using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Janela auxiliar clássica para consulta sobre a área de jogo, com foco de teclado reservado à pesquisa.
/// </summary>
internal sealed class FarmOverlayWindow : Window
{
    private static readonly Brush Paper = SystemParameters.HighContrast ? SystemColors.WindowBrush : DesktopUi.Brush("#F2283329");
    private static readonly Brush Ink = SystemParameters.HighContrast ? SystemColors.WindowTextBrush : DesktopUi.Brush("#F9F3DC");
    private static readonly Brush Edge = SystemParameters.HighContrast ? SystemColors.WindowTextBrush : DesktopUi.Brush("#AFC29C");
    private readonly bool passive;
    private (int X, int Y, int W, int H)? bounds;

    /// <summary>Define se a janela serve apenas para leitura ou se permite selecionar um aldeão.</summary>
    internal FarmOverlayWindow(string title, UIElement content, bool passive)
    {
        this.passive = passive;
        Title = title;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = !passive;
        IsHitTestVisible = !passive;
        DesktopUi.Theme(this);
        WindowStartupLocation = WindowStartupLocation.Manual;
        Background = Brushes.Transparent;
        Content = new Border
        {
            Child = content, Background = Paper, BorderBrush = Edge, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(12)
        };
        if (passive)
            SourceInitialized += (_, _) => Native.MakePassiveOverlay(Handle);
    }

    /// <summary>Identificador nativo usado pelo coordenador para conferir a janela em primeiro plano.</summary>
    internal nint Handle => new WindowInteropHelper(this).Handle;

    /// <summary>
    /// Ajusta a janela ao cliente do jogo e ao monitor. Abaixo do tamanho mínimo, recusa a exibição parcial.
    /// </summary>
    internal bool Present(nint game, int dipWidth, int dipHeight, bool right, bool bottom)
    {
        var origin = new Native.Point();
        if (!Native.GetClientRect(game, out var client) || !Native.ClientToScreen(game, ref origin))
            return false;
        if (!Native.TryGetMonitorBounds(game, out var screen))
            screen = new Native.Rect { Left = origin.X, Top = origin.Y, Right = origin.X + client.Right,
                Bottom = origin.Y + client.Bottom };
        // As dimensões solicitadas estão em unidades do WPF. A posição final usa pixels
        // da área cliente convertidos para coordenadas da área de trabalho virtual.
        double scale = Math.Max(96u, Native.GetDpiForWindow(game)) / 96.0;
        int margin = (int)Math.Round(12 * scale);
        int left = Math.Max(origin.X, screen.Left) + margin, top = Math.Max(origin.Y, screen.Top) + margin;
        int endX = Math.Min(origin.X + client.Right, screen.Right) - margin;
        int endY = Math.Min(origin.Y + client.Bottom, screen.Bottom) - margin;
        int width = Math.Min(endX - left, (int)Math.Round(dipWidth * scale));
        int height = (int)Math.Round(dipHeight * scale);
        if (width < Math.Min(dipWidth, 216) * scale || top + height > endY)
            return false;
        var next = (right ? endX - width : left, bottom ? endY - height : top, width, height);
        if (bounds == next && IsVisible)
            return true;
        nint handle = new WindowInteropHelper(this).EnsureHandle();
        if (!Native.SetWindowPos(handle, -1, next.Item1, next.Item2, width, height, 0x0010))
            return false;
        bounds = next;
        if (!IsVisible)
        {
            Show();
            _ = Native.SetWindowPos(handle, -1, next.Item1, next.Item2, width, height, 0x0010);
        }
        return true;
    }

    /// <summary>Solicita foco de digitação apenas quando o painel aceita interação.</summary>
    internal void FocusSearch(TextBox box)
    {
        if (passive)
            return;
        _ = Native.SetForegroundWindow(Handle);
        Activate();
        box.Focus();
        Keyboard.Focus(box);
    }

    /// <summary>Cria um texto que acompanha as cores do HUD, inclusive com alto contraste ativo.</summary>
    internal static TextBlock Label(string value, double size = 13) => new()
    {
        Text = value, FontSize = size, TextWrapping = TextWrapping.Wrap, Foreground = Ink
    };

    /// <summary>
    /// Monta a pesquisa de moradores. Cancelar devolve uma seleção nula para preservar o cartão anterior.
    /// </summary>
    internal static (FarmOverlayWindow Window, TextBox Search) CreateSearch(Action<Villager?> close)
    {
        var search = new TextBox { MinHeight = 30, Margin = new Thickness(0, 6, 0, 6) };
        var matches = new ListBox { MinHeight = 100, MaxHeight = 156 };
        AutomationProperties.SetName(search, "Buscar aldeão");
        AutomationProperties.SetName(matches, "Aldeões");
        var choose = DesktopUi.Button("Acompanhar", () => { if (matches.SelectedItem is Villager person) close(person); });
        var actions = new UniformGrid { Rows = 1, Columns = 2 };
        actions.Children.Add(choose);
        actions.Children.Add(DesktopUi.Button("Cancelar", () => close(null)));
        var content = new StackPanel();
        content.Children.Add(Label("Buscar aldeão", 18));
        content.Children.Add(search);
        content.Children.Add(matches);
        content.Children.Add(actions);
        var window = new FarmOverlayWindow("Buscar aldeão · ReFarmed", content, false);
        void Refresh()
        {
            matches.ItemsSource = VillagerOverlay.Search(search.Text).ToArray();
            matches.SelectedIndex = matches.Items.Count > 0 ? 0 : -1;
            choose.IsEnabled = matches.SelectedIndex >= 0;
        }
        search.TextChanged += (_, _) => Refresh();
        matches.MouseDoubleClick += (_, _) => { if (matches.SelectedItem is Villager person) close(person); };
        // Trate as teclas antes do controle em foco. Enter confirma na própria busca
        // e a seta para baixo entrega a navegação à lista de resultados.
        window.PreviewKeyDown += (_, key) =>
        {
            if (key.Key == Key.Enter && matches.SelectedItem is Villager person)
            {
                key.Handled = true;
                close(person);
            }
            else if (key.Key == Key.Down && search.IsKeyboardFocused && matches.SelectedItem is { } match)
            {
                key.Handled = true;
                matches.Focus();
                (matches.ItemContainerGenerator.ContainerFromItem(match) as ListBoxItem)?.Focus();
            }
        };
        Refresh();
        return (window, search);
    }
}

/// <summary>Grade leve de culturas externas compartilhada pelo HUD clássico e pela aba Fazenda.</summary>
internal sealed class CropGrid : FrameworkElement
{
    private FarmTile[]? tiles;
    private static readonly Brush Soil = DesktopUi.Brush("#38443A");
    private static readonly Brush Growing = DesktopUi.Brush("#85AE76");
    private static readonly Brush Wet = DesktopUi.Brush("#70CAD6");
    private static readonly Brush Dry = DesktopUi.Brush("#F5A469");
    private static readonly Brush Ripe = DesktopUi.Brush("#FBE17D");

    /// <summary>Substitui a amostra usada na renderização da grade de cultivo.</summary>
    internal void SetTiles(FarmTile[]? value)
    {
        // A leitura pode criar outro vetor com o mesmo conteúdo. Nesse caso evite redesenhar a grade.
        if (tiles == value || tiles is not null && value is not null && tiles.AsSpan().SequenceEqual(value))
            return;
        tiles = value;
        InvalidateVisual();
    }

    /// <summary>
    /// Desenha as células como primitivas WPF para evitar um controle independente por quadrado.
    /// </summary>
    protected override void OnRender(DrawingContext drawing)
    {
        if (tiles is null)
            return;
        double side = Math.Min(ActualWidth / FarmOverlay.Columns, ActualHeight / FarmOverlay.Rows);
        double left = (ActualWidth - side * FarmOverlay.Columns) / 2;
        double top = (ActualHeight - side * FarmOverlay.Rows) / 2;
        double marker = Math.Max(1, side * 0.21);
        for (int i = 0; i < tiles.Length; i++)
        {
            double x = left + i % FarmOverlay.Columns * side, y = top + i / FarmOverlay.Columns * side;
            FarmTile tile = tiles[i];
            drawing.DrawRectangle(Soil, null, new Rect(x, y, Math.Max(0, side - 0.55), Math.Max(0, side - 0.55)));
            double centerX = x + side / 2, centerY = y + side / 2;
            // Uma única forma por célula. A colheita tem prioridade visual sobre o estado de rega.
            if (tile.HasFlag(FarmTile.Ready))
                drawing.DrawRectangle(Ripe, null, new Rect(centerX - marker, centerY - marker, marker * 2, marker * 2));
            else if (tile.HasFlag(FarmTile.Dry))
                drawing.DrawRectangle(Dry, null, new Rect(centerX - marker, centerY - marker / 2, marker * 2, marker));
            else if (tile.HasFlag(FarmTile.Watered))
                drawing.DrawEllipse(Wet, null, new Point(centerX, centerY), marker, marker);
            else if (tile != FarmTile.Empty)
                drawing.DrawEllipse(Growing, null, new Point(centerX, centerY), marker / 2, marker / 2);
        }
    }
}
