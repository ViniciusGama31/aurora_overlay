using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Refarmed.Tools.Desktop;
using static Refarmed.Tools.Cheats.Native;

namespace Refarmed.Tools.Cheats;

/// <summary>Editor das teclas de navegação e dos HUDs com validação antes de persistir as escolhas.</summary>
internal sealed class ShortcutSettingsWindow : Window
{
    /// <summary>Lista as ações configuráveis na ordem de apresentação da janela.</summary>
    internal static readonly Dictionary<Shortcut, string> Names = new()
    {
        [Shortcut.Cheats] = "Painel de cheats",
        [Shortcut.MineMap] = "Minimapa",
        [Shortcut.Presents] = "Guia de presentes",
        [Shortcut.Strategies] = "Guia de estratégias",
        [Shortcut.VillagerSearch] = "Buscar aldeão",
        [Shortcut.VillagerCard] = "Mostrar ou ocultar cartão do aldeão",
        [Shortcut.FarmOverlay] = "Mostrar ou ocultar plantações externas",
        [Shortcut.Integrated] = "Alternar janela integrada e tela cheia",
        [Shortcut.Journey] = "Jornada",
        [Shortcut.DisplayMode] = "Alternar Integrado e Dois monitores",
        [Shortcut.Search] = "Busca universal",
        [Shortcut.Back] = "Voltar",
        [Shortcut.Favorites] = "Favoritos",
        [Shortcut.Recent] = "Recentes",
        [Shortcut.ActiveEffects] = "Efeitos ativos",
        [Shortcut.ShortcutCenter] = "Teclas de atalho"
    };
    private readonly Dictionary<Shortcut, Button> rows = new();
    private readonly TextBlock status = DesktopUi.Text("");
    private Shortcut capturing;
    private readonly Func<KeyChord, string?> conflict;

    /// <summary>Rascunho que a janela principal persiste somente se o diálogo terminar em Salvar.</summary>
    internal Dictionary<Shortcut, KeyChord> Bindings { get; private set; }

    /// <summary>Cria uma cópia das associações em uso para permitir que o usuário cancele a edição.</summary>
    internal ShortcutSettingsWindow(Window owner, IReadOnlyDictionary<Shortcut, KeyChord> bindings,
        Func<KeyChord, string?> conflict)
    {
        this.conflict = conflict;
        Bindings = new(bindings);
        Owner = owner;
        Title = "Atalhos · ReFarmed";
        Width = 540;
        SizeToContent = SizeToContent.Height;
        DesktopUi.Theme(this);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Companion.LimitToWorkArea(this);
        var root = new DockPanel { Margin = new Thickness(18) };
        var body = new StackPanel();
        body.Children.Add(DesktopUi.Heading("Atalhos"));
        body.Children.Add(DesktopUi.Text("Selecione uma ação e pressione a combinação. Esc cancela a captura."));
        foreach (var (action, label) in Names)
        {
            var row = new DockPanel();
            var clear = DesktopUi.Button("Limpar", () =>
            {
                capturing = Shortcut.None;
                Bindings.Remove(action);
                status.Text = "";
                Refresh();
            });
            System.Windows.Automation.AutomationProperties.SetName(clear, $"Limpar atalho de {label}");
            DockPanel.SetDock(clear, Dock.Right);
            row.Children.Add(clear);
            var capture = DesktopUi.Button("", () =>
            {
                capturing = action;
                status.Text = $"Pressione a combinação para {label}.";
            });
            row.Children.Add(capture);
            rows[action] = capture;
            body.Children.Add(row);
        }
        var footer = new StackPanel();
        footer.Children.Add(status);
        var actions = new WrapPanel();
        actions.Children.Add(DesktopUi.Button("Restaurar padrões", () =>
        {
            capturing = Shortcut.None;
            var defaults = DefaultShortcuts();
            // Valide o conjunto antes de substituir o rascunho. Um conflito deve preservar todas as edições.
            foreach (var (action, chord) in defaults)
                if (Bindings.GetValueOrDefault(action) != chord && conflict(chord) is { } error)
                {
                    status.Text = $"{Names[action]} · {error}";
                    return;
                }
            Bindings = defaults;
            status.Text = "";
            Refresh();
        }));
        actions.Children.Add(DesktopUi.Button("Salvar atalhos", () => DialogResult = true));
        footer.Children.Add(actions);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        PreviewKeyDown += Capture;
        Refresh();
    }

    /// <summary>Formata a combinação distinguindo modificadores e ação sem tecla atribuída.</summary>
    internal static string Describe(KeyChord? chord)
    {
        if (chord is null)
            return "Sem atalho";
        var parts = new List<string>();
        if (chord.Modifiers.HasFlag(ShortcutModifiers.LeftControl)) parts.Add("Ctrl esquerdo");
        if (chord.Modifiers.HasFlag(ShortcutModifiers.RightControl)) parts.Add("Ctrl direito");
        if (chord.Modifiers.HasFlag(ShortcutModifiers.Shift)) parts.Add("Shift");
        if (chord.Modifiers.HasFlag(ShortcutModifiers.Alt)) parts.Add("Alt");
        parts.Add(KeyInterop.KeyFromVirtualKey(chord.Key).ToString());
        return string.Join(" + ", parts);
    }

    /// <summary>
    /// Captura a tecla final e os modificadores, recusando atalhos reservados ou já associados a outra ação.
    /// </summary>
    private void Capture(object sender, KeyEventArgs e)
    {
        if (capturing == Shortcut.None)
            return;
        e.Handled = true;
        // Em combinações com Alt, o WPF pode fornecer a tecla principal em SystemKey.
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            capturing = Shortcut.None;
            status.Text = "";
            return;
        }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt)
            return;
        // Ctrl esquerdo e direito são atalhos distintos. Shift e Alt são tratados por família.
        var modifiers = ShortcutModifiers.None;
        if (Keyboard.IsKeyDown(Key.LeftCtrl)) modifiers |= ShortcutModifiers.LeftControl;
        if (Keyboard.IsKeyDown(Key.RightCtrl)) modifiers |= ShortcutModifiers.RightControl;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) modifiers |= ShortcutModifiers.Shift;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) modifiers |= ShortcutModifiers.Alt;
        var chord = new KeyChord(KeyInterop.VirtualKeyFromKey(key), modifiers);
        if (!chord.Valid || key == Key.F11 || Keyboard.Modifiers.HasFlag(ModifierKeys.Windows))
        {
            status.Text = "Escolha outra combinação. F7, F11, Esc e a tecla Windows são reservadas.";
            return;
        }
        foreach (var (action, existing) in Bindings)
            if (action != capturing && chord == existing)
            {
                status.Text = $"Combinação já usada por {Names[action]}.";
                return;
            }
        // As demais associações da aplicação são verificadas por quem abriu o diálogo.
        if (conflict(chord) is { } error)
        {
            status.Text = error;
            return;
        }
        Bindings[capturing] = chord;
        capturing = Shortcut.None;
        status.Text = "";
        Refresh();
    }

    /// <summary>Exibe as combinações do rascunho. O aviso de captura é mantido no campo de status.</summary>
    private void Refresh()
    {
        foreach (var (action, button) in rows)
            button.Content = new TextBlock { Text = $"{Names[action]} · {Describe(Bindings.GetValueOrDefault(action))}",
                TextWrapping = TextWrapping.Wrap };
    }
}
