using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.Cheats;

// Configuração de exibição compartilhada pelo launcher e pelo painel lateral.
internal sealed partial class Companion
{
    private DisplayChoice displayChoice = DisplayChoice.Load();
    private readonly DisplayPicker? launcherDisplays;
    // A aba Ajustes é recriada ao navegar. A referência fraca libera o seletor que saiu da árvore visual.
    private WeakReference<DisplayPicker>? settingsDisplays;

    /// <summary>Insere o seletor de telas no contexto visual correspondente.</summary>
    private void AddDisplaySettings(StackPanel body)
    {
        var picker = new DisplayPicker(this, overlay: true);
        settingsDisplays = new(picker);
        body.Children.Add(picker);
    }

    /// <summary>Descarta as seleções provisórias nas duas superfícies ao confirmar uma configuração.</summary>
    private void RefreshDisplayPicker()
    {
        launcherDisplays?.Reset();
        if (settingsDisplays?.TryGetTarget(out var picker) == true)
            picker.Reset();
    }

    /// <summary>Restringe a janela às dimensões que o Windows reservou para aplicativos no monitor.</summary>
    internal static void LimitToWorkArea(Window window)
    {
        void Fit()
        {
            nint handle = new WindowInteropHelper(window).Handle;
            if (handle == 0 || !Native.TryGetMonitorWorkArea(handle, out var work))
                return;
            // A área útil vem em pixels físicos e os limites do WPF usam unidades de 1/96 de polegada.
            double scale = Math.Max(1, Native.GetDpiForWindow(handle) / 96d);
            window.MaxHeight = Math.Max(1, (work.Bottom - work.Top) / scale - 24);
            window.MaxWidth = Math.Max(1, (work.Right - work.Left) / scale - 24);
        }
        window.MaxHeight = Math.Max(1, SystemParameters.WorkArea.Height - 24);
        window.SourceInitialized += (_, _) => Fit();
        window.LocationChanged += (_, _) => Fit();
        window.DpiChanged += (_, _) => window.Dispatcher.InvokeAsync(Fit);
    }

    // Botões na própria janela evitam abrir controles flutuantes que tomariam o foco do jogo.
    /// <summary>Seletor com rascunho próprio. Escolher um destino ainda não move a janela da partida.</summary>
    private sealed class DisplayPicker : StackPanel
    {
        private readonly Companion owner;
        private readonly bool overlay;
        private DisplayChoice draft;
        private IReadOnlyList<AuroraDisplay> lastScreens = [];

        /// <summary>Inicializa uma edição independente com a configuração confirmada no launcher.</summary>
        internal DisplayPicker(Companion owner, bool overlay)
        {
            this.owner = owner;
            this.overlay = overlay;
            draft = owner.displayChoice;
            Margin = new Thickness(0, 0, 0, 10);
            Refresh();
        }

        /// <summary>Descarta o rascunho local e enumera novamente as telas disponíveis.</summary>
        internal void Reset()
        {
            draft = owner.displayChoice;
            Refresh();
        }

        /// <summary>Usa o estilo do local de abertura e destaca as opções atualmente escolhidas.</summary>
        private Button Choice(string text, Action action, bool selected = false)
        {
            string caption = selected ? "✓ " + text : text;
            if (overlay)
            {
                var button = IntegratedWindow.Button(caption, action);
                button.Tag = selected;
                return button;
            }
            var control = DesktopUi.Button(caption, action);
            if (caption.Length > 32)
                control.Content = new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
            if (selected)
            {
                control.Background = DesktopUi.Brush("#315740");
                control.Foreground = DesktopUi.Brush("#FFF9E9");
            }
            return control;
        }

        /// <summary>Inclui uma instrução no seletor com o estilo do launcher ou do painel integrado.</summary>
        private void Line(string text, double size = 13)
        {
            Children.Add(overlay ? IntegratedWindow.Label(text, size) : DesktopUi.Text(text, size));
        }

        /// <summary>Atualiza os destinos provisórios até que o usuário pressione Aplicar.</summary>
        private void Select(DisplayChoice choice)
        {
            draft = choice;
            Refresh();
        }

        /// <summary>Reconstrói a lista apenas quando a topologia ou a área útil mudou.</summary>
        internal void CheckMonitors()
        {
            var screens = AuroraDisplays.All();
            if (!lastScreens.SequenceEqual(screens))
                Refresh();
        }

        /// <summary>Atualiza as opções e resolve os dois destinos para o rascunho em edição.</summary>
        internal void Refresh()
        {
            Children.Clear();
            var screens = AuroraDisplays.All();
            lastScreens = screens;
            var current = AuroraDisplays.ForWindow(owner.integratedGame, screens);
            var (game, panel) = AuroraDisplays.Resolve(screens, draft, current);
            if (draft.Dual && draft != owner.displayChoice && game is not null && panel is not null)
                draft = new(true, game.Id, panel.Id);
            Line("Exibição", 19);
            var modes = new UniformGrid { Columns = 2 };
            modes.Children.Add(Choice("Integrado", () => Select(draft with { Dual = false }), !draft.Dual));
            modes.Children.Add(Choice("Dois monitores", () => Select(draft with { Dual = true }), draft.Dual));
            Children.Add(modes);
            if (draft.Dual)
            {
                Line("Jogo em tela cheia");
                foreach (var screen in screens)
                {
                    Children.Add(Choice(screen.Label, () => Select(draft with
                    {
                        GameId = screen.Id,
                        // Se o jogo passar para a tela do painel, ofereça a antiga tela do jogo ao Aurora.
                        PanelId = panel?.Id == screen.Id ? game?.Id ?? "" : draft.PanelId
                    }), game == screen));
                }
                Line("Dashboard do Aurora");
                foreach (var screen in screens.Where(screen => screen != game))
                    Children.Add(Choice(screen.Label, () => Select(draft with { PanelId = screen.Id }), panel == screen));
                if (game is null || panel is null)
                {
                    if (draft == owner.displayChoice)
                        Line("Tela salva indisponível. O painel ficará oculto até a reconexão. Você também pode escolher Integrado.");
                    else if (screens.Count < 2)
                        Line("Conecte outra tela e selecione Estender nas configurações de exibição do Windows.");
                    else
                        Line("Selecione uma tela para o jogo e outra para o Aurora.");
                }
            }
            else
                Line("O jogo e as ferramentas compartilham a mesma tela.");

            var actions = new UniformGrid { Columns = draft.Dual ? 2 : 1 };
            var apply = Choice("Aplicar exibição", () => Apply());
            apply.IsEnabled = draft != owner.displayChoice && (!draft.Dual || game is not null && panel is not null);
            actions.Children.Add(apply);
            if (draft.Dual)
                actions.Children.Add(Choice("Atualizar telas", Refresh));
            Children.Add(actions);
        }

        /// <summary>Valida a seleção antes de pedir à janela principal que aplique o modo de exibição.</summary>
        internal bool Apply()
        {
            if (draft == owner.displayChoice)
                return true;
            if (owner.switching)
                return false;
            if (draft.Dual)
            {
                // Um monitor pode ter sido desconectado entre o desenho da lista e o clique.
                var screens = AuroraDisplays.All();
                var current = AuroraDisplays.ForWindow(owner.integratedGame, screens);
                var (game, panel) = AuroraDisplays.Resolve(screens, draft, current);
                if (game is null || panel is null)
                {
                    Refresh();
                    return false;
                }
                draft = new(true, game.Id, panel.Id);
            }
            owner.ChangeDisplay(draft);
            return true;
        }
    }
}
