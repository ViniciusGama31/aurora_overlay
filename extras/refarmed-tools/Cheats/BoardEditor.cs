using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Editor de rascunhos sem acesso à sessão. Os desenhos da prévia não são cartões reais.
/// O chamador escolhe quando aplicar o rascunho ao perfil e quando descartar a edição.
/// </summary>
internal sealed partial class BoardEditor : UserControl
{
    private readonly BoardLayout? inherited;
    private readonly Action<BoardLayout> changed;
    private readonly List<BoardLayout> history = [];
    private readonly WrapPanel modes = new();
    private readonly WrapPanel choices = new();
    private readonly StackPanel tools = new();
    private readonly TextBlock notice = Line("");
    private readonly Grid columns = new();
    private readonly StackPanel inspector = new() { Margin = new Thickness(5, 0, 0, 0) };
    private readonly Canvas preview = new()
    {
        Height = 355, Background = Brushes.Transparent, Focusable = false, ClipToBounds = true,
        Margin = new Thickness(0, 4, 0, 3)
    };
    private BoardLayout draft;
    private string selected = "Jornada";
    private int targetWidth = 950, targetHeight = 1170;
    private string? groupOffer;
    private BoardLayout Effective => (inherited ?? new()).Merge(draft);

    internal BoardEditor(BoardLayout draft, BoardLayout? inherited, Action<BoardLayout> changed)
    {
        this.draft = draft.Normalize();
        this.inherited = inherited?.Normalize();
        this.changed = changed;
        Focusable = false;
        IsTabStop = false;
        var body = new StackPanel();
        body.Children.Add(modes);
        body.Children.Add(Line("Arraste um cartão ou use os botões. A borda inferior ajusta a altura."));
        columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        columns.Children.Add(preview);
        inspector.Children.Add(notice);
        inspector.Children.Add(Line("Escolha um bloco", true));
        inspector.Children.Add(choices);
        inspector.Children.Add(tools);
        columns.Children.Add(inspector);
        body.Children.Add(columns);
        body.Margin = new Thickness(5);
        Content = body;
        SizeChanged += (_, _) => FitColumns();
        FitColumns();
        AttachPreview();
        Refresh();
    }

    /// <summary>Usa a área útil do painel de destino, excluindo jogo, moldura e barra do Windows.</summary>
    internal void SetViewport(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || height < 1) return;
        if (targetWidth == (int)width && targetHeight == (int)height) return;
        CancelGesture();
        targetWidth = Math.Clamp((int)width, 1, 32768);
        targetHeight = Math.Clamp((int)height, 1, 32768);
        Refresh();
    }

    private void FitColumns()
    {
        bool wide = ActualWidth >= 680;
        columns.ColumnDefinitions[1].Width = new GridLength(wide ? 1.35 : 0, GridUnitType.Star);
        Grid.SetRow(inspector, wide ? 0 : 1);
        Grid.SetColumn(inspector, wide ? 1 : 0);
        preview.Height = wide ? 415 : 355;
        preview.VerticalAlignment = VerticalAlignment.Top;
    }

    private static TextBlock Line(string value, bool bold = false)
    {
        var caption = IntegratedWindow.Label(value, bold ? 15 : 13);
        caption.FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal;
        return caption;
    }

    private static Button Add(Panel parent, string label, Action action, bool chosen = false, bool enabled = true)
    {
        var button = IntegratedWindow.Button(chosen ? "✓ " + label : label, action);
        button.IsTabStop = false;
        button.Padding = new Thickness(7, 3, 7, 3);
        button.MinHeight = 31;
        button.Margin = new Thickness(2);
        button.FontSize = 13;
        button.Tag = chosen;
        button.IsEnabled = enabled;
        AutomationProperties.SetName(button, label);
        parent.Children.Add(button);
        return button;
    }

    private void Refresh(string hint = "")
    {
        var effective = Effective;
        bool free = effective.Free == true;
        modes.Children.Clear();
        Add(modes, "Grade", () => Commit(draft with { Free = false }), !free);
        Add(modes, "Livre", () => Commit(draft with { Free = true }), free);
        Add(modes, "Desfazer", Undo, enabled: history.Count > 0);
        if (draft.Free != null)
            Add(modes, "Modo da base", () => Commit(draft with { Free = null }));
        choices.Children.Clear();
        foreach (string id in BoardLayout.Ids)
            Add(choices, effective.IsHidden(id) ? id + " · oculto" : id, () => Choose(id), id == selected);
        var fit = Fit(effective);
        Draw(fit);
        if (hint.Length == 0 && fit.Height > targetHeight)
            hint = "Haverá rolagem para manter a leitura. Agrupe cartões se preferir.";
        else if (hint.Length == 0 && fit.Slots.Any(item => item.Adjusted))
            hint = "Encaixe temporário para caber nesta tela. O tamanho escolhido está preservado.";
        notice.Text = hint;
        notice.Visibility = hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        tools.Children.Clear();

        var slot = fit.Slots.FirstOrDefault(s => s.Members.Contains(selected));
        string anchor = slot?.Id ?? selected;
        var block = effective.Get(anchor);
        bool hidden = effective.IsHidden(selected);
        bool grouped = slot?.Members.Length > 1;
        bool pinned = slot?.Pinned ?? block.Pinned == true;
        var actions = Row();
        if (selected != VisualLayout.Tool)
            Add(actions, hidden ? "Mostrar" : "Ocultar", () =>
                Change(selected, b => b with { Hidden = !hidden }));
        if (!hidden)
        {
            Add(actions, pinned ? "Desafixar" : "Fixar posição", () =>
            {
                if (!pinned || slot == null) Change(anchor, b => b with { Pinned = true });
                else
                {
                    var next = draft;
                    foreach (string member in slot.Members)
                        if (effective.Get(member).Pinned == true)
                            next = next.Set(member, next.Get(member) with { Pinned = false });
                    Commit(next);
                }
            });
            if (grouped) Add(actions, "Separar aba", () => Commit(draft.Separate(inherited, selected)));
        }

        if (slot != null && !hidden)
        {
            int index = fit.Slots.ToList().IndexOf(slot);
            tools.Children.Add(Line(grouped ? $"Grupo de abas · posição de {anchor}" : selected, true));
            if (pinned)
                tools.Children.Add(Line("Posição protegida. Desafixe para mover ou redimensionar."));
            else
            {
                var move = Row();
                if (free)
                {
                    Add(move, "←", () => Nudge(slot, -1, 0)).ToolTip = "Mover à esquerda";
                    Add(move, "→", () => Nudge(slot, 1, 0)).ToolTip = "Mover à direita";
                    Add(move, "↑", () => Nudge(slot, 0, -1)).ToolTip = "Mover para cima";
                    Add(move, "↓", () => Nudge(slot, 0, 1)).ToolTip = "Mover para baixo";
                    Add(move, "Largura −", () => StretchSlot(slot, -1, 0));
                    Add(move, "Largura +", () => StretchSlot(slot, 1, 0));
                }
                else
                {
                    Add(move, "↑ Subir", () => Commit(draft.Move(inherited, anchor, index - 1)),
                        enabled: index > 0 && !fit.Slots[index - 1].Pinned);
                    Add(move, "↓ Descer", () => Commit(draft.Move(inherited, anchor, index + 1)),
                        enabled: index + 1 < fit.Slots.Count && !fit.Slots[index + 1].Pinned);
                }
                Add(move, "Altura −", () => StretchSlot(slot, 0, -1));
                Add(move, "Altura +", () => StretchSlot(slot, 0, 1));
                if (fit.Slots.Count > 1)
                {
                    tools.Children.Add(Line("Agrupar em abas com", true));
                    var join = Row();
                    foreach (var candidate in fit.Slots.Where(s => s != slot).OrderByDescending(s => s.Id == groupOffer))
                    {
                        string label = candidate.Id == groupOffer ? "Agrupar com " + candidate.Id : candidate.Id;
                        Add(join, label, () => Commit(draft.Join(inherited, selected, candidate.Id)));
                    }
                }
            }
        }
        var raw = draft.Get(anchor);
        var own = draft.Get(selected);
        tools.Children.Add(Line("Usar base · " + (inherited == null ? "padrão" : "herdar do painel"), true));
        var reset = Row();
        void Restore(string title, bool explicitValue, string id, Func<BoardBlock, BoardBlock> restore)
        {
            Add(reset, explicitValue ? title : title + " · base", () => Change(id, restore), enabled: explicitValue);
        }
        Restore("Posição", raw.Order != null || raw.X != null || raw.Y != null, anchor,
            b => b with { Order = null, X = null, Y = null });
        Restore("Tamanho", raw.Width != null || raw.Height != null, anchor,
            b => b with { Width = null, Height = null });
        Restore("Visibilidade", own.Hidden != null, selected, b => b with { Hidden = null });
        Restore("Fixação", own.Pinned != null, selected, b => b with { Pinned = null });
        Restore("Abas", own.Group != null, selected, b => b with { Group = null });
    }

    private WrapPanel Row()
    {
        var row = new WrapPanel();
        tools.Children.Add(row);
        return row;
    }

    private void Choose(string id)
    {
        selected = id;
        groupOffer = null;
        Refresh();
    }

    private void Change(string id, Func<BoardBlock, BoardBlock> transform) =>
        Commit(draft.Set(id, transform(draft.Get(id))));

    private void Commit(BoardLayout next, string? target = null)
    {
        if (ReferenceEquals(next, draft))
        {
            Refresh("Posição protegida ou sem espaço. Tente outro local ou agrupe em abas.");
            return;
        }
        if (history.Count >= 50) history.RemoveAt(0);
        history.Add(draft);
        draft = next.Normalize();
        groupOffer = target;
        Refresh(target == null ? "" : $"Encaixe proposto. Você também pode agrupar com {target} ou desfazer.");
        changed(draft);
    }

    private void Undo()
    {
        if (history.Count == 0) return;
        draft = history[^1];
        history.RemoveAt(history.Count - 1);
        groupOffer = null;
        Refresh();
        changed(draft);
    }

    private void Nudge(BoardSlot slot, int dx, int dy) =>
        Commit(Adjust(slot, dx * targetWidth * .01, dy * targetHeight * .01, true, false, false));

    private void StretchSlot(BoardSlot slot, int dw, int dh) =>
        Commit(Adjust(slot, dw * targetWidth * .05, dh * targetHeight * .05, false, dw != 0, dh != 0));

    /// <summary>Teclas visuais e arraste compartilham o mesmo cálculo em unidades do painel.</summary>
    private BoardLayout Adjust(BoardSlot slot, double dx, double dy, bool move, bool width, bool height)
    {
        var bounds = slot.Bounds;
        var raw = draft.Get(slot.Id);
        static int Ratio(double pos, int length) => Math.Clamp((int)Math.Round(1000 * pos / length), 0, 1000);
        if (move)
        {
            raw = raw with
            {
                X = Ratio(Math.Clamp(bounds.X + dx, 0, Math.Max(0, targetWidth - bounds.Width)), targetWidth),
                Y = Ratio(Math.Clamp(bounds.Y + dy, 0, Math.Max(0, targetHeight - bounds.Height)), targetHeight)
            };
        }
        if (width) raw = raw with { Width = Math.Max(1, Ratio(bounds.Width + dx, targetWidth)) };
        if (height) raw = raw with { Height = Math.Max(1, Ratio(bounds.Height + dy, targetHeight)) };
        return draft.Set(slot.Id, raw);
    }

    private BoardArrangement Fit(BoardLayout layout) => BoardArrangement.Fit(layout, targetWidth, targetHeight);
}
