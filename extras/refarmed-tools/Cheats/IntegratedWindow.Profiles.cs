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
    internal void ApplyVisualProfile(VisualLayout layout)
    {
        nav.Children.Clear();
        foreach (string key in layout.Toolbar())
            nav.Children.Add(tabs[key]);

        // Retire os filhos antes de ordenar. Cada controle WPF só pode pertencer a um painel.
        journeyHint.Children.Clear();
        taskLines.Children.Clear();
        foreach (string key in layout.Visible(VisualLayout.Header))
        {
            journeyHint.Children.Add(key == "Recomendação" ? guidance : progress);
            if (IsDashboard) taskLines.Children.Add(key == "Recomendação" ? journeyTask : journeyProgress);
        }
        if (IsDashboard)
        {
            dashboardActions.Children.Clear();
            foreach (string key in layout.Visible(VisualLayout.Actions))
                dashboardActions.Children.Add(key == "Detalhes" ? taskDetails : completeTask);
        }
        bool Shown(string key) => layout.Shows(VisualLayout.Panels, key);
        journeyHint.Visibility = Shown("Jornada") ? Visibility.Visible : Visibility.Collapsed;
        summaryCard.Visibility = Shown("Mapa da fazenda") ? Visibility.Visible : Visibility.Collapsed;
        dashboardStats.Visibility = Shown("Status") ? Visibility.Visible : Visibility.Collapsed;

        // A faixa inferior integrada tem altura constante mesmo quando o HUD não é usado.
        villagerFooter.Visibility = Shown("Aldeões") ? Visibility.Visible : Visibility.Hidden;
        left.Visibility = Visibility.Visible;
        if (IsDashboard)
        {
            // O cabeçalho conserva os comandos de voltar ao integrado e fechar, mesmo sem o status.
            var elements = new Dictionary<string, FrameworkElement>
            {
                ["Status"] = dashboardHeader, ["Jornada"] = agenda, ["Aldeões"] = left,
                ["Mapa da fazenda"] = summaryCard, [VisualLayout.Tool] = side, ["Favoritos"] = dashboardFooter
            };
            root.RowDefinitions.Clear();
            foreach (var item in layout.Groups[VisualLayout.Panels])
            {
                var element = elements[item.Id];
                element.Visibility = !item.Hidden || item.Id == "Status" ? Visibility.Visible : Visibility.Collapsed;
                Grid.SetRow(element, root.RowDefinitions.Count);
                root.RowDefinitions.Add(new RowDefinition
                {
                    Height = item.Id == VisualLayout.Tool ? new GridLength(1, GridUnitType.Star) : GridLength.Auto
                });
            }
        }
        else
        {
            agenda.Visibility = dashboardHeader.Visibility = dashboardFooter.Visibility = Visibility.Collapsed;
            // SetDashboard já restaurou as duas primeiras linhas. As linhas extras não têm filhos visíveis.
            for (int index = 2; index < root.RowDefinitions.Count; index++)
                root.RowDefinitions[index].Height = new GridLength(0);
            Grid.SetRow(left, 1);
            Grid.SetRow(side, 1);
        }
        FitDashboard();
    }
}
