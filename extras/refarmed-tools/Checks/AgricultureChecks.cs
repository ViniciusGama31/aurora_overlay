using Refarmed.Tools;
using static Refarmed.Tools.AgriculturePlanner;

/// <summary>Cenários do planejador com terrenos artificiais, orçamento, rotas e edições protegidas.</summary>
internal static class AgricultureChecks
{
    /// <summary>Compara as seis estratégias e verifica a consistência entre simulação, histórico do editor e
    /// previsões da Jornada.</summary>
    internal static void Run()
    {
        int checks = 0;
        void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Planejamento agrícola · " + label);
            checks++;
        }
        // Comece com a grade livre e o mesmo orçamento para todas as estratégias. A data é um índice
        // iniciado em zero.
        var first = new AgricultureInput(Guid.NewGuid().ToString("N"), "campo", 0, 10000, false, false, 1,
            Enumerable.Repeat(true, Size).ToArray());
        var defaults = AgricultureLayout.Empty;
        // Varie a estação e a estratégia mantendo o mesmo terreno para separar escolha de cultura e
        // geometria.
        foreach (var strategy in Enum.GetValues<AgricultureStrategy>())
        foreach (int date in new[] { 1, 30, 60 })
        {
            var input = first with { Date = date };
            var layout = Calculate(input, defaults, strategy);
            Require(Evaluate(input, layout).Valid && layout.Beds.Length > 0 && layout.Beds.All(b =>
                Crop(b.Seed).Season == input.Season && b.Count == 8 && !b.Locked), $"{strategy} · {date}");
        }
        // O nabo de referência ocupa oito células e exige quatro regas por célula antes da colheita no dia 5.
        var one = defaults with { MaxBeds = 1, Strategy = AgricultureStrategy.Profit };
        var patch = new AgricultureBed(0, 0x22, AgricultureBed.Open, false);
        var turnip = one with { Beds = [patch] };
        Require(Evaluate(first, turnip) is { Cost: 120, Revenue: 480, Profit: 360, First: 5, Last: 5, Waterings: 32 },
            "nabo, plantio dia 1");
        Require(Evaluate(first with { HardMode = true }, turnip) is { Cost: 180, Revenue: 336 }, "preços difíceis por unidade");
        Require(Evaluate(first with { Date = 25 }, turnip) is { Valid: true, Last: 30 } &&
            !Evaluate(first with { Date = 26 }, turnip).Valid, "limite da estação");
        Require(!Evaluate(first with { Date = 30 }, turnip).Valid, "estação diferente");
        Require(Calculate(first with { Date = 90 }, defaults, AgricultureStrategy.Profit).Beds.Length == 0, "inverno");
        Require(Calculate(first with { Money = 119 }, one, AgricultureStrategy.Profit).Beds.Length == 0, "saldo insuficiente");
        Require(Calculate(first with { Money = 620 }, one with { CashReserve = 500 }, AgricultureStrategy.Profit)
            .Beds.Single().Seed == 0x22, "reserva financeira");
        // Separe o requisito de compra do direito de usar um pacote de sementes já disponível.
        var free = first with { Money = 0, Seeds = new Dictionary<int, int> { [0x25] = 1 } };
        Require(Calculate(free, defaults, AgricultureStrategy.Profit).Beds.Single().Seed == 0x25, "não comprar semente bloqueada");
        var strawberry = one with { Beds = [patch with { Seed = 0x25 }] };
        Require(!Evaluate(first, strawberry).Valid && Evaluate(free, strawberry) is { Cost: 0, Valid: true },
            "pacote em estoque independe do desbloqueio");
        Require(Evaluate(first with { Shipped = new Dictionary<int, int>
            { [0x22] = 100, [0x23] = 100, [0x24] = 100, [0x26] = 100 } }, strawberry).Valid, "quatro culturas vendidas");
        Require(Evaluate(first with { Date = 60 }, one with { Beds = [patch with { Seed = 0x2E }] }) is
            { First: 6, Last: 30, Harvests: 72 }, "batata-doce sem atravessar a estação");
        // Sem a opção de atravessar plantas, o centro ocupado de uma grade 3 × 3 pode impedir o acesso.
        Require(Calculate(first with { CropWalk = true }, one, AgricultureStrategy.Profit).Beds.Single().Count == 9,
            "passar pela lavoura");
        Require(!Evaluate(first, one with { Beds = [patch with { Mask = AgricultureBed.Full }] }).Valid,
            "muda central sem passagem no cultivo");
        Require(Calculate(first with { Date = 29 }, defaults, AgricultureStrategy.Profit).Beds.Length == 0,
            "sem previsão de colheita se plantar no último dia");
        // Duas plantações e uma passagem manuais devem sobreviver a qualquer estratégia de preenchimento.
        var summer = first with { Date = 31, Route = "Expert", Money = 8400 };
        var tomatoes = new AgricultureEditor(defaults with { MaxBeds = 12 });
        tomatoes.Put(0, 0x27, AgricultureBed.Open);
        tomatoes.Put(4, 0x27, AgricultureBed.Open);
        tomatoes.Erase(8, false);
        var beforeCompare = tomatoes.Layout;
        foreach (var strategy in Enum.GetValues<AgricultureStrategy>())
        {
            var choice = Calculate(summer, tomatoes.Layout, strategy);
            Require(choice.Beds.Take(2).SequenceEqual(beforeCompare.Beds) && choice.Corridors.Contains(8)
                && choice.Beds.All(b => !b.Cells().Contains(8)) && Evaluate(summer, choice).Valid,
                "dois tomates e corredor manuais, estratégia " + strategy);
        }
        var summerPlan = Calculate(summer, tomatoes.Layout, AgricultureStrategy.Journey);
        Require(tomatoes.Layout == beforeCompare && summerPlan.Beds.Count(b => b.Seed == 0x2B) == 8 &&
            Evaluate(summer, summerPlan).Cost == 8400, "dez espaços, orçamento para oito abacaxis após proteger dois tomates");
        // Mude uma condição por vez entre o cálculo e a publicação. Uma prévia antiga não serve de
        // autorização.
        var shortCash = summer with { Money = 399 };
        var overlap = summer with { Available = summer.Available.ToArray() };
        overlap.Available[0] = false;
        Require(!StillCurrent(summer, overlap) && !StillCurrent(summer, shortCash) &&
            !StillCurrent(summer, summer with { Date = 32 }) && !StillCurrent(summer, summer with { FarmToken = "outra" }),
            "exigir nova leitura antes de publicar com outro saldo, data, terreno ou fazenda");
        tomatoes.Replace(Calculate(shortCash, summerPlan, AgricultureStrategy.Profit));
        Require(!Evaluate(shortCash, tomatoes.Layout).Valid && tomatoes.Layout.Beds.SequenceEqual(beforeCompare.Beds),
            "saldo abaixo do custo dos protegidos sinaliza inviabilidade");
        tomatoes.Undo();
        Require(tomatoes.Layout == beforeCompare, "desfazer recálculo inviável");
        tomatoes.Redo();
        Require(!Evaluate(shortCash, tomatoes.Layout).Valid && tomatoes.Layout.Corridors.Contains(8),
            "refazer recálculo preserva o corredor");
        // Três linhas de 36 células acomodam doze quadrados 3 × 3, abaixo da quantidade pedida no roteiro.
        var limited = summer with { Money = 30000, CropWalk = true, Available = new bool[Size] };
        for (int y = 0; y < 3; y++) Array.Fill(limited.Available, true, y * FarmOverlay.Columns, 36);
        var itinerary = Calculate(limited, StartingLayout(limited), AgricultureStrategy.Journey);
        string comparison = CompareRoute(limited, itinerary);
        Require(itinerary.Beds.Length == 12 && itinerary.Beds.All(b => b.Seed == 0x2B) &&
            comparison.Contains("16") && comparison.Contains("12") && comparison.Contains("espaço"), "Expert pede 16, cabem 12");
        var two = one with { MaxBeds = 2 };
        var budget = first with { Money = 650 };
        var optimal = Calculate(budget, two, AgricultureStrategy.Profit);
        // Enumere as combinações de duas culturas para conferir o ótimo financeiro sem repetir o
        // algoritmo de busca.
        var feasible = from a in Crops.Take(5) from b in Crops.Take(5)
                       let result = Evaluate(budget, two with { Beds = [patch with { Seed = a.Seed }, patch with { Origin = 4, Seed = b.Seed }] })
                       where result.Valid select result.Profit;
        Require(Evaluate(budget, optimal).Profit == feasible.Max(), "lucro máximo conferido por enumeração");
        // Uma operação manual depois de desfazer cria outra sequência de edição e invalida a antiga
        // opção de refazer.
        var editor = new AgricultureEditor(defaults);
        editor.Put(0, 0x22, AgricultureBed.Open);
        var original = editor.Layout;
        editor.Put(4, 0x22, AgricultureBed.Open, editor.At(0));
        Require(editor.At(4)?.Locked == true && editor.Layout.Corridors.Contains(0), "movimento protegido");
        editor.Undo();
        Require(editor.Layout == original && editor.CanRedo, "desfazer movimento");
        editor.Redo();
        editor.Erase(4, false);
        Require(editor.Layout.Corridors.Contains(4) && editor.Layout.Beds.Single().Count == 7, "abrir passagem");
        editor.Replace(Calculate(first, editor.Layout, AgricultureStrategy.Profit));
        Require(editor.At(4) == null && editor.At(6) is { Seed: 0x22, Locked: true, Count: 7 }, "recalcular preserva edição");
        editor.Unlock(4);
        Require(!editor.Layout.Corridors.Contains(4) && editor.Layout.Corridors.Contains(0), "liberar só uma passagem");
        editor.Erase(6, true);
        Require(editor.At(6) == null && editor.Layout.Corridors.Contains(6), "apagar e proteger");
        editor.Undo();
        editor.Unlock(6);
        Require(editor.At(6)?.Locked == false && !editor.CanRedo, "edição invalida refazer");
        var changed = first with { Available = new bool[Size] };
        var locked = one with { Beds = [patch with { Locked = true }] };
        Require(Calculate(changed, locked, AgricultureStrategy.Effort).Beds.Single().Locked &&
            !Evaluate(changed, locked).Valid, "conflito com o campo preserva manual e bloqueia publicação");
        // Redirecione o armazenamento global durante o teste. O bloco finally restaura o destino anterior.
        var originalStorage = Storage;
        Storage = Path.Combine(Path.GetTempPath(), "aurora-agricultura-" + Guid.NewGuid().ToString("N"));
        try
        {
            Save(first, locked);
            Require(Goals(first.JourneyId, first.FarmToken, first.Date).Count == 0, "rascunho não publica");
            // O rascunho só entra no calendário após publicação explícita. Ler a agenda em duplicidade deve
            // ser inócuo.
            Save(first, locked, apply: true);
            var today = Goals(first.JourneyId, first.FarmToken, 0);
            Require(today.Any(g => g.Id.EndsWith("/plant")) && today.Any(g => g.Id.EndsWith("/water")) &&
                today.SequenceEqual(Goals(first.JourneyId, first.FarmToken, 0)), "agenda idempotente");
            Require(Goals(first.JourneyId, first.FarmToken, 4).Single().Id.EndsWith("/harvest"), "colheita no dia previsto");
            Require(Goals(first.JourneyId, first.FarmToken, 5).Count == 0 &&
                Goals(first.JourneyId, "outra", 0).Count == 0 &&
                Goals(Guid.NewGuid().ToString("N"), first.FarmToken, 0).Count == 0 &&
                Goals(first.JourneyId, first.FarmToken, 120).Count == 0, "isolamento de data, ID e fazenda");
            Save(first, turnip);
            Require(Load(first).Active?.Layout.Beds.Single().Locked == true, "novo rascunho não substitui seleção");
            Save(first, turnip, withdraw: true);
            Require(Goals(first.JourneyId, first.FarmToken, 0).Count == 0, "retirar previsões");
        }
        finally
        {
            string created = Storage;
            Storage = originalStorage;
            string dir = Path.Combine(created, "agricultura");
            if (Directory.Exists(dir))
            {
                File.Delete(Path.Combine(dir, first.JourneyId + "-0.json"));
                Directory.Delete(dir);
                Directory.Delete(created);
            }
        }
        Console.WriteLine($"Planejamento agrícola · {checks} verificações concluídas.");
    }
}
