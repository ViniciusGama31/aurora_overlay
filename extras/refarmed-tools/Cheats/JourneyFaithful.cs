using static Refarmed.Tools.Cheats.JourneyPlanner;
using static Refarmed.Tools.JourneyHistory;

namespace Refarmed.Tools.Cheats;

/// <summary>Resultado de uma única leitura. A mesma contagem alimenta o painel, o cabeçalho
/// e o checklist. Um dia vazio e o fim do calendário são situações distintas.</summary>
internal sealed record JourneySummary(int Done, int Total, string Headline, string Progress, DailyTask? Next, bool Finished)
{
    internal static JourneySummary From(JourneyHistory h, DailyPlan plan)
    {
        int done=0,total=0;
        foreach (var t in plan.Tasks)
        {
            bool complete=t.Automatic || h.IsDone(t.Key);
            if (!complete && h.Skipped.Contains(t.Key)) continue;
            if (complete) done++;
            total++;
        }
        bool finished=h.Faithful && h.Date>=JourneyRoutes.Days(h.Route);
        var next=finished ? null : plan.Next(h);
        string label=finished ? "Balanço final" : total==0 ?
            (plan.Tasks.Count>0 ? "Tarefas dispensadas" : "Sem tarefas para hoje") :
            done==total ? "Tarefas concluídas" : "Conferir agenda e pendências";
        string progress=finished ? "Fim do roteiro" : total==0 ? "Sem tarefas pendentes" : $"{done}/{total} tarefas";
        return new(done,total,next?.Title??label,progress,next,finished);
    }
}

/// <summary>A edição fiel nunca usa a fila de sugestões como calendário. ForDay alimenta
/// Hoje e Agenda. A mesma chave de ocorrência reaproveita provas e decisões equivalentes.</summary>
internal static class JourneyFaithful
{
    private static readonly Dictionary<string,RouteGoal[]> objectives=JourneyRoutes.Names.ToDictionary(
        route=>route,route=>FaithfulCatalog.All(route)
            .Where(g=>!FaithfulCatalog.IsRoutine(g) && !FaithfulCatalog.IsNote(g))
            .OrderBy(g=>DayIndex(g.Year,g.Season,g.StartDay)).ToArray());

    internal static IReadOnlyList<RouteGoal> Objectives(string route)=>objectives[route];

    internal static string Key(RouteGoal goal,int date) =>
        FaithfulCatalog.IsRoutine(goal) && FaithfulCatalog.RoutineKey(goal) is string key
            ? $"{date}/{key}" : goal.Id;

    internal static string Title(RouteGoal goal,JourneyHistory h) =>
        !goal.Spoiler || h.Spoilers || h.Revealed.Contains("route/"+goal.Id)
        ? goal.Title : "Etapa especial do roteiro";

    /// <summary>O resumo antigo permanece na adaptativa. Quando ele reunia ações diferentes,
    /// peça a conferência das partes sem gerar confirmações nem duplicar o registro original.</summary>
    internal static bool CheckPart(JourneyHistory h,string key)
    {
        if (!h.Faithful || h.Done.ContainsKey(key) || h.Skipped.Contains(key)) return false;
        string? parent=key switch
        {
            "normal-70-tv" or "normal-70-calendar" or "normal-70-tools" => "normal-70",
            "normal-80-plot" => "normal-88",
            "normal-112-feed" => "normal-112a",
            "expert-206-pasture" => "expert-206b",
            "master-103-feed" => "master-103c",
            "ultimate-212a-chicken" or "ultimate-212a-feed" => "ultimate-212a",
            "ultimate-355-feed" => "ultimate-355",
            "ultimate-503-animals" => "ultimate-503",
            _ => null
        };
        return parent!=null && h.IsDone(parent);
    }

    /// <summary>O progresso é observado mesmo depois do último dia. Dinheiro e madeira
    /// depois do prazo não comprovam que a reserva existia na data do guia.</summary>
    internal static bool Observe(JourneyHistory h, JourneySnapshot s)
    {
        if (!h.Faithful) return JourneyReschedule.Observe(h,s);
        if (h.FarmToken!=s.FarmToken || h.Date!=DayIndex(s.Year,s.Season,s.Day) ||
            h.Minute!=s.Minute || s.Minute is <0 or >=1440) return false;
        bool changed=false;
        foreach (var g in Objectives(h.Route))
        {
            if (DayIndex(g.Year,g.Season,g.StartDay)>h.Date) break;
            if (h.Done.ContainsKey(g.Id) || !JourneyReschedule.Automatic(h,g,s)) continue;
            h.Done[g.Id]=new(h.Date,h.Minute,g.Spoiler ? "Etapa especial do roteiro" : g.Title);
            h.AutoGoals.Add(g.Id);
            changed=true;
        }
        return changed;
    }

    internal static IReadOnlyList<RouteGoal> Day(JourneyHistory h,int date,JourneySnapshot? s)
    {
        if (date<0 || date>=JourneyRoutes.Days(h.Route)) return [];
        var goals=FaithfulCatalog.ForDay(h.Route,date/120+1,date/30%4,date%30+1);
        if (s is null || date!=h.Date) return goals;
        return goals.Where(g=>!FaithfulCatalog.IsRoutine(g) || h.Done.ContainsKey(Key(g,date)) ||
            FaithfulCatalog.Applies(g,s)).ToArray();
    }

    /// <summary>Não antecipe ações com horário nem deduza uma colheita a partir de uma previsão.
    /// Os avisos de contexto e os textos do guia não geram caixas de seleção.</summary>
    internal static List<DailyTask> Tasks(JourneyHistory h,JourneySnapshot s)
    {
        var tasks=new List<DailyTask>();
        foreach (var g in Day(h,h.Date,s))
        {
            if (FaithfulCatalog.IsNote(g)) continue;
            bool routine=FaithfulCatalog.IsRoutine(g);
            string key=Key(g,h.Date);
            if (!routine && h.Skipped.Contains(key)) continue;
            int start=g.StartMinute??-1, end=g.EndMinute??-1;
            bool wait=Clock(start)>Clock(s.Minute) || end>=0 && Clock(s.Minute)>=Clock(end);
            tasks.Add(new(key,Title(g,h),FaithfulCatalog.SourceNote(g),tasks.Count,start,end,
                Automatic:h.IsDone(key) && h.AutoGoals.Contains(key),Later:wait,Goal:g,Routine:routine));
        }
        return tasks;
    }

    /// <summary>Datas sem observação e oportunidades encerradas ficam disponíveis para
    /// conferência. Nem elas nem as tarefas diárias entram na contagem de pendências.</summary>
    internal static List<RescheduledGoal> Past(JourneyHistory h,bool review)
    {
        var entries=new List<RescheduledGoal>();
        foreach(var g in Objectives(h.Route))
        {
            if (!JourneyReschedule.Delayed(h,g) || h.IsDone(g.Id) || h.Skipped.Contains(g.Id)) continue;
            bool missing=!h.ObservedDuring(g);
            bool revision=h.Done.GetValueOrDefault(g.Id)?.Review==true;
            bool recoverable=JourneyReschedule.CanRecover(g,h.Date);
            bool split=CheckPart(h,g.Id);
            if (review!=(revision || split || missing || !recoverable)) continue;
            entries.Add(new(g,null,revision ? "Para revisar após carregar uma partida." :
                split ? "Uma etapa mais ampla foi confirmada. Confira esta parte separadamente." :
                missing ? "Período sem acompanhamento. Confira se já fez esta etapa." :
                !recoverable ? "Prazo encerrado ou sem retomada confirmada." :
                "Pode ser retomada. Confira as condições da etapa."));
        }
        entries.Reverse();
        return entries;
    }
}
