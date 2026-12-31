using static Refarmed.Tools.JourneyHistory;
using static Refarmed.Tools.Cheats.JourneyPlanner;

namespace Refarmed.Tools.Cheats;

/// <summary>Meta em atraso com data sugerida opcional e motivo da decisão de reagendamento.</summary>
internal sealed record RescheduledGoal(RouteGoal Goal, int? Date, string Reason);

/// <summary>Projeção da Jornada sobre o calendário editorial. Nunca altera o catálogo.</summary>
internal sealed class RouteSchedule(JourneyHistory history)
{
    private readonly Dictionary<int,List<RouteGoal>> extra = [];
    private readonly HashSet<string> shifted = [];
    /// <summary>Fila para revisão na interface. Uma data nula mantém a explicação sem reservar outro
    /// dia.</summary>
    internal List<RescheduledGoal> Pending { get; } = [];
    /// <summary>
    /// Retira a previsão da data original e só cria outra ocorrência quando há uma data substituta viável.
    /// </summary>
    internal void Shift(RouteGoal goal, int? date)
    {
        shifted.Add(goal.Id);
        if(date is int target) Add(target,goal);
    }
    /// <summary>Inclui uma ocorrência adicional na agenda sem tocar na definição original do
    /// roteiro.</summary>
    internal void Add(int date, RouteGoal goal)
    {
        if (!extra.TryGetValue(date,out var day)) extra[date]=day=[];
        day.Add(goal);
    }

    /// <summary>Combina roteiro e retomadas com base no índice absoluto do dia da Jornada.</summary>
    internal IReadOnlyList<RouteGoal> ForDay(int date)
    {
        if (date<0) return [];
        // O índice absoluto começa em zero. Ano e dia do mês começam em um, a estação em zero.
        var goals=JourneyRoutes.ForDay(history.Route,date/120+1,date/30%4,date%30+1)
            .Where(g=>!shifted.Contains(g.Id) && !history.Skipped.Contains(g.Id) &&
                (date<=history.Date || !history.IsDone(g.Id))).ToList();
        if (extra.TryGetValue(date,out var delayed)) goals.AddRange(delayed);
        return goals;
    }
}

/// <summary>
/// Reorganiza as etapas recuperáveis sem alterar a referência editorial nem inventar confirmações
/// retroativas.
/// </summary>
internal static class JourneyReschedule
{
    /// <summary>Primeiro dia em que uma observação da partida pode confirmar a meta.</summary>
    static int Start(RouteGoal g) => DayIndex(g.Year,g.Season,g.StartDay);
    /// <summary>Último dia do prazo original, inclusive, na escala absoluta do histórico.</summary>
    static int End(RouteGoal g) => DayIndex(g.Year,g.Season,g.EndDay);
    /// <summary>A etapa só entra em atraso no dia seguinte ao fim da sua janela original.</summary>
    internal static bool Delayed(int date,RouteGoal g) => End(g)<date;
    /// <summary>Compara o prazo com o dia efetivamente acompanhado na partida.</summary>
    internal static bool Delayed(JourneyHistory h,RouteGoal g) => Delayed(h.Date,g);

    /// <summary>
    /// Explica a diferença entre atraso observado e prazo anterior ao primeiro dia acompanhado.
    /// </summary>
    internal static string Describe(JourneyHistory h,RouteGoal g)
    {
        if (!Delayed(h,g)) return "";
        var when=Stamp(End(g));
        if (h.StartedOn>End(g)) return $"Conferir meta anterior ao início do acompanhamento ({when}). ";
        return $"Retomada · prazo original em {when}. Confira os materiais e as condições de hoje. ";
    }

    /// <summary>Reconhece a meta de obter a vara inicial nos quatro roteiros do assistente.</summary>
    static bool FirstRod(RouteGoal g) => g.Id is "normal-669" or "expert-96f" or "master-108d" or "ultimate-240a";
    /// <summary>A vara aprimorada também comprova a obtenção da primeira vara, mesmo após sua
    /// troca.</summary>
    static bool Met(RouteGoal g,JourneySnapshot s) => FirstRod(g)
        ? s.Values.GetValueOrDefault("tool-id:56")>0 || s.Values.GetValueOrDefault("tool-id:57")>0
        : Satisfied(g,s);

    /// <summary>Identifica metas verificáveis fora do prazo. Saldos posteriores de dinheiro e madeira
    /// não comprovam uma reserva pedida para uma data específica.</summary>
    static bool Milestone(RouteGoal g) => FirstRod(g) || g.Condition is string c &&
        !c.StartsWith("money>=") && !c.StartsWith("lumber>=");

    /// <summary>
    /// Verifica se uma etapa pode ser confirmada por evidência observável, levando em conta o prazo original.
    /// </summary>
    internal static bool Automatic(JourneyHistory h,RouteGoal g,JourneySnapshot s)
    {
        if (h.Done.TryGetValue(g.Id,out var mark)) return !mark.Review && h.AutoGoals.Contains(g.Id);
        return !h.Skipped.Contains(g.Id) && Start(g)<=h.Date && (!Delayed(h,g) || Milestone(g)) && Met(g,s);
    }

    /// <summary>Executar só após a conferência da fazenda e da data em JourneyHistory.Observe.
    /// Um registro guarda o primeiro momento em que o estado foi observado, nunca a data presumida.</summary>
    internal static bool Observe(JourneyHistory h,JourneySnapshot s)
    {
        if (h.Date<0 || h.Date!=DayIndex(s.Year,s.Season,s.Day) || h.FarmToken!=s.FarmToken ||
            s.Minute is <0 or >=1440 || s.Minute!=h.Minute) return false;
        bool changed=false;
        foreach (var g in JourneyRoutes.All(h.Route))
        {
            // A coleção vem ordenada por data inicial. As etapas futuras ainda não contam como concluídas.
            if (Start(g)>h.Date) break;
            if (g.Condition==null && !FirstRod(g) || h.Done.ContainsKey(g.Id) || !Automatic(h,g,s)) continue;
            h.Done[g.Id]=new(h.Date,s.Minute,g.Spoiler ? "Etapa especial do roteiro" : g.Title);
            h.AutoGoals.Add(g.Id);
            changed=true;
        }
        return changed;
    }

    /// <summary>Retorna o roteiro adaptado de hoje, incluindo retomadas e previsões agrícolas já
    /// deslocadas.</summary>
    internal static IReadOnlyList<RouteGoal> Today(JourneyHistory h,JourneySnapshot s) =>
        Schedule(h,s).ForDay(h.Date);

    // Apenas metas recuperáveis entram em outra data. Convites, cenas, saldos na
    // virada e vendas de lotes datados permanecem no histórico para conferência.
    // https://harvestmoonbtn.com.br/guia-de-producao
    // https://harvestmoonbtn.com.br/encontrando-as-power-berries
    /// <summary>Locais que impõem restrições próprias de horário ou disponibilidade.</summary>
    private enum Place
    {
        /// <summary>Sem destino obrigatório para reagendar a tarefa.</summary>
        Any,
        /// <summary>Rancho para a obtenção do cavalo ou compra de animais.</summary>
        Ranch,
        /// <summary>Avicultura para aquisição de aves.</summary>
        Poultry,
        /// <summary>Ferraria para ferramentas e melhorias.</summary>
        Smith,
        /// <summary>Supermercado para mochila, cesta e outras compras.</summary>
        Market,
        /// <summary>Carpintaria para construções da fazenda.</summary>
        Gotz,
        /// <summary>Píer para a primeira vara de pesca.</summary>
        Pier,
        /// <summary>Lago para a oportunidade da fruta mística.</summary>
        Lake,
        /// <summary>Estufa associada às metas de cultivo protegido.</summary>
        Greenhouse,
        /// <summary>Programação da televisão para tarefas vinculadas à exibição.</summary>
        TV,
        /// <summary>Comerciante itinerante com ofertas sujeitas ao calendário.</summary>
        Won
    }
    /// <summary>Restrições de calendário e clima que limitam as datas candidatas de uma retomada.</summary>
    private sealed record Rule(Place Where = Place.Any, int? Season = null, int LastDay = 30,
        int? Year = null, bool Dry = false);

    /// <summary>
    /// Converte uma meta em requisitos de recuperação ou mantém a decisão pendente para revisão.
    /// </summary>
    private static Rule? Recovery(RouteGoal g)
    {
        if (FirstRod(g)) return new(Place.Pier);
        if (g.Condition!=null)
        {
            if (!Milestone(g)) return null;
            return g.Condition switch
            {
                "horse>=1" => new(Place.Ranch,Season:0,Year:1),
                "mystic>=1" => new(Place.Lake,Season:0,Dry:true),
                "fishedBerry" => new(Season:3),
                "coopExpanded" or "barnExpanded" or "greenhouse>=1" or "house>=1" or "house>=2" => new(Place.Gotz),
                "bag>=1" or "bag>=2" or "basket>=1" => new(Place.Market),
                "chickens>=1" => new(Place.Poultry),
                "tool-id:57" => new(),
                var c when c.StartsWith("tool:") || c.StartsWith("tool-id:") => new(Place.Smith),
                var c when c.StartsWith("cows>=") || c.StartsWith("sheep>=") => new(Place.Ranch),
                _ => new()
            };
        }
        // O limite conservador de semeadura considera a cultura mais lenta do lote.
        return g.Id switch
        {
            "normal-112-feed" or "master-103-feed" or "ultimate-212a-feed" => new(Place.Poultry),
            "normal-128a" or "master-108b" or "expert-106a" or "ultimate-232" => new(Season:0,Dry:true),
            "normal-282b" => new(Season:2),
            "master-274b" or "master-286b" or "ultimate-563b" => new(Season:1),
            "normal-183w" => new(Place.Smith,Season:1),
            "normal-190" or "master-561b" => new(),
            "normal-143" or "master-168b" or "expert-117" or "normal-447" => new(Place.Won,Season:1,LastDay:9),
            "master-258b" => new(Season:1,LastDay:20),
            "master-486d" => new(Season:3),
            "master-295a" => new(Place.Won,Season:2,LastDay:20),
            "ultimate-281c-15" or "ultimate-281c-16" => new(Season:0,LastDay:16),
            "normal-88" or "master-98a" or "ultimate-212b" => new(Season:0,LastDay:20),
            "normal-100" or "normal-113" or "normal-126" or "expert-96h" => new(Season:0,LastDay:25),
            "normal-423" or "expert-91b" or "expert-96a" or "master-125b-12" or "master-125b-13" or
                "master-125b-14" or "ultimate-275-13" or "ultimate-275-14" => new(Season:0,LastDay:15),
            "normal-427" or "normal-568" => new(Season:0,LastDay:20),
            "normal-183" or "normal-488" or "expert-195" or "master-253a" or "ultimate-509a-1" or
                "ultimate-509a-2" or "ultimate-509a-3" => new(Season:1,LastDay:9),
            "normal-594" or "ultimate-509b" => new(Season:1,LastDay:15),
            "normal-268" or "expert-273" => new(Season:2,LastDay:24),
            "master-366" or "ultimate-702" or "ultimate-722" or "normal-532" => new(Season:2,LastDay:20),
            "master-401a" => new(Season:2,LastDay:22),
            "normal-358" or "expert-382" or "master-486a" or "master-486c" => new(Season:3),
            "normal-93" or "master-98b" or "ultimate-212c" => new(Dry:true),
            "normal-94" or "normal-95" or "normal-521" or "normal-569" or "expert-96g" or "master-103d" or
                "master-108e" or "ultimate-211" or "ultimate-217b" or "ultimate-240b" => new(),
            "normal-419d" or "normal-463" or "master-396a" or "master-412a" => new(Place.Smith),
            "expert-308b" or "master-412b" or "ultimate-590b" => new(Place.Greenhouse),
            "normal-226" or "normal-279a" or "normal-713a" or "normal-318" or "normal-359a" or
                "normal-362" or "normal-368" or "normal-371" or "normal-379" or "expert-150" or
                "expert-236" or "ultimate-352b" or "ultimate-520" or "ultimate-552" or "ultimate-575"
                or "ultimate-713" or "ultimate-719" or "ultimate-728" => new(Place.TV),
            var key when key.Contains("-winter-") || key.StartsWith("expert-melhoria-") => new(Place.Smith),
            _ => null
        };
    }

    /// <summary>Consulta a viabilidade geral sem reservar nem transferir a tarefa para outro dia.</summary>
    internal static bool CanRecover(RouteGoal goal,int date)
    {
        var rule=Recovery(goal);
        return rule!=null && (rule.Year==null || date<=DayIndex(rule.Year.Value,rule.Season??3,rule.LastDay));
    }

    // Horários comerciais usuais. A agenda é uma previsão, sem garantia de
    // estoque, abertura excepcional ou evento. https://harvestmoonbtn.com.br/a-vila
    /// <summary>
    /// Indica a janela de atendimento em minutos após a meia-noite quando há restrição conhecida.
    /// </summary>
    private static (int? Start,int? End) Hours(Place place) => place switch
    {
        Place.Market => (480,1080), Place.Smith => (540,960), Place.Ranch => (540,900),
        Place.Poultry => (660,960), Place.Gotz => (660,1020), Place.Pier => (420,600),
        Place.TV => (480,1260), Place.Lake => (730,null), Place.Won => (780,960), _ => (null,null)
    };
    /// <summary>Confere a folga semanal do local antes de escolher uma nova data.</summary>
    private static bool Closed(Place place,int weekday) => place switch
    {
        Place.Market => weekday is 0 or 2,
        Place.Smith => weekday==4,
        Place.Ranch => weekday==1,
        Place.Poultry => weekday==0,
        Place.Gotz => weekday is 0 or 6,
        Place.Pier => weekday is not (5 or 6 or 0),
        Place.TV => weekday!=6,
        _ => false
    };
    private static readonly JourneyEvent[] Festivals=JourneyBook.Events.Where(e=>e.Id.StartsWith("festival-")).ToArray();

    // Vincular só os lotes com origem identificável no guia. A confirmação do
    // plantio dá uma previsão, nunca comprova maturação, colheita ou venda.
    /// <summary>
    /// Identifica o plantio associado a uma meta de colheita para estimar o deslocamento do prazo.
    /// </summary>
    private static string? Sowing(string id) => id switch
    {
        "normal-112" => "normal-88",
        "normal-110" => "normal-100",
        "master-157-27" => "master-125b-12", "master-157-28" => "master-125b-13",
        "master-157-29" => "master-125b-14",
        "ultimate-352-27" => "ultimate-275-13", "ultimate-352-28" => "ultimate-275-14",
        "ultimate-352-29" => "ultimate-281c-15", "ultimate-352-30" => "ultimate-281c-16",
        _ when id.StartsWith("normal-milho-") || id.StartsWith("normal-tomate-") ||
            id.StartsWith("normal-abacaxi-") => "normal-183",
        _ when id.StartsWith("normal-batata-") => "normal-268",
        _ when id.StartsWith("expert-abacaxi-") => "expert-195",
        _ when id.StartsWith("expert-safra-") => "expert-273",
        _ => null
    };

    // Resolva os pares uma vez por roteiro. Os dois IDs de cada par precisam existir na mesma rota.
    private static readonly Dictionary<string,(RouteGoal Harvest, RouteGoal Plant)[]> Batches =
        JourneyRoutes.Names.ToDictionary(route=>route,route=>
        {
            var goals=JourneyRoutes.All(route).ToDictionary(g=>g.Id);
            return goals.Values.Where(g=>Sowing(g.Id)!=null).Select(g=>(g,goals[Sowing(g.Id)!])).ToArray();
        });

    /// <summary>
    /// Ajusta previsões associadas a plantios confirmados com atraso e sinaliza conflitos com a estação.
    /// </summary>
    private static void AdjustHarvests(JourneyHistory h,RouteSchedule result)
    {
        foreach(var (harvest,plant) in Batches[h.Route])
        {
            if (h.Skipped.Contains(harvest.Id) || h.Done.ContainsKey(harvest.Id) || !h.IsDone(plant.Id)) continue;
            int planted=h.Done[plant.Id].Date;
            int delay=planted-Start(plant);
            // Cada bloco de 30 dias representa uma estação específica, incluindo o ano em que ela ocorre.
            if(delay<=0 || planted/30!=Start(plant)/30) continue;
            int estimate=Start(harvest)+delay;
            if(estimate<h.Date) continue;
            bool fits=estimate/30==Start(harvest)/30;
            string reason=fits ? $"Estimativa ajustada à confirmação do plantio em {Stamp(planted)}. Confira a maturação no campo." :
                "A previsão ultrapassa o fim da estação. Confira a lavoura, sem contar com esta safra.";
            int? date=fits ? estimate : null;
            result.Shift(harvest with { Details=reason+" "+harvest.Details },date);
            result.Pending.RemoveAll(p=>p.Goal.Id==harvest.Id);
            result.Pending.Add(new(harvest,date,reason));
        }
    }

    /// <summary>
    /// Distribui retomadas em datas possíveis, respeitando agenda, capacidade diária e recursos que não
    /// aceitam duas reservas.
    /// </summary>
    internal static RouteSchedule Schedule(JourneyHistory h,JourneySnapshot? s)
    {
        var result=new RouteSchedule(h);
        if (h.Date<0) return result;
        var queue=new List<(RouteGoal Goal, Rule Rule)>();
        var load=new Dictionary<int,int>();
        var reserved=new HashSet<(Place,int)>();
        foreach (var g in JourneyRoutes.All(h.Route))
        {
            if (Start(g)>=h.Date) break;
            if (g.Id.StartsWith("routine-") || h.Skipped.Contains(g.Id) || !Delayed(h,g)) continue;
            // Uma partida anexada no meio do ano não comprova o que o jogador fez antes.
            if (End(g)<h.StartedOn && !Milestone(g)) continue;
            if (h.Done.TryGetValue(g.Id,out var mark))
            {
                if (mark.Review) result.Pending.Add(new(g,null,"Aguardando revisão do histórico."));
                else if (mark.Date==h.Date && End(g)>=h.StartedOn)
                {
                    result.Add(h.Date,g);
                    load[h.Date]=load.GetValueOrDefault(h.Date)+1;
                }
                continue;
            }
            var rule=Recovery(g);
            if (rule==null || rule.Year is int year && h.Date>DayIndex(year,g.Season,30))
                result.Pending.Add(new(g,null,"Prazo encerrado. Confira a etapa original antes de decidir."));
            else if (rule.Where==Place.Greenhouse && s?.Facts.GetValueOrDefault("greenhouse")!=true)
                result.Pending.Add(new(g,null,"Aguardando confirmação da estufa."));
            else if (rule.Where==Place.TV && s?.Facts.GetValueOrDefault("kitchen")!=true)
                result.Pending.Add(new(g,null,"Aguardando confirmação da cozinha."));
            else queue.Add((g,rule));
        }

        // No máximo duas retomadas por dia. Em dias com várias etapas originais,
        // só uma. A fila inteira permanece consultável, mesmo sem uma data viável.
        int Capacity(int d)
        {
            if (load.TryGetValue(d,out int count) && count>=2) return 0;
            var original=JourneyRoutes.ForDay(h.Route,d/120+1,d/30%4,d%30+1);
            int busy=original.Count(g=>!g.Id.StartsWith("routine-") && !h.IsDone(g.Id) && !h.Skipped.Contains(g.Id));
            return (busy>=3 ? 1 : 2)-count;
        }
        // Agende primeiro metas com ano fixo, depois as sazonais. O prazo anterior desempata cada grupo.
        foreach (var (g,rule) in queue.OrderBy(x=>x.Rule.Year==null).ThenBy(x=>x.Rule.Season==null).ThenBy(x=>End(x.Goal)))
        {
            var (opens,closes)=Hours(rule.Where);
            var task=g with { StartMinute=opens??g.StartMinute,EndMinute=closes??g.EndMinute };
            int? planned=null;
            // Procure até um ano à frente, sem ultrapassar o último dia do ano 99.
            for (int d=h.Date; d<=h.Date+120 && d<11880; d++)
            {
                int year=d/120+1,season=d/30%4,day=d%30+1;
                if (rule.Year!=null && rule.Year!=year || rule.Season!=null && rule.Season!=season || day>rule.LastDay) continue;
                int delta=d-h.Date;
                int weekday=s?.Weekday is >=0 and <=6 ? (s.Weekday+delta)%7 : -1;
                if (Closed(rule.Where,weekday) || reserved.Contains((rule.Where,d))) continue;
                if (delta==0 && task.EndMinute is int end && Clock(h.Minute)>=Clock(end)) continue;
                // Só hoje e amanhã podem ter clima conhecido. Datas posteriores permanecem provisórias.
                int weather=delta switch { 0=>s?.Weather??-1, 1=>s?.Tomorrow??-1, _=>-1 };
                if (weather is 3 or 4 || rule.Dry && weather is 1 or 2) continue;
                if (Capacity(d)<=0 || Festivals.Any(e=>Occurs(e,year,season,day))) continue;
                load[d]=load.GetValueOrDefault(d)+1;
                // Evite sugerir duas encomendas na mesma oficina ou duas ofertas de TV na mesma data.
                if (rule.Where is Place.Smith or Place.Gotz or Place.TV) reserved.Add((rule.Where,d));
                result.Add(d,task);
                planned=d;
                break;
            }
            string reason=planned==null ? "Sem data viável no próximo ciclo. Reveja as condições." :
                rule.Where==Place.TV ? "Confira a oferta do sábado. A ordem pode variar." :
                rule.Dry ? "Confirme o tempo seco antes de sair." :
                rule.Season!=null ? "Previsão ajustada à estação." :
                End(g)<h.StartedOn ? "Meta anterior ao acompanhamento. Confira sua partida." :
                "Retomada sugerida conforme a agenda.";
            result.Pending.Add(new(g,planned,reason));
        }
        AdjustHarvests(h,result);
        result.Pending.Sort((a,b)=>
        {
            // Pendências sem data ficam no fim. A chave de roteiro mantém estável a ordem em datas iguais.
            int order=(a.Date??int.MaxValue).CompareTo(b.Date??int.MaxValue);
            return order!=0 ? order : StringComparer.Ordinal.Compare(a.Goal.Id,b.Goal.Id);
        });
        return result;
    }
}
