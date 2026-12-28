using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Combina umidade do solo e situação do cultivo na mesma célula do mapa.</summary>
[Flags]
public enum FarmTile : byte
{
    /// <summary>Sem indicadores de cultivo. A ocupação física ainda depende do mapa de terreno.</summary>
    Empty = 0,
    /// <summary>Canteiro elegível para a ação de rega neste momento.</summary>
    Dry = 1,
    /// <summary>Solo identificado como molhado, inclusive quando já há colheita disponível.</summary>
    Watered = 2,
    /// <summary>Cultivo colhível cujo estágio coincide com a maturidade da espécie.</summary>
    Ready = 4,
    /// <summary>Cultivo sem colheita confirmada. Pode coexistir com o indicador de umidade.</summary>
    Growing = 8
}

/// <summary>Grade externa em ordem de linha e totais usados tanto pelo painel quanto pela rotina
/// diária.</summary>
public sealed record FarmOverlay(FarmTile[] Tiles, int ToWater, int ToHarvest)
{
    /// <summary>Largura de uma linha. Um índice linear avança esse número de posições ao descer
    /// uma célula.</summary>
    public const int Columns = 45;
    /// <summary>Altura da área de plantio externa, sem a estufa.</summary>
    public const int Rows = 25;
    /// <summary>Número de registros exigidos na tabela de itens da leitura.</summary>
    public const int ItemCount = 378;
    /// <summary>Distância, em bytes, entre os registros de dois IDs consecutivos.</summary>
    public const int ItemSize = 40;
    /// <summary>Quantidade de ciclos na tabela de crescimento, indexada a partir de
    /// zero.</summary>
    public const int GrowthCount = 22;
    /// <summary>Tamanho em bytes de cada ciclo, incluindo o estágio final usado na
    /// colheita.</summary>
    public const int GrowthSize = 16;

    /// <summary>Interpreta o terreno cruzando as tabelas de itens e fases de crescimento da mesma
    /// leitura.</summary>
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
            // GF_FARM_026 combina o indicador de colheita com o último estágio da cultura. Flores e pasto
            // são tratados à parte.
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
