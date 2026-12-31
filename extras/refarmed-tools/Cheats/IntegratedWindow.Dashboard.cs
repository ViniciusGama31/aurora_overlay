using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

// Disposição para uma segunda tela. Os controles continuam ligados às mesmas ações do modo integrado.
internal sealed partial class IntegratedWindow
{
    /// <summary>Indica que o Aurora ocupa seu próprio monitor e não precisa reservar uma área para a partida.</summary>
    internal bool IsDashboard { get; private set; }
    /// <summary>Solicita a volta ao modo integrado pelo mesmo fluxo de validação do launcher.</summary>
    internal Action? SwitchDisplay { get; set; }

    private readonly StackPanel dashboardHeader = new();
    private readonly DockPanel agenda = new() { Margin = new Thickness(14, 8, 14, 4) };
    private readonly Border dashboardFooter = Surface("panels/side_panel.png", new Thickness(20, 14, 20, 16));
    private readonly TextBlock dashboardStats = Label("Aguardando a partida", 16);
    private readonly TextBlock journeyTask = DashboardLine("Escolha uma Jornada", 17);
    private readonly TextBlock journeyProgress = DashboardLine("", 14);
    private readonly TextBlock villagersEmpty = DashboardLine("", 14);
    private readonly TextBlock favoritesEmpty = DashboardLine("Fixe um cheat na aba Cheats para usá-lo aqui.", 14);
    private readonly UniformGrid favorites = new();
    private readonly ScrollViewer favoritesScroll = new()
    {
        Focusable = false,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };
    private readonly TextBlock favoritesHeading = Label("Favoritos", 20);
    private readonly Button completeTask = CreateButton("Concluir");
    private readonly Button suggestion = CreateButton("");
    private Action? completeAction;
    private (long Generation, string? Key) completeOccurrence;
    private Action? suggestionAction;

    // Preserve a árvore visual entre os dois modos. A aba selecionada, o editor em andamento,
    // a rolagem e os cartões de moradores pertencem à sessão.
    /// <summary>Alterna a composição visual respeitando a hierarquia única de cada elemento WPF.</summary>
    internal void SetDashboard(bool enabled)
    {
        if (IsDashboard == enabled)
            return;
        IsDashboard = enabled;
        if (dashboardHeader.Children.Count == 0)
            BuildDashboard();

        dashboardHeader.Visibility = dashboardFooter.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        frame.Visibility = titlePlaque.Visibility = top.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        root.RowDefinitions[0].Height = enabled ? GridLength.Auto : new GridLength(70);
        root.RowDefinitions[1].Height = enabled ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        root.RowDefinitions[2].Height = enabled ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        left.RowDefinitions[0].Height = enabled ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetColumnSpan(left, enabled ? 2 : 1);
        Grid.SetColumn(side, enabled ? 0 : 1);
        Grid.SetColumnSpan(side, enabled ? 2 : 1);
        Grid.SetRow(side, enabled ? 2 : 1);
        left.Margin = enabled ? new Thickness(0, 6, 0, 0) : new Thickness(0, 10, 10, 0);
        manageVillagers.Content = enabled ? "Aldeões" : "Acompanhar aldeões";
        manageVillagers.ToolTip = "Acompanhar aldeões";
        UpdateVillagerPlaceholder();
        suggestion.Visibility = enabled && suggestionAction != null ? Visibility.Visible : Visibility.Collapsed;
        message.MaxHeight = enabled ? 58 : double.PositiveInfinity;
        message.TextTrimming = enabled ? TextTrimming.CharacterEllipsis : TextTrimming.None;
        message.ToolTip = enabled && message.Text.Length != 0 ? message.Text : null;
        FitDashboard();
    }

    /// <summary>Limita a uma linha os textos das faixas fixas para preservar o espaço da ferramenta ativa.</summary>
    private static TextBlock DashboardLine(string value, double size)
    {
        var text = Label(value, size);
        text.TextWrapping = TextWrapping.NoWrap;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Margin = new Thickness(4, 1, 4, 1);
        text.VerticalAlignment = VerticalAlignment.Center;
        return text;
    }

    /// <summary>Agrupa o ícone e o título mantendo a mesma hierarquia nas faixas do dashboard.</summary>
    private static FrameworkElement Badge(string icon, string title, double size)
    {
        var badge = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        badge.Children.Add(Artwork("icons/" + icon + "_64.png", size + 7));
        var heading = Label(title, size);
        heading.VerticalAlignment = VerticalAlignment.Center;
        heading.Margin = new Thickness(6, 0, 10, 0);
        badge.Children.Add(heading);
        return badge;
    }

    /// <summary>
    /// Monta as faixas permanentes de status, Jornada, moradores e favoritos ao redor da ferramenta atual.
    /// </summary>
    private void BuildDashboard()
    {
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumnSpan(dashboardHeader, 2);
        Grid.SetColumnSpan(dashboardFooter, 2);
        Grid.SetRow(dashboardFooter, 3);
        root.Children.Add(dashboardHeader);
        root.Children.Add(dashboardFooter);

        var header = Surface("panels/side_panel.png", new Thickness(20, 15, 20, 15));
        var status = new DockPanel();
        AutomationProperties.SetName(status, "Status");
        status.Children.Add(Badge("gameplay/turnip", "Aurora", 25));
        var controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        controls.Children.Add(Button("Integrado", () => SwitchDisplay?.Invoke()));
        controls.Children.Add(Button("Fechar", close));
        DockPanel.SetDock(controls, Dock.Right);
        status.Children.Add(controls);
        dashboardStats.VerticalAlignment = VerticalAlignment.Center;
        dashboardStats.TextTrimming = TextTrimming.CharacterEllipsis;
        dashboardStats.Margin = new Thickness(7, 2, 7, 2);
        status.Children.Add(dashboardStats);
        header.Child = status;
        dashboardHeader.Children.Add(header);

        Grid.SetColumnSpan(agenda, 2);
        AutomationProperties.SetName(agenda, "Jornada");
        agenda.Children.Add(Badge("navigation/strategies", "Jornada", 19));
        var actions = dashboardActions;
        actions.Children.Add(taskDetails);
        // O botão persiste durante a sessão. Consulte a ação atual no clique, sem capturar a primeira tarefa.
        completeTask.Click += (_, _) => completeAction?.Invoke();
        completeTask.Tag = true;
        completeTask.IsEnabled = completeAction != null;
        actions.Children.Add(completeTask);
        DockPanel.SetDock(actions, Dock.Right);
        agenda.Children.Add(actions);
        var task = taskLines;
        journeyTask.FontWeight = FontWeights.SemiBold;
        journeyProgress.Foreground = Brushes.Wheat;
        task.Children.Add(journeyTask);
        task.Children.Add(journeyProgress);
        agenda.Children.Add(task);
        root.Children.Add(agenda);

        villagersEmpty.Background = Dark;
        villagersEmpty.Padding = new Thickness(8, 4, 8, 4);
        AutomationProperties.SetName(footerContent, "Aldeões acompanhados");
        footerContent.Children.Add(villagersEmpty);
        suggestion.Click += (_, _) => suggestionAction?.Invoke();
        suggestion.HorizontalAlignment = HorizontalAlignment.Right;
        suggestion.VerticalAlignment = VerticalAlignment.Center;
        suggestion.MaxWidth = 240;
        var toolHeader = new DockPanel();
        DockPanel.SetDock(toolHeader, Dock.Top);
        DockPanel.SetDock(suggestion, Dock.Right);
        sideGrid.Children.Remove(heading);
        toolHeader.Children.Add(suggestion);
        toolHeader.Children.Add(heading);
        sideGrid.Children.Insert(1, toolHeader);

        dashboardFooter.Margin = new Thickness(0, 6, 0, 0);
        var shortcuts = new DockPanel();
        AutomationProperties.SetName(shortcuts, "Cheats favoritos");
        var shortcutsHeader = new DockPanel();
        shortcutsHeader.Children.Add(Artwork("icons/navigation/cheats_64.png", 23));
        shortcutsHeader.Children.Add(favoritesHeading);
        DockPanel.SetDock(shortcutsHeader, Dock.Top);
        shortcuts.Children.Add(shortcutsHeader);
        favoritesScroll.Content = favorites;
        var list = new Grid();
        list.Children.Add(favoritesScroll);
        list.Children.Add(favoritesEmpty);
        shortcuts.Children.Add(list);
        dashboardFooter.Child = shortcuts;
    }

    /// <summary>Ajusta a distribuição do espaço ao tamanho útil do monitor escolhido.</summary>
    private void FitDashboard()
    {
        FitMap();
        // A altura e a largura têm efeitos distintos. Uma tela larga e baixa pode mostrar
        // as nove abas lado a lado e ainda precisar de faixas compactas.
        bool compact = IsDashboard && (ActualHeight < 960 || ActualWidth < 810);
        bool wide = IsDashboard && ActualWidth >= 860;
        root.Margin = new Thickness(compact ? 6 : 13);
        nav.Columns = VisualLayout.MenuColumns(IsDashboard, ActualWidth, nav.Children.Count);
        foreach (var button in tabs.Values)
            if (button.Content is StackPanel tab)
                tab.Orientation = wide ? Orientation.Vertical : Orientation.Horizontal;
        heading.FontSize = compact ? 20 : 26;
        footerContent.Height = IsDashboard && !compact ? 50 : 40;
        dashboardStats.FontSize = compact ? 14 : 16;
        dashboardStats.MaxHeight = compact ? 42 : 50;
        journeyTask.FontSize = compact ? 15 : 17;
        journeyProgress.FontSize = compact ? 13 : 14;
        favorites.Columns = Math.Clamp((int)(ActualWidth / 212), 2, 6);
        favoritesScroll.MaxHeight = compact ? 86 : 120;
    }

    /// <summary>Usa a área vazia dos moradores para explicar como iniciar um acompanhamento.</summary>
    private void UpdateVillagerPlaceholder()
    {
        villagersEmpty.Visibility = IsDashboard && villagerHud.Visibility != Visibility.Visible
            ? Visibility.Visible : Visibility.Collapsed;
        villagersEmpty.Text = villagerLabels.Count == 0
            ? "Selecione os aldeões que deseja acompanhar."
            : "Acompanhamento oculto. Abra Aldeões para mostrar o HUD.";
    }

    /// <summary>Atualiza os dados resumidos da partida no cabeçalho do segundo monitor.</summary>
    internal void DashboardStatus(string text)
    {
        if (dashboardStats.Text != text)
        {
            dashboardStats.Text = text;
            dashboardStats.ToolTip = text;
        }
    }

    /// <summary>Liga as ações de detalhe e conclusão à tarefa atualmente em destaque.</summary>
    internal void DashboardJourney(string title, string detail, Action? toggle, long generation=0, string? key=null)
    {
        if (journeyTask.Text != title || completeOccurrence != (generation,key))
        {
            // Rotinas em dias sucessivos podem ter exatamente o mesmo título. Um clique
            // iniciado na ocorrência de ontem não pode concluir a de hoje.
            completeOccurrence = (generation,key);
            if (completeTask.IsMouseCaptured)
                completeTask.ReleaseMouseCapture();
            journeyTask.Text = title;
            journeyTask.ToolTip = title;
        }
        if (journeyProgress.Text != detail)
        {
            journeyProgress.Text = detail;
            journeyProgress.ToolTip = detail;
        }
        completeAction = toggle;
        completeTask.IsEnabled = toggle != null;
    }

    /// <summary>Permite aceitar uma recomendação de navegação sem interromper uma ferramenta em uso.</summary>
    internal void DashboardSuggestion(string text, Action? accept)
    {
        if (!Equals(suggestion.Content, text))
        {
            if (suggestion.IsMouseCaptured)
                suggestion.ReleaseMouseCapture();
            suggestion.Content = text;
        }
        suggestionAction = string.IsNullOrWhiteSpace(text) ? null : accept;
        suggestion.Visibility = IsDashboard && suggestionAction != null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Atualiza os botões de ação rápida sem trocar a aba principal.</summary>
    internal void DashboardFavorites(IReadOnlyList<(string Text, bool Active, bool Enabled, Action Click)> items)
    {
        // Reaproveite os botões entre leituras para preservar um clique em andamento.
        if (favorites.Children.Count != items.Count)
        {
            foreach (Button previous in favorites.Children)
            {
                previous.CommandParameter = null;
                if (previous.IsMouseCaptured)
                    previous.ReleaseMouseCapture();
            }
            favorites.Children.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                var button = CreateButton("");
                button.Click += (_, _) => (button.CommandParameter as Action)?.Invoke();
                favorites.Children.Add(button);
            }
            favoritesHeading.Text = items.Count == 0 ? "Favoritos" : $"Favoritos · {items.Count}";
            favoritesEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var button = (Button)favorites.Children[i];
            if (!Equals(button.ToolTip, item.Text) || !Equals(button.Tag, item.Active))
            {
                if (button.IsMouseCaptured)
                    button.ReleaseMouseCapture();
                button.Content = item.Active ? "✓ " + item.Text : item.Text;
                button.ToolTip = item.Text;
                button.Tag = item.Active;
            }
            button.IsEnabled = item.Enabled;
            // O único evento registrado acima consulta este campo. Limpe a ação ao desabilitar o favorito.
            button.CommandParameter = item.Enabled ? item.Click : null;
        }
    }
}
