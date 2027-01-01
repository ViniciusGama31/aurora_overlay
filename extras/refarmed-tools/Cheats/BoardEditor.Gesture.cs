using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

internal sealed partial class BoardEditor
{
    private sealed record Gesture(Point Start, BoardArrangement Layout, BoardSlot Slot,
        bool ResizeWidth, bool ResizeHeight);

    private Gesture? gesture;
    private Window? owner;
    private FrameworkElement? workspace;

    // Dentro da partida a prévia considera a coluna real ou o segundo monitor.
    // A Central, sem uma tela anexada, conserva as medidas de referência.
    private void TrackWorkspace()
    {
        if (owner is not IntegratedWindow) return;
        for (DependencyObject? parent = this; parent != null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is IntegratedWindow.SlicedSurface surface) workspace = surface;
            if (parent is BoardEditorHost host)
            {
                workspace = host;
                break;
            }
        }
        if (workspace == null) return;
        workspace.SizeChanged += WorkspaceChanged;
        FitWorkspace();
    }

    private void WorkspaceChanged(object sender, SizeChangedEventArgs e) => FitWorkspace();

    private void FitWorkspace()
    {
        if (workspace is not { ActualWidth: > 0, ActualHeight: > 0 }) return;
        var margin = workspace.Margin;
        SetViewport(workspace.ActualWidth + margin.Left + margin.Right,
            workspace.ActualHeight + margin.Top + margin.Bottom);
    }

    /// <summary>
    /// Captura local e sem DragDrop do Windows. Nenhum cartão de verdade, comando de jogo
    /// ou editor de texto participa da árvore de eventos da miniatura.
    /// </summary>
    private void AttachPreview()
    {
        AutomationProperties.SetName(preview, "Prévia de organização dos blocos");
        preview.PreviewMouseLeftButtonDown += Start;
        preview.PreviewMouseMove += Trace;
        preview.PreviewMouseLeftButtonUp += FinishGesture;
        preview.PreviewMouseRightButtonDown += (_, e) =>
        {
            if (gesture == null) return;
            e.Handled = true;
            CancelGesture();
        };
        preview.LostMouseCapture += (_, _) => CancelGesture();
        preview.SizeChanged += (_, _) => { CancelGesture(); Draw(Fit(Effective)); };
        preview.IsVisibleChanged += (_, _) => { if (!preview.IsVisible) CancelGesture(); };
        Loaded += (_, _) =>
        {
            if (owner != null) return;
            owner = Window.GetWindow(this);
            if (owner == null) return;
            owner.LocationChanged += MonitorChanged;
            owner.DpiChanged += MonitorChanged;
            owner.SizeChanged += MonitorChanged;
            owner.PreviewKeyDown += CancelKey;
            TrackWorkspace();
        };
        Unloaded += (_, _) =>
        {
            CancelGesture();
            if (owner == null) return;
            owner.LocationChanged -= MonitorChanged;
            owner.DpiChanged -= MonitorChanged;
            owner.SizeChanged -= MonitorChanged;
            owner.PreviewKeyDown -= CancelKey;
            if (workspace != null) workspace.SizeChanged -= WorkspaceChanged;
            workspace = null;
            owner = null;
        };
    }

    private void MonitorChanged(object? sender, EventArgs e) => CancelGesture();

    private void CancelKey(object sender, KeyEventArgs e)
    {
        if (gesture == null || e.Key != Key.Escape) return;
        e.Handled = true;
        CancelGesture();
    }

    internal void CancelGesture()
    {
        if (gesture == null) return;
        Release();
        Refresh("Movimento cancelado. O rascunho foi mantido.");
    }

    private void Release()
    {
        gesture = null;
        if (preview.IsMouseCaptured) preview.ReleaseMouseCapture();
        preview.Cursor = Cursors.Arrow;
    }

    private (BoardSlot? Slot, bool Width, bool Height) Hit(BoardArrangement layout, Point point)
    {
        double x = point.X * layout.Width / preview.ActualWidth;
        double y = point.Y * layout.Height / preview.ActualHeight;
        var slot = layout.Slots.FirstOrDefault(s => s.Bounds.Contains(x, y));
        if (slot == null || slot.Pinned) return (slot, false, false);
        bool width = Effective.Free == true &&
            (slot.Bounds.Right - x) * preview.ActualWidth / layout.Width <= 8;
        bool height = (slot.Bounds.Bottom - y) * preview.ActualHeight / layout.Height <= 5;
        return (slot, width, height);
    }

    private void Start(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (preview.CaptureMouse()) BeginGesture(e.GetPosition(preview));
    }

    // A camada de entrada fornece as coordenadas. A suíte pode conferir a mesma operação
    // em uma janela fora da tela sem mover o cursor nem capturar o mouse do usuário.
    internal void BeginGesture(Point point)
    {
        var fit = Fit(Effective);
        var (slot, resizeX, resizeY) = Hit(fit, point);
        if (slot == null) { Release(); return; }
        gesture = new Gesture(point, fit, slot, resizeX, resizeY);
        if (!slot.Members.Contains(selected)) selected = slot.Id;
        Draw(fit);
    }

    private void Trace(object sender, MouseEventArgs e)
    {
        Point point = e.GetPosition(preview);
        if (gesture == null)
        {
            var (slot, resizeX, resizeY) = Hit(Fit(Effective), point);
            preview.Cursor = slot == null ? Cursors.Arrow : slot.Pinned ? Cursors.Hand :
                resizeX && resizeY ? Cursors.SizeNWSE : resizeX ? Cursors.SizeWE :
                resizeY ? Cursors.SizeNS : Cursors.SizeAll;
            return;
        }
        e.Handled = true;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            CancelGesture();
            return;
        }
        if (!Inside(point)) { Draw(gesture.Layout); return; }
        var (next, target) = Proposal(gesture, point);
        if (next == null) { Draw(gesture.Layout); return; }
        Draw(Fit((inherited ?? new()).Merge(next)), target);
    }

    private bool Inside(Point p) => p.X >= 0 && p.Y >= 0 && p.X < preview.ActualWidth && p.Y < preview.ActualHeight;

    /// <summary>
    /// Só a soltura dentro da prévia produz uma operação para desfazer. Toda a prévia se
    /// baseia no retângulo inicial, evitando desvio acumulado ao atravessar várias linhas.
    /// </summary>
    private void FinishGesture(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        FinishGesture(e.GetPosition(preview));
    }

    internal void FinishGesture(Point point)
    {
        if (gesture is not { } current) return;
        if (!Inside(point)) { CancelGesture(); return; }
        var (next, target) = Proposal(current, point);
        Release();
        if (next == null) Choose(selected);
        else Commit(next, target);
    }

    private (BoardLayout? Next, string? Target) Proposal(Gesture current, Point point)
    {
        Vector delta = point - current.Start;
        if (current.Slot.Pinned || delta.Length < 3) return (null, null);
        var fit = current.Layout;
        double dx = delta.X * fit.Width / preview.ActualWidth;
        double dy = delta.Y * fit.Height / preview.ActualHeight;
        if (current.ResizeWidth || current.ResizeHeight)
            return (Adjust(current.Slot, dx, dy, false, current.ResizeWidth, current.ResizeHeight), null);

        var (target, _, _) = Hit(fit, point);
        string? offer = target?.Id == current.Slot.Id ? null : target?.Id;
        if (Effective.Free != true)
        {
            int destination = target == null ? fit.Slots.Count - 1 : fit.Slots.ToList().IndexOf(target);
            return (draft.Move(inherited, current.Slot.Id, destination), offer);
        }

        var next = Adjust(current.Slot, dx, dy, true, false, false);
        var adjusted = BoardArrangement.Fit((inherited ?? new()).Merge(next), targetWidth,
            targetHeight, moving: current.Slot.Id).Slots.First(s => s.Id == current.Slot.Id);
        if (adjusted.Adjusted && adjusted.Bounds.Bottom <= targetHeight)
        {
            next = Adjust(current.Slot, adjusted.Bounds.X - current.Slot.Bounds.X,
                adjusted.Bounds.Y - current.Slot.Bounds.Y, true, false, false);
        }
        return (next, offer);
    }

    /// <summary>Desenha somente formas e texto. A posição e a área clicável usam a mesma escala.</summary>
    private void Draw(BoardArrangement fit, string? target = null)
    {
        var skin = AuroraSkin.Read(this);
        preview.Children.Clear();
        if (preview.ActualWidth < 1 || preview.ActualHeight < 1) return;
        double sx = preview.ActualWidth / fit.Width, sy = preview.ActualHeight / fit.Height;
        foreach (var slot in fit.Slots)
        {
            string title = slot.Members.Contains(selected) ? selected : slot.Id;
            bool current = title == selected;
            if (slot.Members.Length > 1) title += $" +{slot.Members.Length - 1}";
            var box = slot.Bounds;
            var caption = new TextBlock
            {
                Text = (slot.Pinned ? "◆  " : "⠿  ") + title, FontSize = 12,
                FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = current ? skin?.OnAccent ?? Brushes.White : skin?.Ink ?? Brushes.DarkSlateGray,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 11, 0)
            };
            var face = new Grid();
            face.Children.Add(caption);
            if (box.Height * sy >= 60 && box.Width * sx >= 150)
            {
                caption.VerticalAlignment = VerticalAlignment.Top;
                caption.Margin = new Thickness(6, 4, 6, 0);
                face.Children.Add(new TextBlock
                {
                    Text = $"{box.Width} × {box.Height} · prévia", Foreground = caption.Foreground,
                    FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 10, 0, 0)
                });
            }
            if (!slot.Pinned) face.Children.Add(new TextBlock
            {
                Text = "◢", Foreground = caption.Foreground, FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom
            });
            var tile = new Border
            {
                IsHitTestVisible = false, ClipToBounds = true, CornerRadius = new CornerRadius(4),
                BorderBrush = slot.Id == target ? skin?.Warning ?? Brushes.DarkOrange : skin?.Edge ?? Brushes.CadetBlue,
                BorderThickness = new Thickness(slot.Id == target ? 2 : 1),
                Background = current ? skin?.Accent ?? Brushes.DarkSlateGray :
                    slot.Id == target ? skin?.Hover ?? Brushes.PapayaWhip : skin?.Card ?? Brushes.White,
                Width = Math.Max(0, box.Width * sx - 2), Height = Math.Max(0, box.Height * sy - 2),
                Child = face
            };
            Canvas.SetLeft(tile, box.X * sx + 1);
            Canvas.SetTop(tile, box.Y * sy + 1);
            preview.Children.Add(tile);
        }
    }
}
