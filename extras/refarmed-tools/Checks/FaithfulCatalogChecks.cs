using Refarmed.Tools;
using static Refarmed.Tools.FaithfulCatalog;

/// <summary>
/// Matriz independente do planejador e do calendário adaptativo. Conta as ações editoriais antes de
/// filtrar pelo estado da partida. Uma alteração de conteúdo deve incluir a revisão da estação afetada.
/// </summary>
internal static class FaithfulCatalogChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Catálogo fiel · " + message);
    }

    // O índice começa na primavera do primeiro ano.
    // As variações de contagem decorrem das instruções que começam ou cessam no meio da estação.
    private static int Routines(string route, int period, int day) => (route, period) switch
    {
        (_, 0) when day == 1 => 0,
        ("Normal", 0) => 13,
        ("Normal", 1) => day >= 29 ? 11 : 9,
        ("Normal", 2) => 9,
        ("Normal", 3) => 6,
        ("Normal", 4) => 10,
        ("Normal", 5) => 9,
        ("Normal", 7 or 11) => 4,
        ("Normal", _) => 8,
        ("Expert", 0) => 11,
        ("Expert", 1) => 10,
        ("Expert", 2) => day >= 21 ? 10 : 9,
        ("Expert", 3) => 5,
        ("Master", 0) => day is >= 3 and <= 14 ? 12 : 11,
        ("Master", 1) => 12,
        ("Master", 2) => 9,
        ("Master", 3) => 7,
        ("Ultimate", 0) => day switch { <= 5 => 7, <= 8 => 8, <= 10 => 9, 11 => 8, _ => 7 },
        ("Ultimate", _) => 0,
        _ => throw new InvalidOperationException("Estação fora da matriz.")
    };

    internal static void Run()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        int dates = 0;
        foreach (var (route, length) in new[] { ("Normal", 360), ("Expert", 120), ("Master", 120), ("Ultimate", 90) })
        {
            var entries = All(route);
            Check(Closing(route).Length > 0 && JourneyRoutes.Days(route) == length, route);
            foreach (var g in entries)
            {
                Check(ids.Add(g.Id) && !g.Id.StartsWith("routine-") && !string.IsNullOrWhiteSpace(g.Title) &&
                    !string.IsNullOrWhiteSpace(g.Details) && SourceNote(g).StartsWith(route + " · "), g.Id);
                Check(g.StartDay >= 1 && g.StartDay <= g.EndDay && g.EndDay <= 30 &&
                    JourneyHistory.DayIndex(g.Year,g.Season,g.EndDay) < length &&
                    (g.StartMinute ?? 0) >= 0 && (g.StartMinute ?? 0) < (g.EndMinute ?? 1440) &&
                    (g.EndMinute ?? 1440) <= 1440, "vigência " + g.Id);
                if (IsRoutine(g))
                    Check(g.StartDay == g.EndDay && !IsNote(g) && g.Condition == null, "ocorrência " + g.Id);
                if (IsNote(g))
                    Check(g.Condition == null && RoutineKey(g) == null, "nota " + g.Id);
            }
            for (int n = 0; n < length; n++)
            {
                int year = n / 120 + 1, season = n / 30 % 4, day = n % 30 + 1;
                var goals = ForDay(route, year, season, day);
                string date = $"{route} · {year}/{season}/{day}";
                Check(goals.Count(IsRoutine) == Routines(route, n / 30, day), "rotina de " + date);
                Check(goals.SequenceEqual(entries.Where(g => g.Year == year && g.Season == season &&
                    day >= g.StartDay && day <= g.EndDay)), "índice de " + date);
                Check(goals.Select(g => RoutineKey(g) ?? g.Id).Distinct().Count() == goals.Count, "duplicação em " + date);
                Check(goals.Where(IsRoutine).All(g => g.Id.Contains($"-routine-{n}-")), "data da marca em " + date);
                if (n == 0) Check(goals.Count == 0, "apresentação " + route);
                dates++;
            }
            Check(ForDay(route, length / 120 + 1, length / 30 % 4, 1).Count == 0, "epílogo " + route);
            Check(ForDay(route, int.MaxValue, 2, 1).Count == 0 && ForDay(route, 1, 0, 31).Count == 0 &&
                ForDay(route, 1, -1, 1).Count == 0, "datas inválidas " + route);
        }
        Check(dates == 690, "cobertura dos quatro detonados");
        Milestones();
        Conditions();
        Console.WriteLine($"Catálogo fiel · {dates} datas, {ids.Count} chaves únicas, rotinas, fontes, limites e exceções.");
    }

    private static void Milestones()
    {
        static RouteGoal Expect(string route, int season, int day, string id) =>
            ForDay(route, 1, season, day).Single(g => g.Id == id && !IsNote(g) && !IsRoutine(g));

        Check(Expect("Normal",0,2,"normal-88").Title.Contains("pepino"), "pepinos");
        Check(Expect("Expert",0,2,"expert-91a").Details.Contains("2.000 G") &&
            Expect("Expert",0,2,"expert-91b").Title.Contains("repolho"), "mina e repolho");
        Check(Expect("Master",0,2,"master-98a").Details.Contains("três de nabo"), "plantio Master");
        Check(Expect("Ultimate",0,2,"ultimate-212a-chicken").Condition == "chickens>=1" &&
            Expect("Ultimate",0,2,"ultimate-212a-feed").Condition == null, "compra da ração é independente");

        // Uma janela representa uma compra. Cada turno de trabalho é uma ocorrência independente.
        Check(Expect("Normal",0,15,"normal-119") == Expect("Normal",0,16,"normal-119"), "machado de cobre");
        Check(Expect("Normal",0,11,"normal-675") == Expect("Normal",0,17,"normal-675") &&
            !ForDay("Normal",1,0,18).Any(g => g.Id == "normal-675"), "prazo da mochila");
        foreach (var (route, prefix) in new[] { ("Normal","normal-290-"), ("Master","master-406-") })
        for (int d = 15; d <= 20; d++)
        {
            var shift = Expect(route,2,d,prefix + d);
            Check(shift is {StartMinute:1005, EndMinute:1020, Spoiler:true}, "vindima " + shift.Id);
        }
        foreach (var (route, season, day, id) in new[] {
            ("Normal",1,11,"normal-tomate-11"), ("Expert",2,6,"expert-safra-6"),
            ("Master",0,27,"master-157-27"), ("Ultimate",0,27,"ultimate-352-27") })
            Check(Expect(route,season,day,id).Condition == null, "previsão não confirma colheita " + id);

        Check(ForDay("Normal",3,2,20).All(IsRoutine) && ForDay("Normal",3,2,20).Any(g => RoutineKey(g) == "water"),
            "outono do terceiro ano");
        Check(ForDay("Normal",3,3,20).All(IsRoutine) && ForDay("Normal",3,3,20).All(g => RoutineKey(g) != "water"),
            "inverno sem rega externa");
        Check(Expect("Master",3,14,"master-508b") == Expect("Master",3,15,"master-508b"), "pedido de casamento");
        Check(ForDay("Ultimate",1,1,15).Count == 0 && ForDay("Ultimate",1,2,2) is [var note] && IsNote(note),
            "dia vazio e dia com orientação sem tarefa");
        var last = ForDay("Ultimate",1,2,30);
        Check(last.Where(g => !IsNote(g)).Single().Id == "ultimate-745" &&
            IsNote(last.Single(g => g.Id == "ultimate-751")) && last.All(g => g.Id != "ultimate-758"),
            "vara, estimativa e epílogo");
    }

    private static void Conditions()
    {
        var goals = ForDay("Normal",1,0,2);
        var s = new JourneySnapshot { Year = 1, Season = 0, Day = 2, ToWater = 0, ToHarvest = 0,
            Values = new Dictionary<string,int> { ["horse"]=0, ["hens"]=0, ["spawn:88"]=0 } };
        foreach (var g in goals.Where(g => RoutineKey(g) is "brush" or "horseCall" or "hens" or "water" or "harvest" or "pick/88"))
            Check(!Applies(g,s), "pré-requisito ausente " + g.Id);
        var brush = goals.Single(g => RoutineKey(g) == "brush");
        var horse = s with { Values = new Dictionary<string,int> { ["horse"]=1 } };
        Check(!Applies(brush,horse) && Applies(brush,horse with {
            Values = new Dictionary<string,int> { ["horse"]=1, ["tool-id:28"]=1 }}), "escova");
        Check(Applies(brush,s with { Day=3 }), "não inferir outra data");
        Check(ForDay("Ultimate",1,0,9).Single(g => RoutineKey(g) == "water").StartMinute == 1020 &&
            ForDay("Ultimate",1,0,10).Single(g => RoutineKey(g) == "water").StartMinute == null &&
            !ForDay("Ultimate",1,0,11).Any(g => RoutineKey(g) == "water"), "entrega do regador");
    }
}
