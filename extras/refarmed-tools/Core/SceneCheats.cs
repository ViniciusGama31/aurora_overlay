using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Conjunto combinável de minérios extras disponíveis para a mina de inverno.</summary>
[Flags]
public enum MineOre
{
    /// <summary>Inclui mystrile nos andares selecionados.</summary>
    Mystrile = 1,
    /// <summary>Inclui oricalco na distribuição temporária.</summary>
    Orichalcum = 2,
    /// <summary>Inclui adamantita na distribuição temporária.</summary>
    Adamantite = 4,
    /// <summary>Combinação padrão dos três minérios selecionáveis.</summary>
    All = 7
}

/// <summary>Seleção de minérios e intervalo inclusivo de andares numerados a partir de 1.</summary>
public sealed record MineSettings(MineOre Ores = MineOre.All, int First = 1, int Last = 10)
{
    /// <summary>Exige ao menos um minério permitido e um intervalo ordenado dentro dos dez
    /// andares.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid => (int)Ores is >= 1 and <= 7 && First is >= 1 and <= 10 && Last >= First && Last <= 10;
}

/// <summary>Agrupa comandos cujo significado só é válido na cena e na fase correspondentes do jogo.</summary>
public static class SceneCheats
{
    private const int Overlay = 0xB7E20;
    private const int MineArea = 0xA0464;
    /// <summary>IDs das duas áreas que compartilham a cena de mineração.</summary>
    public const uint WinterMineArea = 0x37, WaterfallMineArea = 0x43;
    internal const int MineFloor = 0x12D110;
    /// <summary>Endereço inicial da tabela de pesos da mina de inverno.</summary>
    public const int MineWeights = 0x128088;
    /// <summary>Dez andares de oito pesos, com dois bytes por peso.</summary>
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
                    // No décimo andar o primeiro peso original já consome os 100 resultados.
                    // Preserve essa ausência de sorteios nas duas últimas colunas.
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

    /// <summary>Confere a cena de mineração e o código da mina de inverno. A transição de andar é
    /// validada à parte.</summary>
    public static bool InWinterMine(Func<int, int, uint> read) => read(Overlay, 4) == 6 && read(MineArea, 2) == WinterMineArea;

    /// <summary>Confere a cena de mineração e o código da mina da cachoeira.</summary>
    public static bool InWaterfallMine(Func<int, int, uint> read) => read(Overlay, 4) == 6 && read(MineArea, 2) == WaterfallMineArea;
    /// <summary>Valida o índice do andar e a ausência de indicadores de transição depois de
    /// identificar a mina.</summary>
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
    /// <summary>Compara a tabela inteira com os bytes originais, inclusive as linhas de outros
    /// andares.</summary>
    public static bool OriginalMineTable(ReadOnlySpan<byte> table) => table.SequenceEqual(OriginalTable);
    /// <summary>Confirma que a distribuição observada corresponde à seleção dos minérios e dos
    /// andares.</summary>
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

    /// <summary>Expõe os comandos condicionados à cena. O seletor binário da mina representa uma
    /// alteração de toda a tabela de pesos.</summary>
    internal static IEnumerable<Field> Fields()
    {
        yield return new("Mineração", "Minérios e andares da mina de inverno", MineWeights, 2, 0, 1,
            Catalog.Names("Restaurar distribuição original", "Adicionar os três minérios"), Rule: LiveRule.Mine);
        yield return new("Festivais", "Natação · cruzar a linha de chegada", SwimFinishX, 2, 4000, 4000, Rule: LiveRule.Swim);
        yield return new("Festivais", "Sumô de galinhas · derrubar adversária", SumoOpponentY, 2, 0, 0, Rule: LiveRule.Sumo);
    }

    /// <summary>Reconhece somente as cenas de natação e sumô, independentemente da fase da
    /// disputa.</summary>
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

    /// <summary>Reconhece a cena de natação pelo identificador, ponto de entrada e instruções
    /// iniciais, já que a região é compartilhada.</summary>
    private static bool IsSwimming(Func<int, int, uint> read) => read(Overlay, 4) == 11 &&
        read(Overlay + 4, 4) == 0x800B7F7C && read(0xB7EB4, 4) == 0x27BDFFE0 &&
        read(0xB7EB8, 4) == 0xAFBF0018;

    /// <summary>Confere a identificação e as instruções da cena de sumô antes de interpretar os
    /// campos da luta.</summary>
    private static bool IsSumo(Func<int, int, uint> read) => read(Overlay, 4) == 8 &&
        read(Overlay + 4, 4) == 0x800B7F74 && read(0xB7ED8, 4) == 0x27BDFFE8 &&
        read(0xB7EDC, 4) == 0xAFBF0014;

    /// <summary>Reconstrói a tabela em leituras de quatro bytes, preservando a ordem usada por <see
    /// cref="Encode"/>.</summary>
    private static byte[] ReadMineTable(Func<int, int, uint> read)
    {
        var table = new byte[MineTableSize];
        for (int i = 0; i < table.Length; i += 4)
            BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan(i, 4), read(MineWeights + i, 4));
        return table;
    }

    /// <summary>Retorna zero para a tabela original e um para qualquer diferença. A autorização da
    /// alteração exige uma tabela reconhecida.</summary>
    internal static uint MineChoice(Func<int, int, uint> read) => OriginalMineTable(ReadMineTable(read)) ? 0u : 1u;

    /// <summary>Converte o seletor binário para a configuração padrão ou para o pedido de
    /// restauração.</summary>
    internal static GameWrite MineWrite(uint enabled) => MineWrite(enabled == 1 ? new MineSettings() : null);

    /// <summary>Prepara a tabela selecionada para a visita. Uma seleção ausente solicita a restauração da
    /// distribuição original.</summary>
    public static GameWrite MineWrite(MineSettings? settings) =>
        new(MineWeights, (byte[])(settings is null ? OriginalTable : MineTables[settings]).Clone());

    /// <summary>Serializa cada peso em dois bytes na ordem little-endian para comparação ou aplicação
    /// da tabela completa.</summary>
    private static byte[] Encode(ushort[] weights)
    {
        var bytes = new byte[weights.Length * 2];
        for (int i = 0; i < weights.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2, 2), weights[i]);
        return bytes;
    }
}
