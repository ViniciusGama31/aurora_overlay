using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Recebe controles existentes. A área reservada ao jogo nunca entra no cálculo do painel.
/// Os comandos pertencem aos controles entregues pelo chamador, não ao editor de miniaturas.
/// </summary>
internal sealed class BoardEditorHost : Grid
{
    private readonly Canvas surface = new() { ClipToBounds = true };
    private readonly ScrollViewer scroll = new()
    {
        Focusable = false,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };
    private readonly Dictionary<string, Grid> cards = [];
    private readonly Dictionary<string, Grid> elements = [];
    private readonly Dictionary<string, string> active = [];
    private readonly Dictionary<string, Button> tabs = [];
    private BoardLayout layout = new();
    private BoardArrangement? arrangement;

    internal BoardEditorHost()
    {
        ClipToBounds = true;
        scroll.Content = surface;
        Children.Add(scroll);
        SizeChanged += (_, _) => Reflow();
    }

    /// <summary>Libera cada controle do pai anterior antes de alternar entre monitores.</summary>
    internal void ClearBlocks()
    {
        foreach (var card in cards.Values) card.Children.Clear();
        surface.Children.Clear();
        tabs.Clear();
        cards.Clear();
        foreach (var wrapper in elements.Values) wrapper.Children.Clear();
        elements.Clear();
        arrangement = null;
    }

    internal void SetBlocks(BoardLayout effective, IReadOnlyDictionary<string, FrameworkElement> blocks)
    {
        ClearBlocks();
        layout = effective.Normalize();
        foreach (var (id, element) in blocks)
        {
            if (!BoardLayout.Ids.Contains(id)) continue;
            if (element.Parent is Panel container) container.Children.Remove(element);
            var wrapper = new Grid { ClipToBounds = true };
            wrapper.Children.Add(element);
            element.Visibility = Visibility.Visible;
            elements.Add(id, wrapper);
        }
        Reflow();
    }

    private void Reflow()
    {
        if (elements.Count == 0 || ActualWidth < 1 || ActualHeight < 1) return;
        int width = (int)ActualWidth, height = (int)ActualHeight;
        var next = BoardArrangement.Fit(layout, width, height, elements.Keys);
        // A barra ocupa área apenas quando todos os mínimos não cabem na tela.
        if (next.Height > height)
            next = BoardArrangement.Fit(layout, width - (int)Math.Ceiling(SystemParameters.VerticalScrollBarWidth),
                height, elements.Keys);

        surface.Height = next.Height;
        arrangement = next;
        foreach (var slot in next.Slots)
        {
            if (!cards.TryGetValue(slot.Id, out var card))
            {
                card = new Grid { ClipToBounds = true };
                cards[slot.Id] = card;
                surface.Children.Add(card);
                foreach (string member in slot.Members)
                    card.Children.Add(elements[member]);

                if (slot.Members.Length > 1) AddTabs(slot, card);
                Show(slot, slot.Members.Contains(active.GetValueOrDefault(slot.Id))
                    ? active[slot.Id] : slot.Id);
            }
            Canvas.SetLeft(card, slot.Bounds.X);
            Canvas.SetTop(card, slot.Bounds.Y);
            card.Width = slot.Bounds.Width;
            card.Height = slot.Bounds.Height;
        }
    }

    private void AddTabs(BoardSlot slot, Grid card)
    {
        card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(BoardArrangement.TabHeight) });
        card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        var viewport = new ScrollViewer
        {
            Focusable = false, Content = strip,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden
        };
        var bar = new DockPanel();
        var previous = TabButton("‹", "Abas anteriores", () => viewport.ScrollToHorizontalOffset(viewport.HorizontalOffset - 100));
        var next = TabButton("›", "Próximas abas", () => viewport.ScrollToHorizontalOffset(viewport.HorizontalOffset + 100));
        DockPanel.SetDock(next, Dock.Right);
        bar.Children.Add(previous);
        bar.Children.Add(next);
        bar.Children.Add(viewport);
        viewport.ScrollChanged += (_, _) =>
        {
            previous.IsEnabled = viewport.HorizontalOffset > 0;
            next.IsEnabled = viewport.HorizontalOffset < viewport.ScrollableWidth;
        };
        foreach (string member in slot.Members)
        {
            SetRow(elements[member], 1);
            tabs[member] = TabButton(member, member, () => Show(slot, member));
            strip.Children.Add(tabs[member]);
        }
        card.Children.Add(bar);
    }

    private static Button TabButton(string label, string name, Action click)
    {
        var button = IntegratedWindow.Button(label, click);
        button.ToolTip = name;
        button.IsTabStop = false;
        button.MinHeight = button.MinWidth = 30;
        button.Padding = new Thickness(8, 1, 8, 1);
        button.Margin = new Thickness(1, 2, 1, 2);
        AutomationProperties.SetName(button, name);
        return button;
    }

    /// <summary>
    /// Mantém a aba inativa montada para conservar sua rolagem. Visibility.Hidden
    /// retira o controle da interação sem descarregar seu conteúdo.
    /// </summary>
    private void Show(BoardSlot slot, string selected)
    {
        if (slot.Members.Length > 1) active[slot.Id] = selected;
        foreach (string member in slot.Members)
        {
            bool current = member == selected;
            elements[member].Visibility = current ? Visibility.Visible : Visibility.Hidden;
            if (!tabs.TryGetValue(member, out var tab)) continue;
            tab.Content = current ? "✓ " + member : member;
            tab.Tag = current;
            AutomationProperties.SetItemStatus(tab, current ? "Aba atual" : "");
        }
    }

    /// <summary>Ao navegar para uma ferramenta agrupada, revela a aba sem tomar o foco.</summary>
    internal bool SelectBlock(string id)
    {
        var slot = arrangement?.Slots.FirstOrDefault(candidate => candidate.Members.Contains(id));
        if (slot == null) return false;
        Show(slot, id);
        if (tabs.TryGetValue(id, out var tab)) tab.BringIntoView();
        if (slot.Bounds.Y < scroll.VerticalOffset || slot.Bounds.Bottom > scroll.VerticalOffset + scroll.ViewportHeight)
            scroll.ScrollToVerticalOffset(slot.Bounds.Y);
        return true;
    }
}
