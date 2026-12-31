using System.Text.Json;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;
using static Refarmed.Tools.Cheats.JourneyPlanner;

/// <summary>Verifica o contrato entre modo, detonado e partida sem usar memória de um jogo real.</summary>
internal static class FaithfulJourneyChecks
{
    private static JourneySnapshot Day(int d,int minute=700,int capacity=2)=>new()
    {
        Year=d/120+1,Season=d/30%4,Day=d%30+1,Weekday=d%7,Minute=minute,Weather=0,
        FarmToken="sintética",Money=0,Capacity=capacity,Stamina=10,Fatigue=97,FreeSlots=capacity,
        ToWater=1,ToHarvest=1
    };

    private static void Require(bool condition,string scenario)
    {
        if(!condition) throw new InvalidOperationException("Jornada fiel · "+scenario);
    }

    private static DailyPlan Read(JourneyHistory h,JourneySnapshot s,bool restored=false)
    {
        h.Observe(s,restored);
        JourneyRoutine.Observe(h,s,null);
        JourneyFaithful.Observe(h,s);
        return Build(h,s,new Dictionary<string,GameSession.VillagerReading>());
    }

    internal static void Run()
    {
        // Leitura antiga: não havia escolha de modo nem um arquivo por detonado.
        var h=JsonSerializer.Deserialize<JourneyHistory>("""{"Route":"Normal","Done":{"normal-70":{"Date":1,"Minute":500,"Label":"Casa"}}}""")!;
        Require(!h.Faithful && h.IsDone("normal-70") && h.OtherRoutes.Count==0,"padrão da atualização");
        h.Personal.Add(new("meta","Objetivo criado pelo jogador",1,true));
        var s=Day(1);
        var adaptive=Read(h,s);
        var baseline=adaptive.Tasks.Select(t=>t.Key).ToArray();
        Require(baseline.Contains("1/rest") && baseline.Contains("1/meta"),"adaptativa mantém os extras");
        h.Faithful=true;
        var faithful=Read(h,s);
        Require(faithful.Tasks.All(t=>t.Goal!=null && !FaithfulCatalog.IsNote(t.Goal)) &&
            !faithful.Tasks.Any(t=>t.Key is "1/rest" or "1/meta"),"seleção sem extras");
        Require(h.IsDone("normal-70") && !h.IsDone("normal-70-tv"),"um resumo antigo não comprova subtarefas");
        Require(faithful.Tasks.Any(t=>t.Key=="normal-88"),"etapa compartilhada");
        h.Toggle("normal-88","Plantio");
        h.Faithful=false;
        Require(Read(h,s).Tasks.Any(t=>t.Key=="normal-88" && h.IsDone(t.Key)),"mesma chave entre modos");
        h.Toggle("normal-88","Plantio");
        Require(Read(h,s).Tasks.Select(t=>t.Key).SequenceEqual(baseline),"ida e volta sem alterar a ordem");
        h.Faithful=true;
        var water=Read(h,s with {ToWater=0});
        Require(water.Tasks.Any(t=>t.Key=="1/water" && t.Automatic),"rega compartilhada");
        Require(!Read(h,Day(2)).Tasks.Any(t=>t.Key=="1/water" || t.Key=="2/water" && t.Automatic),"rotina diária independente");
        h=new(){Faithful=true};
        Read(h,Day(10));
        Read(h,Day(16));
        Require(JourneyFaithful.Past(h,false).All(p=>p.Goal.Id!="normal-675"),"prazo inclusivo");
        var after=Read(h,Day(17));
        Require(after.Tasks.All(t=>t.Key!="normal-675") &&
            JourneyFaithful.Past(h,false).Count(p=>p.Goal.Id=="normal-675")==1,"uma pendência separada");
        Read(h,Day(18,capacity:4));
        Require(h.Done["normal-675"].Date==18 && h.AutoGoals.Contains("normal-675") &&
            JourneyFaithful.Past(h,false).All(p=>p.Goal.Id!="normal-675"),"data observada da mochila");
        h=new(){Faithful=true};
        Read(h,Day(1));
        Read(h,Day(18));
        Require(JourneyFaithful.Past(h,true).Any(p=>p.Goal.Id=="normal-675") &&
            JourneyFaithful.Past(h,false).All(p=>!FaithfulCatalog.IsRoutine(p.Goal)),"lacuna não é falha nem dívida diária");

        h=new(){Faithful=true};
        Read(h,Day(14,capacity:4));
        h.Toggle("normal-88","Plantio");
        h.Skipped.Add("normal-119");
        var identity=h.Id;
        h.ChangeRoute("Master");
        Read(h,Day(14,capacity:4));
        Require(h.Id==identity && !h.IsDone("normal-88") && !h.Skipped.Contains("normal-119") &&
            h.AutoGoals.Contains("master-547a") && h.Done["master-547a"].Date==14,"conquista observada no Master");
        // O armazenamento real usa a mesma serialização. Repetir um salvamento é idempotente.
        var root=new DirectoryInfo(Environment.CurrentDirectory);
        while(root!=null && !File.Exists(Path.Combine(root.FullName,"Aurora.slnx"))) root=root.Parent;
        var store=new JourneyStore(Path.Combine(root!.FullName,"scratch","refarmed-tools","journey-checks",
            Guid.NewGuid().ToString("N"),"faithful.sqlite3"));
        store.Save(h);
        store.Save(h);
        h=store.Load().Single();
        h.ChangeRoute("Normal");
        Require(h.Id==identity && h.Faithful && h.IsDone("normal-88") && h.Skipped.Contains("normal-119"),
            "retomar após reinício");
        Read(h,Day(7),true);
        h.ChangeRoute("Master");
        Require(h.Done["master-547a"].Review && !h.IsDone("master-547a"),"histórico inativo revisado ao retroceder");
        var another=new JourneyHistory {Route="Master",FarmToken=h.FarmToken};
        Require(another.Id!=h.Id && !another.IsDone("master-547a"),"outro diário de nome igual");
        h=new(){Route="Ultimate",Faithful=true};
        h.Done["ultimate-212a"]=new(1,670,"Resumo antigo");
        var chicken=Read(h,Day(1) with {Values=new Dictionary<string,int>{{"chickens",1}}});
        Require(chicken.Tasks.Any(t=>t.Key=="ultimate-212a-chicken" && t.Automatic) &&
            chicken.Tasks.Any(t=>t.Key=="ultimate-212a-feed" && !t.Automatic && !h.IsDone(t.Key)),"ração precisa de evidência própria");
        // Uma anotação agregada de 2.2 continua acessível. Reler e salvar não deve
        // confirmar a ração nem criar um segundo histórico para a mesma partida.
        for (int i=0;i<2;i++)
        {
            store.Save(h);
            h=store.Load().Single(entry=>entry.Id==h.Id);
            Read(h,Day(1) with {Values=new Dictionary<string,int>{{"chickens",1}}});
            Require(h.IsDone("ultimate-212a") && JourneyFaithful.CheckPart(h,"ultimate-212a-feed") &&
                !JourneyFaithful.CheckPart(h,"ultimate-212a-chicken"),"resumo preservado e conferência sem duplicação");
        }
        Read(h,Day(2));
        Require(JourneyFaithful.Past(h,true).Count(p=>p.Goal.Id=="ultimate-212a-feed")==1,
            "parte não comprovada vai para conferência");
        h.Toggle("ultimate-212a-feed","Ração");
        Require(!JourneyFaithful.CheckPart(h,"ultimate-212a-feed") && h.IsDone("ultimate-212a"),
            "confirmar a parte mantém a marca do resumo");
        Require(Read(h,Day(33)).Tasks.Any(t=>t.Key=="ultimate-514"),"reserva para a frigideira ainda válida");
        var empty=JourneySummary.From(h,Read(h,Day(44)));
        Require(empty.Total==0 && !empty.Finished && !empty.Progress.Contains("0/0") &&
            empty.Headline!="Tarefas concluídas","dia sem orientação");
        Require(Read(h,Day(61)).Tasks.Count==0,"nota sem caixa de seleção");
        var last=Read(h,Day(89) with {Money=500000});
        Require(last.Tasks.Any(t=>t.Key=="ultimate-745") && last.Tasks.All(t=>t.Key is not ("ultimate-751" or "ultimate-758")),
            "estimativa de saldo e epílogo fora da contagem");
        h.Toggle("ultimate-745","Vara");
        var summary=JourneySummary.From(h,Read(h,Day(90)));
        Require(summary.Finished && summary.Total==0 && summary.Next==null && h.Faithful,"balanço sem migração automática");
        Require(!JourneySummary.From(h,Read(h,Day(89,600),true)).Finished && !h.IsDone("ultimate-745"),
            "restaurar o último dia e rever marcações futuras");

        // O Windows impede a abertura para escrita enquanto a cópia de teste é exclusiva.
        // A última transação válida deve poder ser recuperada após uma tentativa malsucedida.
        var lockedPath=Path.Combine(root!.FullName,"scratch","refarmed-tools","journey-checks",
            Guid.NewGuid().ToString("N"),"isolated.sqlite3");
        var lockedStore=new JourneyStore(lockedPath);
        lockedStore.Save(h);
        bool failed=false;
        if (OperatingSystem.IsWindows())
        {
            using (File.Open(lockedPath,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                h.Faithful=false;
                try { lockedStore.Save(h); }
                catch (IOException) { failed=true; }
            }
            Require(failed && lockedStore.Load().Single().Faithful,"erro de escrita preserva a última versão");
            lockedStore.Save(h);
            Require(!lockedStore.Load().Single().Faithful,"nova tentativa de gravação");
        }
        int dates=0;
        foreach(string route in JourneyRoutes.Names)
        {
            h=new(){Route=route,Faithful=true};
            int length=JourneyRoutes.Days(route);
            for(int d=0;d<length;d++)
            {
                var read=Day(d);
                var plan=Read(h,read);
                var visible=JourneyFaithful.Day(h,d,read).Where(g=>!FaithfulCatalog.IsNote(g)).ToArray();
                var keys=visible.Select(g=>JourneyFaithful.Key(g,d)).ToArray();
                Require(plan.Tasks.Select(t=>t.Key).SequenceEqual(keys) && keys.Distinct().Count()==keys.Length,
                    $"chaves de Hoje e Agenda · {route} {d}");
                var result=JourneySummary.From(h,plan);
                Require(!result.Finished && result.Total==keys.Length && result.Done<=result.Total &&
                    result.Next==plan.Next(h),$"resumo · {route} {d}");
                Require(plan.Tasks.Where(t=>t.Goal?.Spoiler==true).All(t=>t.Title=="Etapa especial do roteiro"),
                    "spoilers ocultos no resumo");
                dates++;
            }
            var final=Read(h,Day(length));
            Require(JourneySummary.From(h,final).Finished && final.Tasks.Count==0 &&
                JourneyFaithful.Day(h,length+1,null).Count==0,"fim de "+route);
            h.Faithful=false;
            Require(Read(h,Day(length)).Tasks.Any(t=>t.Key.EndsWith("/rest")),"continuar na adaptativa");
        }
        Require(dates==690,"cobertura integrada");
        Console.WriteLine($"Jornada fiel · {dates} datas no planejador, agenda, balanços, equivalências, trocas e histórico verificados.");
    }
}
