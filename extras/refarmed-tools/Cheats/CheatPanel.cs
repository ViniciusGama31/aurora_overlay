using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Refarmed.Tools.Desktop;
using CheatEffect = Refarmed.Tools.Cheats.Effect;

namespace Refarmed.Tools.Cheats;

/// <summary>Estado visível da grade da mina. Uma desativação pendente dura até a saída do andar.</summary>
internal sealed record MineExactUiState(bool Active, bool Stopping, string Message, bool CanEnable = false);
/// <summary>
/// Ponte entre o painel clássico e a sessão da mina para consultar e alternar o mapa da visita.
/// </summary>
internal sealed record MineExactControls(Func<MineExactUiState> Read, Action Enable, Action Disable);

/// <summary>
/// Painel clássico de edição com o jogo pausado. A janela principal mantém a responsabilidade de retomar a
/// partida.
/// </summary>
internal sealed class CheatPanel : Window
{
    private readonly GameSession game;
    private readonly Action close;
    private readonly Func<bool> confirm;
    private readonly MineExactControls? exactMine;
    private readonly string mineMapShortcut;
    private readonly PanelPreferences preferences;
    private List<string> favorites;
    private readonly TextBox search = new() { MinHeight = 36, Padding = new Thickness(8, 5, 8, 5) };
    private readonly ComboBox categories = new() { MinHeight = 34 };
    private readonly ListBox results = new();
    private readonly TabControl tabs = new();
    private readonly TabItem home = new() { Header = "Início" };
    private readonly TabItem catalog = new() { Header = "Catálogo" };
    private readonly TabItem effects = new() { Header = "Efeitos" };
    private readonly TabItem guide = new() { Header = "Guia" };
    private readonly GuideView guideView = new();
    private readonly ContentControl detail = new()
    {
        Visibility = Visibility.Collapsed,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly TextBlock status = Label("", 13);
    private readonly TextBlock count = Label("", 13);
    private readonly Button clear;
    private readonly Button openResult;
    private (int X, int Y, int Width, int Height)? bounds;
    private bool dismissing;
    private bool focusSearchOnActivation = true;
    private ComboBox? openDropdown;

    /// <summary>Identifica a janela clássica ao testar o foco ou encaminhar a soltura de Esc.</summary>
    internal nint Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Monta a navegação por abas e conecta os comandos à sessão cuja pausa já foi verificada.</summary>
    internal CheatPanel(GameSession game, Action close, Func<bool> confirm, bool ownsPause,
        MineExactControls? exactMine = null, string mineMapShortcut = "Ctrl esquerdo + Shift + M")
    {
        this.game = game;
        this.close = close;
        this.confirm = confirm;
        this.exactMine = exactMine;
        this.mineMapShortcut = mineMapShortcut;
        preferences = new(Path.Combine(DesktopUi.Storage, "ui-settings.json"));
        favorites = preferences.Load().ToList();
        game.Settings = preferences.LoadEffects();
        Title = "Cheats do ReFarmed";
        Width = 448;
        Height = 730;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Opacity = 0;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/RefarmedCheats;component/PanelStyles.xaml", UriKind.Relative)
        });
        SetResourceReference(BackgroundProperty, "PanelBackground");
        SetResourceReference(ForegroundProperty, "PanelText");
        ApplyColors();
        SystemParameters.StaticPropertyChanged += SystemColorsChanged;

        var layout = new DockPanel();
        var chrome = new StackPanel { Margin = new Thickness(14, 10, 14, 7) };
        DockPanel.SetDock(chrome, Dock.Top);
        var header = new DockPanel();
        var dismiss = Button("Fechar", close);
        AutomationProperties.SetHelpText(dismiss, "Fecha o painel. Atalho Esc.");
        DockPanel.SetDock(dismiss, Dock.Right);
        header.Children.Add(dismiss);
        header.Children.Add(Label("Cheats", 24, true));
        chrome.Children.Add(header);
        var pause = Label(ownsPause ? "Jogo pausado" : "Jogo pausado pelo F7", 12);
        pause.Margin = new Thickness(0, 1, 0, 8);
        pause.SetResourceReference(ForegroundProperty, "PanelMuted");
        chrome.Children.Add(pause);

        var searchRow = new DockPanel();
        clear = Button("Limpar", ClearSearch);
        clear.Visibility = Visibility.Collapsed;
        clear.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(clear, Dock.Right);
        searchRow.Children.Add(clear);
        AutomationProperties.SetName(search, "Buscar cheats");
        AutomationProperties.SetHelpText(search, "Busca no catálogo inteiro. Use a seta para baixo para entrar nos resultados.");
        searchRow.Children.Add(search);
        var searchLabel = new Label { Content = "_Buscar cheats", Target = search, Padding = new Thickness(0, 0, 0, 3) };
        AutomationProperties.SetLabeledBy(search, searchLabel);
        chrome.Children.Add(searchLabel);
        chrome.Children.Add(searchRow);
        layout.Children.Add(chrome);

        status.Margin = new Thickness(14, 4, 14, 8);
        status.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        DockPanel.SetDock(status, Dock.Bottom);
        layout.Children.Add(status);
        var viewport = new Grid { Margin = new Thickness(14, 0, 14, 10) };
        layout.Children.Add(viewport);
        viewport.Children.Add(tabs);
        viewport.Children.Add(detail);
        var frame = new Border { BorderThickness = new Thickness(1), Child = layout };
        frame.SetResourceReference(Border.BorderBrushProperty, "PanelLine");
        Content = frame;

        tabs.Items.Add(home);
        tabs.Items.Add(catalog);
        tabs.Items.Add(effects);
        tabs.Items.Add(guide);
        guide.Content = guideView;
        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != tabs)
                return;
            var visibility = tabs.SelectedItem == guide ? Visibility.Collapsed : Visibility.Visible;
            searchRow.Visibility = searchLabel.Visibility = visibility;
        };
        categories.ItemsSource = PanelCatalog.Entries.Select(e => e.Category).Distinct().OrderBy(c => c, StringComparer.CurrentCulture)
            .Prepend("Todas as categorias").ToArray();
        categories.SelectedIndex = 0;
        AutomationProperties.SetName(categories, "Categoria");
        TrackDropdown(categories);
        AutomationProperties.SetName(results, "Resultados de cheats");
        results.SetResourceReference(BackgroundProperty, "PanelSurface");
        results.SetResourceReference(ForegroundProperty, "PanelText");
        results.ItemTemplate = ResultTemplate();
        VirtualizingPanel.SetIsVirtualizing(results, true);
        VirtualizingPanel.SetVirtualizationMode(results, VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(results, true);
        openResult = Button("Abrir cheat", OpenSelected, primary: true);
        results.SelectionChanged += (_, _) => openResult.IsEnabled = results.SelectedItem is PanelEntry;
        results.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && results.SelectedItem is PanelEntry)
            {
                e.Handled = true;
                OpenSelected();
            }
        };
        results.AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(results, source) is ListBoxItem row && row.Content is PanelEntry entry)
                Open(entry);
        }), handledEventsToo: true);

        BuildHome();
        catalog.Content = BuildCatalog();
        BuildEffects();
        categories.SelectionChanged += (_, _) => RefreshResults();
        search.TextChanged += (_, _) =>
        {
            clear.Visibility = search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (search.Text.Length != 0)
                ShowBrowse(catalog);
            RefreshResults();
        };
        RefreshResults();
        SizeChanged += (_, _) =>
        {
            bool compact = ActualHeight < 320;
            pause.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            count.Visibility = compact && results.Items.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            openResult.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            categories.Visibility = ActualHeight < 225 ? Visibility.Collapsed : Visibility.Visible;
            chrome.Margin = compact ? new Thickness(8, 4, 8, 4) : new Thickness(14, 10, 14, 7);
        };
        PreviewKeyDown += OnKey;
        Activated += (_, _) =>
        {
            if (!focusSearchOnActivation)
                return;
            focusSearchOnActivation = false;
            // Um clique deve deixar o foco no controle escolhido. Ao ativar a janela pelo teclado,
            // a busca é o ponto inicial da navegação.
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                if (tabs.SelectedItem == guide)
                    guideView.FocusSearch();
                else
                    search.Focus();
            }
        };
        Closing += (_, e) =>
        {
            if (dismissing)
                return;
            e.Cancel = true;
            _ = Dispatcher.BeginInvoke(close);
        };
        Closed += (_, _) => SystemParameters.StaticPropertyChanged -= SystemColorsChanged;
    }

    /// <summary>Reúne favoritos persistentes e atalhos contextuais disponíveis no local da partida.</summary>
    private void BuildHome()
    {
        var body = Page();
        var pinned = favorites.Select(id => PanelCatalog.Entries.Single(e => e.Id == id)).ToArray();
        bool inMine = game.InWinterMine();
        if (inMine)
            body.Children.Add(EntryButton(PanelCatalog.Mine, game.ActiveMine is null ? "Desligado nesta visita" : "Ligado nesta visita"));
        if (exactMine is not null)
            AddExactMineControls(body, exactMine);
        body.Children.Add(Label("Favoritos", 18, true));
        if (pinned.Length == 0)
            body.Children.Add(Help("Marque um cheat como favorito para encontrá-lo aqui."));
        foreach (var entry in pinned.Where(e => !inMine || e != PanelCatalog.Mine))
            body.Children.Add(EntryButton(entry));
        var shortcuts = Label("Atalhos", 18, true);
        shortcuts.Margin = new Thickness(0, 12, 0, 4);
        body.Children.Add(shortcuts);
        foreach (var entry in PanelCatalog.QuickAccess.Where(e => !favorites.Contains(e.Id)))
            body.Children.Add(EntryButton(entry));
        home.Content = Scroll(body);
    }

    /// <summary>
    /// Mostra a disponibilidade da grade e bloqueia uma nova alternância durante o desligamento pendente.
    /// </summary>
    private void AddExactMineControls(Panel body, MineExactControls controls)
    {
        body.Children.Add(Label(game.InWinterMine() ? "Mapa exato da Mina de Inverno" : "Mapa exato da mina", 18, true));
        var note = Help("");
        AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
        body.Children.Add(note);
        var toggle = Button("", primary: true);
        toggle.Margin = new Thickness(0, 0, 0, 5);
        body.Children.Add(toggle);
        body.Children.Add(Help($"Minimapa no jogo · {mineMapShortcut}"));
        toggle.Click += (_, _) =>
        {
            try
            {
                var state = ReadState();
                if (state.Stopping)
                    return;
                if (state.Active)
                    controls.Disable();
                else if (state.CanEnable && confirm())
                    controls.Enable();
            }
            catch (Exception error) when (Expected(error)) { Announce(error.Message); }
            finally { Refresh(); }
        };
        Refresh();

        MineExactUiState ReadState() => game.InMappedMine()
            ? controls.Read()
            : new(false, false, "Entre na Mina da Cachoeira ou de Inverno e abra este painel antes de escavar para ativar.");

        void Refresh()
        {
            MineExactUiState state;
            try { state = ReadState(); }
            catch (Exception error) when (Expected(error)) { state = new(false, false, error.Message); }
            string caption = state.Stopping ? "Desligamento solicitado" : state.Active ? "Desligar ao sair do andar" :
                "Ativar mapa exato nesta visita";
            toggle.Content = Label(caption, 14, true);
            toggle.IsEnabled = !state.Stopping && (state.Active || state.CanEnable);
            AutomationProperties.SetName(toggle, caption);
            SetMessage(note, state.Message);
        }
    }

    /// <summary>
    /// Prepara a lista de resultados que compartilha o campo de pesquisa com o restante do painel.
    /// </summary>
    private DockPanel BuildCatalog()
    {
        var body = new DockPanel { Margin = new Thickness(4, 7, 4, 4) };
        var filters = new StackPanel();
        DockPanel.SetDock(filters, Dock.Top);
        filters.Children.Add(categories);
        count.Margin = new Thickness(0, 6, 0, 4);
        filters.Children.Add(count);
        body.Children.Add(filters);
        DockPanel.SetDock(openResult, Dock.Bottom);
        openResult.Margin = new Thickness(0, 5, 0, 0);
        body.Children.Add(openResult);
        body.Children.Add(results);
        return body;
    }

    /// <summary>
    /// Expõe os controles que se repetem durante a partida, separados da edição de valores pontuais.
    /// </summary>
    private void BuildEffects()
    {
        var body = Page();
        body.Children.Add(Help("Os efeitos ligados entram em vigor ao retomar a partida."));
        foreach (var entry in PanelCatalog.Entries.Where(e => e.Effect != CheatEffect.None))
            body.Children.Add(EntryButton(entry, game.Effects.HasFlag(entry.Effect) ? "Ligado" : "Desligado"));
        effects.Content = Scroll(body);
    }

    /// <summary>Reaplica a consulta ao catálogo e tenta conservar a seleção após a filtragem.</summary>
    private void RefreshResults()
    {
        bool isSearch = search.Text.Trim().Length > 0;
        categories.IsEnabled = !isSearch;
        var matches = PanelCatalog.Search(search.Text, !isSearch && categories.SelectedIndex > 0 ? categories.SelectedItem as string : null);
        var previous = results.SelectedItem;
        results.ItemsSource = matches;
        results.SelectedItem = matches.Contains(previous) ? previous : null;
        if (results.SelectedIndex < 0 && matches.Count != 0)
            results.SelectedIndex = 0;
        openResult.IsEnabled = results.SelectedItem is PanelEntry;
        count.Text = matches.Count switch
        {
            0 => "Nenhum cheat encontrado. Tente outro termo.",
            1 => "1 resultado",
            _ => $"{matches.Count} resultados"
        };
        count.Visibility = ActualHeight is > 0 and < 320 && matches.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Limpa a consulta antes de reconstruir a lista completa.</summary>
    private void ClearSearch()
    {
        search.Clear();
        search.Focus();
    }

    /// <summary>
    /// Vincula o botão à entrada do catálogo para reutilizar a mesma ficha nos atalhos e favoritos.
    /// </summary>
    private Button EntryButton(PanelEntry entry, string? value = null)
    {
        var button = Button(value is null ? entry.Name : $"{entry.Name}  ·  {value}", () => Open(entry));
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 4, 0, 0);
        return button;
    }

    /// <summary>Abre a ficha apenas quando o resultado selecionado representa uma entrada do catálogo.</summary>
    private void OpenSelected()
    {
        if (results.SelectedItem is PanelEntry entry)
            Open(entry);
    }

    /// <summary>Encaminha a entrada ao editor adequado e preserva o contexto para a volta à lista.</summary>
    private void Open(PanelEntry entry)
    {
        var wrapper = new DockPanel { Margin = new Thickness(4, 4, 4, 0) };
        var back = Button("Voltar", () =>
        {
            ShowBrowse();
            if (tabs.SelectedItem == catalog && results.SelectedItem is PanelEntry selected)
                (results.ItemContainerGenerator.ContainerFromItem(selected) as ListBoxItem)?.Focus();
            else
                search.Focus();
        });
        back.HorizontalAlignment = HorizontalAlignment.Left;
        DockPanel.SetDock(back, Dock.Top);
        wrapper.Children.Add(back);
        var body = Page();
        body.Children.Add(Label(entry.Category, 12));
        body.Children.Add(Label(entry.Name, 22, true));
        var pin = Button(FavoriteLabel(entry));
        pin.Click += (_, _) => ToggleFavorite(entry, pin);
        pin.HorizontalAlignment = HorizontalAlignment.Left;
        pin.Margin = new Thickness(0, 7, 0, 10);
        body.Children.Add(pin);
        var sourceTab = tabs.SelectedItem as TabItem;
        void ReturnToEntry()
        {
            ShowBrowse(sourceTab);
            Open(entry);
        }
        if (entry.Effect == CheatEffect.Water || entry == PanelCatalog.OutdoorWater ||
            entry.Fields.FirstOrDefault()?.Rule == LiveRule.Water)
            body.Children.Add(Button("Ver estratégia de rega", () =>
                ShowGuide(GuideSection.Strategies, "Canteiros", ReturnToEntry)));
        if (entry.Fields.FirstOrDefault()?.Address == 0x712BC)
            body.Children.Add(Button("Ver efeitos das Power Berries", () =>
                ShowGuide(GuideSection.Tips, "Power Berries", ReturnToEntry)));
        if (entry.Category == "Relacionamentos")
        {
            string person = entry.Name.Split('·')[0].Trim();
            if (GuideCatalog.Articles(GuideSection.People).Any(article => article.Title == person))
                body.Children.Add(Button($"Ver presentes de {person}", () =>
                    ShowGuide(GuideSection.People, person, ReturnToEntry)));
        }
        if (entry.Effect != CheatEffect.None)
            ShowEffect(entry, body);
        else if (entry == PanelCatalog.OutdoorWater)
            ShowOutdoorWatering(body);
        else if (entry.Fields[0].Rule == LiveRule.Mine)
            ShowMine(entry.Fields[0], body);
        else if (entry.IsStorage)
            ShowStorage(entry, body);
        else
            ShowEditor(entry.Fields[0], body);
        wrapper.Children.Add(Scroll(body));
        detail.Content = wrapper;
        detail.Visibility = Visibility.Visible;
        tabs.Visibility = Visibility.Collapsed;
        Announce("");
        back.Focus();
    }

    /// <summary>
    /// Prepara a prévia da rega e pede confirmação antes de aplicar o lote de canteiros ainda secos.
    /// </summary>
    private void ShowOutdoorWatering(Panel body)
    {
        body.Children.Add(Help("Rega os canteiros plantados e secos da área externa uma vez. A terra pode aparecer molhada ao voltar à fazenda."));
        var summary = Help("");
        var feedback = Help("");
        feedback.SetResourceReference(ForegroundProperty, "PanelError");
        AutomationProperties.SetLiveSetting(summary, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(feedback, AutomationLiveSetting.Polite);
        body.Children.Add(summary);
        body.Children.Add(feedback);
        GameSession.WateringPreview? preview = null;
        var apply = Button("Regar canteiros", primary: true);
        apply.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(apply);
        apply.Click += (_, _) =>
        {
            if (preview is null || !confirm())
                return;
            SetMessage(feedback, "");
            try
            {
                int count = game.ApplyWatering(preview);
                Announce(count == 1 ? "1 canteiro regado." : $"{count} canteiros regados.");
            }
            catch (Exception error) when (Expected(error)) { SetMessage(feedback, error.Message); }
            Refresh();
        };
        Refresh();

        void Refresh()
        {
            preview = null;
            apply.IsEnabled = false;
            try
            {
                preview = game.PreviewWatering();
                int count = preview.Writes.Count;
                summary.Text = count switch
                {
                    0 => "Nenhum canteiro seco para regar.",
                    1 => "1 canteiro seco para regar.",
                    _ => $"{count} canteiros secos para regar."
                };
                apply.IsEnabled = count > 0;
            }
            catch (Exception error) when (Expected(error)) { summary.Text = error.Message; }
        }
    }

    /// <summary>
    /// Reabre a navegação depois de fechar uma ficha, restaurando a aba de origem quando informada.
    /// </summary>
    private void ShowBrowse(TabItem? tab = null)
    {
        detail.Visibility = Visibility.Collapsed;
        detail.Content = null;
        tabs.Visibility = Visibility.Visible;
        if (tab is not null)
            tabs.SelectedItem = tab;
        Announce("");
    }

    /// <summary>Leva uma ficha de cheat à seção correspondente do guia integrado ao painel clássico.</summary>
    internal void ShowGuide(GuideSection section, string query = "", Action? returnToCheat = null)
    {
        ShowBrowse(guide);
        guideView.Open(section, query, returnToCheat);
    }

    /// <summary>Apresenta a ação disponível para a ficha segundo a lista atual de favoritos.</summary>
    private string FavoriteLabel(PanelEntry entry) =>
        favorites.Contains(entry.Id) ? "Remover dos favoritos" : "Adicionar aos favoritos";

    /// <summary>
    /// Persiste a nova lista antes de atualizar os controles, evitando exibir um favorito que não foi salvo.
    /// </summary>
    private void ToggleFavorite(PanelEntry entry, Button pin)
    {
        var pending = favorites.ToList();
        if (!pending.Remove(entry.Id))
            pending.Add(entry.Id);
        try
        {
            preferences.Save(pending);
            favorites = pending;
            string label = FavoriteLabel(entry);
            pin.Content = Label(label, 14);
            AutomationProperties.SetName(pin, label);
            BuildHome();
            Announce(favorites.Contains(entry.Id) ? "Adicionado aos favoritos." : "Removido dos favoritos.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Announce("Não foi possível salvar os favoritos.");
        }
    }

    /// <summary>
    /// Coordena parâmetros, confirmação e estado real do efeito. Uma falha de validação exige refletir o
    /// estado da sessão.
    /// </summary>
    private void ShowEffect(PanelEntry entry, Panel body)
    {
        var settings = game.Settings;
        var controls = new StackPanel();
        TextBox? value = null;
        CheckBox? clockNow = null, hurricane = null, blizzard = null;
        switch (entry.Effect)
        {
            case CheatEffect.Clock:
                clockNow = Check("Manter a hora atual", settings.ClockMinute is null);
                controls.Children.Add(clockNow);
                uint clockMinute = settings.ClockMinute ?? 360;
                value = EffectInput(controls, "Horário fixo (HH:mm)", $"{clockMinute / 60:00}:{clockMinute % 60:00}");
                value.IsEnabled = clockNow.IsChecked != true;
                clockNow.Click += (_, _) => value.IsEnabled = clockNow.IsChecked != true;
                break;
            case CheatEffect.Materials:
                value = EffectInput(controls, "Quantidade por material (0 a 999)", settings.Materials.ToString(CultureInfo.InvariantCulture));
                break;
            case CheatEffect.Water:
                value = EffectInput(controls, "Carga do regador (0 a 100)", settings.Water.ToString(CultureInfo.InvariantCulture));
                break;
            case CheatEffect.Weather:
                hurricane = Check("Evitar furacão", settings.Storms.HasFlag(Storms.Hurricane));
                blizzard = Check("Evitar nevasca", settings.Storms.HasFlag(Storms.Blizzard));
                controls.Children.Add(hurricane);
                controls.Children.Add(blizzard);
                break;
        }
        if (controls.Children.Count != 0)
        {
            body.Children.Add(controls);
            body.Children.Add(Button("Salvar ajustes", () =>
            {
                try
                {
                    SaveSettings();
                    Announce("Ajustes salvos.");
                }
                catch (Exception error) when (Expected(error)) { Announce(error.Message); }
            }));
        }
        var blocked = game.ContinuousBlockReason();
        if (blocked is not null)
            body.Children.Add(Help(blocked));
        var toggle = new ToggleButton { MinHeight = 36, IsChecked = game.Effects.HasFlag(entry.Effect) };
        // Mesmo que a partida já não permita ligar efeitos, o jogador deve poder interromper um ativo.
        toggle.IsEnabled = blocked is null || toggle.IsChecked == true;
        AutomationProperties.SetName(toggle, entry.Name);
        toggle.Content = toggle.IsChecked == true ? "Ligado" : "Desligado";
        toggle.Click += (_, _) =>
        {
            bool currentlyOn = game.Effects.HasFlag(entry.Effect);
            try
            {
                if (toggle.IsChecked == true && !currentlyOn && confirm())
                {
                    SaveSettings();
                    game.SetEffect(entry.Effect, true);
                }
                else if (toggle.IsChecked == false && currentlyOn)
                    game.SetEffect(entry.Effect, false);
                if (currentlyOn != game.Effects.HasFlag(entry.Effect))
                {
                    BuildEffects();
                    Announce(currentlyOn ? "Efeito desligado." : "Efeito ligado. Entra em vigor ao retomar.");
                }
            }
            catch (Exception error) when (Expected(error)) { Announce(error.Message); }
            finally
            {
                // O WPF alterna o botão antes do evento. Releia a sessão também após cancelar ou falhar.
                toggle.IsChecked = game.Effects.HasFlag(entry.Effect);
                toggle.Content = toggle.IsChecked == true ? "Ligado" : "Desligado";
            }
        };
        body.Children.Add(toggle);
        body.Children.Add(Help("Entra em vigor ao retomar a partida."));

        void SaveSettings()
        {
            var current = game.Settings;
            if (entry.Effect == CheatEffect.Clock)
            {
                uint? minute = null;
                if (clockNow?.IsChecked != true)
                {
                    if (!PanelCatalog.TryTime(value!.Text, out uint hour))
                        throw new InvalidDataException("Digite um horário válido, no formato HH:mm.");
                    minute = hour;
                }
                current = current with { ClockMinute = minute };
            }
            else if (entry.Effect is CheatEffect.Materials or CheatEffect.Water)
            {
                uint max = entry.Effect == CheatEffect.Materials ? 999u : LiveCheats.WaterFull;
                if (!uint.TryParse(value!.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint number) || number > max)
                    throw new InvalidDataException($"Digite um número inteiro de 0 a {max}.");
                current = entry.Effect == CheatEffect.Materials ? current with { Materials = number } : current with { Water = number };
            }
            else if (entry.Effect == CheatEffect.Weather)
            {
                var storms = (hurricane?.IsChecked == true ? Storms.Hurricane : 0) |
                    (blizzard?.IsChecked == true ? Storms.Blizzard : 0);
                if (storms == 0)
                    throw new InvalidDataException("Escolha ao menos um tipo de tempestade.");
                current = current with { Storms = storms };
            }
            // Guarde os parâmetros antes de trocar a configuração em memória. Salvar não liga o efeito.
            if (current != game.Settings)
            {
                preferences.SaveEffects(current);
                game.Settings = current;
            }
        }
    }

    /// <summary>Edita a faixa de andares e a seleção de minérios da visita atual à mina de inverno.</summary>
    private void ShowMine(Field field, Panel body)
    {
        var saved = preferences.LoadMine();
        var config = game.ActiveMine ?? saved;
        var mystrile = Check("Mystrile", config.Ores.HasFlag(MineOre.Mystrile));
        var orichalcum = Check("Oricalco", config.Ores.HasFlag(MineOre.Orichalcum));
        var adamantite = Check("Adamantita", config.Ores.HasFlag(MineOre.Adamantite));
        body.Children.Add(mystrile);
        body.Children.Add(orichalcum);
        body.Children.Add(adamantite);
        int[] floors = Enumerable.Range(1, 10).ToArray();
        var first = new ComboBox { MinHeight = 34, ItemsSource = floors, SelectedItem = config.First };
        var last = new ComboBox { MinHeight = 34, ItemsSource = floors, SelectedItem = config.Last };
        AddInput(body, "Primeiro andar", first);
        AddInput(body, "Último andar", last);
        body.Children.Add(Help("Começa desligado a cada visita. Os itens já coletados permanecem com você."));
        var toggle = new ToggleButton { MinHeight = 36, Margin = new Thickness(0, 6, 0, 4) };
        AutomationProperties.SetName(toggle, "Mineração");
        var reason = Help("");
        Refresh();
        body.Children.Add(reason);
        body.Children.Add(toggle);
        body.Children.Add(Button("Salvar ajustes", () =>
        {
            try
            {
                var requested = Selected();
                // Com a visita ativa, mudar a seleção altera a tabela em uso. Fora dela, guarde apenas
                // a preferência para a próxima ativação manual.
                if (game.ActiveMine is not null)
                {
                    if (!confirm())
                        return;
                    if (game.MineBlockReason(field) is { } unavailable)
                        throw new InvalidOperationException(unavailable);
                    preferences.SaveMine(requested);
                    game.SetMine(field, requested);
                }
                else
                    preferences.SaveMine(requested);
                Announce(game.ActiveMine is null ? "Ajustes salvos. A mineração continua desligada." : "Distribuição da mina atualizada.");
            }
            catch (Exception error) when (Expected(error)) { Announce(error.Message); }
            finally { Refresh(); }
        }));
        toggle.Click += (_, _) =>
        {
            try
            {
                if (!confirm())
                    return;
                if (game.ActiveMine is not null)
                {
                    game.SetMine(field, null);
                    Announce("Mineração desligada. Chances originais restauradas.");
                }
                else
                {
                    var requested = Selected();
                    preferences.SaveMine(requested);
                    game.SetMine(field, requested);
                    Announce("Mineração ligada nesta visita.");
                }
            }
            catch (Exception error) when (Expected(error)) { Announce(error.Message); }
            finally { Refresh(); }
        };

        MineSettings Selected()
        {
            var ores = (mystrile.IsChecked == true ? MineOre.Mystrile : 0) |
                (orichalcum.IsChecked == true ? MineOre.Orichalcum : 0) |
                (adamantite.IsChecked == true ? MineOre.Adamantite : 0);
            var value = new MineSettings(ores, (int)first.SelectedItem, (int)last.SelectedItem);
            if (!value.Valid)
                throw new InvalidDataException("Escolha pelo menos um minério e uma faixa válida de andares.");
            return value;
        }

        void Refresh()
        {
            toggle.IsChecked = game.ActiveMine is not null;
            toggle.Content = toggle.IsChecked == true ? "Ligado" : "Desligado";
            try
            {
                string? blocked = game.MineBlockReason(field);
                toggle.IsEnabled = blocked is null;
                reason.Text = blocked ?? "";
            }
            catch (Exception error) when (Expected(error))
            {
                toggle.IsEnabled = false;
                reason.Text = error.Message;
            }
        }
    }

    /// <summary>Cria uma opção de seleção inicializada com a preferência recuperada para a visita.</summary>
    private static CheckBox Check(string caption, bool selected) =>
        new() { Content = caption, IsChecked = selected, Padding = new Thickness(3, 4, 3, 4) };

    /// <summary>Cria o campo curto de parâmetro, usado tanto para quantidades quanto para HH:mm.</summary>
    private TextBox EffectInput(Panel body, string caption, string initial)
    {
        var input = new TextBox { Text = initial, MinHeight = 34, MaxLength = 5 };
        AddInput(body, caption, input);
        return input;
    }

    /// <summary>Converte a seleção de caixa e posição em um único campo editável de armazenamento.</summary>
    private void ShowStorage(PanelEntry entry, Panel body)
    {
        var editor = new StackPanel();
        var slot = new ComboBox { MinHeight = 36 };
        if (entry.Fields[0].Rule == LiveRule.Toolbox)
        {
            var box = new ComboBox { MinHeight = 36, ItemsSource = Enumerable.Range(1, 8).ToArray() };
            AddInput(body, "Caixa", box);
            box.SelectionChanged += (_, _) =>
            {
                if (box.SelectedIndex < 0)
                    return;
                slot.ItemsSource = entry.Fields.Skip(box.SelectedIndex * 8).Take(8).ToArray();
                slot.SelectedIndex = 0;
            };
            box.SelectedIndex = 0;
        }
        else
        {
            slot.ItemsSource = entry.Fields;
            slot.SelectedIndex = 0;
        }
        AddInput(body, "Espaço", slot);
        body.Children.Add(editor);
        slot.SelectionChanged += (_, _) => FillSlot();
        FillSlot();

        void FillSlot()
        {
            editor.Children.Clear();
            if (slot.SelectedItem is Field selected)
                ShowEditor(selected, editor);
        }
    }

    /// <summary>
    /// Interpreta o campo conforme sua regra e limita as escolhas antes de confirmar a alteração com o jogo
    /// pausado.
    /// </summary>
    private void ShowEditor(Field field, Panel body)
    {
        uint current;
        try
        {
            if (game.BlockReason(field) is { } reason)
            {
                body.Children.Add(Help(reason));
                return;
            }
            current = game.ReadField(field);
        }
        catch (Exception error) when (Expected(error))
        {
            body.Children.Add(Help(error.Message));
            return;
        }

        var currentText = Label($"Valor atual: {Format(field, current)}", 14, true);
        body.Children.Add(currentText);
        Button? undoWeather=null;
        if(field.Address==Catalog.Weather)
        {
            currentText.Text=game.ForecastNow().Summary;
            body.Children.Add(Help("Só amanhã. A previsão seguinte volta a ser sorteada pelo jogo."));
            undoWeather=Button("Desfazer previsão");
            undoWeather.IsEnabled=game.ForecastUndo(game.ForecastNow()).HasValue;
        }
        var hint = Label("", 13);
        hint.SetResourceReference(ForegroundProperty, "PanelMuted");
        ComboBox? choices = null;
        TextBox? text = null;
        // Um intervalo unitário representa uma ação com resultado fixo. Os demais campos
        // usam a lista de escolhas do catálogo ou aceitam um valor digitado.
        bool action = field.Minimum == field.Maximum;
        if (!action && field.Choices is not null)
        {
            choices = new ComboBox { MinHeight = 36, ItemsSource = field.Choices };
            choices.SelectedItem = field.Choices.FirstOrDefault(c => c.Value == current);
            AddInput(body, "Novo valor", choices);
            if (choices.SelectedIndex < 0)
                hint.Text = "Escolha um novo valor para continuar.";
        }
        else if (!action)
        {
            text = new TextBox { Text = Format(field, current), MaxLength = 10, MinHeight = 36, Padding = new Thickness(8, 5, 8, 5) };
            AddInput(body, "Novo valor", text);
            hint.Text = field.Rule == LiveRule.Clock ? "Use HH:mm, de 00:00 a 23:59." : $"De {field.Minimum:N0} a {field.Maximum:N0}.";
        }
        if (field.Rule == LiveRule.Clock)
            body.Children.Add(Help("Os eventos do intervalo pulado não são executados."));
        var errorText = Label("", 13, true);
        errorText.SetResourceReference(ForegroundProperty, "PanelError");
        AutomationProperties.SetLiveSetting(errorText, AutomationLiveSetting.Polite);
        if (hint.Text.Length > 0)
            body.Children.Add(hint);
        body.Children.Add(errorText);
        var conflictText = Help("");
        body.Children.Add(conflictText);
        var apply = Button(ActionLabel(field), primary: true);
        apply.Click += (_, _) => Commit();
        apply.HorizontalAlignment = HorizontalAlignment.Left;
        apply.Margin = new Thickness(0, 7, 0, 4);
        apply.IsEnabled = choices is null || choices.SelectedItem is Choice;
        body.Children.Add(apply);
        // A previsão original só pode ser recuperada durante o mesmo dia e enquanto a leitura continuar
        // compatível.
        if(undoWeather!=null)
        {
            undoWeather.Click+=(_,_) =>
            {
                if(game.ForecastUndo(game.ForecastNow()) is not uint original || choices==null) return;
                choices.SelectedItem=field.Choices!.Single(c=>c.Value==original);
                Commit();
            };
            body.Children.Add(undoWeather);
        }
        RefreshConflict();
        if (choices is not null)
            choices.SelectionChanged += (_, _) => { apply.IsEnabled = choices.SelectedItem is Choice; SetMessage(errorText, ""); };
        if (text is not null)
        {
            text.TextChanged += (_, _) => SetMessage(errorText, "");
            text.PreviewKeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter)
                    return;
                e.Handled = true;
                Commit();
            };
        }

        void Commit()
        {
            Announce("");
            SetMessage(errorText, "");
            try
            {
                uint value = field.Minimum;
                if (choices is not null)
                {
                    if (choices.SelectedItem is not Choice choice)
                        throw new InvalidDataException("Escolha um novo valor para continuar.");
                    value = choice.Value;
                }
                else if (text is not null && field.Rule == LiveRule.Clock)
                {
                    if (!PanelCatalog.TryTime(text.Text, out value))
                        throw new InvalidDataException("Digite um horário válido, no formato HH:mm.");
                }
                else if (text is not null && !uint.TryParse(text.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value))
                    throw new InvalidDataException("Digite um número inteiro dentro da faixa exibida.");
                // Valide os limites antes de pedir confirmação. O mesmo codificador atende ao editor
                // de cartão e às fichas ao vivo.
                _ = field.Encode(value);
                if (!confirm())
                    return;
                var conflict = game.ConflictingEffect(field);
                game.Apply(field, value, conflict);
                BuildEffects();
                RefreshConflict();
                // Mostre o valor relido. Campos compostos podem representar o resultado com uma máscara.
                uint actual = game.ReadField(field);
                currentText.Text = $"Valor atual: {Format(field, actual)}";
                if(undoWeather!=null)
                {
                    currentText.Text=game.ForecastNow().Summary;
                    undoWeather.IsEnabled=game.ForecastUndo(game.ForecastNow()).HasValue;
                }
                Announce(conflict == CheatEffect.None ? $"{field.Name} atualizado." :
                    $"{PanelCatalog.EffectName(conflict)} desligado. {field.Name} atualizado.");
                string? blocked = game.BlockReason(field);
                if (blocked is not null)
                {
                    apply.IsEnabled = false;
                    SetMessage(errorText, blocked);
                }
            }
            catch (Exception error) when (Expected(error)) { SetMessage(errorText, error.Message); }
        }

        // Deixe explícito, inclusive para leitores de tela, quando aplicar vai desligar um efeito.
        void RefreshConflict()
        {
            var conflict = game.ConflictingEffect(field);
            string caption = conflict == CheatEffect.None ? ActionLabel(field) : "Desligar e aplicar";
            apply.Content = Label(caption, 14, true);
            AutomationProperties.SetName(apply, caption);
            conflictText.Text = conflict == CheatEffect.None ? "" : $"Ao aplicar, o efeito {PanelCatalog.EffectName(conflict)} será desligado.";
            conflictText.Visibility = conflict == CheatEffect.None ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Encaminha Ctrl+F e a navegação por teclado ao guia ou à lista, conforme a aba ativa.</summary>
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (tabs.SelectedItem == guide && detail.Visibility != Visibility.Visible)
                guideView.FocusSearch();
            else
            {
                search.Focus();
                search.SelectAll();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Down && search.IsKeyboardFocusWithin)
        {
            ShowBrowse(catalog);
            if (results.SelectedItem is PanelEntry selected)
            {
                results.ScrollIntoView(selected);
                results.Focus();
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                {
                    if (results.IsKeyboardFocusWithin && results.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem row)
                        Keyboard.Focus(row);
                }));
            }
            e.Handled = true;
        }
    }

    /// <summary>Fecha primeiro o seletor aberto para que o mesmo Esc não descarte a ficha inteira.</summary>
    internal void OnEscapeReleased()
    {
        if (openDropdown is { IsDropDownOpen: true } combo)
        {
            combo.IsDropDownOpen = false;
            return;
        }
        close();
    }

    /// <summary>Formata valores do jogo para exibição, inclusive cores de coração entre dois limiares.</summary>
    private static string Format(Field field, uint value)
    {
        if (field.Rule == LiveRule.Clock && value < 1440)
            return $"{value / 60:00}:{value % 60:00}";
        if (field.Rule == LiveRule.MysticBerry)
            return value == 0 ? "Inativo" : "Ativo";
        var exact = field.Choices?.FirstOrDefault(c => c.Value == value);
        if (field.Choices is not null && field.Name.Contains("coração", StringComparison.Ordinal))
            return $"{Catalog.HeartColor(field, value)?.Label} ({value})";
        return exact?.Label ?? value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Substitui o rótulo genérico de aplicação por uma descrição da ação específica do campo.</summary>
    private static string ActionLabel(Field field) => field.Rule switch
    {
        LiveRule.MysticBerry => "Ativar Mystic Berry",
        LiveRule.Utensils => "Liberar utensílios",
        LiveRule.Barn or LiveRule.Coop => "Concluir expansão",
        LiveRule.Greenhouse => "Construir estufa",
        LiveRule.Swim => "Cruzar a chegada",
        LiveRule.Sumo => "Derrubar adversária",
        _ => "Aplicar"
    };

    /// <summary>Liga o rótulo ao controle para navegação assistiva e registra seletores que podem consumir Esc.</summary>
    private void AddInput(Panel panel, string name, Control input)
    {
        var label = new Label { Content = name, Target = input, Padding = new Thickness(0, 5, 0, 3) };
        AutomationProperties.SetLabeledBy(input, label);
        if (input is ComboBox combo)
            TrackDropdown(combo);
        panel.Children.Add(label);
        panel.Children.Add(input);
    }

    /// <summary>Registra qual seletor deve consumir o próximo Esc.</summary>
    private void TrackDropdown(ComboBox combo)
    {
        combo.DropDownOpened += (_, _) => openDropdown = combo;
        combo.DropDownClosed += (_, _) =>
        {
            if (openDropdown == combo)
                openDropdown = null;
        };
    }

    /// <summary>Comunica ao usuário o resultado de uma operação sem abrir outra janela.</summary>
    private void Announce(string message)
    {
        status.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        SetMessage(status, message);
    }

    /// <summary>Notifica a região acessível apenas quando há texto para ser anunciado.</summary>
    private static void SetMessage(TextBlock element, string message)
    {
        element.Text = message;
        if (message.Length > 0)
            UIElementAutomationPeer.CreatePeerForElement(element)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    /// <summary>
    /// Delimita erros recuperáveis de entrada, sessão ou armazenamento que podem aparecer no próprio painel.
    /// </summary>
    private static bool Expected(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or Win32Exception;

    /// <summary>Permite quebrar legendas longas dentro da largura disponível no painel.</summary>
    private static TextBlock Label(string text, int size, bool prominent = false) => new()
    {
        Text = text,
        FontSize = size,
        TextWrapping = TextWrapping.Wrap,
        FontWeight = prominent ? FontWeights.SemiBold : FontWeights.Normal
    };

    /// <summary>Exibe a orientação da ficha com a cor secundária atualizada pelo tema.</summary>
    private static TextBlock Help(string text)
    {
        var label = Label(text, 13);
        label.Margin = new Thickness(0, 4, 0, 7);
        label.SetResourceReference(ForegroundProperty, "PanelMuted");
        return label;
    }

    /// <summary>Aplica uma margem comum ao conteúdo das abas do painel clássico.</summary>
    private static StackPanel Page() => new() { Margin = new Thickness(7, 7, 7, 10) };

    /// <summary>Mantém o conteúdo na largura do painel e libera a rolagem vertical quando necessário.</summary>
    private static ScrollViewer Scroll(UIElement child) => new()
    {
        Content = child,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    /// <summary>Aplica a paleta dinâmica e expõe a legenda textual às tecnologias assistivas.</summary>
    private static Button Button(string caption, Action? click = null, bool primary = false)
    {
        var button = new Button
        {
            Content = Label(caption, 14, primary),
            Padding = new Thickness(10, 5, 10, 5),
            MinHeight = 34
        };
        button.SetResourceReference(BackgroundProperty, primary ? "PanelAccent" : "PanelSurface");
        button.SetResourceReference(ForegroundProperty, primary ? "PanelAccentText" : "PanelText");
        button.SetResourceReference(Control.BorderBrushProperty, "PanelLine");
        AutomationProperties.SetName(button, caption);
        if (click is not null)
            button.Click += (_, _) => click();
        return button;
    }

    /// <summary>
    /// Apresenta cada resultado com título e categoria, preservando o objeto original para edição.
    /// </summary>
    private static DataTemplate ResultTemplate()
    {
        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(FrameworkElement.MarginProperty, new Thickness(7, 5, 7, 5));
        var name = new FrameworkElementFactory(typeof(TextBlock));
        name.SetBinding(TextBlock.TextProperty, new Binding(nameof(PanelEntry.Name)));
        name.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        row.AppendChild(name);
        var category = new FrameworkElementFactory(typeof(TextBlock));
        category.SetBinding(TextBlock.TextProperty, new Binding(nameof(PanelEntry.Category)));
        category.SetValue(TextBlock.FontSizeProperty, 12.0);
        row.AppendChild(category);
        return new DataTemplate { VisualTree = row };
    }

    /// <summary>Reage à alteração de alto contraste do Windows sem recriar a sessão.</summary>
    private void SystemColorsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            _ = Dispatcher.BeginInvoke(ApplyColors);
    }

    /// <summary>Atualiza as chaves dinâmicas de PanelStyles.xaml sem perder a seleção do usuário.</summary>
    private void ApplyColors()
    {
        bool high = SystemParameters.HighContrast;
        Resources["PanelBackground"] = high ? SystemColors.WindowBrush : DesktopUi.Brush("#F5F2E6");
        Resources["PanelSurface"] = high ? SystemColors.WindowBrush : DesktopUi.Brush("#FFFDF5");
        Resources["PanelText"] = high ? SystemColors.WindowTextBrush : DesktopUi.Brush("#263629");
        Resources["PanelMuted"] = high ? SystemColors.WindowTextBrush : DesktopUi.Brush("#465847");
        Resources["PanelAccent"] = high ? SystemColors.HighlightBrush : DesktopUi.Brush("#365742");
        Resources["PanelAccentText"] = high ? SystemColors.HighlightTextBrush : Brushes.White;
        Resources["PanelLine"] = high ? SystemColors.WindowTextBrush : DesktopUi.Brush("#889782");
        Resources["PanelError"] = high ? SystemColors.WindowTextBrush : DesktopUi.Brush("#8A2A1B");
    }

    /// <summary>
    /// Ajusta a janela aos limites disponíveis sem ativá-la. Uma área inválida cancela a apresentação.
    /// </summary>
    internal bool Fit(nint parent, Native.Point origin, Native.Rect client)
    {
        uint dpi = Native.GetDpiForWindow(parent);
        var next = Native.TryGetMonitorBounds(parent, out var screen)
            ? PanelCatalog.FitVisible(origin.X, origin.Y, client, dpi, screen)
            : PanelCatalog.Fit(origin.X, origin.Y, client, dpi);
        if (next.Width <= 0 || next.Height <= 0)
            return false;
        if (bounds == next && IsVisible)
            return true;
        nint handle = new WindowInteropHelper(this).EnsureHandle();
        if (!Native.SetWindowPos(handle, new nint(-1), next.X, next.Y, next.Width, next.Height, 0x0010))
            return false;
        bounds = next;
        Opacity = 1;
        return true;
    }

    /// <summary>Exibe o painel na ordem visual correta e preserva o foco do jogo.</summary>
    internal void Present()
    {
        Show();
        const uint noMove = 0x0002, noSize = 0x0001, noActivate = 0x0010;
        // Exibir a janela pode mudar sua ordem de sobreposição. Reposicione sem ativar o teclado.
        _ = Native.SetWindowPos(Handle, new nint(-1), 0, 0, 0, 0, noMove | noSize | noActivate);
    }

    /// <summary>Distingue o encerramento solicitado pela sessão da tentativa de fechar pela interface.</summary>
    internal void Dismiss()
    {
        dismissing = true;
        Close();
    }
}
