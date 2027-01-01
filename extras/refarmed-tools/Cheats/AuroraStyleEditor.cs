using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Refarmed.Tools.Cheats.IntegratedWindow;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Editor sem foco, compartilhado pelo painel e pela Central. A amostra recebe os
/// mesmos recursos do painel definitivo e não tem referência à partida em execução.
/// </summary>
internal sealed class AuroraStyleEditor : StackPanel
{
    private readonly Action<AuroraStyle> apply;
    private readonly Action cancel;
    private readonly Stack<AuroraStyle> undo = new();
    private AuroraStyle draft;
    private string? block;
    private bool advanced;

    internal AuroraStyleEditor(AuroraStyle style, Action<AuroraStyle> apply, Action cancel)
    {
        this.apply = apply;
        this.cancel = cancel;
        draft = style.Normalize();
        AutomationProperties.SetName(this, "Aparência do Aurora");
        Draw();
    }

    private void Change(AuroraStyle style)
    {
        if (style == draft) return;
        undo.Push(draft);
        draft = style;
        Draw();
    }

    private void Draw()
    {
        var chosen = draft.Choices(block);
        var view = draft.Resolve(block);
        var inherited = block == null ? "Usar tema" : "Usar base";
        Children.Clear();

        Children.Add(Label("Prévia · " + (block ?? "Painel inteiro"), 17));
        Preview();
        Actions();
        Children.Add(Label("Tema do painel", 16));
        var themes = GridOf(3);
        foreach (string theme in AuroraStyle.Themes)
            Add(themes, theme, () => Change(draft with { Theme = theme }), draft.Theme == theme);

        var scope = GridOf(2);
        Add(scope, "Painel inteiro", () => { block = null; Draw(); }, block is null);
        Add(scope, "Ajustar um bloco", () => { block ??= VisualLayout.Villagers; Draw(); }, block != null);
        if (block != null)
        {
            var targets = GridOf(2);
            foreach (string id in AuroraStyle.Blocks)
                Add(targets, id, () => { block = id; Draw(); }, block == id);
            Children.Add(Label($"Só em {block}. Os demais ajustes acompanham o painel.", 13));
        }
        else Children.Add(Label("Os blocos acompanham o painel até receberem um ajuste próprio.", 13));

        void Edit(AuroraPaint changes) => Change(draft.Edit(block, changes));
        void Choice<T>(string label, T current, bool custom, Action reset, T[] values, Action<T> set,
            Func<T, string>? caption = null) where T : notnull
        {
            string Describe(T value) => caption?.Invoke(value) ?? value.ToString()!;
            var line = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
            Children.Add(line);
            if (custom)
            {
                var useBase = Add(line, inherited, reset);
                useBase.ToolTip = inherited + " · " + label;
                AutomationProperties.SetName(useBase, (string)useBase.ToolTip);
                DockPanel.SetDock(useBase, Dock.Right);
            }
            var heading = Label(label + (custom ? " · Próprio" : block == null ? " · Tema" : " · Base"), 14);
            heading.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(heading);
            var items = GridOf(values.Length > 3 ? values.Length == 5 ? 3 : 2 : values.Length);
            foreach (var value in values)
            {
                bool selected = EqualityComparer<T>.Default.Equals(current, value);
                var option = Add(items, Describe(value), () => set(value), selected);
                AutomationProperties.SetName(option, label + " · " + Describe(value));
            }
        }
        void Toggle(string title, bool current, bool? custom, Func<bool?, AuroraPaint> update)
            => Choice(title, current, custom.HasValue, () => Edit(update(null)), [false, true],
                on => Edit(update(on)), on => on ? "Sim" : "Não");
        Choice("Tamanho do texto", view.Size, chosen.Size.HasValue, () => Edit(chosen with { Size = null }),
            [90, 100, 110, 120, 130], v => Edit(chosen with { Size = v }), v => $"{v}%");
        Choice("Espaçamento", view.Spacing, chosen.Spacing.HasValue, () => Edit(chosen with { Spacing = null }),
            [0, 1, 2], v => Edit(chosen with { Spacing = v }), v => v switch { 0 => "Justo", 1 => "Normal", _ => "Amplo" });

        Add(this, advanced ? "▴ Recolher ajustes avançados" : "▾ Avançado", () => { advanced = !advanced; Draw(); });
        if (advanced)
        {
            Choice("Cor de destaque", view.Accent, chosen.Accent != null, () => Edit(chosen with { Accent = null }),
                ["Floresta", "Oceano", "Ameixa", "Mel", "Cereja"], v => Edit(chosen with { Accent = v }));
            Choice("Fundo", view.Tone, chosen.Tone != null, () => Edit(chosen with { Tone = null }),
                ["Claro", "Escuro"], v => Edit(chosen with { Tone = v }));
            Choice("Fonte", view.Typeface, chosen.Typeface != null, () => Edit(chosen with { Typeface = null }),
                ["Aurora", "Segoe UI", "Verdana", "Georgia"], v => Edit(chosen with { Typeface = v }));
            Toggle("Negrito", view.Bold, chosen.Bold, on => chosen with { Bold = on });
            Choice("Opacidade do fundo", view.Opacity, chosen.Opacity != null, () => Edit(chosen with { Opacity = null }),
                [75, 85, 95, 100], v => Edit(chosen with { Opacity = v }), v => $"{v}%");
            Choice("Borda", view.Border, chosen.Border != null, () => Edit(chosen with { Border = null }),
                [0, 1, 2], v => Edit(chosen with { Border = v }), v => v switch { 0 => "Sem borda", 1 => "Fina", _ => "Forte" });
            Toggle("Sombra", view.Shadow, chosen.Shadow, on => chosen with { Shadow = on });
            Toggle("Ícones", view.Icons, chosen.Icons, on => chosen with { Icons = on });
            Toggle("Textura", view.Texture, chosen.Texture, on => chosen with { Texture = on });
            Toggle("Ilustração", view.Illustration, chosen.Illustration, on => chosen with { Illustration = on });
            Choice("Animação", view.Motion, chosen.Motion != null, () => Edit(chosen with { Motion = null }),
                [0, 1, 2], v => Edit(chosen with { Motion = v }), v => v switch { 0 => "Nenhuma", 1 => "Suave", _ => "Intensa" });
            Toggle("Alto contraste", view.HighContrast, chosen.HighContrast, on => chosen with { HighContrast = on });
            if (SystemParameters.HighContrast || view.HighContrast)
                Children.Add(Label("O alto contraste prioriza a leitura e suspende texturas, ilustrações e movimento.", 13));
        }
        Add(this, "↑ Ver prévia", () => ((FrameworkElement)Children[0]).BringIntoView());
        Add(this, block == null ? "Restaurar aparência padrão" : "Seguir o painel em tudo", () =>
            Change(block == null ? new AuroraStyle() : draft.Edit(block, new AuroraPaint())));
        Actions();
    }

    private void Actions()
    {
        var actions = GridOf(3);
        Add(actions, "Aplicar", () => apply(draft), true);
        Add(actions, "Desfazer", () => { if (undo.TryPop(out var prior)) { draft = prior; Draw(); } }).IsEnabled = undo.Count > 0;
        Add(actions, "Cancelar", cancel);
    }

    private UniformGrid GridOf(int columns)
    {
        var row = new UniformGrid { Columns = columns };
        Children.Add(row);
        return row;
    }

    private static Button Add(Panel area, string text, Action action, bool selected = false)
    {
        var button = Button(text, action);
        button.Tag = selected;
        button.Padding = new Thickness(4, 3, 4, 3);
        if (selected) AutomationProperties.SetItemStatus(button, "Selecionado");
        area.Children.Add(button);
        return button;
    }

    private void Preview()
    {
        var section = block ?? VisualLayout.Villagers;
        var card = new SlicedSurface("panels/side_panel.png") { Padding = new Thickness(15), IsHitTestVisible = false };
        var skin = AuroraSkin.Bind(card, draft, section);
        var stack = new StackPanel();
        card.Child = stack;
        var header = new DockPanel();
        header.Children.Add(new AuroraLandscape());
        header.Children.Add(Artwork("icons/gameplay/turnip_64.png", 22));
        var title = Label(section, 18);
        title.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(title);
        stack.Children.Add(header);
        if (section == VisualLayout.Villagers)
        {
            stack.Children.Add(Label("Karen · Sem acesso", 15, Brushes.LightSalmon));
            stack.Children.Add(Label("Supermercado · Área da família", 14));
            stack.Children.Add(Label("08:10 · Previsto pela rotina", 13, Brushes.Wheat));
        }
        else stack.Children.Add(Label(section switch
        {
            "Status" => "Primavera · 12 · 08:10",
            "Mapa da fazenda" => "No terreno · 2 animais",
            AuroraStyle.Mine => "Cachoeira · Andar 3",
            "Favoritos" => "Congelar relógio · Desligado",
            _ => "Próxima tarefa · Escovar o cavalo"
        }, 15));
        Add(stack, "Exemplo de botão", () => { }, true);
        Children.Add(new Border { Child = card, Padding = new Thickness(2), Background = skin.Canvas });
        Children.Add(Label("Dados de exemplo. Aplique ao rascunho e confirme em Salvar e aplicar.", 13, Brushes.Wheat));
    }
}
