using System.Text.Json;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;
using static Refarmed.Tools.Cheats.JourneyReschedule;
using static Refarmed.Tools.JourneyHistory;

/// <summary>Regressões de calendário que distinguem um atraso recuperável de uma oportunidade
/// expirada.</summary>
internal static class JourneyRescheduleChecks
{
    /// <summary>Destaca o cenário de atraso ou restauração que violou a regra do calendário.</summary>
    private static void Check(bool ok,string scenario)
    {
        if (!ok) throw new InvalidOperationException("Reagendamento · "+scenario);
    }
    /// <summary>Constrói uma observação do calendário a partir de um índice absoluto de dia.</summary>
    private static JourneySnapshot Day(int date,int minute=420) => new()
    {
        Year=date/120+1, Season=date/30%4, Day=date%30+1, Weekday=date%7, Minute=minute,
        FarmToken="A", Weather=0, Tomorrow=0, Capacity=2, Money=0
    };
    /// <summary>Inicia um histórico diretamente na data de teste para exercitar partidas já em
    /// andamento.</summary>
    private static JourneyHistory Start(string route,int date=1)
    {
        var h=new JourneyHistory {Route=route};
        h.Observe(Day(date),false);
        return h;
    }
    /// <summary>Acompanha metas com datas, janelas e prazos de cultivo ao longo de saltos e revisões da linha
    /// do tempo.</summary>
    internal static void Run()
    {
        // A fazenda e o horário precisam coincidir com o histórico. Repetir a leitura preserva a
        // primeira confirmação.
        var h=Start("Normal");
        var s=Day(3) with { Values=new Dictionary<string,int> { ["horse"]=1, ["tool-id:28"]=1 } };
        Check(!Observe(h,s),"não aplica leituras de outra data");
        h.Observe(s,false);
        Check(!Observe(h,s with {FarmToken="B"}),"não mistura dados de duas fazendas");
        Check(Observe(h,s) && !Observe(h,s),"observação idempotente");
        Check(h.Done["normal-97a"]==new JourneyMark(3,420,"Etapa especial do roteiro") &&
              h.IsDone("normal-97b") && !h.IsDone("normal-112a"),"data da leitura sem spoiler");
        var later=Day(3,600);
        h.Observe(later,false);
        Check(Today(h,later).Count(g=>Automatic(h,g,later))==2,"não desmarca ao guardar uma ferramenta");
        Check(!Start("Normal",3).IsDone("normal-97b"),"duas jornadas independentes");
        // A restauração anterior ao horário registrado exige revisão até mesmo após recarregar o histórico.
        h=JsonSerializer.Deserialize<JourneyHistory>(JsonSerializer.Serialize(h))!;
        Check(h.AutoGoals.Contains("normal-97b") && h.Done["normal-97b"].Minute==420,"persistência");
        s=s with {Minute=360};
        h.Observe(s,true);
        Check(!Observe(h,s) && h.Done["normal-97b"].Review &&
              !Automatic(h,Today(h,s).Single(g=>g.Id=="normal-97b"),s),"não sobrescreve revisão após retrocesso");

        // Compare a reserva exigida no prazo com um saldo ainda maior observado apenas depois do vencimento.
        h=Start("Ultimate");
        s=Day(13) with {Money=12000};
        h.Observe(s,false);
        Observe(h,s);
        Check(h.IsDone("ultimate-275b") && !h.IsDone("ultimate-361"),"reserva na data certa");
        var other=Start("Ultimate");
        s=Day(16) with {Money=15000};
        other.Observe(s,false);
        Observe(other,s);
        Check(!other.IsDone("ultimate-275b"),"saldo posterior não comprova saldo anterior");

        // No mesmo salto, separe a meta recuperável, o evento em data fixa e a rotina que já se renovou.
        h=Start("Normal");
        s=Day(8);
        h.Observe(s,false);
        var calendar=Schedule(h,s);
        Check(calendar.Pending.Single(t=>t.Goal.Id=="normal-107").Date==null,"festival não muda de dia");
        Check(calendar.Pending.All(t=>!t.Goal.Id.StartsWith("routine-")),"rotina não acumula");
        Check(calendar.Pending.Single(t=>t.Goal.Id=="normal-88").Date==h.Date,"plantio recuperável");
        Check(calendar.Pending.Single(t=>t.Goal.Id=="normal-97a").Date>h.Date,"rancho fechado na segunda");
        h.Toggle("normal-88","Pepinos");
        Check(Today(h,s).Any(g=>g.Id=="normal-88") && Schedule(h,s).Pending.All(t=>t.Goal.Id!="normal-88"),
              "etapa marcada permanece em concluídas");
        h.Skipped.Add("normal-97a");
        Check(!Schedule(h,s).Pending.Any(t=>t.Goal.Id=="normal-97a"),"ignorada respeitada");
        // Compare um histórico novo com outro que acompanhou o intervalo. O novo não presume falhas
        // manuais passadas.
        other=Start("Normal",8);
        var prior=Schedule(other,s).Pending;
        Check(prior.All(t=>t.Goal.Id!="normal-88") && prior.Any(t=>t.Goal.Id=="normal-97b"),
              "partida em andamento sem acúmulo de tarefas manuais anteriores");

        h=Start("Normal");
        s=Day(29,1160) with { Weather=1 }; // Chuva impede Kappa no último dia da primavera.
        h.Observe(s,false);
        calendar=Schedule(h,s);
        Check(calendar.Pending.Single(t=>t.Goal.Id=="normal-88").Date is >=120 and <140,
              "janela de cultivo da próxima primavera");
        Check(calendar.Pending.Single(t=>t.Goal.Id=="normal-128b").Date is >=120 and <150,"lago só na primavera");
        Check(calendar.Pending.Single(t=>t.Goal.Id=="normal-97a").Date==null,"primeira visita ao rancho expirada");
        Check(calendar.Pending.Single(t=>t.Goal.Id=="normal-675").Date>h.Date,"supermercado já fechou");
        s=Day(33) with {Capacity=4};
        h.Observe(s,false);
        Observe(h,s);
        Check(h.Done["normal-675"].Date==33 && !h.IsDone("normal-204"),"retomada registrada sem antecipar a próxima meta");
        Check(Today(h,s).Any(g=>g.Id=="normal-675"),"retomada automática visível no dia da leitura");

        // Atrase o plantio dois dias em cada roteiro e confira a projeção adaptada e a data editorial
        // original.
        foreach(var (level,plant,harvest,plantDay,harvestDay) in new[]{
            ("Normal","normal-183","normal-tomate-11",31,40),
            ("Expert","expert-273","expert-safra-6",60,65),
            ("Master","master-125b-12","master-157-27",11,26),
            ("Ultimate","ultimate-275-13","ultimate-352-27",12,26)})
        {
            var crops=Start(level,plantDay);
            crops.Observe(Day(plantDay+2),false);
            crops.Toggle(plant,"Plantio");
            var moves=Schedule(crops,Day(crops.Date));
            Check(!moves.ForDay(harvestDay).Any(g=>g.Id==harvest) &&
                moves.ForDay(harvestDay+2).Count(g=>g.Id==harvest)==1 &&
                JourneyRoutes.ForDay(level,1,harvestDay/30,harvestDay%30+1).Any(g=>g.Id==harvest),
                level+" · safra adiada sem alterar o guia original");
            if(level=="Expert")
                Check(moves.Pending.Single(t=>t.Goal.Id=="expert-safra-30").Date is null &&
                    moves.ForDay(91).All(g=>g.Id!="expert-safra-30"),"não prever batata-doce no inverno");
        }

        // Salte além do último dia de cada roteiro. Toda etapa fixa precisa de uma data de retomada ou
        // de uma justificativa.
        foreach(string route in JourneyRoutes.Names)
        {
            h=Start(route);
            s=Day(JourneyRoutes.Days(route)+3);
            h.Observe(s,false);
            calendar=Schedule(h,s);
            var goals=JourneyRoutes.All(route).Where(g=>!g.Id.StartsWith("routine-")).ToArray();
            Check(calendar.Pending.Select(t=>t.Goal.Id).Order().SequenceEqual(goals.Select(g=>g.Id).Order()),
                  $"{route} · todas as etapas anteriores têm destino ou justificativa");
            var allocated=calendar.Pending.Where(t=>t.Date.HasValue).ToArray();
            Check(allocated.Length>3 && allocated.GroupBy(t=>t.Date).All(group=>group.Count()<=2),
                  $"{route} · atrasos distribuídos");
            Check(allocated.All(t=>t.Date>=h.Date && calendar.ForDay(t.Date!.Value).Count(g=>g.Id==t.Goal.Id)==1),
                  $"{route} · agenda e atrasos coerentes");
            Check(allocated.All(t=>!JourneyBook.Events.Any(e=>e.Id.StartsWith("festival-") &&
                JourneyPlanner.Occurs(e,t.Date!.Value/120+1,t.Date.Value/30%4,t.Date.Value%30+1))),
                  $"{route} · festivais protegidos");
            Check(Schedule(h,s).Pending.SequenceEqual(calendar.Pending),$"{route} · agenda reproduzível");
        }
        Console.WriteLine("Jornada · metas observadas, dias pulados, retomadas dos quatro roteiros e revisão verificados.");
    }
}
