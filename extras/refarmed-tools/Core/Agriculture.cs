namespace Refarmed.Tools;

/// <summary>A área corresponde à grade exterior do jogo, em ordem de leitura.
/// Date é o índice absoluto do calendário da Jornada. As chaves de inventário são IDs de sementes.</summary>
public sealed record AgricultureInput(string JourneyId, string FarmToken, int Date, int Money,
    bool HardMode, bool CropWalk, int WateringLevel, bool[] Available, IReadOnlyDictionary<int, int>? Seeds = null,
    IReadOnlyDictionary<int, int>? Shipped = null, string Route = "Normal", IReadOnlyDictionary<int, int>? GiftWeights = null)
{
    /// <summary>Índice de 0 (primavera) a 3 (inverno), reiniciado a cada ano.</summary>
    public int Season => Date / 30 % 4;
    /// <summary>Dia de 1 a 30 usado para comparar o calendário do jogador com o ciclo de
    /// crescimento.</summary>
    public int Day => Date % 30 + 1;
    /// <summary>Exige um dia nos 99 anos representáveis, saldo não negativo e uma célula por
    /// posição do terreno.</summary>
    public bool Valid => Date is >= 0 and < 11880 && Money >= 0 && Available is { Length: AgriculturePlanner.Size };
    /// <summary>Exige tanto a identidade da Jornada quanto a da fazenda para persistir o
    /// plano.</summary>
    public bool Linked => Guid.TryParseExact(JourneyId, "N", out _) && !string.IsNullOrWhiteSpace(FarmToken);
}

/// <summary>Escolhe a prioridade de cada lote e quantas unidades da produção ficam reservadas.</summary>
public enum AgricultureStrategy
{
    /// <summary>Busca a maior margem prevista dentro do orçamento e da área disponível.</summary>
    Profit,
    /// <summary>Limita a proposta a um canteiro e privilegia o menor esforço de cultivo.</summary>
    Effort,
    /// <summary>Considera as metas de plantio e as necessidades do roteiro selecionado.</summary>
    Journey,
    /// <summary>Prioriza os cultivos com entregas pendentes para os objetivos de conclusão.</summary>
    Completion,
    /// <summary>Valoriza as culturas úteis aos presentes planejados para a vila.</summary>
    Gifts,
    /// <summary>Pondera a margem por esforço, a repetição da cultura e os dias até a primeira colheita.</summary>
    Balanced
}

/// <summary>Custos e calendário de uma cultura. Days conta até a primeira colheita e Repeat é o intervalo
/// entre as seguintes, em dias.</summary>
public sealed record AgricultureCrop(int Seed, string Name, int Cost, int Sale, int Days, int Repeat, bool Special = false)
{
    /// <summary>As sementes externas formam três grupos sucessivos de cinco culturas por
    /// estação.</summary>
    public int Season => (Seed - 0x22) / 5;
    /// <summary>ID do item colhido. A tabela de produtos repete a ordem das sementes a partir de
    /// 0x41.</summary>
    public int Produce => Seed - 0x22 + 0x41;
    /// <summary>Indica as sementes compradas de Won para separar as visitas aos
    /// vendedores.</summary>
    public bool FromWon => Seed is 0x26 or 0x2B or 0x30;
    /// <summary>Conta as colheitas possíveis até o último dia da estação, inclusive. O primeiro dia é
    /// 1.</summary>
    public int Harvests(int day) => day + Days > 30 ? 0 : Repeat == 0 ? 1 : 1 + (30 - day - Days) / Repeat;
    /// <summary>Retorna o último dia previsto de colheita ou zero se o primeiro ciclo exceder a
    /// estação.</summary>
    public int LastDay(int day) => Harvests(day) == 0 ? 0 : day + Days + Repeat * (Harvests(day) - 1);
}

/// <summary>Canteiro de 3 × 3 ancorado no canto superior esquerdo. Cada bit de Mask representa uma muda em
/// ordem de linha.</summary>
public sealed record AgricultureBed(int Origin, int Seed, int Mask, bool Locked)
{
    /// <summary>Máscaras de nove e oito mudas. Em <c>Open</c>, o bit 1 livre dá acesso ao centro.</summary>
    public const int Full = 511, Open = Full - 2;
    /// <summary>Quantidade de mudas, independente do número de colheitas.</summary>
    public int Count => System.Numerics.BitOperations.PopCount((uint)Mask);
    /// <summary>Exige espaço para o quadrado inteiro, mesmo que alguns bits da máscara estejam
    /// livres.</summary>
    public static bool ValidOrigin(int cell) => cell is >= 0 and < AgriculturePlanner.Size &&
        cell % FarmOverlay.Columns <= FarmOverlay.Columns - 3 && cell / FarmOverlay.Columns <= FarmOverlay.Rows - 3;
    /// <summary>Converte um bit local em posição linear na grade externa de 45 colunas.</summary>
    public static int Cell(int origin, int bit) => origin + bit % 3 + bit / 3 * FarmOverlay.Columns;
    /// <summary>Percorre só as células plantadas. Uma passagem dentro do canteiro permanece livre.</summary>
    public IEnumerable<int> Cells()
    {
        for (int bit = 0; bit < 9; bit++)
            if ((Mask & (1 << bit)) != 0) yield return Cell(Origin, bit);
    }
}

/// <summary>Desenho do campo, passagens protegidas, limite de lotes e saldo que deve sobrar depois das
/// compras.</summary>
public sealed record AgricultureLayout(AgricultureStrategy Strategy, AgricultureBed[] Beds, int[] Corridors,
    int MaxBeds = 6, int CashReserve = 0)
{
    /// <summary>Começa na estratégia equilibrada, sem canteiros nem corredores
    /// reservados.</summary>
    public static AgricultureLayout Empty => new(AgricultureStrategy.Balanced, [], []);
}

/// <summary>Projeção para uma estação. Issues reúne os impedimentos para publicar o plano na
/// Jornada.</summary>
public sealed record AgricultureResult(int Cost, int Revenue, int ReserveUnits, int Waterings, int Visits,
    int First, int Last, int Harvests, int Packets, string[] Issues)
{
    /// <summary>Saldo projetado em G depois de descontar os pacotes a comprar. Unidades reservadas
    /// não geram receita.</summary>
    public int Profit => Revenue - Cost;
    /// <summary>Indica que a simulação não encontrou impedimentos para enviar o plano à
    /// Jornada.</summary>
    public bool Valid => Issues.Length == 0;
}

/// <summary>Simulação de uma semeadura por canteiro, com rega diária até a última colheita.
/// Valores unitários de farm_tables.c (596–624, 658–686). Noites da soma das fases (499–514).
/// Recrescimento desde regrowStage, mais uma noite pelo FIELD_TILE_SKIP_DAY do campo.
/// https://github.com/coalslav/hmbtn-decomp/blob/a2dd23e4/src/main/game/farm_tables.c#L499
/// https://github.com/coalslav/hmbtn-decomp/blob/a2dd23e4/src/overlay/11_GF_FARM/field/field.c#L653
/// As publicações divergem. As datas são estimativas, sem previsão de chuva ou perdas.
/// https://harvestmoonbtn.com.br/guia-de-producao
/// https://h-moon.ir/en/back-to-nature-guide/farm/
/// https://www.harvestmoonbacktonatureguide.com/crops.html (vendedores e requisitos)
/// </summary>
public static partial class AgriculturePlanner
{
    /// <summary>Número de células da grade linear usada pelo terreno, pelos canteiros e pelos
    /// corredores.</summary>
    public const int Size = FarmOverlay.Columns * FarmOverlay.Rows;
    /// <summary>Rótulos na ordem de <see cref="AgricultureStrategy"/>, usada pelos
    /// seletores.</summary>
    public static readonly string[] Names =
        ["Lucro máximo", "Esforço mínimo", "Jornada", "Conclusão 100%", "Relacionamentos", "Equilibrada"];
    /// <summary>Tabela contígua de sementes de 0x22 a 0x30. A posição é parte do mapeamento dos
    /// itens.</summary>
    public static readonly AgricultureCrop[] Crops =
    [
        new(0x22, "Nabo", 120, 60, 4, 0), new(0x23, "Batata", 150, 80, 7, 0),
        new(0x24, "Pepino", 200, 60, 9, 6), new(0x25, "Morango", 150, 30, 8, 6, true),
        new(0x26, "Repolho", 500, 250, 14, 0), new(0x27, "Tomate", 200, 60, 9, 4),
        new(0x28, "Milho", 300, 100, 14, 4), new(0x29, "Cebola", 150, 80, 7, 0),
        new(0x2A, "Abóbora", 500, 250, 14, 0, true), new(0x2B, "Abacaxi", 1000, 500, 20, 6),
        new(0x2C, "Berinjela", 120, 80, 9, 4), new(0x2D, "Cenoura", 300, 120, 7, 0),
        new(0x2E, "Batata-doce", 300, 120, 5, 3), new(0x2F, "Espinafre", 200, 80, 5, 0, true),
        new(0x30, "Pimentão", 150, 40, 7, 3)
    ];
    /// <summary>Resolve um ID de semente já validado no intervalo de 0x22 a 0x30.</summary>
    public static AgricultureCrop Crop(int seed) => Crops[seed - 0x22];
    /// <summary>Para a compra de sementes especiais, exige ao menos 100 unidades enviadas de cada
    /// cultura comum da mesma estação.</summary>
    public static bool Unlocked(AgricultureInput input, AgricultureCrop crop) =>
        !crop.Special || Crops.Where(c => c.Season == crop.Season && !c.Special)
            .All(c => input.Shipped?.GetValueOrDefault(c.Seed) >= 100);
    /// <summary>Retorna os pacotes utilizáveis por semente. Estoque ausente ou negativo não gera
    /// desconto na compra.</summary>
    private static int Packs(AgricultureInput input, int seed) =>
        Math.Max(0, input.Seeds?.GetValueOrDefault(seed) ?? 0);
    /// <summary>Separa as unidades destinadas ao objetivo da estratégia antes de calcular a venda.</summary>
    public static int Reserve(AgricultureStrategy strategy, int count) =>
        Math.Min(count, strategy switch
        {
            AgricultureStrategy.Gifts => 3,
            AgricultureStrategy.Journey => 2,
            AgricultureStrategy.Balanced => 1,
            _ => 0
        });

    /// <summary>Confere a geometria e os limites de um plano, inclusive quando foi carregado de disco sem
    /// leitura do jogo.</summary>
    public static bool WellFormed(AgricultureLayout? layout)
    {
        if (layout is not { Beds.Length: <= Size, Corridors.Length: <= Size, MaxBeds: >= 1 and <= 125,
                CashReserve: >= 0 and <= 9999999 } || !Enum.IsDefined(layout.Strategy)) return false;
        var occupied = new bool[Size];
        foreach (int cell in layout.Corridors)
        {
            if ((uint)cell >= Size || occupied[cell]) return false;
            occupied[cell] = true;
        }
        foreach (var bed in layout.Beds)
        {
            if (bed is null || !AgricultureBed.ValidOrigin(bed.Origin) || bed.Seed is < 0x22 or > 0x30 ||
                bed.Mask is <= 0 or > AgricultureBed.Full) return false;
            foreach (int cell in bed.Cells())
            {
                if (occupied[cell]) return false;
                occupied[cell] = true;
            }
        }
        return true;
    }

    /// <summary>Estima compras, colheitas e trabalho com o terreno atual. O jogador pode examinar os
    /// conflitos mesmo se o plano não puder ser publicado.</summary>
    public static AgricultureResult Evaluate(AgricultureInput input, AgricultureLayout layout)
    {
        var problems = new HashSet<string>();
        if (!input.Valid || !WellFormed(layout))
            return new(0, 0, 0, 0, 0, 0, 0, 0, 0, ["Dados do terreno ou plano inválidos."]);
        if (input.Season == 3) problems.Add("No inverno não há plantio externo.");
        if (layout.Beds.Length == 0) problems.Add("Nenhum canteiro viável selecionado.");
        if (layout.Beds.Length > layout.MaxBeds) problems.Add("O limite de canteiros é menor que a área protegida.");
        var prices = new PortOptions { HardMode = input.HardMode };
        int cost = 0, revenue = 0, reserves = 0, watering = 0, harvests = 0, first = 31, last = 0, packets = 0;
        var ground = (bool[])input.Available.Clone();
        // Agrupar pela semente evita descontar o estoque disponível mais de uma vez.
        foreach (var group in layout.Beds.GroupBy(b => b.Seed))
        {
            var crop = Crop(group.Key);
            int buy = Math.Max(0, group.Count() - Packs(input, group.Key));
            if (buy > 0 && !Unlocked(input, crop)) problems.Add($"{crop.Name} · semente especial sem desbloqueio confirmado.");
            if (input.Season != crop.Season) problems.Add($"{crop.Name} · fora de estação.");
            int cycles = crop.Harvests(input.Day);
            if (cycles == 0) problems.Add($"{crop.Name} · não amadurece até o dia 30.");
            packets += buy;
            cost += buy * prices.Buy(crop.Cost);
            foreach (var bed in group)
            {
                foreach (int cell in bed.Cells())
                {
                    if (!ground[cell]) problems.Add($"{crop.Name} · terreno ocupado em {Position(cell)}.");
                    ground[cell] = false;
                }
                if (cycles == 0 || input.Season != crop.Season) continue;
                // A reserva é por canteiro, aplicada à soma de suas colheitas e descontada antes da venda.
                int units = bed.Count * cycles, held = Reserve(layout.Strategy, units);
                revenue += prices.Sell(crop.Sale) * (units - held);
                reserves += held;
                harvests += units;
                first = Math.Min(first, input.Day + crop.Days);
                last = Math.Max(last, crop.LastDay(input.Day));
                watering += bed.Count * (crop.LastDay(input.Day) - input.Day);
            }
        }
        if (!input.CropWalk && !Reachable(ground, layout.Beds))
            problems.Add("Sem passagem até uma ou mais mudas. Abra um corredor.");
        if (cost + layout.CashReserve > input.Money)
            problems.Add($"Faltam {cost + layout.CashReserve - input.Money:N0} G, incluindo a reserva.");
        return new(cost, revenue, reserves, watering, Math.Max(0, last - input.Day),
            first > 30 ? 0 : first, last, harvests, packets, problems.ToArray());
    }

    /// <summary>Converte o índice a partir de zero na coluna e linha numeradas a partir de um na
    /// interface.</summary>
    public static string Position(int cell) => $"C{cell % FarmOverlay.Columns + 1} L{cell / FarmOverlay.Columns + 1}";

    /// <summary>Verifica se cada muda tem ao menos uma face acessível a partir da borda da
    /// plantação.</summary>
    /// <remarks>Considera o acesso a pé, sem pressupor saltos ou ajuda de duendes.</remarks>
    private static bool Reachable(bool[] ground, AgricultureBed[] beds)
    {
        const int width = FarmOverlay.Columns;
        var reached = new bool[Size];
        var queue = new Queue<int>();
        void Enter(int cell)
        {
            if (ground[cell] && !reached[cell]) { reached[cell] = true; queue.Enqueue(cell); }
        }
        static bool Edge(int cell) => cell < width || cell >= Size - width || cell % width is 0 or width - 1;
        // A busca parte de todas as entradas possíveis. Um espaço livre isolado entre canteiros não dá
        // acesso.
        for (int cell = 0; cell < Size; cell++) if (Edge(cell)) Enter(cell);
        while (queue.TryDequeue(out int i))
        {
            if (i >= width) Enter(i - width);
            if (i < Size - width) Enter(i + width);
            if (i % width != 0) Enter(i - 1);
            if (i % width != width - 1) Enter(i + 1);
        }
        return beds.SelectMany(b => b.Cells()).All(i =>
            Edge(i) || reached[i - 1] || reached[i + 1] || reached[i - width] || reached[i + width]);
    }
}
