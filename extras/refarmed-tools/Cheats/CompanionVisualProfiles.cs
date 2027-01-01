using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Refarmed.Tools.Desktop;
using static Refarmed.Tools.Cheats.IntegratedWindow;

namespace Refarmed.Tools.Cheats;

// O editor ocupa a mesma janela sem ativação usada pelo jogo. Não abre caixas de diálogo que
// capturem o teclado. O rascunho só substitui as preferências depois de gravado com sucesso.
internal sealed partial class Companion
{
    private const string EditorTab = "Personalizar";
    private static string LayoutFile => Path.Combine(DesktopUi.Storage, "interface-v2.json");
    private static VisualProfiles ReadProfiles(out bool recovered) =>
        VisualProfiles.ReadInterface(LayoutFile, Path.Combine(DesktopUi.Storage, "visual-profiles.json"), out recovered);
    private VisualProfiles appearance = VisualProfiles.Default();
    private VisualProfiles? appearanceDraft;
    private bool draftScreen;
    private VisualLayout Layout => appearance.For(dual);
    private bool layoutRecovered;
    private string selectedSection = "Interface";
    private bool journeyMore;

    /// <summary>Preserva os formulários abertos ao mudar de tela e recompõe apenas as páginas personalizáveis.</summary>
    private void ApplyAppearance(bool first, bool changedMode)
    {
        if (integrated is null) return;
        if (first)
        {
            appearance = ReadProfiles(out layoutRecovered);
            // Personalizar pode ser a primeira aba, sem passar pela troca de página.
            draftScreen = dual;
            appearanceDraft = null;
            beforeEditor = null;
            selectedSection = "Interface";
            integratedTab = Layout.StartTab;
        }
        ApplyScreen();
        dashboardContext.Profile = Layout;
        if (first)
        {
            OpenInitialPage();
            if (layoutRecovered) integrated.SetStatus("A aparência foi restaurada. Revise em Ajustes › Personalizar.");
            return;
        }
        // Preservar o editor montado mantém a captura, o texto e as alterações locais não confirmadas.
        if (!changedMode || integratedEntry is not null || integrated.MapOpen || integratedTab == EditorTab) return;
        if (integratedTab == "Jornada") DrawJourney(true);
        else if (integratedTab is "Início" or "Aldeões" or "Guia" or "Presentes" or "Mineração" or "Mais" ||
                 integratedTab == "Fazenda" && integratedCropGrid != null)
        {
            double offset = integrated.PageOffset;
            OpenInitialPage();
            integrated.PageOffset = offset;
        }
    }

    /// <summary>Resolve atalhos de subpáginas sem duplicar as telas e seus controles de segurança.</summary>
    private bool OpenVisualDestination(string name)
    {
        if (name == EditorTab && integratedTab != EditorTab)
        {
            beforeEditor = integratedTab;
            if (appearanceDraft == null) selectedSection = "Interface";
            draftScreen = dual;
        }
        switch (name)
        {
            case "Hoje" or "Agenda" or "Progresso" or "Roteiro" or "Pendências" or "Eventos" or "Economia":
                JourneyPage(name == "Pendências" ? "Atrasos" : name);
                return true;
            case "Animais":
                OpenIntegratedTab("Fazenda");
                integrated?.ShowFarmMap();
                return true;
            case "Plantações":
                OpenIntegratedTab("Fazenda");
                integrated?.MarkTab("Plantações", "Fazenda");
                return true;
            case "Jornada" when journal != null && !Layout.Shows(VisualLayout.Journey, "Hoje"):
                JourneyPage(Layout.Visible(VisualLayout.Journey).FirstOrDefault() ?? "Hoje");
                return true;
            default: return false;
        }
    }

    /// <summary>É sempre possível recuperar uma aba ou restaurar o perfil sem precisar de uma tecla.</summary>
    private void ShowMore(StackPanel body)
    {
        var controls = Row(body, 2);
        Link(controls, "Personalizar", () => OpenIntegratedTab(EditorTab), true);
        Link(controls, "Ajustes", () => OpenIntegratedTab("Ajustes"));
        Link(controls, "Teclas de atalho", () => OpenQuick("Teclas de atalho"));
        Link(controls, "Recentes", () => OpenQuick("Recentes"));
        if (dual)
        {
            Link(controls, "Modo integrado", ToggleDisplay);
            Link(controls, "Fechar Aurora", LeaveIntegrated);
        }
        Note(body, "Ferramentas", 19);
        var tools = Row(body, 2);
        foreach (var key in Layout.Groups[VisualLayout.Menu].Select(item => item.Id))
        {
            if (key is "Ajustes" or EditorTab or "Teclas de atalho" or "Recentes") continue;
            Link(tools, key, () => OpenIntegratedTab(key));
        }
        Link(body, "Ampliar mapa da fazenda", () => integrated?.ShowFarmMap());
        Link(body, "Restaurar aparência padrão…", () =>
        {
            appearanceDraft = appearance.WithLayout(dual, VisualLayout.FromPreset(VisualLayout.Complete));
            OpenIntegratedTab(EditorTab);
        });
    }

    /// <summary>Usa os mesmos nomes de destino da Jornada e mantém acesso às páginas recolhidas.</summary>
    private void DrawJourneyNavigation(StackPanel body)
    {
        integrated?.MarkTab(journeyView == "Atrasos" ? "Pendências" : journeyView == "Presentes" ? "Jornada" : journeyView, "Jornada");
        var items = Layout.Groups[VisualLayout.Journey];
        string Caption(string id) => id switch
        {
            "Presentes" => "Rodada",
            "Jornadas" => "Históricos",
            "Atrasos" => "Pendências",
            _ => id
        };
        var grid = Row(body, 3);
        // Em Hoje, deixe a tarefa e o roteiro à vista. O menu completo usa uma única expansão.
        var main = items.Where(item => !item.Hidden).Take(journeyView == "Hoje" ? 2 : items.Length).ToArray();
        foreach (var item in main)
            Link(grid, Caption(item.Id), () => JourneyPage(item.Id), item.Id == journeyView);
        var other = Row(body, 3);
        other.Visibility = journeyMore ? Visibility.Visible : Visibility.Collapsed;
        foreach (var item in items.Except(main))
            Link(other, Caption(item.Id), () => { journeyMore = false; JourneyPage(item.Id); }, item.Id == journeyView);
        if (other.Children.Count > 0)
            Link(grid, "Mais…", () => { journeyMore = !journeyMore; ToggleSection(other); },
                items.Except(main).Any(item => item.Id == journeyView));
    }

    private static void ToggleSection(UIElement section) =>
        section.Visibility = section.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>
    /// Reordena os blocos de uma ferramenta. As opções ocultas continuam acessíveis por um clique
    /// explícito, inclusive o controle para encerrar um efeito já ligado.
    /// </summary>
    private void ArrangeBlocks(StackPanel body, string group, Dictionary<string, UIElement> blocks, int columns = 1)
    {
        Panel Destination() => columns == 1 ? new StackPanel() : new UniformGrid { Columns = columns };
        var shown = Destination();
        var hidden = Destination();
        foreach (var item in Layout.Groups[group])
        {
            if (!blocks.TryGetValue(item.Id, out var component)) continue;
            (item.Hidden ? hidden : shown).Children.Add(component);
        }
        body.Children.Add(shown);
        if (hidden.Children.Count == 0) return;
        hidden.Visibility = Visibility.Collapsed;
        var reveal = Link(body, "Mais opções…", () => ToggleSection(hidden));
        hidden.IsVisibleChanged += (_, _) => reveal.Content = hidden.Visibility == Visibility.Visible
            ? "Recolher opções" : "Mais opções…";
        body.Children.Add(hidden);
    }

    /// <summary>Abre os ajustes com um único rascunho compartilhado entre as duas telas.</summary>
    private void ShowAppearanceEditor(StackPanel body)
    {
        appearanceDraft ??= appearance;
        var draft = appearanceDraft;
        DrawAppearanceEditor(body, draft, draftScreen, selectedSection, layoutRecovered,
            (updated, section) =>
            {
                if (integrated is null || integratedTab != EditorTab) return;
                double offset = section == selectedSection ? integrated.PageOffset : 0;
                selectedSection = section;
                appearanceDraft = updated;
                ShowAppearanceEditor(PrepareIntegratedPage(EditorTab));
                integrated.PageOffset = offset;
            },
            () => RunIntegrated(() => SaveAppearance(draft)),
            () =>
            {
                appearanceDraft = null;
                appearance = ReadProfiles(out layoutRecovered);
                ApplyScreen();
                LeaveEditor();
            });
    }

    /// <summary>
    /// Renderização comum ao launcher e à janela do jogo. O modo selecionado é um parâmetro
    /// local para permitir que a Central edite as duas telas mesmo com apenas um monitor conectado.
    /// </summary>
    private static void DrawArrangement(StackPanel body, VisualProfiles draft, bool dual,
        string selectedSection, bool recovered, Action<VisualProfiles, string> redraw, Action save, Action cancel)
    {
        void Redraw(VisualProfiles updated) => redraw(updated, selectedSection);
        var layout = draft.For(dual);
        bool shared = draft.Shared != null;
        string screen = dual ? "Segundo monitor" : "Integrado";
        string other = dual ? "integrado" : "segundo monitor";
        var actions = Row(body, 2);
        Link(actions, "Salvar e aplicar", save, true);
        Link(actions, "Cancelar", cancel);
        Note(body, (shared ? "Ambas as telas" : screen) + " · " + layout.Name, 18);
        if (recovered) Note(body, "O arquivo de aparência está inválido. Salvar criará um perfil recuperado.");
        Note(body, "Menu · " + string.Join(" · ", layout.Toolbar()), 13);
        var models = Row(body, 2);
        foreach (string name in VisualLayout.Presets)
            Link(models, name, () => Redraw(draft.WithLayout(dual, layout with { Name = name, Groups = VisualLayout.FromPreset(name).Groups })), layout.Name == name);
        Link(models, "Restaurar padrão", () => Redraw(draft.WithLayout(dual, VisualLayout.FromPreset(VisualLayout.Complete))));
        var sync = Row(body, 2);
        Link(sync, shared ? "✓ Sincronizadas" : "Sincronizar telas", () => Redraw(draft.ToggleSync(dual)), shared);
        Link(sync, "Copiar do " + other, () => Redraw(draft.CopyFromOther(dual))).IsEnabled = !shared;
        Note(body, shared ? "Ao desligar, a tela atual fica com estas escolhas e a outra recupera o perfil anterior."
            : "Sincronizar usa esta aparência nos dois modos. Copiar só importa a organização uma vez.", 13);

        Note(body, "Organizar", 18);
        var sections = Row(body, 3);
        foreach (string section in VisualLayout.Sections)
            Link(sections, section, () => { selectedSection = section; Redraw(draft); }, section == selectedSection);
        Note(body, selectedSection switch
        {
            VisualLayout.Menu => "A primeira aba abre com o Aurora. O excedente fica em Todas.",
            VisualLayout.Panels => "A ordem das faixas vale no segundo monitor. No integrado, o espaço do jogo é fixo.",
            VisualLayout.Stats => "Estes indicadores aparecem no Início e no status do segundo monitor.",
            VisualLayout.Header => "Escolha as linhas da Jornada no cabeçalho. O painel Jornada deve estar visível.",
            VisualLayout.Actions => "Botões da Jornada no segundo monitor. As opções continuam acessíveis pela aba.",
            _ => "Fixar mantém o item no início da seção. Use as setas para ordenar."
        }, 13);
        if (selectedSection != VisualLayout.Menu)
        {
            string[] preview = layout.Visible(selectedSection).ToArray();
            // A prévia é textual para não redimensionar o jogo nem alterar os painéis antes de salvar.
            var sample = Label(preview.Length == 0 ? "Prévia · Nenhum item fixado na tela"
                : "Prévia · " + string.Join(" › ", preview), 13);
            sample.Background = new SolidColorBrush(Color.FromRgb(41, 86, 64));
            sample.Padding = new Thickness(7, 4, 7, 4);
            body.Children.Add(sample);
        }
        var entries = layout.Groups[selectedSection];
        for (int i = 0; i < entries.Length; i++)
        {
            var item = entries[i];
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            for (int c = 0; c < 3; c++) row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.Children.Add(row);
            void Edit(VisualLayout.Change change) =>
                Redraw(draft.WithLayout(dual, layout.Edit(selectedSection, item.Id, change)));
            void ActionButton(int column, string text, string label, VisualLayout.Change change, bool enabled, bool selected)
            {
                var action = Link(row, text, () => Edit(change), selected);
                Grid.SetColumn(action, column);
                if (column > 0) { action.MinWidth = 32; action.Padding = new Thickness(6, 4, 6, 4); }
                action.IsEnabled = enabled;
                action.ToolTip = label + " · " + item.Id;
                AutomationProperties.SetName(action, (string)action.ToolTip);
            }
            bool required = item.Id == VisualLayout.Tool;
            ActionButton(0, (item.Hidden ? "○ " : "✓ ") + item.Id, required ? "Sempre visível" : item.Hidden ? "Mostrar" : "Ocultar",
                VisualLayout.Change.Toggle, !required, !item.Hidden);
            ActionButton(1, item.Pinned ? "★" : "☆", item.Pinned ? "Desafixar" : "Fixar", VisualLayout.Change.Pin, true, item.Pinned);
            ActionButton(2, "↑", "Subir", VisualLayout.Change.Up, i > 0 && entries[i - 1].Pinned == item.Pinned, false);
            ActionButton(3, "↓", "Descer", VisualLayout.Change.Down, i + 1 < entries.Length && entries[i + 1].Pinned == item.Pinned, false);
        }
        Link(body, "Salvar e aplicar", save, true);
    }

    private Window? appearanceWindow;
    private int appearanceRevision;

    /// <summary>O jogo e a pasta da instalação não participam da edição de preferências visuais.</summary>
    private void OpenOfflineAppearance()
    {
        if (appearanceWindow is { IsVisible: true } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        if (appearanceDraft != null)
        {
            status.Text = "Salve ou cancele a personalização aberta no painel antes de editar na Central.";
            return;
        }
        int revision = appearanceRevision;
        var defaults = ReadProfiles(out bool recovered);
        appearanceWindow = CreateAppearanceWindow(defaults, displayChoice.Dual, recovered, draft =>
        {
            if (appearanceRevision != revision || appearanceDraft != null)
                throw new InvalidOperationException("A aparência mudou no painel. Feche este editor e abra novamente na Central.");
            draft = draft.Persist(LayoutFile);
            appearanceRevision++;
            appearance = draft;
            layoutRecovered = false;
            journeyMore = false;
            if (integrated != null) ApplyAppearance(first: false, changedMode: true);
            status.Text = "Aparência salva. As telas e a partida permanecem como estavam.";
        });
        appearanceWindow.Owner = this;
        appearanceWindow.Closed += (_, _) => appearanceWindow = null;
        appearanceWindow.Show();
    }

    /// <summary>O rascunho pertence a esta janela. Fechar ou cancelar não altera os perfis gravados.</summary>
    private static Window CreateAppearanceWindow(VisualProfiles initial, bool editingDashboard, bool recovered,
        Action<VisualProfiles> commit)
    {
        var draft = initial;
        string section = "Interface";
        var shell = new DockPanel { Margin = new Thickness(12) };
        var options = new StackPanel();
        DockPanel.SetDock(options, Dock.Top);
        shell.Children.Add(options);
        var error = Label("", 14, Brushes.Wheat);
        error.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(error, Dock.Bottom);
        shell.Children.Add(error);
        var body = new StackPanel();
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        shell.Children.Add(scroll);
        var window = new Window
        {
            Title = "Aurora · Personalizar interface", WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(540, SystemParameters.WorkArea.Width), Height = Math.Min(720, SystemParameters.WorkArea.Height),
            Background = new SolidColorBrush(Color.FromRgb(61, 41, 27)), Content = shell, FontSize = 14
        };
        void Save()
        {
            try
            {
                commit(draft);
                window.Close();
            }
            catch (Exception ex) when (Expected(ex))
            {
                error.Text = ex.Message;
                error.Visibility = Visibility.Visible;
            }
        }
        void Draw(bool resetScroll)
        {
            double offset = resetScroll ? 0 : scroll.VerticalOffset;
            body.Children.Clear();
            shell.Background = AuroraSkin.Bind(shell, draft.For(editingDashboard).Style).Surface;
            window.Background = AuroraSkin.Read(shell)!.Canvas;
            options.Children.Clear();
            Note(options, "Escolha o perfil a editar. A exibição do jogo não muda.", 14);
            var row = Row(options, 2);
            bool canSwitch = section == "Interface" || VisualLayout.Sections.Contains(section);
            Link(row, "Integrado", () => { editingDashboard = false; Draw(true); }, !editingDashboard).IsEnabled = canSwitch && editingDashboard;
            Link(row, "Segundo monitor", () => { editingDashboard = true; Draw(true); }, editingDashboard).IsEnabled = canSwitch && !editingDashboard;
            if (!canSwitch) Note(options, "Volte à interface antes de mudar a tela em edição.", 13);
            DrawAppearanceEditor(body, draft, editingDashboard, section, recovered, (updated, selected) =>
            {
                bool changed = section != selected;
                draft = updated;
                section = selected;
                Draw(changed);
            }, Save, window.Close);
            scroll.ScrollToVerticalOffset(offset);
        }
        Draw(true);
        return window;
    }

    private void SaveAppearance(VisualProfiles draft)
    {
        if (integrated == null || integratedTab != EditorTab || !ReferenceEquals(draft, appearanceDraft)) return;
        draft = draft.Persist(LayoutFile);
        appearanceRevision++;
        appearance = draft;
        appearanceDraft = null;
        layoutRecovered = false;
        journeyMore = false;
        dashboardContext.Profile = Layout;
        ApplyScreen();
        LeaveEditor();
        integrated.SetStatus("Aparência salva · " + Layout.Style.Theme);
    }

    private void LeaveEditor()
    {
        selectedSection = "Interface";
        if (navigation.CanGoBack) OpenQuick("Voltar");
        else OpenIntegratedTab(beforeEditor is null or EditorTab ? "Início" : beforeEditor);
        beforeEditor = null;
    }
}
