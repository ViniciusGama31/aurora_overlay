namespace Refarmed.Tools;

/// <summary>Leitura de um único instante da partida. Datas e anos começam em 1,
/// estações e dias da semana em 0. Valores ausentes nunca confirmam tarefas.</summary>
public sealed record JourneySnapshot
{
    /// <summary>Configuração da conexão usada para interpretar preço, relógio e recursos
    /// opcionais.</summary>
    public PortOptions Options { get; init; } = new();
    /// <summary>Identidade usada para suspender a coleta quando o usuário carrega outra fazenda com a Jornada
    /// ainda aberta.</summary>
    public string FarmToken { get; init; } = "";
    /// <summary>Ano exibido, a partir de 1. O valor inicial negativo sinaliza ausência de
    /// leitura.</summary>
    public int Year { get; init; } = -1;
    /// <summary>Índice da estação, de 0 (primavera) a 3 (inverno).</summary>
    public int Season { get; init; } = -1;
    /// <summary>Dia da estação, de 1 a 30. A conversão para índice absoluto fica em <see
    /// cref="JourneyHistory.DayIndex"/>.</summary>
    public int Day { get; init; } = -1;
    /// <summary>Minutos desde a meia-noite. A madrugada ainda pode pertencer à jornada de trabalho
    /// anterior.</summary>
    public int Minute { get; init; } = -1;
    /// <summary>Dia da semana a partir de domingo (0), usado nas rotinas e horários de
    /// abertura.</summary>
    public int Weekday { get; init; } = -1;
    /// <summary>Código do clima de hoje. Um valor negativo indica leitura indisponível.</summary>
    public int Weather { get; init; } = -1;
    /// <summary>Código da previsão do próximo dia, separado do clima observado.</summary>
    public int Tomorrow { get; init; } = -1;
    /// <summary>Estação de aniversário do jogador ou valor negativo quando a data não pôde ser
    /// validada.</summary>
    public int PlayerBirthdaySeason { get; init; } = -1;
    /// <summary>Dia de aniversário de 1 a 30 ou valor negativo para data ausente.</summary>
    public int PlayerBirthdayDay { get; init; } = -1;

    /// <summary>Saldo observado em G, antes das reservas do planejador.</summary>
    public int Money { get; init; } = -1;
    /// <summary>Energia disponível no momento da leitura.</summary>
    public int Stamina { get; init; } = -1;
    /// <summary>Fadiga acumulada, acompanhada separadamente da energia.</summary>
    public int Fatigue { get; init; } = -1;
    /// <summary>Quantidade observada no exterior. Um valor ausente impede inferir que a rega foi
    /// concluída.</summary>
    public int? ToWater { get; init; }
    /// <summary>Células externas maduras. Ausência de leitura não equivale a uma colheita
    /// concluída.</summary>
    public int? ToHarvest { get; init; }
    /// <summary>Percentual de avaliação da fazenda, quando validado entre 0 e 100.</summary>
    public int? FarmScore { get; init; }
    /// <summary>Total conhecido de receitas. Os indicadores individuais ficam em <see
    /// cref="Facts"/>.</summary>
    public int? Recipes { get; init; }
    /// <summary>Quantidade de Power Berries contabilizadas de 0 a 10, independente da Mystic
    /// Berry.</summary>
    public int? Berries { get; init; }
    /// <summary>Estado do efeito especial, lido do indicador próprio do jogador.</summary>
    public bool? MysticBerry { get; init; }
    /// <summary>Indica noivado quando o respectivo estado pôde ser lido.</summary>
    public bool? Engaged { get; init; }
    /// <summary>Estado de casamento, usado para adaptar as recomendações de
    /// relacionamento.</summary>
    public bool? Married { get; init; }

    /// <summary>Número de espaços para itens na mochila, excluindo a mão.</summary>
    public int Capacity { get; init; }
    /// <summary>Posições vazias da mochila, sem contar a possibilidade de empilhar
    /// itens.</summary>
    public int FreeSlots { get; init; }
    /// <summary>Indica se a consulta de estoque cobriu todos os locais necessários para calcular
    /// reservas.</summary>
    public bool InventoryComplete { get; init; }
    /// <summary>Identifica o conteúdo da mochila usado na prévia de presentes, para detectar mudanças antes
    /// da confirmação.</summary>
    public string BagToken { get; init; } = "";
    /// <summary>Quantidades por ID, incluindo o item na mão. Espaços livres contam só a mochila.</summary>
    public IReadOnlyDictionary<int, int> Bag { get; init; } = new Dictionary<int, int>();
    /// <summary>Totais por ID guardados nos móveis acessíveis, separados das quantidades que o
    /// jogador carrega.</summary>
    public IReadOnlyDictionary<int, int> Storage { get; init; } = new Dictionary<int, int>();
    /// <summary>Por nome do catálogo, 0..65535 para pretendentes e 0..255 para os demais.</summary>
    public IReadOnlyDictionary<string, int> Affection { get; init; } = new Dictionary<string, int>();

    /// <summary>kitchen, greenhouse, bagMedium, bagLarge, houseExpanded, barnExpanded, coopExpanded,
    /// basket, pregnant, child, weddingToday, building, fishedBerry, rivalMarried:Nome e recipe:ID.
    /// Indicadores do dia: talked:Nome, gifted:Nome, dogCalled, dogHeld, dogInteracted, dogTrained,
    /// horseCalled, horseBrushed, riding, barnTalked, barnBrushed, barnFed, hensFed, fishFed, cowsMilked e honeyTaken.
    /// Contexto: dogGrown, horseGrown, beehive, inMine, inMountain e binKnown.</summary>
    public IReadOnlyDictionary<string, bool> Facts { get; init; } = new Dictionary<string, bool>();
    /// <summary>tool:axe/hammer/sickle/hoe/watering-can (0..4), tool-id:ID decimal (unidades),
    /// chickens, cows, sheep, house, barn, coop, greenhouse, horse, dog, horseAffection, dogAffection,
    /// basket, utensils (máscara), lumber, fodder, fish, fishFood e chickenFeed.
    /// Rotina: area, inHand, watered, hens, eggsLeft, barnAnimals, milkCows, woolSheep, shippingGold,
    /// bin:ID (saldo confirmado por item), spawn:ID e picked:ID (total e retirados, ID decimal).
    /// O saldo da caixa pode incluir itens de ontem. O estoque inicial não comprova uma venda.</summary>
    public IReadOnlyDictionary<string, int> Values { get; init; } = new Dictionary<string, int>();
}
