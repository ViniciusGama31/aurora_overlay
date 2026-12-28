namespace Refarmed.Tools;

/// <summary>Leitura de um único instante da partida. Datas e anos começam em 1,
/// estações e dias da semana em 0. Valores ausentes nunca confirmam tarefas.</summary>
public sealed record JourneySnapshot
{
    public PortOptions Options { get; init; } = new();
    /// <summary>Identidade usada para suspender a coleta quando o usuário carrega outra fazenda com a Jornada
    /// ainda aberta.</summary>
    public string FarmToken { get; init; } = "";
    public int Year { get; init; } = -1;
    public int Season { get; init; } = -1;
    public int Day { get; init; } = -1;
    public int Minute { get; init; } = -1;
    public int Weekday { get; init; } = -1;
    public int Weather { get; init; } = -1;
    public int Tomorrow { get; init; } = -1;
    public int PlayerBirthdaySeason { get; init; } = -1;
    public int PlayerBirthdayDay { get; init; } = -1;

    public int Money { get; init; } = -1;
    public int Stamina { get; init; } = -1;
    public int Fatigue { get; init; } = -1;
    /// <summary>Quantidade observada no exterior. Um valor ausente impede inferir que a rega foi
    /// concluída.</summary>
    public int? ToWater { get; init; }
    public int? ToHarvest { get; init; }
    public int? FarmScore { get; init; }
    public int? Recipes { get; init; }
    public int? Berries { get; init; }
    public bool? MysticBerry { get; init; }
    public bool? Engaged { get; init; }
    public bool? Married { get; init; }

    public int Capacity { get; init; }
    public int FreeSlots { get; init; }
    /// <summary>Indica se a consulta de estoque cobriu todos os locais necessários para calcular
    /// reservas.</summary>
    public bool InventoryComplete { get; init; }
    /// <summary>Identifica o conteúdo da mochila usado na prévia de presentes, para detectar mudanças antes
    /// da confirmação.</summary>
    public string BagToken { get; init; } = "";
    /// <summary>Quantidades por ID, incluindo o item na mão. Espaços livres contam só a mochila.</summary>
    public IReadOnlyDictionary<int, int> Bag { get; init; } = new Dictionary<int, int>();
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
