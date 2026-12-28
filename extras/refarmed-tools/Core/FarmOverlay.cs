using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Combina umidade do solo e situação do cultivo na mesma célula do mapa.</summary>
[Flags]
public enum FarmTile : byte { Empty = 0, Dry = 1, Watered = 2, Ready = 4, Growing = 8 }

/// <summary>Grade externa em ordem de linha e totais usados tanto pelo painel quanto pela rotina
/// diária.</summary>
public sealed record FarmOverlay(FarmTile[] Tiles, int ToWater, int ToHarvest)
{
    public const int Columns = 45;
    public const int Rows = 25;
    public const int ItemCount = 378;
    public const int ItemSize = 40;
    public const int GrowthCount = 22;
    public const int GrowthSize = 16;

    /// <summary>Interpreta o terreno cruzando as tabelas de itens e fases de crescimento da mesma
    /// leitura.</summary>
    // GF_FARM_026: harvestable item flag, signed growth-table index, final stage.
    public static FarmOverlay Decode(ReadOnlySpan<byte> field, ReadOnlySpan<byte> items, ReadOnlySpan<byte> growth,
        bool winter)
    {
        if (field.Length != OutdoorWatering.FieldSize || items.Length != ItemCount * ItemSize ||
            growth.Length != GrowthCount * GrowthSize)
            throw new ArgumentException("Dados de plantação incompletos.");
        var tiles = new FarmTile[OutdoorWatering.TileCount];
        int dry = 0, ripe = 0;
        for (int index = 0; index < tiles.Length; index++)
        {
            var tile = field[(index * OutdoorWatering.TileSize)..];
            ushort item = BinaryPrimitives.ReadUInt16LittleEndian(tile);
            ushort soil = BinaryPrimitives.ReadUInt16LittleEndian(tile[2..]);
            if (item is not (>= 0x22 and <= 0x36 or 0x178 or 0x179))
                continue;
            var data = items[(item * ItemSize)..];
            // O índice é assinado. O valor negativo de um item sem ciclo agrícola não pode indexar a tabela.
            int growthIndex = (sbyte)data[3];
            bool harvestable = item is not (0x36 or >= 49 and < 54) &&
                (BinaryPrimitives.ReadUInt16LittleEndian(data) & 0x40) != 0 && growthIndex is >= 0 and < GrowthCount;
            bool ready = harvestable && tile[4] ==
                BinaryPrimitives.ReadUInt16LittleEndian(growth[(growthIndex * GrowthSize + 2)..]);
            // Compartilhar a regra de solo com a ação de rega mantém o contador alinhado aos canteiros
            // elegíveis.
            bool needsWater = !winter && !ready && OutdoorWatering.WateredGround(item, soil, tile[4]) != 0;
            bool watered = soil is 0x169 or 0x16B;
            dry += needsWater ? 1 : 0;
            ripe += ready ? 1 : 0;
            tiles[index] = (needsWater ? FarmTile.Dry : FarmTile.Empty) |
                (watered ? FarmTile.Watered : FarmTile.Empty) |
                (ready ? FarmTile.Ready : FarmTile.Growing);
        }
        return new(tiles, dry, ripe);
    }
}
