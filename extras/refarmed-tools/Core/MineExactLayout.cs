namespace Refarmed.Tools;

/// <summary>Códigos do mapa exato. A sequência de prêmios muda entre as minas e os códigos reservados
/// distinguem escada e terreno intocado.</summary>
public enum MineExactCell : byte
{
    /// <summary>Ausência de prêmio em uma célula sorteada.</summary>
    Empty = 0,
    /// <summary>Dinheiro na cachoeira ou pedra no inverno.</summary>
    Money = 1,
    /// <summary>Pedra na cachoeira ou dinheiro no inverno.</summary>
    JunkOre = 2,
    /// <summary>Cobre na cachoeira ou mystrile no inverno.</summary>
    Copper = 3,
    /// <summary>Prata na cachoeira ou oricalco no inverno.</summary>
    Silver = 4,
    /// <summary>Ouro na cachoeira ou adamantita no inverno.</summary>
    Gold = 5,
    /// <summary>Mystrile na cachoeira ou Power Berry no inverno.</summary>
    Mystrile = 6,
    /// <summary>Power Berry na cachoeira ou achado especial no inverno.</summary>
    PowerBerry = 7,
    /// <summary>Posição exclusiva da descida. O último andar não tem essa célula.</summary>
    Downstairs = 254,
    /// <summary>Posição sem intervenção da grade, inclusive as bordas e a escada de
    /// entrada.</summary>
    Unchanged = 255
}

/// <summary>Grade de uma única visita a um andar, indexada por posição para que a ordem das escavações não
/// altere o achado.</summary>
public sealed class MineExactLayout
{
    /// <summary>Quantidade de pesos por andar. Os códigos de escada e terreno preservado ficam
    /// fora do sorteio.</summary>
    public const int LootSlotCount = 8;
    private readonly MineExactCell[] tiles;

    /// <summary>Associa uma grade já validada ao andar e à mina. Os métodos de criação fornecem um
    /// vetor próprio para evitar mudanças posteriores.</summary>
    private MineExactLayout(int floor, MineExactCell[] tiles, bool winter)
    {
        Floor = floor;
        this.tiles = tiles;
        Winter = winter;
    }

    /// <summary>Andar de 1 a 10 desta grade, sem o deslocamento de índice usado no estado da
    /// mina.</summary>
    public int Floor { get; }
    /// <summary>Seleciona a tabela de interpretação dos prêmios da mina de inverno.</summary>
    public bool Winter { get; }
    /// <summary>Códigos em ordem de linha, na mesma indexação de <see
    /// cref="MineMapSnapshot"/>.</summary>
    public ReadOnlySpan<MineExactCell> Tiles => tiles;

    /// <summary>Reconstrói somente uma grade confirmada pela sessão e compatível com os limites de escadas e
    /// itens únicos.</summary>
    public static MineExactLayout? ReadCommitted(int floor, ReadOnlySpan<byte> cells, bool winter = false)
    {
        if (floor is < 1 or > MineMap.Size || cells.Length != MineMap.CellCount)
            return null;

        var result = new MineExactCell[MineMap.CellCount];
        // Verifique a grade recebida independentemente da geração local. Uma inconsistência invalida
        // o andar inteiro.
        int stairs = 0, berries = 0, specials = 0;
        for (int index = 0; index < result.Length; index++)
        {
            var cell = (MineExactCell)cells[index];
            if (cell != MineExactCell.Unchanged && (IsEdge(index) ||
                (cell > MineExactCell.PowerBerry && cell != MineExactCell.Downstairs)))
                return null;
            if (cell == MineExactCell.Downstairs)
                stairs++;
            if (cell == (winter ? MineExactCell.Mystrile : MineExactCell.PowerBerry))
                berries++;
            if (winter && cell == MineExactCell.PowerBerry)
                specials++;
            result[index] = cell;
        }
        return stairs == (floor == MineMap.Size ? 0 : 1) && berries <= 1 && specials <= 1 ? new(floor, result, winter) : null;
    }

    /// <summary>Usa os pesos do andar para gerar a grade opcional a partir de uma semente. Rejeita andares já
    /// escavados e leituras parciais.</summary>
    public static MineExactLayout? Generate(MineMapSnapshot floor, ReadOnlySpan<ushort> weights, uint seed,
        bool powerBerryAlreadyRolled, bool winter = false, bool specialAlreadyRolled = false)
    {
        if (floor.Floor is < 1 or > MineMap.Size || floor.Tiles is not { Length: MineMap.CellCount } ||
            weights.Length != LootSlotCount)
            return null;
        int sum = 0;
        foreach (ushort weight in weights)
            sum += weight;
        if (sum != 100)
            return null;

        Span<int> eligible = stackalloc int[MineMap.CellCount];
        int eligibleCount = 0;
        int upstairs = -1;
        for (int index = 0; index < floor.Tiles.Length; index++)
        {
            switch (floor.Tiles[index])
            {
                case MineTile.Barren:
                    break;
                case MineTile.Upstairs when floor.Floor > 1 && upstairs < 0 && !IsEdge(index):
                    upstairs = index;
                    break;
                case MineTile.TryDigging when !IsEdge(index):
                    eligible[eligibleCount++] = index;
                    break;
                default:
                    return null;
            }
        }
        if (eligibleCount == 0 || (floor.Floor > 1 && upstairs < 0))
            return null;
        eligible = eligible[..eligibleCount];
        // Uma posição elegível junto à escada de entrada contradiz a zona de exclusão do cenário.
        if (upstairs >= 0)
        {
            foreach (int cell in eligible)
                if (Math.Abs(cell % MineMap.Size - upstairs % MineMap.Size) <= 2 &&
                    Math.Abs(cell / MineMap.Size - upstairs / MineMap.Size) <= 2)
                    return null;
        }

        // O padrão conserva a célula original. Apenas as posições escaváveis entram no sorteio de
        // escada e itens.
        var result = new MineExactCell[MineMap.CellCount];
        Array.Fill(result, MineExactCell.Unchanged);
        uint state = seed ^ (uint)floor.Floor;
        int downstairs = floor.Floor < MineMap.Size ? eligible[Next(ref state, eligibleCount)] : -1;
        Span<int> berryCells = stackalloc int[MineMap.CellCount];
        Span<int> specialCells = stackalloc int[MineMap.CellCount];
        int berryCount = 0, specialCount = 0;
        // O índice da fruta é 6 no inverno e 7 na cachoeira. O índice 7 do inverno corresponde ao achado
        // especial.
        var berrySlot = winter ? MineExactCell.Mystrile : MineExactCell.PowerBerry;
        foreach (int cell in eligible)
        {
            if (cell == downstairs)
            {
                result[cell] = MineExactCell.Downstairs;
                continue;
            }
            var loot = ChooseLoot(weights, Next(ref state, 100));
            if (loot == berrySlot)
            {
                if (!powerBerryAlreadyRolled)
                    berryCells[berryCount++] = cell;
                loot = MineExactCell.Empty;
            }
            else if (winter && loot == MineExactCell.PowerBerry)
            {
                if (!specialAlreadyRolled)
                    specialCells[specialCount++] = cell;
                loot = MineExactCell.Empty;
            }
            result[cell] = loot;
        }
        // Entre os sorteios elegíveis para cada achado único, selecione uma só posição sem favorecer a
        // primeira da grade.
        if (berryCount > 0)
            result[berryCells[Next(ref state, berryCount)]] = berrySlot;
        if (specialCount > 0)
            result[specialCells[Next(ref state, specialCount)]] = MineExactCell.PowerBerry;
        return new(floor.Floor, result, winter);
    }

    /// <summary>Identifica a borda externa da grade, que deve conservar <see
    /// cref="MineExactCell.Unchanged"/> tanto na geração quanto na leitura da sessão.</summary>
    private static bool IsEdge(int cell) =>
        cell % MineMap.Size is 0 or MineMap.Size - 1 || cell / MineMap.Size is 0 or MineMap.Size - 1;

    /// <summary>Converte um sorteio percentual em índice pela soma acumulada dos pesos do andar.</summary>
    private static MineExactCell ChooseLoot(ReadOnlySpan<ushort> weights, int roll)
    {
        for (int slot = 0; slot < weights.Length; slot++)
        {
            if (roll < weights[slot])
                return (MineExactCell)slot;
            roll -= weights[slot];
        }
        return MineExactCell.Empty;
    }

    /// <summary>Avança o estado local da grade. Usar a mesma semente e os mesmos dados permite reproduzir um
    /// ensaio.</summary>
    private static int Next(ref uint state, int range)
    {
        // O estado avança com aritmética de 32 bits e transbordamento intencional.
        // A metade alta do produto de 64 bits coloca o resultado no intervalo de zero a range exclusivo.
        unchecked
        {
            state += 0x9E3779B9u;
            uint mixed = state;
            mixed = (mixed ^ (mixed >> 16)) * 0x21F0AAADu;
            mixed = (mixed ^ (mixed >> 15)) * 0x735A2D97u;
            mixed ^= mixed >> 15;
            return (int)(((ulong)mixed * (uint)range) >> 32);
        }
    }
}
