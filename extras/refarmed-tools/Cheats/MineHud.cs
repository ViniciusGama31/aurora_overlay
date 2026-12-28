using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.Cheats;

/// <summary>Indicador discreto do andar e do estado dos minérios extras no modo clássico.</summary>
internal sealed class MineHud : Window
{
    private readonly TextBlock title = new() { FontSize = 15, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock status = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap };
    // O texto pode mudar sem que a janela se mova. As duas comparações são independentes.
    private (int X, int Y, int Width, int Height)? bounds;
    private (int Floor, bool Winter, MineSettings? Settings, bool Exact, bool Stopping, string Shortcut)? contents;

    /// <summary>Configura o indicador sem foco e aplica as cores do sistema quando há alto contraste.</summary>
    internal MineHud()
    {
        Title = "HUD da mina";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        ResizeMode = ResizeMode.NoResize;

        var stack = new StackPanel();
        stack.Children.Add(title);
        status.Margin = new Thickness(0, 3, 0, 0);
        stack.Children.Add(status);
        bool high = SystemParameters.HighContrast;
        title.Foreground = high ? SystemColors.WindowTextBrush : DesktopUi.Brush("#F8F2DE");
        status.Foreground = high ? SystemColors.WindowTextBrush : DesktopUi.Brush("#E3EBD4");
        Content = new Border
        {
            CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Child = stack,
            Background = high ? SystemColors.WindowBrush : DesktopUi.Brush("#F027372D"),
            BorderBrush = high ? SystemColors.WindowTextBrush : DesktopUi.Brush("#A0B591"),
            BorderThickness = new Thickness(1)
        };
        // O identificador nativo só existe após SourceInitialized. A transparência do WPF
        // sozinha não garante que o clique chegue à janela da partida.
        SourceInitialized += (_, _) => Native.MakePassiveOverlay(new WindowInteropHelper(this).Handle);
    }

    /// <summary>Calcula a posição do HUD em relação ao jogo antes de exibir a leitura do andar.</summary>
    internal void Present(nint game, int floor, bool winter, MineSettings? settings, bool exact = false,
        bool stopping = false, string shortcut = "Ctrl esquerdo + Shift + M")
    {
        var origin = new Native.Point();
        if (!Native.GetClientRect(game, out var client) || !Native.ClientToScreen(game, ref origin))
        {
            Hide();
            return;
        }
        var monitor = Native.TryGetMonitorBounds(game, out var screen) ? screen : new Native.Rect
        {
            Left = origin.X, Top = origin.Y, Right = origin.X + client.Right, Bottom = origin.Y + client.Bottom
        };
        // Posicione o HUD na interseção entre a área cliente e o monitor. Converta as margens
        // para pixels físicos antes de compará-las com os retângulos devolvidos pelo Windows.
        uint dpi = Native.GetDpiForWindow(game);
        double scale = (dpi == 0 ? 96 : dpi) / 96.0;
        int margin = (int)Math.Round(12 * scale);
        int x = Math.Max(origin.X, monitor.Left) + margin;
        int y = Math.Max(origin.Y, monitor.Top) + margin;
        int width = Math.Min((int)Math.Round(270 * scale), Math.Min(origin.X + client.Right, monitor.Right) - x - margin);
        int height = (int)Math.Round((winter || exact ? 82 : 66) * scale);
        // Se o espaço visível for pequeno, esconda a leitura para não deixar uma legenda cortada.
        if (width < 176 * scale || y + height > Math.Min(origin.Y + client.Bottom, monitor.Bottom))
        {
            Hide();
            return;
        }
        if (contents != (floor, winter, settings, exact, stopping, shortcut))
        {
            title.Text = $"{(winter ? "Mina de inverno" : "Mina da cachoeira")} · Andar {floor}";
            status.Text = !winter ? (exact ? (stopping ? "Sorteio normal ao sair do andar\n" : "Modo exato ativo\n") : "") +
                $"Minimapa · {shortcut}" :
                (settings is null ? "Minérios extras desligados nesta visita" :
                $"{(floor >= settings.First && floor <= settings.Last ? "Ativo neste andar" : "Inativo neste andar")} · Faixa {settings.First}–{settings.Last}") +
                $"\nMinimapa · {shortcut}";
            contents = (floor, winter, settings, exact, stopping, shortcut);
        }
        var next = (x, y, width, height);
        if (bounds == next && IsVisible)
            return;
        nint handle = new WindowInteropHelper(this).EnsureHandle();
        // O valor 0x0010 (SWP_NOACTIVATE) preserva o foco do jogo ao mover o HUD.
        if (!Native.SetWindowPos(handle, -1, x, y, width, height, 0x0010))
        {
            Hide();
            return;
        }
        bounds = next;
        if (!IsVisible)
        {
            Show();
            _ = Native.SetWindowPos(handle, -1, x, y, width, height, 0x0010);
        }
    }
}
