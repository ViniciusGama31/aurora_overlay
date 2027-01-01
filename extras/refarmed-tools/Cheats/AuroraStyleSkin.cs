using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Um tema por área, herdado inclusive por fichas criadas depois da mudança. Evita
/// percorrer a árvore visual durante as leituras do jogo e recriar comandos ou menus.
/// </summary>
internal sealed class AuroraSkin
{
    private static readonly DependencyProperty SkinProperty = DependencyProperty.RegisterAttached(
        "Skin", typeof(AuroraSkin), typeof(AuroraSkin),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, Changed));
    internal static AuroraSkin? Read(DependencyObject child) => (AuroraSkin?)child.GetValue(SkinProperty);
    internal static AuroraSkin Bind(FrameworkElement area, AuroraStyle style, string? block = null)
    {
        var resolved = style.Resolve(block);
        if (area.ReadLocalValue(SkinProperty) is AuroraSkin previous &&
            previous.Options == resolved && previous.Theme == style.Theme) return previous;
        var skin = new AuroraSkin(style.Theme, resolved);
        area.SetValue(SkinProperty, skin);
        return skin;
    }

    private static void Changed(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is not AuroraSkin skin) return;
        switch (element)
        {
            case IntegratedWindow.SlicedSurface surface: surface.Apply(skin); break;
            case IntegratedWindow.ResidentCard card: card.Apply(skin); break;
            case AuroraButton control: control.Apply(skin); break;
            case AuroraCaption text: text.Apply(skin); break;
            case AuroraIcon icon:
                icon.CoerceValue(UIElement.VisibilityProperty);
                break;
            case AuroraLandscape art:
                art.Visibility = skin.Options.Illustration && !skin.Contrast ? Visibility.Visible : Visibility.Collapsed;
                break;
            case AuroraList list:
                list.FontFamily = skin.Body;
                list.FontSize = skin.Scale(14);
                list.FontWeight = skin.Weight;
                list.Background = skin.Card;
                list.Foreground = skin.Ink;
                list.BorderBrush = skin.Edge;
                list.Resources["AuroraHover"] = skin.Hover;
                list.Resources["AuroraSelect"] = skin.Accent;
                list.Resources["AuroraSelectedInk"] = skin.OnAccent;
                break;
            // Somente cartões semânticos. A paleta de minérios e os retratos permanecem intactos.
            case AuroraCard panel: panel.Background = skin.Card; break;
        }
    }

    internal AuroraAppearance Options { get; }
    internal string Theme { get; }
    internal bool Wood => Theme == AuroraStyle.Wood && !Contrast;
    internal bool Contrast { get; }
    internal bool Light { get; }
    internal FontFamily Heading { get; }
    internal FontFamily Body { get; }
    internal FontWeight Weight => Options.Bold ? FontWeights.Bold : FontWeights.Normal;
    internal Brush Surface { get; }
    internal Brush Canvas { get; }
    internal Brush Card { get; }
    internal Brush Ink { get; }
    internal Brush Muted { get; }
    internal Brush Edge { get; }
    internal Brush Accent { get; }
    internal Brush OnAccent { get; }
    internal Brush Warning { get; }
    internal Brush Good { get; }
    internal Brush Hover { get; }
    private Style? commandStyle;
    internal Style CommandStyle => commandStyle ??= new Style(typeof(Button))
    {
        Setters = { new Setter(Control.ForegroundProperty, Wood ? Paint(0x301D13) : Ink) }
    };
    private ControlTemplate? face;
    internal ControlTemplate Face => face ??= BuildFace();
    internal double Scale(double size) => Math.Round(size * Options.Size / 100d, 1);

    private static SolidColorBrush Paint(int rgb, int opacity = 100)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity / 100d),
            (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    // Use pares contrastantes sobre o fundo final, sempre sem alterar a opacidade do texto.
    private AuroraSkin(string theme, AuroraAppearance options)
    {
        Theme = theme;
        Options = options;
        Contrast = SystemParameters.HighContrast || options.HighContrast;
        Light = options.Tone == "Claro" && !SystemParameters.HighContrast;
        bool focus = theme == AuroraStyle.Focus;
        bool classic = options.Typeface == "Aurora";
        Body = classic ? PackFont("Aurora Texto") : new FontFamily(options.Typeface);
        Heading = classic ? PackFont("Aurora Campo") : Body;
        Canvas = Paint(Light ? 0xEAEBDC : focus ? 0x07121C : Wood ? 0x251914 : 0x151F19);
        // Uma exceção escura pode estar sobre o painel claro. Compense a mistura mais
        // desfavorável sem alterar a opacidade das legendas nem dos comandos.
        int darkPanel = options.Opacity == 75 ? (Wood ? 0x332015 : 0x1C241D) : (Wood ? 0x432B1D : 0x263029);
        Surface = Paint(Light ? 0xFFFCF1 : focus ? 0x11212E : darkPanel, options.Opacity);
        Card = Paint(Light ? 0xEEF1E5 : focus ? 0x173749 : Wood ? 0x583520 : 0x323E34);
        Hover = Paint(Light ? 0xE0EADA : focus ? 0x204A60 : Wood ? 0x693D1E : 0x425345);
        Ink = Paint(Light ? 0x182A20 : 0xFFFEF6);
        Muted = Paint(Light ? 0x344331 : focus ? 0xD4E3EF : Wood ? 0xF8DFB9 : 0xD8E7D2);
        Edge = Paint(Light ? 0x899984 : focus ? 0x4C6E82 : Wood ? 0xBA8348 : 0x607260);
        Warning = Paint(Light ? 0x842910 : 0xFFE4AD);
        Good = Paint(Light ? 0x14472A : 0xBFF7BC);
        (int pale, int dark) = options.Accent switch
        {
            "Oceano" => (0xBCE6FF, 0x104564),
            "Ameixa" => (0xF0DAFF, 0x572D67),
            "Mel" => (0xFFE298, 0x643900),
            "Cereja" => (0xFFDADA, 0x752136),
            _ => (0xBDECC4, 0x184A32)
        };
        Accent = Paint(Light || Wood ? dark : pale);
        OnAccent = Paint(Light || Wood ? 0xFFFFFF : 0x0E2219);
        if (!Contrast)
        {
            if (options.Illustration || options.Texture) Surface = Decorate(Surface);
            return;
        }
        Canvas = Surface = Card = Hover = Light ? Brushes.White : Brushes.Black;
        Edge = Ink = Muted = Light ? Brushes.Black : Brushes.White;
        Accent = Good = Light ? Brushes.DarkBlue : Brushes.Cyan;
        Warning = Light ? Brushes.Maroon : Brushes.Yellow;
        OnAccent = Canvas;
    }

    /// <summary>
    /// A textura e o ramo ornamental são pintados atrás do conteúdo. Cada bloco
    /// pode desligá-los individualmente. O pincel congelado é reutilizado durante a sessão.
    /// </summary>
    private Brush Decorate(Brush background)
    {
        var group = new DrawingGroup();
        using (var drawing = group.Open())
        {
            drawing.DrawRectangle(background, null, new Rect(0, 0, 240, 100));
            if (Options.Texture)
            {
                var grain = new Pen(Edge, .8);
                drawing.PushOpacity(.08);
                for (int y = 4; y < 100; y += 5)
                    drawing.DrawLine(grain, new Point(0, y), new Point(240, y));
                drawing.Pop();
            }
            if (Options.Illustration)
            {
                drawing.PushOpacity(.045);
                drawing.DrawGeometry(Ink, null, Geometry.Parse("M240,100 Q216,94 216,78 Q234,81 240,100 M240,99 Q230,73 240,62 Z"));
                drawing.Pop();
            }
        }
        var brush = new DrawingBrush(group) { Stretch = Stretch.Fill };
        brush.Freeze();
        return brush;
    }

    private static FontFamily PackFont(string name) =>
        new(new Uri(AppContext.BaseDirectory), "./Fonts/#" + name + ", Segoe UI");

    /// <summary>O relevo e os marcadores de estado continuam identificáveis sem cores.</summary>
    private ControlTemplate BuildFace()
    {
        var face = new FrameworkElementFactory(typeof(Border), "face");
        face.SetValue(Border.CornerRadiusProperty, new CornerRadius(Wood ? 8 : 6));
        face.SetValue(Border.BorderThicknessProperty, new Thickness(Options.Border, Options.Border,
            Options.Border, Options.Shadow && !Contrast ? 3 : Options.Border));
        face.SetValue(Border.BorderBrushProperty, Edge);
        face.SetValue(Border.BackgroundProperty, Wood ? new LinearGradientBrush(
            Color.FromRgb(255, 244, 205), Color.FromRgb(239, 193, 136), 90) : Card);
        face.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter), "caption");
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        face.AppendChild(presenter);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = face };
        Trigger State(DependencyProperty property, bool on, Brush fill, Brush ink)
        {
            var state = new Trigger { Property = property, Value = on };
            state.Setters.Add(new Setter(Border.BackgroundProperty, fill, "face"));
            state.Setters.Add(new Setter(Control.ForegroundProperty, ink));
            template.Triggers.Add(state);
            return state;
        }
        var hover = State(UIElement.IsMouseOverProperty, true, Hover, Ink);
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, Ink, "face"));
        var active = State(FrameworkElement.TagProperty, true, Accent, OnAccent);
        active.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(4, 1, 1, 1), "face"));
        active.Setters.Add(new Setter(Border.BorderBrushProperty, Wood ? Brushes.Gold : Ink, "face"));
        var down = State(ButtonBase.IsPressedProperty, true, Accent, OnAccent);
        down.Setters.Add(new Setter(UIElement.RenderTransformProperty, new TranslateTransform(0, 2), "caption"));
        down.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "face"));
        var disabled = State(UIElement.IsEnabledProperty, false, Card, Muted);
        disabled.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 2), "face"));
        disabled.Setters.Add(new Setter(Border.CornerRadiusProperty, new CornerRadius(0), "face"));
        return template;
    }
}


/// <summary>O menu pode ocultar uma imagem por falta de espaço, mas nunca força os ícones desligados.</summary>
internal sealed class AuroraIcon : Image
{
    static AuroraIcon() => VisibilityProperty.OverrideMetadata(typeof(AuroraIcon),
        new FrameworkPropertyMetadata(Visibility.Visible, null,
            (source, value) => AuroraSkin.Read(source)?.Options.Icons == false ? Visibility.Collapsed : value));
}
internal sealed class AuroraList : ListBox { }
internal sealed class AuroraCard : Border { }

/// <summary>A função tipográfica vem do rótulo original. Aumentar o corpo não o transforma em título.</summary>
internal sealed class AuroraCaption(double size, Brush? intent) : TextBlock
{
    private readonly bool heading = size >= 18;
    private double basis = size;
    private FontWeight? initialWeight;
    internal void Resize(double value)
    {
        basis = value;
        FontSize = AuroraSkin.Read(this)?.Scale(value) ?? basis;
    }

    internal void Apply(AuroraSkin skin)
    {
        initialWeight ??= FontWeight;
        FontSize = skin.Scale(basis);
        FontFamily = heading ? skin.Heading : skin.Body;
        FontWeight = skin.Options.Bold || heading ? FontWeights.Bold : initialWeight.Value;
        if (System.Windows.Data.BindingOperations.IsDataBound(this, ForegroundProperty)) return;
        Foreground = intent == Brushes.White ? Brushes.White :
            intent == Brushes.Wheat ? skin.Muted :
            intent == Brushes.LightSalmon ? skin.Warning :
            intent == Brushes.PaleGreen ? skin.Good :
            heading && !skin.Wood ? skin.Accent : skin.Ink;
        if (Background != null && Background != Brushes.Transparent) Background = skin.Card;
    }
}

internal sealed class AuroraButton : Button
{
    private double? basis;
    private Thickness? initialMargin, initialPadding;
    private FontWeight? initialWeight;

    internal void Apply(AuroraSkin skin)
    {
        basis ??= FontSize;
        initialWeight ??= FontWeight;
        initialMargin ??= Margin;
        initialPadding ??= Padding;
        Template = skin.Face;
        Style = skin.CommandStyle;
        FontFamily = skin.Body;
        FontSize = skin.Scale(basis.Value);
        FontWeight = skin.Options.Bold ? FontWeights.Bold : initialWeight.Value;
        double delta = skin.Options.Spacing - 1;
        // Respeita a largura declarada das setas e teclas virtuais.
        if (double.IsNaN(Width))
        {
            var m = initialMargin.Value;
            Margin = new Thickness(m.Left, Math.Max(0, m.Top + delta), m.Right, Math.Max(0, m.Bottom + delta));
            var p = initialPadding.Value;
            double gutter = skin.Options.Size >= 120 ? 2 : double.MaxValue;
            Padding = new Thickness(Math.Min(p.Left, gutter), Math.Max(0, p.Top + delta),
                Math.Min(p.Right, gutter), Math.Max(0, p.Bottom + delta));
        }
        else if (Width < 44) Padding = new Thickness(1);
    }

    // Só o indicador visual se move. A área clicável e o disparo do comando não aguardam a transição.
    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        if (AuroraSkin.Read(this) is not { Contrast: false, Options.Motion: > 0 } skin ||
            !SystemParameters.ClientAreaAnimation || !IsEnabled) return;
        if (Template?.FindName("face", this) is not Border face) return;
        var motion = new TranslateTransform();
        face.RenderTransform = motion;
        motion.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(skin.Options.Motion, 0,
            TimeSpan.FromMilliseconds(skin.Options.Motion == 1 ? 85 : 140)) { FillBehavior = FillBehavior.Stop });
    }
}
