namespace Refarmed.Tools;

/// <summary>
/// Um campo nulo acompanha a base. Coordenadas e tamanhos são milésimos da área do painel,
/// nunca pixels do monitor. Grupo vazio separa explicitamente uma aba herdada.
/// </summary>
public sealed record BoardBlock
{
    public int? Order { get; init; }
    public int? X { get; init; }
    public int? Y { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public bool? Hidden { get; init; }
    public bool? Pinned { get; init; }
    public string? Group { get; init; }

    internal BoardBlock Overlay(BoardBlock local) => new()
    {
        Order = local.Order ?? Order,
        X = local.X ?? X,
        Y = local.Y ?? Y,
        Width = local.Width ?? Width,
        Height = local.Height ?? Height,
        Hidden = local.Hidden ?? Hidden,
        Pinned = local.Pinned ?? Pinned,
        Group = local.Group ?? Group
    };
}

/// <summary>
/// Representa tanto a organização geral quanto apenas as alterações de um local.
/// A resolução cria uma cópia e não grava adaptações temporárias de escala no perfil.
/// </summary>
public sealed record BoardLayout
{
    public const string Mine = "Mapa da mina";
    public static IReadOnlyList<string> Ids { get; } = Array.AsReadOnly<string>(
        ["Status", "Jornada", "Aldeões", "Mapa da fazenda", VisualLayout.Tool, "Favoritos", Mine]);

    public bool? Free { get; init; }
    public Dictionary<string, BoardBlock> Blocks { get; init; } = new();

    public BoardBlock Get(string id) =>
        Blocks != null && Blocks.TryGetValue(id, out var entry) && entry != null ? entry : new();

    public bool IsHidden(string id) => id != VisualLayout.Tool && (Get(id).Hidden ?? id == Mine);

    /// <summary>Importa a lista já ordenada pela 2.3 sem preencher as exceções do perfil novo.</summary>
    public static BoardLayout FromVisual(VisualLayout layout)
    {
        var result = new BoardLayout();
        int index = 0;
        foreach (var item in layout.Normalize().Groups[VisualLayout.Panels])
            result.Blocks[item.Id] = new BoardBlock { Order = Rank(index++), Hidden = item.Hidden, Pinned = item.Pinned };
        return result;
    }

    public BoardLayout Normalize() => Merge(null);

    /// <summary>Uma exceção de altura não deve congelar a posição, a ordem nem a visibilidade.</summary>
    public BoardLayout Merge(BoardLayout? local)
    {
        var result = new BoardLayout { Free = local?.Free ?? Free };
        static int? Limit(int? value, int min = 0, int max = 1000) =>
            value.HasValue ? Math.Clamp(value.Value, min, max) : null;

        foreach (string id in Ids)
        {
            var entry = Get(id);
            if (local != null) entry = entry.Overlay(local.Get(id));
            var clean = entry with
            {
                Order = Limit(entry.Order, -1_000_000, 1_000_000),
                X = Limit(entry.X), Y = Limit(entry.Y),
                Width = Limit(entry.Width, 1), Height = Limit(entry.Height, 1),
                Hidden = id == VisualLayout.Tool && entry.Hidden == true ? false : entry.Hidden,
                Group = entry.Group is "" || Ids.Contains(entry.Group) ? entry.Group : null
            };
            if (clean != new BoardBlock()) result.Blocks[id] = clean;
        }
        return result;
    }

    /// <summary>Substitui um bloco no rascunho sem invalidar o histórico de desfazer.</summary>
    public BoardLayout Set(string id, BoardBlock value)
    {
        if (!Ids.Contains(id)) return this;
        var copy = new Dictionary<string, BoardBlock>(Blocks);
        if (value == new BoardBlock()) copy.Remove(id);
        else copy[id] = value;
        return this with { Blocks = copy };
    }

    private static int Rank(int index) => (index + 1) * 10000;
    private int Rank(string id) => Get(id).Order ?? Rank(Ids.ToList().IndexOf(id));

    /// <summary>
    /// Para cada conjunto de abas, o alvo original determina a geometria. Os demais cartões
    /// guardam a própria geometria para quando o jogador os separar.
    /// </summary>
    internal List<BoardUnit> Units(IEnumerable<string> available)
    {
        return Ids.Where(id => available.Contains(id) && !IsHidden(id))
            .GroupBy(id => string.IsNullOrEmpty(Get(id).Group) ? "single/" + id : Get(id).Group!)
            .Select(group =>
            {
                string id = group.Contains(group.Key) ? group.Key : group.First();
                return new BoardUnit(id, group.OrderBy(member => member == id ? 0 : 1).ToArray(),
                    Rank(id), group.Any(member => Get(member).Pinned == true));
            }).OrderBy(group => group.Rank).ToList();
    }

    /// <summary>
    /// Uma única operação serve a alça e aos botões. Mudar só a posição do cartão
    /// preserva a herança dos vizinhos. Se esgotar os intervalos, redistribuímos as ordens.
    /// </summary>
    public BoardLayout Move(BoardLayout? inherited, string id, int destination)
    {
        var units = (inherited ?? new()).Merge(this).Units(Ids);
        int origin = units.FindIndex(item => item.Members.Contains(id));
        if (origin < 0) return this;
        destination = Math.Clamp(destination, 0, units.Count - 1);
        if (origin == destination || units.GetRange(Math.Min(origin, destination),
                Math.Abs(destination - origin) + 1).Any(item => item.Pinned)) return this;

        string anchor = units[origin].Id;
        var moving = units[origin];
        units.RemoveAt(origin);
        units.Insert(destination, moving);
        int before = destination == 0 ? -1_000_000 : units[destination - 1].Rank;
        int after = destination + 1 == units.Count ? 1_000_000 : units[destination + 1].Rank;
        if (after - before > 1)
            return Set(anchor, Get(anchor) with { Order = before + (after - before) / 2 });

        var draft = this;
        for (int i = 0; i < units.Count; i++)
            draft = draft.Set(units[i].Id, Get(units[i].Id) with { Order = Rank(i) });
        return draft;
    }

    /// <summary>Agrupa somente após uma escolha explícita. Nenhuma colisão chama este método.</summary>
    public BoardLayout Join(BoardLayout? inherited, string id, string target)
    {
        var layout = (inherited ?? new()).Merge(this);
        if (id == target || !Ids.Contains(id) || !Ids.Contains(target) || layout.IsHidden(id) ||
            layout.IsHidden(target) || layout.Get(id).Pinned == true) return this;
        string group = layout.Get(target).Group is { Length: > 0 } current ? current : target;
        if (layout.Get(id).Group == group) return this;
        // O dono de uma aba pode mudar de grupo. Dê outro identificador às abas que ficaram.
        var draft = Separate(inherited, id);
        return draft.Set(target, draft.Get(target) with { Group = group })
            .Set(id, draft.Get(id) with { Group = group });
    }

    public BoardLayout Separate(BoardLayout? inherited, string id)
    {
        var layout = (inherited ?? new()).Merge(this);
        if (layout.Get(id).Group is not { Length: > 0 } group) return this;
        var draft = Set(id, Get(id) with { Group = "" });
        string[] others = Ids.Where(item => item != id && layout.Get(item).Group == group).ToArray();
        if (others.Length == 1 || group == id)
            foreach (string other in others)
                draft = draft.Set(other, draft.Get(other) with { Group = others.Length == 1 ? "" : others[0] });
        return draft;
    }
}

internal sealed record BoardUnit(string Id, string[] Members, int Rank, bool Pinned);
