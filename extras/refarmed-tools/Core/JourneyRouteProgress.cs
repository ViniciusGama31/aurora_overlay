namespace Refarmed.Tools;

/// <summary>Um histórico de escolhas para cada detonado da mesma Jornada. Não identifica
/// partidas pelos nomes do jogador ou da fazenda, que podem coincidir em dois diários.</summary>
public sealed class RouteProgress
{
    public Dictionary<string,JourneyMark> Done { get; set; } = [];
    public HashSet<string> Automatic { get; set; } = [];
    public HashSet<string> Skipped { get; set; } = [];
    public HashSet<int> Observed { get; set; } = [];
    public int Started { get; set; } = -1;

    internal bool Valid => Done is not null && !Done.Values.Any(v=>v is null) &&
        Automatic is not null && Skipped is not null && Observed is not null &&
        Started is >= -1 and < 11880;
}

public sealed partial class JourneyHistory
{
    /// <summary>Históricos antigos não trazem este campo e continuam na Jornada adaptativa.</summary>
    public bool Faithful { get; set; }
    public Dictionary<string,RouteProgress> OtherRoutes { get; set; } = [];
    public HashSet<int> ObservedDates { get; set; } = [];

    internal bool ValidRoutes => OtherRoutes is not null && ObservedDates is not null &&
        OtherRoutes.All(p=>p.Key!=Route && JourneyRoutes.Names.Contains(p.Key) && p.Value is { Valid:true });

    /// <summary>Troca apenas as decisões vinculadas ao roteiro. Mantém o código da partida, as
    /// reservas, o plano agrícola e os recordes. As conquistas são verificadas na leitura seguinte.</summary>
    public void ChangeRoute(string route)
    {
        if (!JourneyRoutes.Names.Contains(route)) throw new ArgumentException("Detonado desconhecido.",nameof(route));
        if (route==Route) return;
        OtherRoutes[Route]=new() { Done=Done, Automatic=AutoGoals, Skipped=Skipped,
            Observed=ObservedDates, Started=StartedOn };
        var target=OtherRoutes.Remove(route,out var existing) ? existing : new RouteProgress();
        Route=route;
        Done=target.Done;
        AutoGoals=target.Automatic;
        Skipped=target.Skipped;
        ObservedDates=target.Observed;
        StartedOn=target.Started;
        SkippedDays=0;
        TodayObserved.Clear();
        if (Date>=0)
        {
            if (StartedOn<0 || Date<StartedOn) StartedOn=Date;
            if (Date<JourneyRoutes.Days(route)) ObservedDates.Add(Date);
        }
    }

    /// <summary>A ausência de observação não é evidência de uma tarefa perdida.</summary>
    public bool ObservedDuring(RouteGoal g)
    {
        int first=DayIndex(g.Year,g.Season,g.StartDay), last=DayIndex(g.Year,g.Season,g.EndDay);
        for (int d=first;d<=last;d++)
            if (ObservedDates.Contains(d)) return true;
        return false;
    }

    /// <summary>Marcas dos roteiros guardados também podem pertencer ao futuro da partida restaurada.</summary>
    private void ReviewRoutes(int today, int minute, bool restored)
    {
        static int Order(int m) => m is >=0 and <360 ? m+1440 : m;
        foreach (var route in OtherRoutes.Values)
        {
            route.Observed.RemoveWhere(d=>d>today);
            foreach(var (key,mark) in route.Done.ToArray())
                if (!mark.Review && (mark.Date>today || mark.Date==today &&
                    (restored || Order(mark.Minute)>Order(minute))))
                    route.Done[key]=mark with {Review=true};
        }
        ObservedDates.RemoveWhere(d=>d>today);
    }
}
