using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Minimapa passivo do modo clássico. A grade informativa continua disponível sem sorteio exato.
/// </summary>
internal sealed class MineMapWindow : Window
{
    private readonly TextBlock title = new() { FontSize = 15, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock legend = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly Border[] cells = new Border[MineMap.CellCount];
    private readonly Brush foreground;
    private readonly Brush[] tileColors;
    private readonly Brush[] lootColors;
    private readonly Brush playerBorder;
    private (int X, int Y, int Width, int Height)? bounds;
    private MineMapSnapshot? displayed;
    private MineExactLayout? displayedExact;
    private bool displayedStopping;

    /// <summary>Cria uma grade passiva com células reutilizáveis para atualizar só os marcadores alterados.</summary>
    internal MineMapWindow()
    {
        Title = "Minimapa da mina";
        WindowStyle = WindowStyle.None;
        WindowStartupLocation = WindowStartupLocation.Manual;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        ResizeMode = ResizeMode.NoResize;

        bool highContrast = SystemParameters.HighContrast;
        foreground = highContrast ? SystemColors.WindowTextBrush : DesktopUi.Brush("#F7F2DE");
        playerBorder = highContrast ? SystemColors.HighlightBrush : DesktopUi.Brush("#FFE2A0");
        // Estas paletas usam os índices de MineTile e dos resultados do sorteio.
        // Os símbolos e as descrições continuam legíveis mesmo sem diferenciação por cor.
        tileColors = highContrast ? Enumerable.Repeat(SystemColors.WindowBrush, 6).ToArray() :
            [DesktopUi.Brush("#333B38"), DesktopUi.Brush("#454B45"), DesktopUi.Brush("#365A43"),
             DesktopUi.Brush("#594A3E"), DesktopUi.Brush("#365C67"), DesktopUi.Brush("#4A5171")];
        lootColors = highContrast ? Enumerable.Repeat(SystemColors.WindowBrush, MineExactLayout.LootSlotCount).ToArray() :
            [DesktopUi.Brush("#454B45"), DesktopUi.Brush("#3E6339"), DesktopUi.Brush("#68645E"),
             DesktopUi.Brush("#774934"), DesktopUi.Brush("#4D5D6C"), DesktopUi.Brush("#745824"),
             DesktopUi.Brush("#395D77"), DesktopUi.Brush("#773D52")];

        title.Foreground = foreground;
        title.Margin = new Thickness(0, 0, 0, 7);
        legend.Foreground = foreground;
        legend.Margin = new Thickness(0, 7, 0, 0);

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(15) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        for (int i = 0; i < MineMap.Size; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            AddGridLabel(grid, 0, i + 1, ((char)('A' + i)).ToString());
            AddGridLabel(grid, i + 1, 0, (i + 1).ToString());
        }
        for (int i = 0; i < cells.Length; i++)
        {
            var label = new TextBlock
            {
                FontSize = 13, Foreground = foreground, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var cell = new Border { Margin = new Thickness(1), CornerRadius = new CornerRadius(2), Child = label };
            // A primeira linha e a primeira coluna são os eixos. O vetor do jogo começa em zero.
            Grid.SetRow(cell, i / MineMap.Size + 1);
            Grid.SetColumn(cell, i % MineMap.Size + 1);
            cells[i] = cell;
            grid.Children.Add(cell);
        }
        DockPanel.SetDock(title, Dock.Top);
        DockPanel.SetDock(legend, Dock.Bottom);
        var layout = new DockPanel();
        layout.Children.Add(title);
        layout.Children.Add(legend);
        layout.Children.Add(grid);
        Content = new Border
        {
            Padding = new Thickness(10), CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            BorderBrush = highContrast ? SystemColors.WindowTextBrush : DesktopUi.Brush("#A0B591"),
            Background = highContrast ? SystemColors.WindowBrush : DesktopUi.Brush("#F227372D"),
            Child = layout
        };
        SourceInitialized += (_, _) => Native.MakePassiveOverlay(new WindowInteropHelper(this).Handle);
    }

    /// <summary>Apresenta o minimapa quando o espaço visível da janela permite ler a grade.</summary>
    internal void Present(nint game, MineMapSnapshot map, MineExactLayout? exact = null, bool stopping = false)
    {
        // Durante a troca de andar a leitura do terreno pode chegar antes da nova grade.
        // Até que os andares coincidam, exiba apenas o terreno.
        if (exact?.Floor != map.Floor)
            exact = null;
        var origin = new Native.Point();
        if (!Native.GetClientRect(game, out var client) || !Native.ClientToScreen(game, ref origin))
        {
            Hide();
            return;
        }
        if (!Native.TryGetMonitorBounds(game, out var screen))
            screen = new Native.Rect { Left = origin.X, Top = origin.Y, Right = origin.X + client.Right, Bottom = origin.Y + client.Bottom };

        uint dpi = Native.GetDpiForWindow(game);
        double scale = (dpi == 0 ? 96 : dpi) / 96.0;
        int margin = (int)Math.Round(12 * scale);
        int x = Math.Max(origin.X, screen.Left) + margin;
        int availableWidth = Math.Min(origin.X + client.Right, screen.Right) - x - margin;
        int width = Math.Min((int)Math.Round((exact is null ? 260 : 288) * scale), availableWidth);
        int height = (int)Math.Round((exact is null ? 310 : (stopping ? 360 : 339) + (exact.Winter ? 19 : 0)) * scale);
        int y = Math.Min(origin.Y + client.Bottom, screen.Bottom) - margin - height;
        if (width < 240 * scale || y < Math.Max(origin.Y, screen.Top) + margin)
        {
            Hide();
            return;
        }

        RenderMap(map, exact, stopping);
        var next = (x, y, width, height);
        if (bounds == next && IsVisible)
            return;
        nint handle = new WindowInteropHelper(this).EnsureHandle();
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

    /// <summary>Identifica uma coluna por letra ou uma linha por número na borda da grade.</summary>
    private void AddGridLabel(Grid grid, int row, int column, string text)
    {
        var label = new TextBlock
        {
            Text = text, Foreground = foreground, FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetRow(label, row);
        Grid.SetColumn(label, column);
        grid.Children.Add(label);
    }

    /// <summary>
    /// Combina terreno, posição do jogador e achados confirmados numa grade com legenda específica da mina.
    /// </summary>
    private void RenderMap(MineMapSnapshot map, MineExactLayout? exact, bool stopping)
    {
        bool winter = exact?.Winter == true;
        bool changedMine = displayedExact?.Winter != exact?.Winter;
        if (displayed?.Floor != map.Floor || changedMine || displayedStopping != stopping)
        {
            title.Text = $"{(exact is null ? "Minimapa" : "Mapa exato")} · Andar {map.Floor}";
            legend.Text = exact is null ? "· Tentar   – Sem achado   × Cavado\n↑ Subir   ↓ Descer   □ Você   ? Incerto" :
                (winter ? "$ Dinheiro   P Pedra   My Mystrile\nOr Oricalco   Ad Adamantita   PB Power Berry\n★ Achado especial" :
                "$ Dinheiro   P Pedra   Cu Cobre   Ag Prata\nAu Ouro   My Mystrile   PB Power Berry") +
                "\n– Vazio   × Cavado   ↑ Subir   ↓ Descer   □ Você" +
                (stopping ? "\nSorteio normal ao sair deste andar." : "");
        }
        for (int i = 0; i < cells.Length; i++)
        {
            bool player = i == map.PlayerCell;
            var loot = LootAt(exact, i);
            // Ao andar, a posição antiga também precisa perder a borda. Mudar de mina invalida
            // todos os símbolos, pois os mesmos índices podem indicar outros materiais.
            if (!changedMine && displayed is not null && displayed.Tiles[i] == map.Tiles[i] && (i == displayed.PlayerCell) == player &&
                LootAt(displayedExact, i) == loot)
                continue;
            var tile = map.Tiles[i];
            var (symbol, name, fill) = Marker(tile, loot, winter);
            var cell = cells[i];
            cell.Background = fill;
            cell.BorderBrush = playerBorder;
            cell.BorderThickness = new Thickness(player ? 2 : 0);
            ((TextBlock)cell.Child).Text = symbol;
            AutomationProperties.SetName(cell, $"{(char)('A' + i % MineMap.Size)}{i / MineMap.Size + 1}. {name}{(player ? ". Você está aqui." : ".")}");
        }
        displayed = map;
        displayedExact = exact;
        displayedStopping = stopping;
    }

    /// <summary>Representa uma célula sem grade confirmada pelo estado original do jogo.</summary>
    private static MineExactCell LootAt(MineExactLayout? exact, int cell) =>
        exact is null ? MineExactCell.Unchanged : exact.Tiles[cell];

    /// <summary>
    /// Seleciona símbolo, descrição e cor sem expor uma previsão de item para posições desconhecidas.
    /// </summary>
    private (string Symbol, string Name, Brush Fill) Marker(MineTile tile, MineExactCell loot, bool winter)
    {
        // A previsão só se aplica ao chão ainda disponível. O terreno lido prevalece
        // ao revelar uma escada ou depois que a célula foi cavada.
        if (tile == MineTile.TryDigging)
        {
            if (loot == MineExactCell.Downstairs)
                return ("↓", "Escada para descer", tileColors[(int)MineTile.Downstairs]);
            if (loot < (MineExactCell)MineExactLayout.LootSlotCount)
            {
                // Na mina de inverno os códigos representam outra tabela de achados.
                var (symbol, name) = winter ? ((int)loot switch
                {
                    1 => ("P", "Pedra"),
                    2 => ("$", "Saco de dinheiro"),
                    3 => ("My", "Mystrile"),
                    4 => ("Or", "Oricalco"),
                    5 => ("Ad", "Adamantita"),
                    6 => ("PB", "Power Berry"),
                    7 => ("★", "Achado especial"),
                    _ => ("–", "Sem achado")
                }) : loot switch
                {
                    MineExactCell.Money => ("$", "Saco de dinheiro"),
                    MineExactCell.JunkOre => ("P", "Pedra"),
                    MineExactCell.Copper => ("Cu", "Cobre"),
                    MineExactCell.Silver => ("Ag", "Prata"),
                    MineExactCell.Gold => ("Au", "Ouro"),
                    MineExactCell.Mystrile => ("My", "Mystrile"),
                    MineExactCell.PowerBerry => ("PB", "Power Berry"),
                    _ => ("–", "Sem achado")
                };
                return (symbol, name, lootColors[(int)loot]);
            }
        }
        var (baseSymbol, baseName) = tile switch
        {
            MineTile.Barren => ("–", "Sem achado"),
            MineTile.TryDigging => ("·", "Pode cavar"),
            MineTile.Dug => ("×", "Já cavado"),
            MineTile.Downstairs => ("↓", "Escada para descer"),
            MineTile.Upstairs => ("↑", "Escada para subir"),
            _ => ("?", "Solo incerto")
        };
        return (baseSymbol, baseName, tileColors[(int)tile]);
    }
}
