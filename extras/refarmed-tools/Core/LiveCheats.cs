using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Seleciona a regra de validação e composição de alterações para campos que dependem de uma partida
/// ativa.</summary>
public enum LiveRule
{
    /// <summary>Campo que segue o fluxo comum de edição e as restrições do catálogo.</summary>
    None,
    /// <summary>Carga de um regador confirmado no espaço escolhido.</summary>
    Water,
    /// <summary>Quantidade de sementes validada pelo tipo de ferramenta no mesmo registro.</summary>
    Seeds,
    /// <summary>Posição da caixa que recebe uma ferramenta e seus dados de uso.</summary>
    Toolbox,
    /// <summary>Posição do armário limitada às escolhas de armazenamento compatíveis.</summary>
    Cabinet,
    /// <summary>Posição de alimento disponível depois da melhoria da cozinha.</summary>
    Icebox,
    /// <summary>Conjunto dos oito indicadores de utensílios da cozinha.</summary>
    Utensils,
    /// <summary>Total de gastos da estação, separado do saldo em mãos.</summary>
    Expenses,
    /// <summary>Minutos desde a meia-noite com atualização dos campos associados ao relógio.</summary>
    Clock,
    /// <summary>Indicador individual preservado junto dos demais bits do jogador.</summary>
    MysticBerry,
    /// <summary>Etapa de melhoria da casa, sujeita ao estado da obra.</summary>
    House,
    /// <summary>Conclusão da expansão do celeiro quando não há obra impeditiva.</summary>
    Barn,
    /// <summary>Expansão do galinheiro, independente da melhoria do celeiro.</summary>
    Coop,
    /// <summary>Construção da estufa, distinta do terreno agrícola externo.</summary>
    Greenhouse,
    /// <summary>Distribuição temporária de minérios por andar na mina de inverno.</summary>
    Mine,
    /// <summary>Cruzamento da linha de chegada na fase válida da prova de natação.</summary>
    Swim,
    /// <summary>Queda da galinha adversária durante a disputa de sumô.</summary>
    Sumo
}

/// <summary>Define os comandos exclusivos da sessão ao vivo e seus efeitos sobre campos
/// relacionados.</summary>
public static class LiveCheats
{
    internal const int PlayerFlags = 0x71A6C;
    private const int BuildingFlags = 0x6C874;
    private const uint WorkUnderway = 1u << 24;
    private const int House = 0x70D06;
    // As três áreas de armazenamento são contíguas, cada uma com 64 registros de seis bytes.
    private const int Icebox = 0x70D42;
    private const int Toolbox = Icebox + 64 * 6;
    private const int Cabinet = Toolbox + 64 * 6;
    private const int HeldTool = 0x71A84;
    private const int BagTools = 0x71A90;
    /// <summary>Quantidade de água usada ao criar um regador cheio ou repor sua carga.</summary>
    public const int WaterFull = 100;

    /// <summary>Reconhece os cinco níveis de regador pelo ID da ferramenta.</summary>
    public static bool IsWateringCan(uint item) => item is >= 0x15 and <= 0x19;
    /// <summary>Reconhece os itens cujo campo de carga representa a quantidade de sementes, incluindo
    /// flores e pasto.</summary>
    private static bool IsSeed(uint item) => item is >= 0x22 and <= 0x36;

    /// <summary>Estende o catálogo com cargas, armazenamento, construções e ações condicionadas à
    /// cena.</summary>
    internal static IEnumerable<Field> Fields(IReadOnlyList<Choice> tools, IReadOnlyList<Choice> items)
    {
        // A geladeira e o armário aceitam subconjuntos diferentes do inventário. Zero permite
        // esvaziar o espaço.
        var pantry = items.Where(c => c.Value == 0 || c.Value is >= 0x41 and <= 0x4F or >= 0x56 and <= 0x5F or
            >= 0x87 and <= 0x90 or >= 0x97 and <= 0xA3 or >= 0xA5 and <= 0xA7 or
            >= 0xAD and <= 0xE1 or >= 0xE3 and <= 0xE5 or 0xE8 or >= 0xF3 and <= 0xF5 or
            0xFB or 0xFC or >= 0x122 and <= 0x125).ToArray();
        var cabinet = items.Where(c => c.Value == 0 || c.Value is 0x3A or 0x3E or 0x3F or >= 0x51 and <= 0x55 or
            >= 0x60 and <= 0x62 or >= 0x7A and <= 0x7C or >= 0x91 and <= 0x96 or
            0xE6 or 0xE7 or >= 0xF7 and <= 0xF9).ToArray();
        for (int slot = 0; slot <= 8; slot++)
        {
            // O mesmo par de bytes guarda água ou quantidade de sementes. O ID no início do registro
            // distingue os casos.
            int address = slot == 0 ? HeldTool : BagTools + (slot - 1) * 6;
            string place = slot == 0 ? "na mão" : $"na mochila {slot}";
            yield return new("Cargas e sementes", $"Regador {place} · água", address + 4, 2, 0, WaterFull, Slot: slot, Rule: LiveRule.Water);
            yield return new("Cargas e sementes", $"Sementes {place} · quantidade", address + 4, 2, 1, 99, Slot: slot, Rule: LiveRule.Seeds);
        }

        for (int slot = 0; slot < 64; slot++)
        {
            yield return new("Caixa de ferramentas", $"Caixa {slot / 8 + 1} · espaço {slot % 8 + 1}", Toolbox + slot * 6, 2, 0, 0x39, tools, Rule: LiveRule.Toolbox);
            yield return new("Armário", $"Armário · espaço {slot + 1}", Cabinet + slot * 6, 2, 0, 0x125, cabinet, Rule: LiveRule.Cabinet);
            yield return new("Geladeira", $"Geladeira · espaço {slot + 1}", Icebox + slot * 6, 2, 0, 0x125, pantry, Rule: LiveRule.Icebox);
        }

        yield return new("Construções e cozinha", "Ter todos os utensílios", 0x70D04, 1, 255, 255, Rule: LiveRule.Utensils);
        yield return new("Construções e cozinha", "Concluir expansão da casa", House, 2, 1, 2,
            [new(1, "Cozinha"), new(2, "Casa maior")], Rule: LiveRule.House);
        yield return new("Construções e cozinha", "Concluir expansão do celeiro", 0x70D08, 2, 1, 1, Rule: LiveRule.Barn);
        yield return new("Construções e cozinha", "Concluir expansão do galinheiro", 0x70D0A, 2, 1, 1, Rule: LiveRule.Coop);
        yield return new("Construções e cozinha", "Construir estufa", 0x70D0C, 2, 1, 1, Rule: LiveRule.Greenhouse);
        yield return new("Fazenda e produção", "Gastos da estação", 0x71200, 4, 0, 9_999_999, Rule: LiveRule.Expenses);
        yield return new("Jogador", "Mystic Berry · ativar efeito", PlayerFlags, 4, 1, 1, Rule: LiveRule.MysticBerry);
        yield return new("Calendário e clima", "Definir horário (HH:mm)", Catalog.Time, 2, 0, 1439, Rule: LiveRule.Clock);
        foreach (var field in SceneCheats.Fields())
            yield return field;
    }

    /// <summary>Reavalia os pré-requisitos no contexto atual, inclusive utensílios, obra em curso e tipo de
    /// ferramenta.</summary>
    internal static bool Available(Field field, Func<int, int, uint> read) => field.Rule switch
    {
        LiveRule.Water => IsWateringCan(read(field.Address - 4, 2)),
        LiveRule.Seeds => IsSeed(read(field.Address - 4, 2)),
        LiveRule.Icebox or LiveRule.Utensils => read(House, 2) is 1 or 2,
        LiveRule.House or LiveRule.Barn or LiveRule.Coop or LiveRule.Greenhouse =>
            (read(BuildingFlags, 4) & WorkUnderway) == 0 && read(field.Address, field.Width) < field.Maximum,
        LiveRule.Mine or LiveRule.Swim or LiveRule.Sumo => SceneCheats.Available(field.Rule, read),
        _ => true
    };

    /// <summary>Traduz indicadores compartilhados ou tabelas para o valor que aparece no seletor.</summary>
    public static uint ReadValue(Field field, Func<int, int, uint> read) => field.Rule switch
    {
        LiveRule.MysticBerry => (read(PlayerFlags, 4) >> 9) & 1u,
        LiveRule.Mine => SceneCheats.MineChoice(read),
        _ => read(field.Address, field.Width)
    };

    /// <summary>Prepara as mudanças relacionadas como uma unidade para validação e aplicação pela
    /// sessão.</summary>
    internal static IReadOnlyList<GameWrite> Prepare(Field field, uint value, Func<int, int, uint> read)
    {
        var encoded = field.Encode(value);
        switch (field.Rule)
        {
            case LiveRule.Toolbox:
            case LiveRule.Cabinet:
            case LiveRule.Icebox:
                // Selecionar de novo o item atual precisa preservar a carga existente.
                if (value == read(field.Address, 2))
                    return [];
                uint count = value == 0 ? 0u : field.Rule == LiveRule.Toolbox && IsWateringCan(value) ? WaterFull : 1u;
                return [new(field.Address, [encoded[0], encoded[1], 0, 0, (byte)count, 0])];
            // Ativar o bit 9 mantém as demais condições do jogador e independe do contador de Power
            // Berries.
            case LiveRule.MysticBerry:
                return [Word(PlayerFlags, read(PlayerFlags, 4) | 0x200)];
            case LiveRule.Clock:
                // Mantenha em sincronia os minutos totais, o relógio civil e o relógio relativo ao início do
                // dia às 06:00.
                return [Half(Catalog.Time, value), Half(Catalog.Hour, value / 60), Half(Catalog.Hour + 2, value % 60),
                    Half(Catalog.Hour + 4, ((value / 60) + 18) % 24), Half(Catalog.Hour + 6, value % 60)];
            case LiveRule.Mine:
                return [SceneCheats.MineWrite(value)];
            case LiveRule.House:
            case LiveRule.Barn:
            case LiveRule.Coop:
            case LiveRule.Greenhouse:
                if (value < read(field.Address, 2))
                    throw new InvalidDataException("Escolha um nível maior ou igual ao atual.");
                // As expansões também têm indicadores de conclusão. Preserve os bits de obras sem relação com
                // esta escolha.
                uint flags = field.Rule switch
                {
                    LiveRule.Coop => 1u << 26,
                    LiveRule.House => value == 2 ? (1u << 27) | (1u << 29) : 1u << 27,
                    LiveRule.Barn => 1u << 28,
                    _ => (1u << 25) | (1u << 30)
                };
                var buildingFlags = Word(BuildingFlags, read(BuildingFlags, 4) | flags);
                // A estufa também exige um indicador no registro da fazenda, além dos bits de conclusão de
                // obra.
                return field.Rule == LiveRule.Greenhouse
                    ? [new(field.Address, encoded), buildingFlags, Word(0x70D30, read(0x70D30, 4) | 0x2000)]
                    : [new(field.Address, encoded), buildingFlags];
            default:
                return [new(field.Address, encoded)];
        }
    }

    /// <summary>Codifica um valor de 16 bits em ordem little-endian, rejeitando valores que
    /// perderiam bits.</summary>
    internal static GameWrite Half(int address, uint value)
    {
        byte[] bytes = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, checked((ushort)value));
        return new(address, bytes);
    }

    /// <summary>Codifica uma palavra completa de 32 bits em ordem little-endian.</summary>
    internal static GameWrite Word(int address, uint value)
    {
        byte[] bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return new(address, bytes);
    }
}
