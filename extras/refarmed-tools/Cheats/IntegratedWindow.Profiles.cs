using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

internal sealed partial class IntegratedWindow
{
    private readonly StackPanel journeyHint = new() { Cursor = Cursors.Hand, Background = Brushes.Transparent };
    private readonly StackPanel taskLines = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel dashboardActions = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button taskDetails = CreateButton("Detalhes");
    private readonly Border villagerFooter = Surface("panels/title_plaque.png", new Thickness(15, 8, 15, 8));

    /// <summary>
    /// Reutiliza botões e cartões sem criar outra janela. No integrado a posição do jogo é fixa.
    /// No segundo monitor uma única linha elástica reserva todo o espaço restante à ferramenta.
    /// </summary>
    internal void ApplyVisualProfile(VisualLayout layout, string? place = null)
    {
        if (dashboardHeader.Children.Count == 0) BuildDashboard();
        BuildNavigation(layout);

        // Retire os filhos antes de ordenar. Cada controle WPF só pode pertencer a um painel.
        journeyHint.Children.Clear();
        taskLines.Children.Clear();
        foreach (string key in layout.Visible(VisualLayout.Header))
        {
            journeyHint.Children.Add(key == "Recomendação" ? guidance : progress);
            taskLines.Children.Add(key == "Recomendação" ? journeyTask : journeyProgress);
        }
        {
            dashboardActions.Children.Clear();
            foreach (string key in layout.Visible(VisualLayout.Actions))
                dashboardActions.Children.Add(key == "Detalhes" ? taskDetails : completeTask);
        }
        ApplyBoard(layout, place);
    }
}
