namespace Refarmed.Tools;

/// <summary>Retângulo em unidades lógicas do painel, sem as margens internas do cartão.</summary>
public readonly record struct BoardRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool Intersects(BoardRect other) =>
        X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;
    public bool Contains(double x, double y) => x >= X && x < Right && y >= Y && y < Bottom;
}

/// <summary>Um lugar no painel contém um cartão ou um conjunto de abas, com uma única aba ativa.</summary>
public sealed record BoardSlot(string Id, string[] Members, BoardRect Bounds, bool Adjusted, bool Pinned);

/// <summary>
/// Cálculo comum à prévia e ao host WPF. Só o resultado se adapta ao monitor. O layout persistido
/// continua expresso em proporções do espaço livre, mesmo após uma mudança temporária de DPI.
/// </summary>
public sealed record BoardArrangement(int Width, int Height, IReadOnlyList<BoardSlot> Slots)
{
    public const int TabHeight = 38;

    public static BoardArrangement Fit(BoardLayout layout, int width, int height,
        IEnumerable<string>? available = null, string? moving = null)
    {
        width = Math.Clamp(width, 1, 32768);
        height = Math.Clamp(height, 1, 32768);
        var units = layout.Units(available ?? BoardLayout.Ids);
        var slots = new List<BoardSlot>();
        var heights = new Dictionary<string, int>();
        string? flexible = null;
        foreach (var unit in units)
        {
            int? request = layout.Get(unit.Id).Height;
            if (request == null && unit.Members.Contains(VisualLayout.Tool)) flexible = unit.Id;
            heights[unit.Id] = Math.Max(MinHeight(unit), Scale(request ?? 0, height));
        }

        if (flexible != null) heights[flexible] += Math.Max(0, height - heights.Values.Sum());
        int top = 0;
        var grid = new Dictionary<string, BoardRect>();
        foreach (var unit in units)
        {
            var cell = new BoardRect(0, top, width, heights[unit.Id]);
            grid.Add(unit.Id, cell);
            top = cell.Bottom;
            if (layout.Free != true)
                slots.Add(new(unit.Id, unit.Members, cell, false, unit.Pinned));
        }

        if (layout.Free == true)
        {
            // As posições protegidas são reservadas antes de qualquer encaixe. O cartão
            // arrastado é o último a procurar uma vaga, sem expulsar o alvo da colisão.
            foreach (var unit in units.OrderByDescending(u => u.Pinned)
                         .ThenBy(u => u.Members.Contains(moving))
                         .ThenByDescending(u => layout.Get(u.Id) is { X: not null } or { Y: not null }))
            {
                var block = layout.Get(unit.Id);
                var initial = grid[unit.Id];
                int minWidth = Math.Min(width, unit.Members.Max(MinWidth));
                int minHeight = MinHeight(unit);
                int w = Math.Clamp(Scale(block.Width ?? 1000, width), minWidth, width);
                int h = Math.Clamp(initial.Height, minHeight, Math.Max(height, minHeight));
                int x = Scale(block.X ?? 0, width);
                int y = block.Y.HasValue ? Scale(block.Y.Value, height) : initial.Y;
                var request = new BoardRect(x, y, w, h);
                var fitted = Nearest(request, width, height, slots)
                    ?? Nearest(new(x, y, minWidth, minHeight), width, height, slots)
                    ?? new BoardRect(Math.Min(x, width - w), slots.Count == 0 ? 0 : slots.Max(s => s.Bounds.Bottom), w, h);
                slots.Add(new(unit.Id, unit.Members, fitted, fitted != request, unit.Pinned));
            }
            slots.Sort((a, b) => a.Bounds.Y != b.Bounds.Y
                ? a.Bounds.Y.CompareTo(b.Bounds.Y) : a.Bounds.X.CompareTo(b.Bounds.X));
        }
        int extent = Math.Max(height, slots.Count == 0 ? 0 : slots.Max(slot => slot.Bounds.Bottom));
        return new BoardArrangement(width, extent, slots);
    }

    private static int Scale(int ratio, int length) => (int)Math.Round(Math.Clamp(ratio, 0, 1000) * length / 1000d);

    private static int MinWidth(string member) => member switch
    {
        VisualLayout.Tool => 370,
        "Status" => 390,
        "Jornada" => 410,
        "Aldeões" => 385,
        _ => 275
    };

    private static int MinHeight(BoardUnit unit) => unit.Members.Max(member => member switch
    {
        VisualLayout.Tool => 340,
        "Status" => 76,
        "Jornada" => 62,
        "Aldeões" => 76,
        "Favoritos" => 148,
        BoardLayout.Mine => 172,
        _ => 80
    }) + (unit.Members.Length > 1 ? TabHeight : 0);

    /// <summary>
    /// A vaga livre mais próxima fica na posição pedida ou toca a borda de um obstáculo.
    /// No máximo sete cartões tornam viável examinar só essas bordas em vez de varrer pixels.
    /// </summary>
    private static BoardRect? Nearest(BoardRect request, int width, int height, List<BoardSlot> occupied)
    {
        if (request.Height > height || request.Width > width) return null;
        int maxX = width - request.Width, maxY = height - request.Height;
        var xs = new SortedSet<int> { 0, maxX, Math.Clamp(request.X, 0, maxX) };
        var ys = new SortedSet<int> { 0, maxY, Math.Clamp(request.Y, 0, maxY) };
        foreach (var obstacle in occupied)
        {
            xs.Add(obstacle.Bounds.X - request.Width);
            xs.Add(obstacle.Bounds.Right);
            ys.Add(obstacle.Bounds.Y - request.Height);
            ys.Add(obstacle.Bounds.Bottom);
        }
        BoardRect? best = null;
        long distance = long.MaxValue;
        foreach (int y in ys)
        foreach (int x in xs)
        {
            if (x < 0 || x > maxX || y < 0 || y > maxY) continue;
            var candidate = request with { X = x, Y = y };
            long dx = x - request.X, dy = y - request.Y;
            long delta = dx * dx + dy * dy;
            if (delta >= distance || occupied.Any(slot => slot.Bounds.Intersects(candidate))) continue;
            best = candidate;
            distance = delta;
            if (delta == 0) return candidate;
        }
        return best;
    }
}
