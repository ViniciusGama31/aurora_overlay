using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Conjunto combinável de minérios extras disponíveis para a mina de inverno.</summary>
[Flags]
public enum MineOre { Mystrile = 1, Orichalcum = 2, Adamantite = 4, All = 7 }

/// <summary>Seleção de minérios e intervalo inclusivo de andares numerados a partir de 1.</summary>
public sealed record MineSettings(MineOre Ores = MineOre.All, int First = 1, int Last = 10)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid => (int)Ores is >= 1 and <= 7 && First is >= 1 and <= 10 && Last >= First && Last <= 10;
}

/// <summary>Agrupa comandos cujo significado só é válido na cena e na fase correspondentes do jogo.</summary>
public static class SceneCheats
{
    private const int Overlay = 0xB7E20;
    private const int MineArea = 0xA0464;
    public const uint WinterMineArea = 0x37, WaterfallMineArea = 0x43;
    internal const int MineFloor = 0x12D110;
    public const int MineWeights = 0x128088;
    public const int MineTableSize = 160;
    private const int SwimState = 0xBFE34;
    private const int SwimFinishX = 0xBFE64;
    private const int SumoState = 0xBF4C0;
    private const int SumoHitSlot = 0xBD070;
    private const int SumoOpponentY = 0xBF52A;
    private static readonly ushort[] RetailWeights =
    [
        40, 30, 20, 10, 0, 0, 0, 0,
        40, 20, 20, 10, 5, 5, 0, 0,
        35, 20, 20, 15, 5, 5, 0, 0,
        25, 20, 20, 15, 10, 10, 0, 0,
        25, 15, 20, 15, 10, 10, 5, 0,
        20, 10, 20, 15, 15, 15, 5, 0,
        15, 10, 20, 20, 15, 15, 5, 0,
        10, 5, 15, 25, 20, 20, 5, 0,
        0, 0, 0, 0, 25, 25, 0, 50,
        100, 0, 10, 30, 25, 20, 10, 5
    ];

    private static readonly byte[] OriginalTable = Encode(RetailWeights);
    private static readonly Dictionary<MineSettings, byte[]> MineTables = BuildMineTables();

    /// <summary>Prepara as distribuições permitidas para cada seleção. Os andares fora do intervalo mantêm os
    /// pesos originais.</summary>
    private static Dictionary<MineSettings, byte[]> BuildMineTables()
    {
        var tables = new Dictionary<MineSettings, byte[]>();
        for (int mask = 1; mask <= 7; mask++)
        {
            var selected = Enumerable.Range(0, 3).Where(i => (mask & (1 << i)) != 0).ToArray();
            for (int first = 1; first <= 10; first++)
            for (int last = first; last <= 10; last++)
            {
                var weights = (ushort[])RetailWeights.Clone();
                for (int floor = first; floor <= last; floor++)
                {
                    int row = (floor - 1) * 8;
                    Array.Clear(weights, row, 6);
                    // The first native weight on floor 10 already consumes all 100 outcomes.
                    if (floor == 10)
                        weights[row + 6] = weights[row + 7] = 0;
                    // Divida o saldo entre os minérios escolhidos e atribua o resto ao último, mantendo a
                    // soma dos pesos.
                    int ordinary = 100 - weights[row + 6] - weights[row + 7];
                    int portion = ordinary / selected.Length;
                    foreach (int ore in selected)
                        weights[row + 3 + ore] = (ushort)portion;
                    weights[row + 3 + selected[^1]] += (ushort)(ordinary % selected.Length);
                }
                tables.Add(new((MineOre)mask, first, last), Encode(weights));
            }
        }
        return tables;
    }

    public static bool InWinterMine(Func<int, int, uint> read) => read(Overlay, 4) == 6 && read(MineArea, 2) == WinterMineArea;

    public static bool InWaterfallMine(Func<int, int, uint> read) => read(Overlay, 4) == 6 && read(MineArea, 2) == WaterfallMineArea;
    public static bool StableMineFloor(Func<int, int, uint> read) =>
        read(MineFloor, 2) < 10 && (read(0x12D510, 4) & 0xE000) == 0;

    /// <summary>Retorna o andar reconhecido enquanto a sessão estiver em uma mina estável.</summary>
    public static int? CurrentMineFloor(Func<int, int, uint> read)
    {
        if ((!InWaterfallMine(read) && !InWinterMine(read)) || read(0xA0466, 2) == 0x42 ||
            (read(0x12D510, 4) & 0xE000) != 0)
            return null;
        uint floor = read(MineFloor, 2);
        return floor < 10 ? (int)floor + 1 : null;
    }
    public static bool OriginalMineTable(ReadOnlySpan<byte> table) => table.SequenceEqual(OriginalTable);
    public static bool MatchesMineTable(ReadOnlySpan<byte> table, MineSettings settings) =>
        MineTables.TryGetValue(settings, out var expected) && table.SequenceEqual(expected);
    /// <summary>Aceita apenas a distribuição original ou uma das variações conhecidas do Aurora.</summary>
    public static bool RecognizedMineTable(ReadOnlySpan<byte> table)
    {
        if (OriginalMineTable(table))
            return true;
        foreach (var candidate in MineTables.Values)
            if (table.SequenceEqual(candidate))
                return true;
        return false;
    }

    internal static IEnumerable<Field> Fields()
    {
        yield return new("Mineração", "Minérios e andares da mina de inverno", MineWeights, 2, 0, 1,
            Catalog.Names("Restaurar distribuição original", "Adicionar os três minérios"), Rule: LiveRule.Mine);
        yield return new("Festivais", "Natação · cruzar a linha de chegada", SwimFinishX, 2, 4000, 4000, Rule: LiveRule.Swim);
        yield return new("Festivais", "Sumô de galinhas · derrubar adversária", SumoOpponentY, 2, 0, 0, Rule: LiveRule.Sumo);
    }

    public static bool IsFestival(Func<int, int, uint> read) => IsSwimming(read) || IsSumo(read);

    /// <summary>Confere se a escavação ou a rodada do festival está na fase apropriada para receber o
    /// comando.</summary>
    internal static bool Available(LiveRule rule, Func<int, int, uint> read) => rule switch
    {
        LiveRule.Mine => InWinterMine(read) && CurrentMineFloor(read) is not null && RecognizedMineTable(ReadMineTable(read)),
        LiveRule.Swim => IsSwimming(read) && read(SwimState, 2) == 2 &&
            read(SwimState + 4, 4) == 0 && read(SwimState + 8, 4) == 0 &&
            read(SwimState + 16, 2) == 0 && read(SwimState + 18, 2) is >= 2 and <= 7 &&
            read(SwimFinishX, 2) < 3680,
        LiveRule.Sumo => IsSumo(read) && read(SumoState + 4, 2) == 5 && read(SumoState, 4) == 0 &&
            read(SumoHitSlot, 2) == 0xFFFF && read(SumoState + 12, 2) == 0xFFFF && read(SumoState + 88, 2) == 1 &&
            unchecked((short)read(SumoOpponentY, 2)) < -90,
        _ => false
    };

    private static bool IsSwimming(Func<int, int, uint> read) => read(Overlay, 4) == 11 &&
        read(Overlay + 4, 4) == 0x800B7F7C && read(0xB7EB4, 4) == 0x27BDFFE0 &&
        read(0xB7EB8, 4) == 0xAFBF0018;

    private static bool IsSumo(Func<int, int, uint> read) => read(Overlay, 4) == 8 &&
        read(Overlay + 4, 4) == 0x800B7F74 && read(0xB7ED8, 4) == 0x27BDFFE8 &&
        read(0xB7EDC, 4) == 0xAFBF0014;

    private static byte[] ReadMineTable(Func<int, int, uint> read)
    {
        var table = new byte[MineTableSize];
        for (int i = 0; i < table.Length; i += 4)
            BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan(i, 4), read(MineWeights + i, 4));
        return table;
    }

    internal static uint MineChoice(Func<int, int, uint> read) => OriginalMineTable(ReadMineTable(read)) ? 0u : 1u;

    internal static GameWrite MineWrite(uint enabled) => MineWrite(enabled == 1 ? new MineSettings() : null);

    /// <summary>Prepara a tabela selecionada para a visita. Uma seleção ausente solicita a restauração da
    /// distribuição original.</summary>
    public static GameWrite MineWrite(MineSettings? settings) =>
        new(MineWeights, (byte[])(settings is null ? OriginalTable : MineTables[settings]).Clone());

    private static byte[] Encode(ushort[] weights)
    {
        var bytes = new byte[weights.Length * 2];
        for (int i = 0; i < weights.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2, 2), weights[i]);
        return bytes;
    }
}
