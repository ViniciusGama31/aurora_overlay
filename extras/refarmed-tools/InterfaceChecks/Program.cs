using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;

/// <summary>
/// Ensaio WPF em STA com a janela real e uma Jornada sintética. Não inicializa o launcher,
/// GameSession, atalhos globais ou leitura de processos. Os tamanhos estão em unidades
/// lógicas e não substituem os testes físicos de entrada, troca de monitor e DPI.
/// </summary>
internal static partial class Program
{
    private static readonly (int Width, int Height, bool Dashboard)[] Sizes =
        [(1366, 720, false), (1092, 576, false), (1024, 1232, true), (819, 985, true)];
    private static int commands;
    private static void Command() => commands++;

    [STAThread]
    private static void Main(string[] args)
    {
        string output = Path.GetFullPath(args.FirstOrDefault() ?? "scratch/refarmed-tools/ui/renders");
        Directory.CreateDirectory(output);
        string storage = Directory.CreateTempSubdirectory("aurora-wpf-").FullName;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var panel = new IntegratedWindow(_ => Command(), Command, Command, storage)
        {
            Left = -26000, Top = -26000, Width = 1366, Height = 720,
            ClosingAllowed = true, ShowActivated = false
        };
        try
        {
            panel.SetAspect(16d / 9);
            panel.Show();
            var defaults = VisualProfiles.ReadInterface(Path.Combine(storage, "current.json"),
                Path.Combine(storage, "old.json"), out bool recovered).For(false);
            Check(!recovered && defaults.Navigation == VisualLayout.Compact &&
                  defaults.Style.Theme == AuroraStyle.Field, "tema e navegação iniciais");
            int count = 0;
            foreach (var (width, height, dashboard) in Sizes)
            {
                panel.Width = width;
                panel.Height = height;
                panel.SetDashboard(dashboard);
                Pump(panel);
                // O limite de janela do Windows pode ser menor que o monitor simulado no CI.
                Console.WriteLine($"Área solicitada {width} × {height} · janela {panel.ActualWidth} × {panel.ActualHeight}");
                Native.Rect? baseline = null;
                foreach (string theme in AuroraStyle.Themes)
                foreach (string menu in VisualLayout.NavigationModes)
                {
                    string id = $"{width}x{height}-{theme.Split(' ')[0]}-{menu.Split(' ')[0]}";
                    var layout = defaults with { Style = new() { Theme = theme }, Navigation = menu };
                    Prepare(panel, layout);
                    var result = panel.TargetRect();
                    if (!dashboard && baseline == null) baseline = result;
                    Check(dashboard ? result == null : result != null && result.Equals(baseline), id + " · área de jogo");
                    Save(panel, output, id);
                    CheckPanel(panel, id);
                    count++;
                }
                Console.WriteLine($"{width} × {height} · {count} combinações concluídas.");
            }
            Check(count == 36, "matriz 3 × 3 × 4");
            Editors(panel, output, defaults);
            ExtraCases(panel, output, defaults, storage);
            Check(commands == 0, "nenhum comando deve ser executado pela prévia");
            Console.WriteLine($"Matriz WPF concluída · {count} combinações, {commands} comandos.");
        }
        finally
        {
            panel.Close();
            app.Shutdown();
            Directory.Delete(storage, true);
        }
    }

    private static void Prepare(IntegratedWindow panel, VisualLayout layout)
    {
        panel.ApplyVisualProfile(layout);
        panel.ApplyAuroraStyle(layout.Style);
        panel.SetPage("Jornada · Hoje", "Jornada");
        panel.SetEffectCount(1);
        panel.Advise("Regar os nabos", "Hoje · 1 de 4 tarefas concluídas");
        panel.DashboardStatus("Primavera 12   08:10   5.395 G   Energia 120");
        panel.DashboardJourney("Regar os nabos", "1 de 4 tarefas concluídas", Command);
        panel.SetVillagerHud([new Villager(1, "Karen", ""), new Villager(2, "Rick", "")], true, _ => Command());
        panel.UpdateVillagerReadings(new Dictionary<short, GameSession.VillagerReading>
        {
            [1] = new(490, "Rua do supermercado", true, VillagerAccess.Public),
            [2] = new(490, "Lado de fora do supermercado", false, VillagerAccess.Public)
        });
        // A ficha e o interruptor são vizinhos distintos, como nos favoritos da partida.
        var clock = new DockPanel();
        var stop = Sample("Desligar", true);
        DockPanel.SetDock(stop, Dock.Right);
        clock.Children.Add(stop);
        clock.Children.Add(Sample("Congelar relógio"));
        panel.DashboardFavorites([clock, Sample("Dinheiro"), Sample("Definir horário")]);
        var body = panel.ContentPanel;
        Companion.JourneyModeBar(body, panel.IsDashboard, "Expert", false, Command, Command, Command);
        var views = new UniformGrid { Columns = 3 };
        body.Children.Add(views);
        views.Children.Add(Sample("Hoje", true));
        views.Children.Add(Sample("Agenda"));
        views.Children.Add(Sample("Mais…"));
        body.Children.Add(IntegratedWindow.Label("Primavera 12 · 08:10 · Expert", 13));
        body.Children.Add(Sample("Regar os nabos"));
        body.Children.Add(Sample("Escovar o cavalo"));
        body.Children.Add(Sample("Conversar com Karen"));
        body.Children.Add(Sample("✓ Brincar com o cachorro", true));
        var offline = Sample("Colher · Indisponível");
        offline.IsEnabled = false;
        body.Children.Add(offline);
        Pump(panel);
    }

    private static Button Sample(string text, bool active = false)
    {
        var button = IntegratedWindow.Button(text, Command);
        button.Tag = active;
        return button;
    }

    private static void Editors(IntegratedWindow panel, string output, VisualLayout layout)
    {
        panel.Width = 1024;
        panel.Height = 1232;
        panel.SetDashboard(true);
        Prepare(panel, layout);
        panel.SetPage("Organizar blocos", "Ajustes");
        var draft = new BoardLayout();
        var editor = new BoardEditor(draft, BoardLayout.FromVisual(layout), value => draft = value);
        editor.SetViewport(998, 1206);
        panel.ContentPanel.Children.Add(editor);
        Save(panel, output, "Editor-blocos");
        CheckBoard(editor, () => draft);
        panel.SetPage("Aparência", "Ajustes");
        AuroraStyle? applied = null;
        bool canceled = false;
        var styles = new AuroraStyleEditor(layout.Style, style => applied = style, () => canceled = true);
        panel.ContentPanel.Children.Add(styles);
        Save(panel, output, "Editor-aparencia");
        CheckStyles(styles, () => (applied, canceled));
    }

    private static void Pump(FrameworkElement visual)
    {
        visual.UpdateLayout();
        visual.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        visual.UpdateLayout();
    }

    private static void Save(FrameworkElement visual, string output, string name)
    {
        Pump(visual);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth),
            (int)Math.Ceiling(visual.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(output, name + ".png"));
        encoder.Save(file);
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Interface WPF · " + message);
    }
}
