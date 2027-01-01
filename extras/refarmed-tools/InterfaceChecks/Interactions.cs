using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;

internal static partial class Program
{
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var item = VisualTreeHelper.GetChild(root, i);
            if (item is T value) yield return value;
            foreach (var child in Descendants<T>(item)) yield return child;
        }
    }

    private static Button Find(FrameworkElement parent, string title) =>
        Descendants<Button>(parent).First(button => button.IsVisible &&
            (AutomationProperties.GetName(button) == title || Equals(button.Content, title)));

    /// <summary>Usa o evento do botão, sem movimentar o mouse ou enviar teclas ao Windows.</summary>
    private static void Click(FrameworkElement parent, string title)
    {
        Button button = Find(parent, title);
        Check(button.IsEnabled && !button.Focusable, title + " · acessível sem foco");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        Pump(parent);
    }

    private static void CheckPanel(IntegratedWindow panel, string id)
    {
        var all = Find(panel, "Todas");
        Check(all.IsEnabled && all.ActualWidth > 5 && all.ActualHeight > 5, id + " · Todas");
        Check(Find(panel.ContentPanel, "✓ Adaptativa").Tag is true, id + " · modo selecionado");
        Check(Find(panel.ContentPanel, "Fiel ao detonado").IsEnabled &&
            Find(panel.ContentPanel, "Trocar detonado · Expert").IsEnabled, id + " · rotas visíveis");
        Check(!Find(panel.ContentPanel, "Colher · Indisponível").IsEnabled, id + " · comando desativado");
        Check(Find(panel, "Efeitos · 1").Tag is true, id + " · indicador de efeito");
        if (panel.IsDashboard)
            Check(Find(panel, "Congelar relógio").Tag is false && Find(panel, "Desligar").Tag is true,
                id + " · ficha separada do interruptor ativo");
        var task = Find(panel.ContentPanel, "Regar os nabos");
        var center = task.TranslatePoint(new Point(task.ActualWidth / 2, task.ActualHeight / 2), panel);
        // IsVisible sozinho não acusa uma tarefa escondida pela rolagem ou por outro bloco.
        var hit = panel.InputHitTest(center) as DependencyObject;
        Check(hit != null && (hit == task || task.IsAncestorOf(hit)), $"{id} · primeira tarefa acessível · janela {panel.ActualWidth} × {panel.ActualHeight}, centro {center}, alvo {hit?.GetType().Name}");
    }

    private static void CheckBoard(BoardEditor editor, Func<BoardLayout> draft)
    {
        var preview = Descendants<Canvas>(editor).Single(c =>
            AutomationProperties.GetName(c) == "Prévia de organização dos blocos");
        Check(!preview.Focusable && !Descendants<Button>(preview).Any(), "miniaturas inertes");
        Point At(int index)
        {
            var tile = (Border)preview.Children[index];
            return new(Canvas.GetLeft(tile) + 12, Canvas.GetTop(tile) + tile.Height / 2);
        }
        var original = draft();
        for (int i = 0; i < preview.Children.Count; i++)
        {
            Point center = At(i);
            editor.BeginGesture(center);
            editor.FinishGesture(center);
            Pump(editor);
        }
        Check(draft() == original, "selecionar miniaturas não altera o perfil");

        var map = At(3);
        editor.BeginGesture(map);
        editor.FinishGesture(At(2));
        Pump(editor);
        int? order = draft().Get("Mapa da fazenda").Order;
        Check(order.HasValue, "arrastar pela grade altera a posição");
        Click(editor, "Desfazer");
        Click(editor, "↑ Subir");
        Check(draft().Get("Mapa da fazenda").Order == order, "o botão produz a mesma ordem do arraste");
        Click(editor, "Altura +");
        Check(draft().Get("Mapa da fazenda").Height > 0, "alterar a altura");
        Click(editor, "Desfazer");
        Check(draft().Get("Mapa da fazenda").Height == null, "desfazer restaura a altura");

        var pending = draft();
        editor.BeginGesture(At(2));
        editor.FinishGesture(new Point(-2, -2));
        editor.BeginGesture(At(2));
        editor.CancelGesture();
        editor.FinishGesture(At(1));
        editor.BeginGesture(At(2));
        editor.SetViewport(810, 955);
        editor.FinishGesture(At(1));
        Check(draft() == pending, "soltura externa, cancelamento e mudança de área mantêm o rascunho");

        Click(editor, "Livre");
        Check(draft().Free == true, "modo livre");
        var tile = (Border)preview.Children[2];
        Point edge = new(Canvas.GetLeft(tile) + tile.Width - 2, Canvas.GetTop(tile) + tile.Height / 2);
        editor.BeginGesture(edge);
        editor.FinishGesture(new Point(edge.X * .7, edge.Y));
        Check(draft().Get("Mapa da fazenda").Width is > 0 and < 1000, "alça lateral");
        editor.BeginGesture(At(2));
        editor.FinishGesture(At(1));
        Check(draft().Get("Mapa da fazenda").Group == null, "colisão não cria abas");
        Pump(editor);
        Click(editor, "Agrupar com Jornada");
        Check(draft().Get("Mapa da fazenda").Group == "Jornada", "agrupamento explícito");
        Click(editor, "Separar aba");
        Check(draft().Get("Mapa da fazenda").Group == "", "separar aba");
    }

    private static void CheckStyles(AuroraStyleEditor editor, Func<(AuroraStyle? Applied, bool Canceled)> state)
    {
        Check(!Find(editor, "Exemplo de botão").IsHitTestVisible, "prévia visual inerte");
        Click(editor, "▾ Avançado");
        Click(editor, "▴ Recolher ajustes avançados");
        Click(editor, "Ajustar um bloco");
        Click(editor, "Tamanho do texto · 130%");
        Click(editor, "Desfazer");
        Click(editor, "Tamanho do texto · 130%");
        Click(editor, "Cancelar");
        Check(state() == (null, true), "cancelar não persiste o tema");
        Click(editor, "Aplicar");
        var style = state().Applied;
        Check(style?.Resolve("Aldeões").Size == 130 && style.Resolve().Size == 100, "só o bloco usa a letra maior");
    }
}
