using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

internal sealed partial class IntegratedWindow
{
    internal Action<string>? QuickNavigate { get; set; }
    internal Action<string>? TogglePin { get; set; }
    private readonly UniformGrid quick = new() { Columns = 4 };
    private readonly ScrollViewer rail = new() { Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly Button activeEffects = CreateButton("Efeitos · 0");
    private readonly Button pin = CreateButton("Fixar");
    private readonly Button drawer = CreateButton("☰ Menu");
    private string pinTarget = "Início";
    private string marked = "Início";
    private VisualLayout menu = VisualLayout.FromPreset(VisualLayout.Complete);

    internal void SetEffectCount(int count)
    {
        string text = $"Efeitos · {count}";
        if (Equals(activeEffects.Content, text)) return;
        activeEffects.Content = text;
        activeEffects.Tag = count > 0;
    }

    /// <summary>Cada estilo usa os mesmos botões. O painel lateral é uma camada local sem janela ou foco próprios.</summary>
    private void InstallNavigation()
    {
        activeEffects.Click += (_, _) => QuickNavigate?.Invoke("Efeitos ativos");
        pin.Click += (_, _) => TogglePin?.Invoke(pinTarget);
        drawer.Click += (_, _) => rail.Visibility = rail.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        var back = Button("‹ Voltar", () => QuickNavigate?.Invoke("Voltar"));
        var search = Button("Buscar", () => QuickNavigate?.Invoke("Buscar"));
        foreach (var action in new[] { back, search, activeEffects, pin })
        {
            action.Padding = new Thickness(2, 3, 2, 3);
            action.MinHeight = 30;
            quick.Children.Add(action);
        }
        DockPanel.SetDock(quick, Dock.Top);
        DockPanel.SetDock(drawer, Dock.Top);
        sideGrid.Children.Insert(0, quick);
        sideGrid.Children.Insert(1, drawer);
        rail.Visibility = drawer.Visibility = Visibility.Collapsed;
        rail.HorizontalAlignment = HorizontalAlignment.Left;
        rail.Width = 213;
        rail.Background = new SolidColorBrush(Color.FromRgb(32, 59, 44));
        var dock = (Grid)side.Child;
        dock.Children.Insert(1, rail);
        // Mais permanece o identificador usado pela navegação e pelos perfis anteriores.
        var all = tabs["Mais"];
        all.Content = Label("Todas", 14);
        ((TextBlock)all.Content).SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = all });
        all.ToolTip = "Todas as ferramentas";
        AutomationProperties.SetName(all, "Todas");
        foreach (var item in VisualLayout.FromPreset(VisualLayout.Complete).Groups[VisualLayout.Menu])
        {
            if (tabs.ContainsKey(item.Id)) continue;
            var control = Button(item.Id, () => navigate(item.Id));
            control.Padding = new Thickness(2);
            control.ToolTip = item.Id;
            tabs[item.Id] = control;
        }
        side.SizeChanged += (_, _) => FitNavigation();
    }

    private void BuildNavigation(VisualLayout layout)
    {
        menu = layout;
        rail.Visibility = Visibility.Collapsed;
        nav.Children.Clear();
        (rail.Content as Panel)?.Children.Clear();
        rail.Content = null;
        drawer.Visibility = layout.Navigation == VisualLayout.Rail ? Visibility.Visible : Visibility.Collapsed;
        if (layout.Navigation == VisualLayout.Rail)
        {
            var list = new StackPanel { Margin = new Thickness(6) };
            list.Children.Add(Button("‹ Recolher", () => rail.Visibility = Visibility.Collapsed));
            foreach (string key in layout.Visible(VisualLayout.Menu)) list.Children.Add(tabs[key]);
            rail.Content = list;
        }
        FitNavigation();
    }

    private void FitNavigation()
    {
        if (quick.Parent == null) return;
        double usable = sideGrid.ActualWidth;
        if (usable <= 0) usable = IsDashboard ? 860 : 366;
        bool grid = menu.Navigation == VisualLayout.Icons;
        bool lateral = menu.Navigation == VisualLayout.Rail;
        int columns = Math.Clamp((int)(usable / (grid ? 108 : 95)), 3, 9);
        // Em uma ferramenta baixa, uma segunda fileira de ícones pode empurrar a
        // tarefa de Hoje para fora da área clicável. Mantenha Todas na mesma faixa.
        bool shortPanel = sideGrid.ActualHeight is > 0 and < 400;
        int rows = !grid || shortPanel ? 1 : usable < 550 ? 2 : 3;
        int limit = lateral ? 0 : Math.Min(9, columns * rows) - 1;
        string[] targets = [..menu.Visible(VisualLayout.Menu).Take(limit), "Mais"];
        if (!nav.Children.Cast<Button>().SequenceEqual(targets.Select(k => tabs[k])))
        {
            nav.Children.Clear();
            foreach (string key in targets) nav.Children.Add(tabs[key]);
        }
        nav.Columns = Math.Min(columns, targets.Length);
        foreach (var b in tabs.Values)
            if (b.Content is StackPanel stack)
            {
                stack.Orientation = grid ? Orientation.Vertical : Orientation.Horizontal;
                foreach (var image in stack.Children.OfType<Image>())
                    image.Visibility = !grid && !lateral && usable < 540 ? Visibility.Collapsed : Visibility.Visible;
            }
        MarkTab(marked);
    }

    private void UpdatePin(string id)
    {
        pinTarget = id;
        var item = menu.Groups[VisualLayout.Menu].FirstOrDefault(i => i.Id == id);
        pin.Visibility = item == null ? Visibility.Hidden : Visibility.Visible;
        pin.Content = item?.Pinned == true ? "Desafixar" : "Fixar";
        pin.ToolTip = (item?.Pinned == true ? "Desafixar da barra" : "Fixar na barra") + " · " + id;
        AutomationProperties.SetName(pin, (string)pin.ToolTip);
    }
}
