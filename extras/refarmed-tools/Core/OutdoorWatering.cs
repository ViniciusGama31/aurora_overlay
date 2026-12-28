using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Identifica canteiros externos secos e prepara somente as mudanças de solo necessárias para a
/// rega.</summary>
public static class OutdoorWatering
{
    // ReFarmed runtime/sprites.c: outdoor field used by Harvest Sprites.
    public const int FieldAddress = 0x71DFC;
    public const int TileCount = 25 * 45;
    public const int TileSize = 8;
    public const int FieldSize = TileCount * TileSize;
    private const int GroundOffset = 2;
    private const ushort DryTilledSoil = 0x168;
    private const ushort WetTilledSoil = 0x169;
    private const ushort DrySownSoil = 0x16A;
    private const ushort WetSownSoil = 0x16B;

    // GF_FARM field.c, field_gate_open and the daily tick. Germination changes
    // the soil back to tilled, even though the plant still occupies the cell.
    // farm_tables.c, crop_table: avoid watering mature post-germination plants.
    /// <summary>Calcula o solo úmido correspondente. Zero significa que o quadrado atual deve permanecer
    /// intacto.</summary>
    internal static ushort WateredGround(ushort item, ushort ground, byte stage)
    {
        if (item is not (>= 0x22 and <= 0x36 or 0x178 or 0x179) || stage > 4 ||
            item == 0x36 && stage != 0) return 0;
        // A mature crop may still have sown soil (e.g. turnip, stage 2).
        int grown = item switch
        {
            0x22 or 0x23 or 0x2D or 0x2E or 0x2F => 2,
            0x24 or 0x25 or 0x26 or 0x29 or 0x2A or 0x2C or 0x31 or 0x32 => 3,
            _ => 4
        };
        if (stage >= grown) return 0;
        if (ground == DrySownSoil) return WetSownSoil;
        return ground == DryTilledSoil && stage > 0 ? WetTilledSoil : (ushort)0;
    }

    public static bool InOutdoorFarm(Func<int, int, uint> read) => read(0xA0466, 2) == 1;

    /// <summary>Constrói o lote de rega a partir de uma leitura completa, preservando item e estágio de
    /// crescimento de cada célula.</summary>
    public static IReadOnlyList<GameWrite> Plan(ReadOnlySpan<byte> field)
    {
        if (field.Length != FieldSize)
            throw new ArgumentException("A leitura dos canteiros está incompleta.", nameof(field));

        var writes = new List<GameWrite>();
        for (int start = 0; start < FieldSize; start += TileSize)
        {
            ushort ground = BinaryPrimitives.ReadUInt16LittleEndian(field[(start + GroundOffset)..]);
            ushort item = BinaryPrimitives.ReadUInt16LittleEndian(field[start..]);
            ushort watered = WateredGround(item, ground, field[start + 4]);
            if (watered != 0)
                writes.Add(new(FieldAddress + start + GroundOffset, [(byte)(watered & 0xFF), (byte)(watered >> 8)]));
        }
        return writes;
    }
}
