using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Estado observado na grade informativa. Uma posição escavável indica uma oportunidade, sem prever
/// o prêmio.</summary>
public enum MineTile { Unknown, Barren, TryDigging, Dug, Downstairs, Upstairs }

/// <summary>Retrato do andar em ordem de linha. A posição do jogador pode ficar ausente durante
/// deslocamentos.</summary>
public sealed record MineMapSnapshot(int Floor, int? PlayerCell, MineTile[] Tiles);

/// <summary>Interpreta a geometria e os registros de escavação das duas minas no formato usado pelo
/// minimapa.</summary>
public static class MineMap
{
    public const int Size = 10;
    public const int CellCount = Size * Size;
    public const int StateAddress = SceneCheats.MineFloor;
    public const int StateSize = 0x404;
    public const int GeometryAddress = 0x9E5F8;
    private const int QuadRowStride = 45 * sizeof(uint);
    public const int GeometrySize = (Size - 1) * QuadRowStride + Size * sizeof(uint);
    private const int GridOffset = 22;
    private const int CellWorldSize = 400;
    private const int WorldOrigin = 2000;

    /// <summary>Lê a referência geométrica da célula respeitando o passo original entre as linhas do
    /// cenário.</summary>
    public static uint QuadPointer(ReadOnlySpan<byte> geometry, int cell) => BinaryPrimitives.ReadUInt32LittleEndian(
        geometry[(cell / Size * QuadRowStride + cell % Size * sizeof(uint))..]);

    /// <summary>Valida andar, escada de entrada e geometria antes de expor a grade. Dados de transição podem
    /// resultar em leitura ausente.</summary>
    public static MineMapSnapshot? Decode(int floor, ReadOnlySpan<byte> state, ReadOnlySpan<bool?> diggable, int x, int z)
    {
        if (floor is < 1 or > Size || state.Length != StateSize || diggable.Length != CellCount ||
            BinaryPrimitives.ReadUInt16LittleEndian(state) != floor - 1 ||
            (BinaryPrimitives.ReadUInt32LittleEndian(state[0x400..]) & 0xE000) != 0)
            return null;

        int layer = floor - 1;
        int previousColumn = BinaryPrimitives.ReadInt16LittleEndian(state[4..]);
        int previousRow = BinaryPrimitives.ReadInt16LittleEndian(state[6..]);
        int previousExit = -1;
        // A saída gravada no andar anterior determina a entrada e a área bloqueada no andar atual.
        if (layer > 0)
        {
            if (previousColumn is < 0 or >= Size || previousRow is < 0 or >= Size ||
                state[GridOffset + (layer - 1) * CellCount + previousColumn * Size + previousRow] != 2)
                return null;
            previousExit = previousRow * Size + previousColumn;
        }

        var tiles = new MineTile[CellCount];
        int downstairs = 0;
        for (int row = 0; row < Size; row++)
        for (int column = 0; column < Size; column++)
        {
            int cell = row * Size + column;
            // The game stores each column contiguously. The display uses rows.
            byte recorded = state[GridOffset + layer * CellCount + column * Size + row];
            if (recorded > 2 || (recorded == 2 && ++downstairs > 1))
                return null;
            bool barren = row is 0 or Size - 1 || column is 0 or Size - 1 ||
                (layer > 0 && Math.Abs(column - previousColumn) <= 2 && Math.Abs(row - previousRow) <= 2);
            tiles[cell] = recorded switch
            {
                2 => MineTile.Downstairs,
                _ when cell == previousExit => MineTile.Upstairs,
                1 => MineTile.Dug,
                _ when barren || diggable[cell] == false => MineTile.Barren,
                _ when diggable[cell] == true => MineTile.TryDigging,
                _ => MineTile.Unknown
            };
        }
        int? player = x is >= -WorldOrigin and < WorldOrigin && z is > -WorldOrigin and <= WorldOrigin
            ? (WorldOrigin - z) / CellWorldSize * Size + (x + WorldOrigin) / CellWorldSize : null;
        return new(floor, player, tiles);
    }
}
