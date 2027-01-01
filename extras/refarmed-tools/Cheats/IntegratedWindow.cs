using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Moldura WPF que acompanha a janela real do jogo. Organiza as ferramentas sem tomar o foco do teclado.
/// </summary>
internal sealed partial class IntegratedWindow : Window
{
    private static readonly Brush Cream = new SolidColorBrush(Color.FromRgb(255, 246, 217));
    private static readonly Brush Dark = new SolidColorBrush(Color.FromRgb(57, 35, 21));
    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(41, 86, 64));
    /// <summary>
    /// Resolve a fonte privada do pacote para que a interface não dependa de instalação no Windows.
    /// </summary>
    private static FontFamily LocalFont(string family) => new(new Uri(AppContext.BaseDirectory), "./Fonts/#" + family + ", Segoe UI");
    private static readonly FontFamily DisplayFont = LocalFont("Aurora Campo");
    private static readonly FontFamily BodyFont = LocalFont("Aurora Texto");
    private static readonly ControlTemplate ButtonFace = CreateButtonFace();
    private static readonly DataTemplate ButtonText = CreateButtonText();
    private readonly Dictionary<string, Button> tabs = new();
    private static readonly string Assets = Path.Combine(AppContext.BaseDirectory, "OverlayAssets");
    private static readonly Dictionary<string, BitmapImage?> Images = new(StringComparer.OrdinalIgnoreCase);
    // O retângulo preto apenas reserva a área da partida. Companion posiciona a própria
    // janela do ReFarmed sobre os limites devolvidos por TargetRect.
    private readonly Border viewport = new() { Background = Brushes.Black, Margin = new Thickness(28) };
    private readonly StackPanel content = new();
    private readonly TextBlock message = Label("", 13);
    private readonly StackPanel villagerCards = new() { Orientation = Orientation.Horizontal };
    private readonly Border villagerHud = new() { Visibility = Visibility.Collapsed };
    private readonly ScrollViewer villagerScroll;
    private readonly Dictionary<short, (TextBlock Location, TextBlock Status)> villagerLabels = new();
    private readonly TextBlock heading = Label("Início", 26);
    private readonly TextBlock guidance = Label("Abrir Jornada", 17, Dark);
    private readonly TextBlock progress = Label("Roteiros · Agenda · Relações", 13, Dark);
    /// <summary>Abre a ficha correspondente ao nome escolhido na faixa de aldeões.</summary>
    internal Action<string>? OpenPerson { get; set; }
    /// <summary>Deslocamento vertical que a Jornada preserva ao atualizar a mesma página.</summary>
    internal double PageOffset { get => scroll.VerticalOffset; set => scroll.ScrollToVerticalOffset(value); }
    /// <summary>Atualiza o título da próxima recomendação e o resumo de progresso no cabeçalho.</summary>
    internal void Advise(string title, string subtitle)
    {
        guidance.Text = title;
        guidance.ToolTip = title;
        progress.Text = subtitle;
    }
    private readonly Grid frame = new();
    private readonly Image frameArt = new() { Stretch = Stretch.Fill, IsHitTestVisible = false };
    private readonly Grid root = new() { Margin = new Thickness(13) };
    private readonly Border titlePlaque;
    private readonly StackPanel top;
    private readonly Grid left = new() { Margin = new Thickness(0, 10, 10, 0) };
    private readonly Grid footerContent = new() { Height = 40 };
    private readonly Button manageVillagers;
    private readonly Border side;
    private readonly UniformGrid nav = new() { Columns = 3, Margin = new Thickness(0, 0, 0, 5) };
    private readonly DockPanel sideGrid = new() { Background = new SolidColorBrush(Color.FromArgb(204, 53, 30, 16)) };
    private readonly ScrollViewer scroll;
    private readonly Action<string> navigate;
    private readonly string? storagePath;
    private readonly Action close;
    private HwndSource? source;
    private double aspect = 4d / 3;

    /// <summary>
    /// Constrói as áreas permanentes de navegação, jogo e cartões com callbacks fornecidos pela janela
    /// principal.
    /// </summary>
    internal IntegratedWindow(Action<string> navigate, Action expand, Action close, string? storagePath = null)
    {
        this.storagePath = storagePath;
        this.navigate = navigate;
        this.close = close;
        taskDetails.Click += (_, _) => navigate("Recomendação");
        Title = "ReFarmed · Central de controle";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowActivated = false;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(20, 29, 20));
        FontFamily = BodyFont;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        FontSize = 14;
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(70) });
        root.RowDefinitions.Add(new RowDefinition());
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.05, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titlePlaque = Surface("panels/title_plaque.png", new Thickness(20, 8, 20, 8));
        var brand = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(statusLandscape);
        titlePlaque.SizeChanged += (_, _) => FitCompanionCards();
        var wordmark = Label("Aurora", 28, Dark);
        wordmark.Margin = new Thickness(7, 0, 20, 0);
        wordmark.VerticalAlignment = VerticalAlignment.Center;
        brand.Children.Add(wordmark);
        var hint = journeyHint;
        foreach (var line in new[] { guidance, progress })
        {
            line.Margin = new Thickness(2, 0, 2, 1);
            line.TextWrapping = TextWrapping.NoWrap;
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            hint.Children.Add(line);
        }
        guidance.FontWeight = FontWeights.Bold;
        hint.MouseLeftButtonUp += (_, e) => { e.Handled = true; navigate("Recomendação"); };
        brand.Children.Add(hint);
        titlePlaque.Child = brand;
        brand.Background = new SolidColorBrush(Color.FromArgb(210, 56, 32, 16));
        wordmark.Foreground = Cream;
        guidance.Foreground = Cream;
        progress.Foreground = Brushes.Wheat;
        root.Children.Add(titlePlaque);
        top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center };
        top.Children.Add(Button("Expandir jogo", expand));
        top.Children.Add(Button("Fechar", close));
        Grid.SetColumn(top, 1);
        root.Children.Add(top);

        left.RowDefinitions.Add(new RowDefinition());
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        frame.Background = Brushes.Black;
        frame.Children.Add(viewport);
        frame.Children.Add(frameArt);
        left.Children.Add(frame);
        var footer = villagerFooter;
        // Mantenha a altura do rodapé fixa. Incluir, remover ou ocultar um cartão de aldeão
        // não deve reduzir o espaço reservado ao jogo.
        footerContent.ColumnDefinitions.Add(new ColumnDefinition());
        footerContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        villagerScroll = new ScrollViewer { Content = villagerCards, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, CanContentScroll = false };
        villagerScroll.PreviewMouseWheel += (_, args) =>
        {
            if (villagerScroll.ScrollableWidth <= 0)
                return;
            villagerScroll.ScrollToHorizontalOffset(villagerScroll.HorizontalOffset - args.Delta);
            args.Handled = true;
        };
        var hudContent = new DockPanel();
        double CardStep() => villagerCards.Children.Count == 0 ? 0 :
            ((FrameworkElement)villagerCards.Children[0]).ActualWidth + 4;
        var previous = Button("‹", () => villagerScroll.ScrollToHorizontalOffset(villagerScroll.HorizontalOffset - CardStep()));
        var next = Button("›", () => villagerScroll.ScrollToHorizontalOffset(villagerScroll.HorizontalOffset + CardStep()));
        previous.ToolTip = "Aldeões anteriores";
        next.ToolTip = "Próximos aldeões";
        foreach (var arrow in new[] { previous, next })
        {
            arrow.Width = 27;
            arrow.MinHeight = 28;
            arrow.Margin = new Thickness(1, 3, 1, 3);
            // Hidden reserva espaço para as setas sem provocar nova medição da faixa ao exibi-las.
            arrow.Visibility = Visibility.Hidden;
        }
        villagerScroll.ScrollChanged += (_, _) =>
        {
            previous.Visibility = next.Visibility = villagerScroll.ScrollableWidth > 0 ? Visibility.Visible : Visibility.Hidden;
            previous.IsEnabled = villagerScroll.HorizontalOffset > 0;
            next.IsEnabled = villagerScroll.HorizontalOffset < villagerScroll.ScrollableWidth;
        };
        DockPanel.SetDock(previous, Dock.Left);
        DockPanel.SetDock(next, Dock.Right);
        hudContent.Children.Add(previous);
        hudContent.Children.Add(next);
        hudContent.Children.Add(villagerScroll);
        villagerHud.Child = hudContent;
        footerContent.Children.Add(villagerHud);
        manageVillagers = Button("Acompanhar aldeões", () => navigate("Aldeões"));
        System.Windows.Automation.AutomationProperties.SetName(manageVillagers, "Acompanhar aldeões");
        footerContent.SizeChanged += (_, _) => FitCompanionCards();
        villagerScroll.SizeChanged += (_, _) => FitCompanionCards();
        Grid.SetColumn(manageVillagers, 1);
        footerContent.Children.Add(manageVillagers);
        footer.Child = footerContent;
        Grid.SetRow(footer, 1);
        left.Children.Add(footer);
        Grid.SetRow(left, 1);
        root.Children.Add(left);

        side = Surface("panels/side_panel.png", new Thickness(22, 22, 22, 18));
        foreach (var (tab, icon) in new[] { ("Início","home"), ("Jornada","journey"), ("Cheats","cheats"), ("Guia","guide"),
                     ("Aldeões","villagers"), ("Fazenda","farm"), ("Mineração","waterfall_mine"), ("Presentes","gifts"), ("Ajustes","hotkeys"),
                     ("Hoje","journey"), ("Agenda","guide"), ("Progresso","journey"), ("Roteiro","guide"), ("Pendências","journey"),
                     ("Eventos","guide"), ("Economia","home"), ("Animais","farm"), ("Plantações","farm"), ("Mais","hotkeys") })
        {
            var button = Button(tab, () => navigate(tab));
            tabs.Add(tab, button);
            button.Padding = new Thickness(2, 2, 2, 2);
            var stack = new StackPanel { Orientation = Orientation.Horizontal };
            var graphic = Artwork(icon switch { "home" => "icons/gameplay/coin_64.png", "journey" => "icons/gameplay/heart_64.png", _ => "icons/navigation/" + icon + "_64.png" }, 21);
            if (graphic.Source is not null)
                stack.Children.Add(graphic);
            var caption = Label(tab, 13);
            caption.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
            caption.Margin = new Thickness(3,0,0,0);
            caption.VerticalAlignment = VerticalAlignment.Center;
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(caption);
            button.Content = stack;
            button.ContentTemplate = null;
            button.ToolTip = tab;
            System.Windows.Automation.AutomationProperties.SetName(button,tab);
            button.MinHeight = 35;
            if (VisualLayout.MainTabs.Contains(tab)) nav.Children.Add(button);
        }
        DockPanel.SetDock(nav, Dock.Top);
        DockPanel.SetDock(heading, Dock.Top);
        DockPanel.SetDock(message, Dock.Bottom);
        sideGrid.Children.Add(nav);
        sideGrid.Children.Add(heading);
        sideGrid.Children.Add(message);
        scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        sideGrid.Children.Add(scroll);
        InstallMap();
        InstallNavigation();
        scroll.PanningMode = PanningMode.VerticalOnly;
        content.Margin = new Thickness(1, 0, 4, 6);
        heading.Margin = new Thickness(6, 2, 3, 4);
        message.Background = Dark;
        message.Padding = new Thickness(9, 6, 9, 6);
        message.Visibility = Visibility.Collapsed;
        Grid.SetColumn(side, 1);
        Grid.SetRow(side, 1);
        side.Margin = new Thickness(0, 10, 0, 0);
        root.Children.Add(side);
        Content = root;
        // Depois da criação da janela nativa, o estilo e o tratamento de WM_MOUSEACTIVATE
        // permitem usar os controles sem transferir o teclado da partida para o WPF.
        SourceInitialized += (_, _) =>
        {
            Native.MakeClickableOverlay(Handle);
            source = HwndSource.FromHwnd(Handle);
            source?.AddHook(MouseHook);
        };
        frame.SizeChanged += (_, _) => ResizeViewport();
        SizeChanged += (_, _) => FitDashboard();
        Closing += (_, args) =>
        {
            // Encaminhe o fechamento ao coordenador para restaurar a janela do jogo antes de destruir a moldura.
            if (!ClosingAllowed)
            {
                args.Cancel = true;
                this.close();
            }
        };
    }

    /// <summary>Autoriza o fechamento definitivo depois que o coordenador conclui a restauração.</summary>
    internal bool ClosingAllowed { get; set; }
    /// <summary>Identificador da janela WPF usado para posicioná-la em relação ao jogo.</summary>
    internal nint Handle => new WindowInteropHelper(this).Handle;
    /// <summary>Área rolável que o coordenador preenche com a ferramenta selecionada.</summary>
    internal StackPanel ContentPanel => content;
    /// <summary>Mostra o resultado da ação atual e libera a linha ao receber uma mensagem vazia.</summary>
    internal void SetStatus(string value)
    {
        message.Text = value;
        message.ToolTip = IsDashboard && value.Length != 0 ? value : null;
        message.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Recompõe os cartões a partir da seleção atual e associa as ações de consulta e remoção.</summary>
    internal void SetVillagerHud(IReadOnlyList<Villager> people, bool visible, Action<Villager> remove)
    {
        villagerCards.Children.Clear();
        villagerLabels.Clear();
        foreach (var person in people)
        {
            var card = new ResidentCard { Width = 260, Margin = new Thickness(2, 1, 2, 1), Padding = new Thickness(5, 1, 3, 1),
                BorderThickness = new Thickness(1), BorderBrush = Cream, CornerRadius = new CornerRadius(6), Background = Dark };
            var body = new DockPanel();
            var dismiss = Button("×", () => remove(person));
            dismiss.ToolTip = $"Parar de acompanhar {person.Name}";
            dismiss.Width = 26;
            dismiss.MinHeight = 26;
            dismiss.Margin = new Thickness(1, 2, 0, 2);
            DockPanel.SetDock(dismiss, Dock.Right);
            body.Children.Add(dismiss);
            var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = new DockPanel();
            var name = Label(person.Name + " ·", 12);
            name.FontWeight = FontWeights.SemiBold;
            name.Margin = new Thickness(0, 0, 4, 0);
            DockPanel.SetDock(name, Dock.Left);
            title.Children.Add(name);
            var location = Label("Local indisponível", 12);
            location.Margin = new Thickness(0);
            location.TextWrapping = TextWrapping.NoWrap;
            location.TextTrimming = TextTrimming.CharacterEllipsis;
            title.Children.Add(location);
            var status = Label("Aguardando dados", 11);
            status.LineStackingStrategy = name.LineStackingStrategy = location.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            status.LineHeight = location.LineHeight = name.LineHeight = 17;
            status.Margin = new Thickness(0);
            status.TextWrapping = TextWrapping.NoWrap;
            status.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(title);
            content.Children.Add(status);
            content.Cursor = Cursors.Hand;
            content.MouseLeftButtonUp += (_,e) => { e.Handled = true; OpenPerson?.Invoke(person.Name); };
            body.Children.Add(content);
            card.Child = body;
            villagerCards.Children.Add(card);
            // As atualizações periódicas alteram somente os rótulos. Use o ID mesmo quando houver nomes iguais.
            villagerLabels.Add(person.Id, (location, status));
        }
        SetVillagerHudVisibility(visible);
        FitCompanionCards();
        villagerScroll.ScrollToHorizontalOffset(0);
    }

    /// <summary>Alterna a visibilidade da faixa mantendo o tamanho reservado ao jogo.</summary>
    internal void SetVillagerHudVisibility(bool visible)
    {
        villagerHud.Visibility = visible && villagerLabels.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateVillagerPlaceholder();
    }

    /// <summary>Atualiza a indicação de acesso e diferencia dados da partida de previsões de rotina.</summary>
    internal void UpdateVillagerReadings(IReadOnlyDictionary<short, GameSession.VillagerReading>? readings,
        string? unavailable = null)
    {
        foreach (var (id, labels) in villagerLabels)
        {
            var reading = readings?.GetValueOrDefault(id);
            string location = reading?.Place ?? "Local indisponível";
            string access = reading?.Access switch
            {
                VillagerAccess.Unreachable => "Sem acesso",
                VillagerAccess.Public when reading.Observed => "Na sua área",
                _ => reading?.AccessLabel ?? ""
            };
            // Em cartões estreitos, a restrição de acesso e a fonte vêm antes da hora.
            string status = reading is null ? unavailable ?? "Aguardando dados" :
                $"{access} · {(reading.Observed ? "Visto" : reading.Assigned ? "Jogo" : "Rotina")} · {reading.Minute / 60:00}:{reading.Minute % 60:00}";
            if (labels.Location.Text != location)
                labels.Location.Text = location;
            if (labels.Status.Text != status)
                labels.Status.Text = status;
            var skin = AuroraSkin.Read(labels.Status);
            labels.Status.Foreground = reading?.Access switch
            {
                VillagerAccess.Unreachable => skin?.Warning ?? Brushes.Salmon,
                VillagerAccess.Restricted or VillagerAccess.Closed => skin?.Warning ?? Brushes.Gold,
                _ => skin?.Ink ?? Cream
            };
            labels.Location.ToolTip = labels.Status.ToolTip = reading?.Tooltip ?? unavailable;
            if (labels.Location.TextTrimming != TextTrimming.None)
                System.Windows.Automation.AutomationProperties.SetHelpText(labels.Location, reading?.Tooltip ?? unavailable ?? "");
        }
    }
    /// <summary>
    /// Marca a aba ativa inclusive para tecnologias assistivas e limpa o conteúdo da aba anterior.
    /// </summary>
    internal void SetPage(string value, string? tab = null)
    {
        mapPage.Visibility = Visibility.Collapsed;
        rail.Visibility = Visibility.Collapsed;
        heading.Text = value == "Mais" ? "Todas as ferramentas" : value;
        if (usingBoard) boardHost.SelectBlock(VisualLayout.Tool);
        SetStatus("");
        MarkTab(tab ?? value);
        content.Children.Clear();
        scroll.ScrollToTop();
    }

    /// <summary>Marca o atalho direto ou, se estiver recolhido, a aba de origem.</summary>
    internal void MarkTab(string key, string? fallback = null)
    {
        marked = key;
        UpdatePin(menu.Groups[VisualLayout.Menu].Any(i => i.Id == key) ? key : fallback ?? key);
        bool InMenu(string id) => tabs.TryGetValue(id, out var button) && button.Parent != null;
        string current = InMenu(key) ? key : fallback is not null && InMenu(fallback) ? fallback : "Mais";
        foreach (var pair in tabs)
        {
            bool active = pair.Key == current;
            pair.Value.Tag = active;
            pair.Value.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
            if (pair.Value.Content is StackPanel cell && cell.Children.OfType<TextBlock>().FirstOrDefault() is { } caption)
                caption.TextDecorations = active ? TextDecorations.Underline : null;
            System.Windows.Automation.AutomationProperties.SetItemStatus(pair.Value,active ? "Aba atual" : "");
        }
    }

    /// <summary>Preserva o clique na interface sem permitir que ele altere a janela ativa no Windows.</summary>
    private static nint MouseHook(nint hwnd, int msg, nint wparam, nint lparam, ref bool handled)
    {
        if (msg != 0x0021) // WM_MOUSEACTIVATE
            return 0;
        handled = true;
        return 3; // MA_NOACTIVATE, preserving the mouse click
    }

    /// <summary>Seleciona a moldura adequada e usa 4:3 se a proporção fornecida não for plausível.</summary>
    internal void SetAspect(double value)
    {
        aspect = value > 0.7 && value < 4 ? value : 4d / 3;
        frameArt.Source = Bitmap(aspect > 1.5 ? "frames/decorative_frame_16_9.png" : "frames/decorative_frame_4_3.png");
        ResizeViewport();
    }

    /// <summary>
    /// Calcula o maior retângulo centralizado que preserva a proporção e a espessura da moldura.
    /// </summary>
    private void ResizeViewport()
    {
        double width = Math.Max(0, frame.ActualWidth - 64), height = Math.Max(0, frame.ActualHeight - 64);
        if (width == 0 || height == 0)
            return;
        width = Math.Min(width, height * aspect);
        height = width / aspect;
        viewport.Width = width;
        viewport.Height = height;
        viewport.HorizontalAlignment = HorizontalAlignment.Center;
        viewport.VerticalAlignment = VerticalAlignment.Center;
        frameArt.Width = width + 64;
        frameArt.Height = height + 64;
        frameArt.HorizontalAlignment = HorizontalAlignment.Center;
        frameArt.VerticalAlignment = VerticalAlignment.Center;
    }

    /// <summary>
    /// Converte os dois cantos em pixels físicos de tela para alinhar o jogo mesmo em monitores com DPI
    /// diferente.
    /// </summary>
    internal Native.Rect? TargetRect()
    {
        // No segundo monitor o jogo já está em tela cheia. Não há retângulo de encaixe a comunicar.
        if (IsDashboard || !IsVisible || viewport.ActualWidth < 64 || viewport.ActualHeight < 64)
            return null;
        Point topLeft = viewport.PointToScreen(new Point(0, 0));
        Point bottomRight = viewport.PointToScreen(new Point(viewport.ActualWidth, viewport.ActualHeight));
        return new Native.Rect { Left = (int)Math.Round(topLeft.X), Top = (int)Math.Round(topLeft.Y),
            Right = (int)Math.Round(bottomRight.X), Bottom = (int)Math.Round(bottomRight.Y) };
    }

    /// <summary>Cria um rótulo com quebra de linha e seleciona a fonte de título ou de corpo pelo tamanho.</summary>
    internal static TextBlock Label(string value, double size = 14, Brush? color = null) => new AuroraCaption(size, color)
    {
        Text = value, FontSize = size, Foreground = color ?? Cream, FontFamily = size >= 18 ? DisplayFont : BodyFont,
        Margin = new Thickness(3, 3, 3, 5), TextWrapping = TextWrapping.Wrap
    };

    /// <summary>Liga o clique à ação do coordenador sem capturar o foco de teclado.</summary>
    internal static Button Button(string text, Action action)
    {
        var button = CreateButton(text);
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>Aplica o estilo compartilhado aos botões comuns e aos botões reutilizados no dashboard.</summary>
    private static Button CreateButton(string text) => new AuroraButton()
    {
        Content = text, Focusable = false, FontFamily = BodyFont,
        Cursor = Cursors.Hand, Template = ButtonFace, ContentTemplate = ButtonText, Margin = new Thickness(3),
        Padding = new Thickness(7, 4, 7, 4), MinHeight = 35
    };

    /// <summary>Permite quebrar o texto de comandos longos sem depender de larguras fixas.</summary>
    private static DataTemplate CreateButtonText()
    {
        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("."));
        label.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        label.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
        return new DataTemplate { VisualTree = label };
    }

    /// <summary>Monta os estados visuais dos botões compartilhados pelas abas e pelo dashboard.</summary>
    private static ControlTemplate CreateButtonFace()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 2));
        border.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(202, 144, 76)));
        border.SetValue(Border.BackgroundProperty, new LinearGradientBrush(Color.FromRgb(255, 243, 211), Color.FromRgb(242, 203, 148), 90));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        border.Name = "face";
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        // Tag igual a true sinaliza a seleção persistente, mesmo depois que o usuário solta o mouse.
        foreach (var (property, state, fill, ink) in new[] {
            (UIElement.IsMouseOverProperty, true, (Brush)Brushes.LemonChiffon, Dark),
            (FrameworkElement.TagProperty, true, Accent, Cream),
            (ButtonBase.IsPressedProperty, true, Accent, Cream),
            (UIElement.IsEnabledProperty, false, (Brush)Brushes.Tan, Dark) })
        {
            var trigger = new Trigger { Property = property, Value = state };
            trigger.Setters.Add(new Setter(Border.BackgroundProperty, fill, "face"));
            trigger.Setters.Add(new Setter(Control.ForegroundProperty, ink));
            if (property == FrameworkElement.TagProperty)
                trigger.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.Gold, "face"));
            if (property == UIElement.IsMouseOverProperty)
                trigger.Setters.Add(new Setter(Border.BorderBrushProperty, Dark, "face"));
            template.Triggers.Add(trigger);
        }
        return template;
    }

    /// <summary>Prepara as listas de seleção usadas pelo painel com navegação por clique.</summary>
    internal static ListBox List(IEnumerable<object> values, Action<object> select, double maxHeight = 220)
    {
        var list = new AuroraList { ItemsSource = values, MaxHeight = maxHeight, Focusable = false,
            Background = Cream, Foreground = Dark, BorderBrush = Brushes.BurlyWood, Margin = new Thickness(3) };
        list.Resources["AuroraHover"] = Brushes.Wheat;
        list.Resources["AuroraSelect"] = Accent;
        list.Resources["AuroraSelectedInk"] = Cream;
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        var line = new FrameworkElementFactory(typeof(TextBlock));
        line.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("."));
        line.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        list.ItemTemplate = new DataTemplate { VisualTree = line };
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 34d));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        var row = new FrameworkElementFactory(typeof(Border));
        row.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        row.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        row.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        row.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = row }));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("AuroraHover")));
        style.Triggers.Add(hover);
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("AuroraSelect")));
        selected.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("AuroraSelectedInk")));
        style.Triggers.Add(selected);
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6)));
        // A seleção precisa acontecer no clique, pois os itens não aceitam o foco do teclado.
        // SelectionChanged é o único responsável por notificar a ferramenta.
        style.Setters.Add(new EventSetter(UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler((sender, args) =>
            {
                if (sender is ListBoxItem item && item.IsEnabled)
                {
                    args.Handled = true;
                    item.IsSelected = true;
                }
            })));
        list.ItemContainerStyle = style;
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is { } item) select(item); };
        return list;
    }

    /// <summary>Exibe uma ilustração decorativa, deixando os cliques para o controle que a contém.</summary>
    internal static Image Artwork(string file, double size) => new AuroraIcon()
    {
        Source = Bitmap(file), Width = size, Height = size, Stretch = Stretch.Uniform, IsHitTestVisible = false
    };

    /// <summary>Reserva a margem interna do conteúdo, preservando os cantos ilustrados no redimensionamento.</summary>
    private static Border Surface(string file, Thickness padding) => new SlicedSurface(file)
    {
        Padding = padding, CornerRadius = new CornerRadius(8)
    };

    /// <summary>
    /// Superfície em nove partes que preserva o acabamento dos cantos ao redimensionar os painéis.
    /// </summary>
    internal sealed class SlicedSurface(string file) : Border
    {
        private Thickness? originalPadding;

        internal void Apply(AuroraSkin skin)
        {
            originalPadding ??= Padding;
            // Preservar a altura do rodapé. As outras superfícies podem usar margens mais leves.
            if (!file.EndsWith("title_plaque.png", StringComparison.Ordinal))
                Padding = skin.Wood && skin.Options.Texture ? originalPadding.Value : new Thickness(9, 7, 9, 7);
            InvalidateVisual();
        }
        /// <summary>Usa a imagem inteira como alternativa quando o pacote não contém o recorte central.</summary>
        protected override void OnRender(DrawingContext drawing)
        {
            var style = AuroraSkin.Read(this);
            if (style == null || style.Wood && style.Options.Texture)
            {
                DrawWood(drawing);
                if (style == null) return;
            }
            double trim = style.Wood && style.Options.Texture ? Math.Min(Padding.Top, 14) : 1;
            var area = new Rect(trim, trim, Math.Max(0, ActualWidth - 2 * trim), Math.Max(0, ActualHeight - 2 * trim));
            if (area.Width <= 0 || area.Height <= 0) return;
            var rim = style.Options.Border == 0 ? null : new Pen(style.Edge, style.Options.Border);
            drawing.DrawRoundedRectangle(style.Surface, rim, area, 10, 10);

        }

        private void DrawWood(DrawingContext drawing)
        {
            string folder = Path.ChangeExtension(file, null) + "_9slice/";
            string[] names = ["top_left", "top", "top_right", "left", "center", "right", "bottom_left", "bottom", "bottom_right"];
            // O limite de meia dimensão evita uma região central com largura ou altura negativa.
            double edge = Math.Min(22, Math.Min(ActualWidth, ActualHeight) / 2);
            double[] x = [0, edge, ActualWidth - edge, ActualWidth];
            double[] y = [0, edge, ActualHeight - edge, ActualHeight];
            if (Bitmap(folder + "center.png") is null)
            {
                drawing.DrawRectangle(ArtBrush(file, Dark), null, new Rect(0, 0, ActualWidth, ActualHeight));
                return;
            }
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    if (Bitmap(folder + names[row * 3 + column] + ".png") is { } image)
                        drawing.DrawImage(image, new Rect(x[column], y[row], x[column + 1] - x[column], y[row + 1] - y[row]));
        }
    }

    /// <summary>Usa a cor fornecida se o arquivo de arte estiver ausente.</summary>
    private static Brush ArtBrush(string file, Brush fallback) => Bitmap(file) is { } element
        ? new ImageBrush(element) { Stretch = Stretch.Fill } : fallback;

    /// <summary>
    /// Reutiliza imagens carregadas e congeladas, inclusive o resultado de uma busca sem arquivo
    /// correspondente.
    /// </summary>
    private static BitmapImage? Bitmap(string file)
    {
        if (Images.TryGetValue(file, out var cached))
            return cached;
        if (!File.Exists(Path.Combine(Assets, file)))
            return Images[file] = null;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(Path.Combine(Assets, file), UriKind.Absolute);
        image.EndInit();
        image.Freeze();
        return Images[file] = image;
    }
}
