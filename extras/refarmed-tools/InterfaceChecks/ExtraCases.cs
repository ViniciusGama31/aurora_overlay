using System.IO;
using System.Windows;
using System.Windows.Controls;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;

internal static partial class Program
{
    private static void ExtraCases(IntegratedWindow panel, string output, VisualLayout layout, string storage)
    {
        // Migração em pasta vazia. Não carregar o histórico ou as configurações do usuário.
        string legacy = Path.Combine(storage, "v1.json");
        string current = Path.Combine(storage, "v2.json");
        var hidden = layout;
        foreach (var item in layout.Groups[VisualLayout.Menu].Where(i => !i.Hidden))
            hidden = hidden.Edit(VisualLayout.Menu, item.Id, VisualLayout.Change.Toggle);
        VisualProfiles.Default().WithLayout(false, hidden).Save(legacy);
        var migrated = VisualProfiles.ReadInterface(current, legacy, out bool recovered);
        Check(!recovered && migrated.Version == 2, "migração da versão 1");
        foreach (string menu in VisualLayout.NavigationModes)
        {
            Prepare(panel, migrated.For(false) with { Navigation = menu });
            Check(Find(panel, "Todas").IsVisible, menu + " · recuperação de todos os destinos");
        }
        CheckTabs(panel, output, layout);

        // Reproduz o recorte de uma janela vertical em um desktop de teste baixo.
        // A primeira tarefa deve receber o clique sem rolar, inclusive com a moldura.
        foreach (int width in new[] { 1024, 819 })
        {
            panel.Width = width;
            panel.Height = 768;
            panel.SetDashboard(true);
            Pump(panel);
            Prepare(panel, layout with { Style = new AuroraStyle { Theme = AuroraStyle.Wood },
                Navigation = VisualLayout.Icons });
            CheckPanel(panel, $"{width}x768 · grade compacta");
        }

        foreach (var (width, height, dual) in Sizes)
        {
            panel.Width = width;
            panel.Height = height;
            panel.SetDashboard(dual);
            Prepare(panel, layout);
            var area = panel.TargetRect();
            panel.ApplyBoard(layout with { Board = new BoardLayout { Free = true } }, null);
            Pump(panel);
            Check(Nullable.Equals(panel.TargetRect(), area), "a edição preserva o retângulo do jogo");
            if (height is 985 or 576)
            {
                foreach (string theme in AuroraStyle.Themes)
                {
                    var contrast = new AuroraStyle
                    {
                        Theme = theme,
                        General = new() { Size = 110, Opacity = 75, HighContrast = true, Motion = 0 },
                        Overrides = new() { ["Aldeões"] = new() { Size = 130 } }
                    };
                    Prepare(panel, layout with { Style = contrast });
                    panel.UpdateVillagerReadings(new Dictionary<short, GameSession.VillagerReading>
                    {
                        [1] = new(490, "Supermercado · área reservada à família", false, VillagerAccess.Unreachable)
                    });
                    Save(panel, output, $"{width}-contraste-{theme.Split(' ')[0]}");
                }
            }
            if (height is 576 or 1232)
            {
                Prepare(panel, layout);
                panel.ContentPanel.Children.Clear();
                panel.SetVillagerHud([], true, _ => Command());
                panel.DashboardFavorites([]);
                panel.DashboardJourney("Sem tarefas", "Sem roteiro selecionado", null);
                panel.SetEffectCount(0);
                Save(panel, output, $"{width}-vazio");
                panel.SetStatus("Carregando a partida…");
                Save(panel, output, $"{width}-carregando");
                panel.SetStatus("Leitura indisponível. Confira a compatibilidade da instalação antes de ligar um efeito.");
                Save(panel, output, $"{width}-indisponivel");
            }
        }
    }

    private static void CheckTabs(IntegratedWindow panel, string output, VisualLayout layout)
    {
        const string map = "Mapa da fazenda";
        var board = new BoardLayout().Join(null, map, VisualLayout.Tool);
        Prepare(panel, layout with { Board = board });
        for (int i = 0; i < 30; i++) panel.ContentPanel.Children.Add(Sample("Tarefa " + i));
        panel.PageOffset = 120;
        Pump(panel);
        double offset = panel.PageOffset;
        var host = Descendants<BoardEditorHost>(panel).Single();
        Check(offset > 0 && host.SelectBlock(map), "abrir o mapa agrupado");
        Pump(panel);
        Check(!panel.ContentPanel.IsVisible, "a aba oculta não recebe cliques");
        Save(panel, output, "Abas-mapa");
        Check(host.SelectBlock(VisualLayout.Tool), "voltar à ferramenta");
        Pump(panel);
        Check(panel.ContentPanel.IsVisible && Math.Abs(panel.PageOffset - offset) < 1, "rolagem preservada");
        panel.ApplyBoard(layout, null);
        Pump(panel);
        Check(panel.ContentPanel.IsVisible, "ferramenta acessível após desagrupar");
    }
}
