namespace Refarmed.Tools;

// A simulação só produz um desenho. AgricultureStore.cs controla a seleção que gera tarefas na Jornada.
// Ao adicionar uma estratégia, atualize os rótulos em Agriculture.cs na ordem do enum e
// revise o cálculo das reservas.
public static partial class AgriculturePlanner
{
    /// <summary>Compara o número absoluto da estação para separar, por exemplo, a primavera de anos
    /// diferentes.</summary>
    public static bool SameSeason(AgricultureInput? old, AgricultureInput input) =>
        old != null && old.JourneyId == input.JourneyId && old.FarmToken == input.FarmToken &&
        old.Date / 30 == input.Date / 30;

    /// <summary>Detecta mudanças de dia, preços, terreno ou estoque que tornam uma prévia
    /// desatualizada.</summary>
    public static bool StillCurrent(AgricultureInput input, AgricultureInput? latest) =>
        latest is { Valid: true } && SameSeason(input, latest) && input.Date == latest.Date &&
        latest.Money == input.Money && latest.HardMode == input.HardMode && latest.CropWalk == input.CropWalk &&
        latest.Available.SequenceEqual(input.Available) && Crops.All(c =>
            latest.Seeds?.GetValueOrDefault(c.Seed) == input.Seeds?.GetValueOrDefault(c.Seed) &&
            latest.Shipped?.GetValueOrDefault(c.Seed) == input.Shipped?.GetValueOrDefault(c.Seed));

    /// <summary>Relaciona cada semente à quantidade de pacotes para semear hoje. Compras antecipadas
    /// ficam de fora. Sem uma meta numérica, o cálculo usa as menções do roteiro na
    /// estação.</summary>
    private static Dictionary<int, int> Targets(AgricultureInput input)
    {
        var targets = new Dictionary<int, int>();
        if (!JourneyRoutes.Names.Contains(input.Route)) return targets;
        void Add(int seed, int count) => targets[seed] = targets.GetValueOrDefault(seed) + count;
        foreach (var g in JourneyRoutes.ForDay(input.Route, input.Date / 120 + 1, input.Season, input.Day))
        {
            switch (g.Id)
            {
                case "normal-88": Add(0x24, 2); break;
                case "normal-100" or "normal-113" or "normal-120" or "normal-126" or "normal-136": Add(0x22, 5); break;
                case "normal-183": Add(0x2B, 3); Add(0x28, 3); Add(0x27, 3); break;
                case "normal-268": Add(0x2E, 9); break;
                case "normal-423": Add(0x26, 6); break;
                case "normal-427": Add(0x24, 3); Add(0x22, 1); Add(0x23, 4); break;
                case "expert-91b": Add(0x26, 4); break;
                case "expert-101": Add(0x24, 1); break;
                case "expert-195": Add(0x2B, 16); break;
                case "expert-273": Add(0x2E, 16); break;
                case "master-98a" or "ultimate-212b": Add(0x24, 1); Add(0x22, 3); break;
                case "master-125b-12" or "master-125b-13" or "master-125b-14": Add(0x26, 5); break;
                case "master-253a": Add(0x2B, 16); Add(0x28, 4); Add(0x27, 3); Add(0x29, 1); break;
                case "ultimate-275-13" or "ultimate-275-14": Add(0x26, 10); Add(0x22, 7); break;
                case "ultimate-281c-15" or "ultimate-281c-16": Add(0x26, 10); break;
                case "ultimate-509a-1" or "ultimate-509a-2" or "ultimate-509a-3": Add(0x2B, 10); break;
                case "ultimate-509b": Add(0x28, 4); Add(0x27, 3); Add(0x29, 12); break;
                case "ultimate-702": Add(0x2E, 40); Add(0x2C, 5); Add(0x2D, 12); Add(0x30, 4); break;
            }
        }
        return targets;
    }

    /// <summary>Explica ao jogador as diferenças entre a quantidade pedida pelo roteiro e os lotes
    /// viáveis.</summary>
    public static string CompareRoute(AgricultureInput input, AgricultureLayout plan)
    {
        if (plan.Strategy != AgricultureStrategy.Journey) return "";
        var targets = Targets(input);
        if (targets.Count == 0) return $"{input.Route} · sem lote quantificado para hoje. Sugestões para a estação.";
        var balance = input.Money - plan.CashReserve - Evaluate(input, plan).Cost;
        var prices = new PortOptions { HardMode = input.HardMode };
        var lines = new List<string>();
        foreach (var (id, wanted) in targets)
        {
            var crop = Crop(id);
            int count = plan.Beds.Count(b => b.Seed == id);
            string label = $"{crop.Name} · {input.Route} pede {wanted} · plano {count}";
            if (count < wanted)
            {
                string reason = crop.Harvests(input.Day) == 0 ? "fim da estação" :
                    count >= Packs(input, id) && balance < prices.Buy(crop.Cost) ? "saldo livre insuficiente" :
                    plan.Beds.Length >= plan.MaxBeds ? "limite de canteiros" : "falta de espaço com acesso";
                label += $" · faltam {wanted - count} por {reason}";
            }
            lines.Add(label);
        }
        return string.Join("\n", lines);
    }

    /// <summary>Adota a quantidade sugerida para hoje dentro dos limites iniciais do editor.</summary>
    public static AgricultureLayout StartingLayout(AgricultureInput input) =>
        AgricultureLayout.Empty with { MaxBeds = Math.Clamp(Targets(input).Values.Sum(), 6, 125) };

    /// <summary>Busca origens livres sem ocupar corredores. Rejeita a tentativa se ela isolar uma muda já
    /// planejada.</summary>
    private static List<int> Space(AgricultureInput input, AgricultureBed[] fixedBeds, int[] corridors, int limit)
    {
        var ground = (bool[])input.Available.Clone();
        var reserved = new bool[Size];
        foreach (int i in corridors) reserved[i] = true;
        foreach (var bed in fixedBeds)
            foreach (int i in bed.Cells()) ground[i] = false;
        var all = fixedBeds.ToList();
        int mask = input.CropWalk ? AgricultureBed.Full : AgricultureBed.Open;
        List<int> slots = [];
        for (int origin = 0; origin < Size && slots.Count < limit; origin++)
        {
            if (!AgricultureBed.ValidOrigin(origin)) continue;
            var bed = new AgricultureBed(origin, 0x22, mask, false);
            if (bed.Cells().Any(i => !ground[i] || reserved[i])) continue;
            // Sem caminhar pelo cultivo, reservar um corredor ao redor dos lotes.
            if (!input.CropWalk)
            {
                int x = origin % FarmOverlay.Columns, y = origin / FarmOverlay.Columns;
                if (all.Any(b => Math.Abs(x - b.Origin % FarmOverlay.Columns) < 4 &&
                                 Math.Abs(y - b.Origin / FarmOverlay.Columns) < 4)) continue;
            }
            foreach (int i in bed.Cells()) ground[i] = false;
            all.Add(bed);
            if (!input.CropWalk && !Reachable(ground, all.ToArray()))
            {
                all.RemoveAt(all.Count - 1);
                foreach (int i in bed.Cells()) ground[i] = true;
                continue;
            }
            slots.Add(origin);
        }
        return slots;
    }

    /// <summary>Os canteiros manuais e corredores são restrições, mesmo quando o campo real mudou.</summary>
    public static AgricultureLayout Calculate(AgricultureInput input, AgricultureLayout current, AgricultureStrategy strategy)
    {
        if (!input.Valid || !WellFormed(current) || !Enum.IsDefined(strategy))
            throw new ArgumentException("Não foi possível simular com este terreno.");
        var prices = new PortOptions { HardMode = input.HardMode };
        // Reserve terreno, orçamento e pacotes dos canteiros protegidos antes de avaliar novos lotes.
        var fixedBeds = current.Beds.Where(b => b.Locked).ToArray();
        var layout = current with { Strategy = strategy, Beds = fixedBeds };
        var crops = Crops.Where(c => c.Season == input.Season && c.Harvests(input.Day) > 0).ToArray();
        int cash = input.Money - layout.CashReserve - Evaluate(input, layout).Cost;
        int max = strategy == AgricultureStrategy.Effort ? 1 : layout.MaxBeds;
        if (cash < 0 || max <= fixedBeds.Length || crops.Length == 0) return layout;
        List<int> space = Space(input, fixedBeds, layout.Corridors, max - fixedBeds.Length);
        if (space.Count == 0) return layout;
        int mask = input.CropWalk ? AgricultureBed.Full : AgricultureBed.Open;
        int plants = input.CropWalk ? 9 : 8;
        var counts = Crops.ToDictionary(c => c.Seed, c => fixedBeds.Count(b => b.Seed == c.Seed));
        int Units(AgricultureCrop crop) => plants * crop.Harvests(input.Day);
        int Gross(AgricultureCrop crop) => prices.Sell(crop.Sale) * (Units(crop) - Reserve(strategy, Units(crop)));
        // O custo marginal é zero enquanto houver estoque. O sentinela exclui compras ainda
        // bloqueadas.
        int Price(AgricultureCrop crop) => counts[crop.Seed] < Packs(input, crop.Seed) ? 0 :
            Unlocked(input, crop) ? prices.Buy(crop.Cost) : int.MaxValue;
        var planned = fixedBeds.ToList();
        void Place(AgricultureCrop c)
        {
            planned.Add(new(space[planned.Count - fixedBeds.Length], c.Seed, mask, false));
            cash -= Price(c);
            counts[c.Seed]++;
        }
        if (strategy == AgricultureStrategy.Profit)
        {
            var options = crops.Select(c => new Option(c, Gross(c), prices.Buy(c.Cost), Unlocked(input, c),
                Math.Max(0, Packs(input, c.Seed) - counts[c.Seed]))).ToArray();
            foreach (var c in BestProfit(options, cash, space.Count)) Place(c);
        }
        else
        {
            var targets = strategy == AgricultureStrategy.Journey ? Targets(input) : [];
            // Sem quantidades explícitas, menções no roteiro da estação dão mais peso às tarefas já
            // iniciadas.
            var route = strategy == AgricultureStrategy.Journey && JourneyRoutes.Names.Contains(input.Route)
                ? JourneyRoutes.All(input.Route).Where(g => g.Year == input.Date / 120 + 1 && g.Season == input.Season &&
                    g.EndDay >= input.Day && !g.Spoiler).ToList() : [];
            int RouteWeight(AgricultureCrop c) => route.Sum(g => (g.Title + " " + g.Details)
                .Contains(c.Name, StringComparison.OrdinalIgnoreCase) ? g.StartDay <= input.Day ? 5 : 1 : 0);
            var need = crops.ToDictionary(c => c.Seed, RouteWeight);
            // Reavalie a prioridade a cada escolha. Um lote adicional pode satisfazer uma meta ou reduzir a
            // demanda.
            double Rank(AgricultureCrop c)
            {
                int n = counts[c.Seed];
                int margin = Gross(c) - Price(c);
                int effort = (c.LastDay(input.Day) - input.Day) * plants + Units(c);
                int missing = Math.Max(0, 100 - (input.Shipped?.GetValueOrDefault(c.Seed) ?? 0) - n * Units(c));
                return strategy switch
                {
                    AgricultureStrategy.Effort => -effort * 10000d + margin,
                    AgricultureStrategy.Journey when targets.Count > 0 => (double)targets[c.Seed] / (n + 1),
                    AgricultureStrategy.Journey => 100000d * need[c.Seed] / (n + 1) + margin,
                    AgricultureStrategy.Completion => (c.Special ? 0 : missing * 10000d) + margin,
                    AgricultureStrategy.Gifts => 10000d * (input.GiftWeights?.GetValueOrDefault(c.Seed) ?? 1)
                        / (n + 1) + margin,
                    _ => (double)margin / effort / (n + 1) + 1d / c.Days
                };
            }
            for (int i = 0; i < space.Count; i++)
            {
                var crop = crops.Where(c => Price(c) <= cash && (targets.Count == 0 || targets.GetValueOrDefault(c.Seed) > counts[c.Seed]) &&
                    (strategy is AgricultureStrategy.Journey or AgricultureStrategy.Completion or AgricultureStrategy.Gifts ||
                     Gross(c) > Price(c))).OrderByDescending(Rank).FirstOrDefault();
                if (crop is null) break;
                Place(crop);
            }
        }
        return layout with { Beds = planned.ToArray() };
    }

    /// <summary>Descreve receita, preço, permissão de compra e estoque de uma cultura. É possível
    /// semear pacotes guardados antes da liberação na loja.</summary>
    private sealed record Option(AgricultureCrop Crop, int Revenue, int Price, bool Buyable, int Stock);
    /// <summary>Registra o lucro de uma combinação e a escolha anterior. Esse encadeamento permite
    /// reconstruir os lotes sem copiar o plano a cada comparação.</summary>
    private sealed record Choice(Option? Crop, int Profit, Choice? Prior);

    /// <summary>Resolve o problema da mochila com limites de vagas e orçamento. Para cada número de
    /// compras, retém o melhor lucro por custo e combina o resultado com os pacotes em estoque que
    /// ainda cabem.</summary>
    private static IEnumerable<AgricultureCrop> BestProfit(Option[] offers, int budget, int slots)
    {
        var free = offers.OrderByDescending(o => o.Revenue)
            .SelectMany(o => Enumerable.Repeat(o, Math.Min(o.Stock, slots))).Take(slots).ToArray();
        var paid = offers.Where(o => o.Buyable && o.Revenue > o.Price).ToArray();
        Choice best = new(null, 0, null);
        int used = 0, bonus = free.Sum(o => o.Revenue);
        int bestTotal = bonus;
        // Cada camada representa um número exato de compras. A chave é o gasto acumulado em G.
        var layer = new Dictionary<int, Choice> { [0] = best };
        for (int count = 1; count <= slots && layer.Count > 0; count++)
        {
            // Uma vaga usada por compra pode deslocar o pacote gratuito de menor receita ainda selecionado.
            if (slots - count < free.Length) bonus -= free[slots - count].Revenue;
            var next = new Dictionary<int, Choice>();
            foreach (var (cost, choice) in layer)
            foreach (var offer in paid)
            {
                int total = cost + offer.Price;
                int profit = choice.Profit + offer.Revenue - offer.Price;
                if (total > budget || next.TryGetValue(total, out var old) && old.Profit >= profit) continue;
                var item = new Choice(offer, profit, choice);
                next[total] = item;
                if (profit + bonus <= bestTotal) continue;
                best = item;
                bestTotal = profit + bonus;
                used = count;
            }
            layer = next;
        }
        foreach (var stock in free.Take(slots - used)) yield return stock.Crop;
        for (var item = best; item.Crop != null; item = item.Prior!) yield return item.Crop.Crop;
    }
}

/// <summary>Cada edição concluída é uma operação reversível, inclusive mover e refazer um canteiro.</summary>
public sealed class AgricultureEditor(AgricultureLayout layout)
{
    /// <summary>Plano em edição. Trate os vetores como imutáveis, pois o histórico retém
    /// referências aos planos anteriores.</summary>
    public AgricultureLayout Layout { get; private set; } = layout;
    private readonly List<AgricultureLayout> undo = [], redo = [];
    /// <summary>Indica se há uma versão anterior à edição atual.</summary>
    public bool CanUndo => undo.Count != 0;
    /// <summary>Indica se uma edição desfeita pode ser restaurada antes de uma nova
    /// alteração.</summary>
    public bool CanRedo => redo.Count != 0;

    /// <summary>Registra uma edição completa no histórico de até 100 passos e invalida o caminho de
    /// refazer.</summary>
    public void Replace(AgricultureLayout value)
    {
        if (!AgriculturePlanner.WellFormed(value)) throw new ArgumentException("Plano inválido.");
        if (value == Layout) return;
        if (undo.Count >= 100) undo.RemoveAt(0);
        undo.Add(Layout);
        redo.Clear();
        Layout = value;
    }

    /// <summary>Transfere o estado atual entre as duas pilhas sem apagar o restante do histórico.</summary>
    private void Restore(List<AgricultureLayout> from, List<AgricultureLayout> to)
    {
        if (from.Count == 0) return;
        to.Add(Layout);
        Layout = from[^1];
        from.RemoveAt(from.Count - 1);
    }
    /// <summary>Recua uma edição quando possível, preservando a versão atual para
    /// refazer.</summary>
    public void Undo() => Restore(undo, redo);
    /// <summary>Recupera a última edição desfeita se ainda estiver disponível.</summary>
    public void Redo() => Restore(redo, undo);

    /// <summary>Procura a célula entre as mudas plantadas. Uma abertura na máscara não pertence ao
    /// canteiro.</summary>
    public AgricultureBed? At(int cell) => Array.Find(Layout.Beds, b => b.Cells().Contains(cell));

    /// <summary>Insere ou move um canteiro como uma única operação protegida. O espaço liberado fica
    /// reservado como passagem.</summary>
    public void Put(int start, int seed, int mask, AgricultureBed? replacing = null)
    {
        if (!AgricultureBed.ValidOrigin(start) || mask is <= 0 or > AgricultureBed.Full || seed is < 0x22 or > 0x30)
            throw new ArgumentException("Use um canteiro de até 3 × 3 inteiramente dentro do mapa.");
        if (replacing != null && !Layout.Beds.Contains(replacing))
            throw new ArgumentException("Selecione novamente o canteiro.");
        var other = Layout.Beds.Where(b => b != replacing).ToArray();
        var next = new AgricultureBed(start, seed, mask, true);
        var cells = next.Cells().ToHashSet();
        if (other.Any(b => b.Cells().Any(cells.Contains)))
            throw new ArgumentException("Já existe um canteiro nessa posição.");
        var corridors = Layout.Corridors.Concat(replacing?.Cells() ?? []).Except(cells).ToArray();
        Replace(Layout with { Beds = [.. other, next], Corridors = corridors });
    }

    /// <summary>Abre uma passagem na célula ou remove o canteiro inteiro, preservando a área livre no próximo
    /// cálculo.</summary>
    public void Erase(int cell, bool whole)
    {
        if ((uint)cell >= AgriculturePlanner.Size) return;
        var bed = At(cell);
        var others = Layout.Beds.Where(b => b != bed).ToList();
        if (!whole && bed != null && bed.Count > 1)
        {
            int offset = cell - bed.Origin;
            int bit = offset / FarmOverlay.Columns * 3 + offset % FarmOverlay.Columns;
            others.Add(bed with { Mask = bed.Mask & ~(1 << bit), Locked = true });
        }
        int[] cleared = whole && bed != null ? bed.Cells().ToArray() : [cell];
        Replace(Layout with { Beds = others.ToArray(), Corridors = Layout.Corridors.Union(cleared).ToArray() });
    }

    /// <summary>Libera manualmente o canteiro ou corredor escolhido para participar do próximo
    /// recálculo.</summary>
    public void Unlock(int cell)
    {
        if (At(cell) is { Locked: true } bed)
            Replace(Layout with { Beds = Layout.Beds.Select(b => b == bed ? b with { Locked = false } : b).ToArray() });
        else if (Layout.Corridors.Contains(cell))
            Replace(Layout with { Corridors = Layout.Corridors.Where(i => i != cell).ToArray() });
    }
}
