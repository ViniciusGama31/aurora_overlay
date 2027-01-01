using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Refarmed.Tools.Cheats;

internal sealed partial class IntegratedWindow
{
    /// <summary>
    /// Cada raiz recebe o tema herdável uma vez. Trocar o pai WPF de um bloco,
    /// por exemplo ao ativar uma aba, não troca a sua aparência.
    /// </summary>
    internal void ApplyAuroraStyle(AuroraStyle style)
    {
        var overall = AuroraSkin.Bind(root, style);
        Background = overall.Canvas;
        frame.Background = overall.Canvas;
        frameArt.Visibility = overall.Wood && overall.Options.Texture ? Visibility.Visible : Visibility.Collapsed;
        AuroraSkin.Bind(titlePlaque, style, "Status");
        ((Panel)titlePlaque.Child).Background = Brushes.Transparent;
        AuroraSkin.Bind(dashboardHeader, style, "Status");
        AuroraSkin.Bind(top, style, "Status");
        var tool = AuroraSkin.Bind(side, style, VisualLayout.Tool);
        rail.Background = tool.Canvas;
        sideGrid.Background = Brushes.Transparent;
        message.Background = tool.Card;
        AuroraSkin.Bind(dashboardFooter, style, "Favoritos");
        var people = AuroraSkin.Bind(villagerFooter, style, VisualLayout.Villagers);
        villagersEmpty.Background = people.Card;
        var task = AuroraSkin.Bind(agenda, style, VisualLayout.Journey);
        AuroraSkin.Bind(journeyHint, style, VisualLayout.Journey);
        agenda.Background = task.Surface;
        journeyHint.Background = task.Card;
        journeyTask.Background = task.Card;
        var map = AuroraSkin.Bind(summaryCard, style, "Mapa da fazenda");
        summaryCard.Background = map.Surface;
        summaryCard.BorderBrush = map.Edge;
        summaryCard.BorderThickness = new Thickness(map.Options.Border);
        AuroraSkin.Bind(mapPage, style, "Mapa da fazenda");
        // O mapa expandido precisa cobrir o painel de trás por completo.
        mapPage.Background = map.Canvas;
        var mine = AuroraSkin.Bind(mineBoard, style, AuroraStyle.Mine);
        mineBoard.Background = mine.Surface;
        mineBoard.BorderBrush = mine.Edge;
        mineBoard.BorderThickness = new Thickness(mine.Options.Border);
        FitDashboard();
    }

    private readonly AuroraLandscape statusLandscape = new() { Height = 48 };

    /// <summary>
    /// Usa a largura de cada bloco. Um cartão no modo livre pode ser muito mais
    /// estreito que a janela, mesmo quando o monitor todo está disponível.
    /// </summary>
    private void FitCompanionCards()
    {
        int Size(DependencyObject source) => AuroraSkin.Read(source)?.Options.Size ?? 100;
        bool compactHeader = titlePlaque.ActualWidth < 790 && Size(titlePlaque) > 110;
        statusLandscape.Visibility = !compactHeader && AuroraSkin.Read(titlePlaque) is
            { Options.Illustration: true, Contrast: false } ? Visibility.Visible : Visibility.Collapsed;
        statusLandscape.Width = titlePlaque.ActualWidth >= 790 && Size(titlePlaque) <= 110 ? 162 : 107;
        dashboardBrand.Visibility = dashboardHeader.ActualWidth >= 620 * Size(dashboardHeader) / 100
            ? Visibility.Visible : Visibility.Collapsed;
        bool small = agenda.ActualWidth < 475 * Size(agenda) / 100;
        journeyBrand.Visibility = small ? Visibility.Collapsed : Visibility.Visible;
        taskDetails.Content = small ? "Ver" : "Detalhes";
        taskDetails.ToolTip = "Detalhes da tarefa";
        completeTask.ToolTip = "Concluir tarefa";
        favorites.Columns = Math.Clamp((int)(favoritesScroll.ActualWidth / (2.35 * Size(favoritesScroll))), 1, 6);
        bool narrow = footerContent.ActualWidth < 510 * Size(villagerFooter) / 100;
        manageVillagers.Content = narrow ? "+" : IsDashboard ? "Aldeões" : "Acompanhar aldeões";
        manageVillagers.Width = narrow ? 32 : double.NaN;
        if (villagerScroll.ActualWidth > 0)
            foreach (ResidentCard card in villagerCards.Children)
                card.MaxWidth = Math.Max(villagerScroll.ActualWidth - 4, 140);
    }

    /// <summary>Redimensiona a base tipográfica sem multiplicar a escala a cada evento SizeChanged.</summary>
    private static void ResizeCaption(TextBlock text, double basis)
    {
        if (text is AuroraCaption caption) caption.Resize(basis);
        else text.FontSize = basis;
    }

    /// <summary>
    /// Aumenta a largura do cartão antes de truncar a localização. A altura fixa do rodapé
    /// e a moldura do jogo não dependem da seleção, do tema nem da fonte.
    /// </summary>
    internal sealed class ResidentCard : Border
    {
        internal void Apply(AuroraSkin skin)
        {
            Width = Math.Ceiling(292 * skin.Options.Size / 100d);
            BorderBrush = skin.Edge;
            BorderThickness = new Thickness(skin.Options.Border == 0 ? 0 : 1);
            Background = skin.Card;
        }
    }
}

/// <summary>Vinheta vetorial local em escala lógica. Não depende de uma imagem de fundo ou da rede.</summary>
internal sealed class AuroraLandscape : FrameworkElement
{
    internal AuroraLandscape()
    {
        Width = 88;
        Height = 41;
        VerticalAlignment = VerticalAlignment.Center;
        IsHitTestVisible = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        double scale = ActualHeight / 41;
        double extension = ActualWidth / scale - 88;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, extension * scale, 0));
        var bounds = new Rect(-extension, 0, 88 + extension, 41);
        dc.PushClip(new RectangleGeometry(bounds, 8, 8));
        dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(148, 206, 213), Color.FromRgb(255, 239, 196), 90),
            null, bounds);
        dc.DrawEllipse(Brushes.Cornsilk, null, new Point(60, 12), 10, 10);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 205, 87)), null, new Point(60, 12), 8, 8);
        dc.DrawEllipse(Brushes.Ivory, null, new Point(-14, 8), 15, 2);
        dc.DrawEllipse(Brushes.Ivory, null, new Point(-10, 6), 6, 3);
        dc.DrawEllipse(Brushes.DarkSeaGreen, null, new Point(-20, 38), 80, 20);
        dc.DrawEllipse(Brushes.DarkSeaGreen, null, new Point(68, 40), 64, 22);
        dc.DrawEllipse(Brushes.OliveDrab, null, new Point(20, 44), 62, 20);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(94, 135, 62)), null, new Point(-19, 38), 46, 13);
        dc.DrawRectangle(Brushes.SaddleBrown, null, new Rect(-33, 20, 3, 12));
        dc.DrawEllipse(Brushes.DarkOliveGreen, null, new Point(-31, 16), 10, 10);
        dc.DrawEllipse(Brushes.OliveDrab, null, new Point(-33, 12), 8, 8);
        dc.DrawGeometry(Brushes.PaleGoldenrod, null, Geometry.Parse("M32,28 L50,28 84,41 46,41 Z"));
        dc.DrawGeometry(Brushes.Sienna, null, Geometry.Parse("M23,31 L23,19 34,11 48,20 48,31 Z"));
        dc.DrawGeometry(Brushes.Firebrick, null, Geometry.Parse("M34,10 L47,10 60,20 60,30 46,31 46,20 Z"));
        var white = new Pen(Brushes.Cornsilk, 1.4);
        dc.DrawGeometry(null, new Pen(Brushes.Cornsilk, 2.5), Geometry.Parse("M20,20 L34,10 48,20"));
        dc.DrawRectangle(Brushes.Brown, white, new Rect(30, 22, 9, 9));
        dc.DrawGeometry(null, white, Geometry.Parse("M30,22 L39,31 M30,31 L39,22"));
        dc.DrawGeometry(null, white, Geometry.Parse("M-60,37 L21,30 M-60,40 L21,33 M6,30 L6,37 M16,29 L16,36 M-7,31 L-7,38 M-19,32 L-19,39 M-32,33 L-32,40 M-44,34 L-44,41"));
        dc.DrawRectangle(Brushes.SaddleBrown, null, new Rect(74, 20, 3, 12));
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(42, 103, 66)), null, new Point(75, 19), 11, 7);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(111, 150, 64)), null, new Point(74, 14), 7, 5);
        dc.Pop();
        dc.Pop();
    }
}
