using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Opção de interface que conserva o código usado no jogo mesmo quando o rótulo é
/// traduzido.</summary>
public sealed record Choice(uint Value, string Label)
{
    /// <summary>Expõe o rótulo à interface sem substituir o ID usado na gravação.</summary>
    public override string ToString() => Label;
}

/// <summary>Descreve uma edição pelos endereços relativos da RAM do jogo. Width é medido em bytes. A máscara
/// restringe os bits que a operação pode alterar.</summary>
public sealed record Field(string Category, string Name, int Address, int Width, uint Minimum, uint Maximum,
    IReadOnlyList<Choice>? Choices = null, int Slot = 0, int Animal = 0, LiveRule Rule = LiveRule.None,
    uint Mask = uint.MaxValue)
{
    /// <summary>Lê um valor sem sinal a partir do início do campo na ordem de bytes do PlayStation.</summary>
    public ulong Read(ReadOnlySpan<byte> bytes) => Width switch
    {
        1 => bytes[0],
        2 => BinaryPrimitives.ReadUInt16LittleEndian(bytes),
        4 => BinaryPrimitives.ReadUInt32LittleEndian(bytes),
        _ => throw new InvalidOperationException("Tamanho de campo inválido.")
    };

    /// <summary>Aplica o intervalo e a lista de opções antes de produzir os bytes em little-endian.</summary>
    public byte[] Encode(uint value)
    {
        if (value < Minimum || value > Maximum || (Choices is not null && !Choices.Any(c => c.Value == value)))
            throw new InvalidDataException($"{Name}: escolha um valor permitido ({Minimum} a {Maximum}).");
        var bytes = new byte[Width];
        switch (Width)
        {
            case 1: bytes[0] = checked((byte)value); break;
            case 2: BinaryPrimitives.WriteUInt16LittleEndian(bytes, checked((ushort)value)); break;
            case 4: BinaryPrimitives.WriteUInt32LittleEndian(bytes, value); break;
        }
        return bytes;
    }

    /// <summary>Usa o nome do campo como texto das listas de seleção.</summary>
    public override string ToString() => Name;
}

/// <summary>Contrato comum das fichas de edição. O cartão e a sessão ao vivo usam conjuntos de campos
/// diferentes.</summary>
public static class Catalog
{
    /// <summary>Ordem física dos registros de duendes em <c>runtime/friends.c</c> (sprite_names).</summary>
    public static IReadOnlyList<string> SpriteNames { get; } =
        Array.AsReadOnly(new[] { "Chef", "Nappy", "Timid", "Hoggy", "Staid", "Bold", "Aqua" });
    /// <summary>Ordem antiga, restrita à identificação de registros anteriores à correção dos índices.</summary>
    public static IReadOnlyList<string> LegacySpriteNames { get; } =
        Array.AsReadOnly(new[] { "Chef", "Nappy", "Hoggy", "Timid", "Aqua", "Bold", "Staid" });
    /// <summary>Início e tamanho em bytes dos registros consecutivos dos duendes.</summary>
    public const int SpriteAddress = 0x7A638, SpriteSize = 248;
    /// <summary>Código da capacidade da mochila. Os valores de 0 a 2 permitem 2, 4 ou 8
    /// espaços.</summary>
    public const int Bag = 0x71A1E;
    /// <summary>Energia atual. A edição respeita o teto em <see cref="StaminaMax"/>.</summary>
    public const int Stamina = 0x71A12;
    /// <summary>Teto da energia. Sua redução também pode diminuir o valor atual.</summary>
    public const int StaminaMax = 0x71A14;
    /// <summary>Fadiga, de 0 a 100, independente da energia.</summary>
    public const int Fatigue = 0x71A16;
    /// <summary>Saldo em G, armazenado em quatro bytes.</summary>
    public const int Money = 0x71A5C;
    /// <summary>Ano interno de 0 a 98. O primeiro ano é apresentado como 1.</summary>
    public const int Year = 0x70CF0;
    /// <summary>Estação interna de 0 a 3, começando na primavera.</summary>
    public const int Season = 0x70CF2;
    /// <summary>Dia da estação de 0 a 29. A interface da Jornada conta de 1 a 30.</summary>
    public const int Day = 0x70CF4;
    /// <summary>Início das horas e minutos civis e dos correspondentes relativos às 06h.</summary>
    public const int Hour = 0x70CF8;
    /// <summary>Minutos decorridos desde a meia-noite, de 0 a 1439.</summary>
    public const int Time = 0x70D02;
    /// <summary>Previsão para amanhã. O clima atual reside em outro campo.</summary>
    public const int Weather = 0x7AD02;

    /// <summary>Fichas do editor de cartões sujeitas ao mapeamento de <see
    /// cref="DiaryCard.DiaryData.Supports"/>.</summary>
    public static IReadOnlyList<Field> Fields { get; } = Build(false).ToList().AsReadOnly();
    /// <summary>Fichas da sessão em andamento, incluindo operações que dependem da cena.</summary>
    public static IReadOnlyList<Field> LiveFields { get; } = Build(true).ToList().AsReadOnly();

    /// <summary>Enumera os campos graváveis. A versão estendida inclui opções e regras que dependem da sessão
    /// em execução.</summary>
    private static IEnumerable<Field> Build(bool extended)
    {
        const string player = "Jogador";
        const string farm = "Fazenda e produção";
        const string calendar = "Calendário e clima";
        const string inventory = "Inventário";
        const string animals = "Animais";
        const string friends = "Relacionamentos";
        const string sprites = "Duendes";

        yield return new(player, "Dinheiro", Money, 4, 0, 9_999_999);
        yield return new(player, "Medalhas", 0x71A60, 4, 0, 9_999_999);
        yield return new(player, "Stamina atual", Stamina, 2, 0, 200);
        yield return new(player, "Stamina máxima", StaminaMax, 2, 1, 200);
        yield return new(player, "Fadiga", Fatigue, 2, 0, 100);
        yield return new(player, "Mochila", Bag, 2, 0, 2, Names("2 espaços", "4 espaços", "8 espaços"));
        string[] tools = ["Foice", "Enxada", "Machado", "Marreta", "Regador"];
        for (int i = 0; i < tools.Length; i++)
            yield return new(player, $"{tools[i]} · experiência", 0x71A40 + 2 * i, 2, 0, ushort.MaxValue);
        yield return new(player, "Power Berries contabilizadas", 0x712BC, 2, 0, 10);

        yield return new(calendar, "Ano (0 = primeiro ano)", Year, 2, 0, 0x62);
        yield return new(calendar, "Estação", Season, 2, 0, 3, Names("Primavera", "Verão", "Outono", "Inverno"));
        yield return new(calendar, "Dia (0 = primeiro dia)", Day, 2, 0, 29);
        yield return new(calendar, "Dia da semana", 0x70CF6, 2, 0, 6,
            Names("Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado"));
        yield return new(calendar, "Clima de amanhã", Weather, 2, 0, 4, Names("Sol", "Chuva", "Neve", "Furacão", "Nevasca"));

        yield return new(farm, "Madeira", 0x70D38, 2, 0, 999);
        yield return new(farm, "Feno", 0x70D3A, 2, 0, 999);
        yield return new(farm, "Comida para peixes", 0x70D3E, 2, 0, 999);
        yield return new(farm, "Ração de galinha", 0x70D40, 2, 0, 999);
        yield return new(farm, "Receita da estação", 0x711FC, 4, 0, 9_999_999);
        string[] produce = ["Nabo", "Batata", "Pepino", "Morango", "Repolho", "Tomate", "Milho", "Cebola",
            "Abóbora", "Abacaxi", "Berinjela", "Cenoura", "Batata-doce", "Espinafre", "Pimentão", "Ovo",
            "Maionese", "Leite", "Queijo", "Lã", "Novelo", "Peixe", "Erva azul", "Erva vermelha", "Erva verde"];
        for (int i = 0; i < produce.Length; i++)
            yield return new(farm, $"{produce[i]} · unidades vendidas", 0x711C4 + i * 2, 2, 0, 4095);

        // A ordem define os IDs de 1 a 25. Cada ferramenta ocupa cinco níveis consecutivos.
        var toolChoices = new List<Choice> { new(0, "Vazio") };
        string[] levels = ["", " de cobre", " de prata", " de ouro", " de mystrile"];
        foreach (string tool in tools)
            foreach (string level in levels)
                toolChoices.Add(new((uint)toolChoices.Count, tool + level));
        toolChoices.AddRange(NamesAt(0x1A, "Ordenhadeira", "Tesoura", "Escova", "Sino", "Remédio animal",
            "Poção para vaca", "Poção para ovelha", "Pena azul", "Sementes de nabo", "Sementes de batata",
            "Sementes de pepino", "Sementes de morango", "Sementes de repolho", "Sementes de tomate",
            "Sementes de milho", "Sementes de cebola", "Sementes de abóbora", "Sementes de abacaxi",
            "Sementes de berinjela", "Sementes de cenoura", "Sementes de batata-doce",
            "Sementes de espinafre", "Sementes de pimentão", "Sementes de Moondrop", "Sementes de Pink Cat",
            "Sementes de Magic Red", "Sementes de Toy Flower", "Sementes de Orange Cup", "Sementes de grama"));
        toolChoices.AddRange(NamesAt(0x38, "Vara de pesca", "Vara de pesca melhorada"));

        // Os IDs de itens têm lacunas. O primeiro código de cada grupo é explícito para não deslocar
        // os seguintes.
        var itemChoices = new List<Choice> { new(0, "Vazio"), new(0x3A, "Pedra"), new(0x3E, "Galho"), new(0x3F, "Madeira") };
        itemChoices.AddRange(NamesAt(0x41, produce[..15]));
        itemChoices.AddRange(NamesAt(0x8B, "Leite pequeno", "Leite médio", "Leite grande", "Queijo pequeno",
            "Queijo médio", "Queijo grande", "Lã pequena", "Lã média", "Lã grande", "Novelo pequeno",
            "Novelo médio", "Novelo grande", "Mel"));
        itemChoices.AddRange(NamesAt(0x99, "Bolinho de arroz", "Pão", "Bodigizer", "Bodigizer XL", "Turbojolt",
            "Turbojolt XL", "Vinho", "Suco de uva", "Peixe grande", "Peixe médio", "Peixe pequeno"));
        itemChoices.AddRange(NamesAt(0xA5, "Óleo", "Farinha", "Curry em pó"));
        if (extended)
        {
            itemChoices.AddRange(NamesAt(0x51, "Flor Gota da Lua", "Flor Pink Cat", "Flor Magic Red azul",
                "Flor Magic Red vermelha", "Flor de brinquedo", "Fruta Orange Cup", "Maçã", "Broto de bambu",
                "Uva silvestre", "Cogumelo", "Cogumelo venenoso", "Trufa", "Erva azul", "Erva vermelha", "Erva verde"));
            itemChoices.AddRange(NamesAt(0x60, "Mystrile", "Orichalcum", "Adamantita"));
            itemChoices.AddRange(NamesAt(0x7A, "Minério de ouro", "Minério de prata", "Minério de cobre"));
            itemChoices.AddRange(NamesAt(0x87, "Ovo das fontes termais", "Maionese pequena", "Maionese média", "Maionese grande"));
            itemChoices.Add(new(0x98, "Maçã SUGDW"));
            itemChoices.AddRange(NamesAt(0xAD, "Panqueca de legumes", "Arroz frito", "Legumes salteados",
                "Sopa de missô", "Ensopado", "Curry", "Salada", "Suco de frutas", "Suco de vegetais", "Suco misto",
                "Sanduíche", "Nabos em conserva", "Batata frita", "Picles", "Geleia de morango", "Leite com morango",
                "Suco de tomate", "Pipoca", "Pudim de abóbora", "Berinjela feliz", "Doce de batata-doce", "Batatas assadas",
                "Verduras", "Ovos mexidos", "Omelete", "Ovo cozido", "Leite quente", "Manteiga", "Cheesecake",
                "Fondue de queijo", "Geleia de maçã", "Torta de maçã", "Arroz com bambu", "Arroz com cogumelos",
                "Arroz com trufas", "Geleia de uva", "Sushi", "Chirashi sushi", "Pão com geleia", "Pão com passas",
                "Pãozinho", "Sashimi", "Peixe grelhado", "Pizza", "Massa italiana", "Macarrão", "Macarrão com curry",
                "Macarrão com tempurá", "Macarrão frito", "Tempurá", "Biscoito", "Sorvete", "Bolo"));
            itemChoices.AddRange(NamesAt(0xE3, "Leite G", "Queijo G", "Maionese G", "Novelo G", "Lã G", "Ovo de ouro"));
            itemChoices.AddRange(NamesAt(0xF3, "Chocolate", "Biscoito de chocolate", "Bolo de chocolate"));
            itemChoices.AddRange(NamesAt(0xF7, "Pulseira", "Colar", "Brincos"));
            itemChoices.AddRange(NamesAt(0xFB, "Folhas de chá relaxante", "Chá relaxante"));
        }
        itemChoices.AddRange(NamesAt(0x122, "Ovo normal", "Ovo bom", "Ovo excelente", "Ovo da Popuri"));
        if (extended)
            foreach (var extra in LiveCheats.Fields(toolChoices.AsReadOnly(), itemChoices.AsReadOnly()))
                yield return extra;
        // O espaço zero é a mão. Os demais são registros de seis bytes em duas tabelas, uma para cada
        // tipo.
        for (int slot = 0; slot <= 8; slot++)
        {
            string place = slot == 0 ? "na mão" : $"na mochila {slot}";
            int toolAddress = slot == 0 ? 0x71A84 : 0x71A90 + (slot - 1) * 6;
            int itemAddress = slot == 0 ? 0x71A8A : 0x71AC0 + (slot - 1) * 6;
            yield return new(inventory, $"Ferramenta {place}", toolAddress, 2, 0, 0x39, toolChoices.AsReadOnly(), slot);
            yield return new(inventory, $"Item {place}", itemAddress, 2, 0, 0x125, itemChoices.AsReadOnly(), slot);
        }

        for (int i = 0; i < 10; i++)
        {
            int record = 0x742EC + 180 * i;
            yield return new(animals, $"Galinha {i + 1} · afeição", record + 22, 2, 0, 255, Animal: record);
            yield return new(animals, $"Galinheiro · comedouro {i + 1}", 0x7130E + i, 1, 0, 1, Names("Vazio", "Cheio"));
        }
        for (int i = 0; i < 20; i++)
        {
            int record = 0x749F4 + 184 * i;
            yield return new(animals, $"Animal do celeiro {i + 1} · afeição", record + 22, 2, 0, 255, Animal: record);
            yield return new(animals, $"Animal do celeiro {i + 1} · maturidade máxima", record + 176, 2, 31, 31, Animal: record);
            yield return new(animals, $"Celeiro · comedouro {i + 1}", 0x712F8 + i, 1, 0, 1, Names("Vazio", "Cheio"));
        }
        yield return new(animals, "Cão · afeição", 0x759FA, 2, 0, 255, Animal: 0x759E4);
        yield return new(animals, "Cão · inteligência", 0x75A90, 2, 0, 255, Animal: 0x759E4);
        yield return new(animals, "Cavalo · afeição", 0x75AEA, 2, 0, 255, Animal: 0x75AD4);
        yield return new(animals, "Cavalo · stamina", 0x75B80, 2, 0, 255, Animal: 0x75AD4);
        yield return new(animals, "Peixes no tanque", 0x70D3C, 2, 0, 63);

        // A cor mapeia o limite inferior do intervalo de pontos. Na leitura, os valores entre limites
        // também são válidos.
        Choice[] hearts = [new(0, "Preto"), new(5000, "Roxo"), new(0x4E20, "Azul"), new(0x7530, "Verde"),
            new(0x9C40, "Amarelo"), new(0xC350, "Laranja"), new(0xEA60, "Vermelho")];
        foreach (var (name, address) in new (string, int)[] { ("Karen", 0x767A0), ("Ann", 0x76EF0),
                     ("Elli", 0x77298), ("Mary", 0x77BBC), ("Popuri", 0x786B4) })
            yield return new(friends, $"{name} · cor do coração", address, 2, 0, ushort.MaxValue, hearts);

        // Entradas nulas preservam a posição física dos registros sem ficha de amizade neste
        // catálogo.
        string?[] villagers = [null, "Jeff", "Sasha", null, "Saibara", "Gray", "Doug", null, "Doutor", null,
            "Carter", "Cliff", "Basil", "Anna", null, "Barley", "May", "Thomas", "Lillia", "Rick", null,
            "Duke", "Manna", "Ellen", "Gotz", "Kai", "Zack", null, "Harris", "Kano", null, "Louis", "Greg", null,
            "Stu", "Won", "Bebê"];
        for (int i = 0; i < villagers.Length; i++)
            if (villagers[i] is { } villager)
                yield return new(friends, $"{villager} · afeição", 0x76222 + i * 468, 1, 0, 255);

        // O passo entre duendes é o tamanho do registro inteiro, mesmo para habilidades de apenas dois bytes.
        for (int i = 0; i < SpriteNames.Count; i++)
        {
            string name = SpriteNames[i];
            int record = SpriteAddress + i * SpriteSize;
            yield return new(sprites, $"{name} · afeição", record + 22, 2, 0, 255);
            yield return new(sprites, $"{name} · habilidade de colheita", record + 174, 2, 0, 255);
            yield return new(sprites, $"{name} · habilidade de rega", record + 176, 2, 0, 255);
            yield return new(sprites, $"{name} · habilidade com animais", record + 178, 2, 0, 255);
            yield return new(sprites, $"{name} · contador do contrato", record + 180, 2, 0, (uint)short.MaxValue);
            yield return new(sprites, $"{name} · tarefas do contrato", record + 184, 2, 0, 7,
                Names("Sem tarefa", "Colher", "Regar", "Colher e regar", "Cuidar dos animais",
                    "Colher e cuidar dos animais", "Regar e cuidar dos animais", "Todas as tarefas"), Mask: 7);
        }
    }

    /// <summary>Associa os rótulos a códigos consecutivos iniciados em zero.</summary>
    public static Choice[] Names(params string[] labels) => NamesAt(0, labels);
    /// <summary>Obtém o último limiar alcançado. As cores devem continuar ordenadas por pontuação
    /// crescente.</summary>
    public static Choice? HeartColor(Field field, uint points) => field.Choices?.LastOrDefault(choice => choice.Value <= points);
    /// <summary>Atribui códigos consecutivos a partir do primeiro ID de cada bloco. Mantenha a ordem
    /// ao traduzir os rótulos.</summary>
    private static Choice[] NamesAt(uint first, params string[] labels) =>
        labels.Select((label, index) => new Choice(first + (uint)index, label)).ToArray();
}
