using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

internal sealed partial class IntegratedWindow
{
    private readonly BoardEditorHost boardHost = new();
    private bool usingBoard;
    internal bool Modular => usingBoard;
    private readonly Border mineBoard = new() { Background = Dark, CornerRadius = new CornerRadius(8), Padding = new Thickness(6) };
    private readonly TextBlock mineBoardTitle = Label("Mineração", 14);
    internal readonly UniformGrid MineCells = new() { Columns = MineMap.Size, Rows = MineMap.Size };
    internal bool MineVisible => usingBoard && mineBoard.IsVisible;

    internal void SetMineTitle(string title, bool available)
    {
        mineBoardTitle.Text = title;
        MineCells.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
    }

    private void InstallMineBoard()
    {
        var panel = new DockPanel();
        DockPanel.SetDock(mineBoardTitle, Dock.Top);
        panel.Children.Add(mineBoardTitle);
        for (int i = 0; i < MineMap.CellCount; i++)
            MineCells.Children.Add(new TextBlock { Foreground = Brushes.Wheat, TextAlignment = TextAlignment.Center,
                FontSize = 12, Width = 22, Height = 16, Margin = new Thickness(1) });
        panel.Children.Add(new Viewbox { Child = MineCells, Stretch = Stretch.Uniform });
        mineBoard.Child = panel;
        mineBoard.Cursor = System.Windows.Input.Cursors.Hand;
        mineBoard.MouseLeftButtonUp += (_, e) => { e.Handled = true; navigate("Mineração"); };
        SetMineTitle("Mineração · entre na mina", false);
    }

    /// <summary>O host só ocupa a coluna das ferramentas ou o monitor do Aurora. A janela do jogo fica fora do host.</summary>
    internal void ApplyBoard(VisualLayout layout, string? place)
    {
        if (mineBoard.Child == null) InstallMineBoard();
        var board = layout.ResolveBoard(place);
        var local = place == null ? null : layout.Areas.GetValueOrDefault(place);
        bool Edited(BoardLayout? b) => b != null && (b.Blocks.Count != 0 || b.Free.HasValue);
        bool modular = IsDashboard || Edited(layout.Board) ||
            local?.Reaction != AreaReaction.KeepBase && Edited(local?.Board);
        boardHost.ClearBlocks();
        root.Children.Remove(boardHost);
        usingBoard = modular;
        foreach (var element in new FrameworkElement[] { side, dashboardHeader, agenda, dashboardFooter, summaryCard, villagerFooter, mineBoard })
        {
            if (element.Parent is Panel parent) parent.Children.Remove(element);
            Grid.SetRow(element, 0);
            Grid.SetColumn(element, 0);
            Grid.SetColumnSpan(element, 1);
            element.Visibility = Visibility.Visible;
        }
        // As duas linhas originais da moldura sempre reservam a mesma altura para a partida.
        for (int i = 0; i < root.RowDefinitions.Count; i++)
            root.RowDefinitions[i].Height = i == 1 ? new GridLength(1, GridUnitType.Star)
                : new GridLength(!IsDashboard && i == 0 ? 70 : 0);
        left.Visibility = IsDashboard ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetRow(left, 1);
        Grid.SetColumnSpan(left, 1);
        left.RowDefinitions[1].Height = new GridLength(56);
        journeyHint.Visibility = board.IsHidden("Jornada") ? Visibility.Collapsed : Visibility.Visible;
        dashboardStats.Visibility = Visibility.Visible;
        if (modular)
        {
            Grid.SetColumn(boardHost, IsDashboard ? 0 : 1);
            Grid.SetColumnSpan(boardHost, IsDashboard ? 2 : 1);
            Grid.SetRow(boardHost, 1);
            root.Children.Add(boardHost);
            boardHost.SetBlocks(board, new Dictionary<string, FrameworkElement>
            {
                ["Status"] = dashboardHeader, ["Jornada"] = agenda, ["Aldeões"] = villagerFooter,
                ["Mapa da fazenda"] = summaryCard, [VisualLayout.Tool] = side, ["Favoritos"] = dashboardFooter,
                [BoardLayout.Mine] = mineBoard
            });
        }
        else
        {
            Grid.SetRow(side, 1);
            Grid.SetColumn(side, 1);
            root.Children.Add(side);
            Grid.SetRow(villagerFooter, 1);
            left.Children.Add(villagerFooter);
            villagerFooter.Visibility = board.IsHidden("Aldeões") ? Visibility.Hidden : Visibility.Visible;
            summaryCard.Visibility = board.IsHidden("Mapa da fazenda") ? Visibility.Collapsed : Visibility.Visible;
        }
        FitDashboard();
        UpdateVillagerPlaceholder();
    }
}
