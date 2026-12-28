using System.Text.Json;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;
using static Refarmed.Tools.Cheats.JourneyPlanner;

/// <summary>Sequências de leituras de uma partida simulada para testar confirmação, reabertura e renovação
/// das tarefas diárias.</summary>
internal static class JourneyRoutineChecks
{
    /// <summary>Distingue no relatório os casos de confirmação, revisão e retomada da rotina.</summary>
    static void Check(bool ok, string scenario)
    {
        if (!ok) throw new InvalidOperationException("Rotina · "+scenario);
    }

    /// <summary>Monta somente as contagens disponíveis na amostra, preservando a diferença entre zero e
    /// ausência.</summary>
    static Dictionary<string,int> Values(params (string,int)[] entries) => entries.ToDictionary(v=>v.Item1,v=>v.Item2);
    /// <summary>Declara os indicadores positivos e mantém os demais sem leitura explícita.</summary>
    static Dictionary<string,bool> Facts(params string[] keys) => keys.ToDictionary(k=>k,_=>true);
    /// <summary>Representa uma unidade do item no inventário que participa da comparação entre duas
    /// amostras.</summary>
    static Dictionary<int,int> One(int id) => new() { [id]=1 };

    /// <summary>Avança o histórico por cenários de cuidado, coleta e venda com indicadores presentes,
    /// ausentes ou restaurados.</summary>
    internal static void Run()
    {
        var h=new JourneyHistory();
        var s=new JourneySnapshot{Year=1,Season=0,Day=2,Minute=360,Weekday=1,FarmToken="A",Weather=0,
            ToWater=3, ToHarvest=2, Values=Values(("dog",1),("spawn:88",3),("picked:88",1))};
        JourneySnapshot? last=null;
        // Valide a data no histórico antes de reconciliar a rotina. Uma restauração rompe a sequência
        // de leituras.
        void Update(JourneySnapshot now,bool restore=false)
        {
            h.Observe(now,restore);
            JourneyRoutine.Observe(h,now,restore ? null : last);
            JourneyReschedule.Observe(h,now);
            last=now;
        }
        bool Done(string key)=>h.IsDone(DayKey(h,key));
        List<DailyTask> Tasks()=>JourneyRoutine.Tasks(h,last!).ToList();
        bool Has(string key)=>Tasks().Any(t=>t.Key==DayKey(h,key));
        Update(s);
        Check(Has("dog") && !Has("brush") && Has("water") && Has("harvest"),"sem cavalo, sem escovação");
        Check(!Done("pick/88") && Tasks().Any(t=>t.Title.Contains("1/3")),"progresso parcial do bambu");
        Check(!JourneyRoutine.Observe(h,s,null),"leitura idêntica não grava novamente");
        // Ao entrar em outra área, a ausência de contagem do terreno precisa conservar o trabalho observado
        // antes.
        var care=s with {Minute=370,ToWater=null,ToHarvest=null,
            Values=Values(("dog",1),("horse",1),("tool-id:28",1),("picked:88",3),("spawn:88",3),("eggsLeft",3),("hens",2)),
            Facts=Facts("dogHeld","horseBrushed","talked:Karen","hensFed")};
        Update(care);
        Check(Has("water") && !Done("water") && Has("harvest"),"ausência de leitura do campo");
        Check(Done("pick/88") && Done("dog") && Done("brush") && !Done("dogCall") && Done("hens"),"sinais separados");
        Check(Done("talk/Karen") && !Done("gift/Karen"),"conversa não comprova presente");
        Check(!Done("eggs"),"ainda há ovos");
        // A contagem zero após uma pendência conclui o trabalho. Voltar a encontrar canteiros reabre as
        // tarefas.
        var finished=care with {Minute=380,ToWater=0,ToHarvest=0,Values=Values(("eggsLeft",0),("hens",2)),
            Facts=Facts("gifted:Karen","horseCalled","fishFed","cowsMilked","beehive","honeyTaken","barnTalked","barnFed","barnBrushed")};
        Update(finished);
        Check(Done("water") && Done("harvest") && Done("gift/Karen") && Done("eggs") && Done("honey"),"campo e colmeia");
        Update(finished with {ToWater=1,ToHarvest=1});
        Check(!Done("water") && !Done("harvest"),"novas necessidades reabrem o campo");
        Check(h.Done["1/dog"].Minute==370 && h.AutoGoals.Contains("1/dog"),"hora da primeira confirmação");
        var adult=finished with { Minute=390,Values=Values(("horse",1)),Facts=Facts("horseGrown","riding") };
        Update(adult);
        Check(Has("ride") && Done("ride"),"cavalgar com o cavalo adulto");
        Update(adult with { Minute=400,Facts=Facts("horseGrown") });
        Check(Done("ride"),"desmontar não reabre a tarefa de cavalgar");
        // Uma nova sessão pode retomar a mesma fazenda e ainda precisa reconhecer as evidências já
        // registradas.
        var sameFarm=JsonSerializer.Deserialize<JourneyHistory>(JsonSerializer.Serialize(h))!;
        Check(sameFarm.IsDone("1/dog") && !new JourneyHistory{FarmToken="A"}.IsDone("1/dog"),"mesma fazenda, perfis distintos");
        // Restaurar uma partida anterior preserva marcações para revisão. Saltar dias renova as tarefas
        // que só valem para a data atual.
        Update(care with {Minute=360},true);
        Check(h.Done["1/dog"].Review && !Done("dog"),"restauração não sobrescreve revisão");
        Update(s with {Day=10,ToWater=0,ToHarvest=0});
        Check(h.SkippedDays==7 && !Done("dog") && !Has("harvest") && !Has("water"),"pulo limpa pendências diárias");
        Check(!JourneyRoutine.Observe(h,s,null) && !JourneyRoutine.Observe(h,last! with {FarmToken="B"},null),"rejeitar diário incorreto");
        // A seleção de plantas silvestres muda com a estação e exclui produtos cuja ausência já está
        // confirmada.
        Update(s with {Day=11,Season=1,Values=Values(("horse",1))});
        Check(!Has("pick/88") && Has("pick/94") && Has("horseCall") && !Has("brush"),"verão e potro sem escova");
        Update(s with {Season=2,Values=Values(("spawn:90",0))});
        Check(Has("pick/89") && Has("pick/92") && !Has("pick/90") && Tasks().Single(t=>t.Key.EndsWith("/mine")).Later,"outono contextual");
        Update(s with {Season=3,ToWater=0,Weather=4});
        Check(!Has("shipWild") && Has("mine") && Tasks().All(t=>t.Later),"nevasca adia a saída");

        h=new(); last=null;
        // Coletar minério e depositá-lo no caixote são etapas independentes, mesmo que o jogador as faça em
        // sequência.
        var mine=s with {ToWater=null,ToHarvest=null,Values=Values(("area",68),("inHand",0)),Facts=Facts("inMine")};
        Update(mine with {Bag=One(0x7B)});
        Check(!Done("mine"),"estoque não é aquisição");
        Update(mine with {Bag=One(0x7B),Values=Values(("area",68),("inHand",0x7B))});
        Check(!Done("mine"),"tirar da mochila não comprova mineração");
        Update(mine);
        Update(mine with {Bag=One(0x7A),Values=Values(("area",68),("inHand",0x7A))});
        Check(Done("mine") && !Done("ship"),"mineração separada do depósito");
        // Uma mudança na carteira sem alteração do caixote não comprova envio. Depois, simule a saída
        // da mão pelo valor esperado.
        var box=s with {Values=Values(("area",1),("inHand",0x7A),("shippingGold",50)),Bag=One(0x7A)};
        Update(box);
        Update(box with {Money=9999});
        Check(!Done("ship"),"saldo e produto de ontem não comprovam depósito");
        Update(box with {Bag=new Dictionary<int,int>(),Values=Values(("area",1),("inHand",0),("shippingGold",75))});
        Check(Done("ship") && Done("shipOre") && !Done("shipWild"),"depósito compatível com minério");
        Update(box with {Day=3,Values=Values(("shippingGold",125))});
        Check(!Done("ship") && !Done("mine"),"depósito não atravessa a virada");
        // Com lista de produtos disponível, o envio de bambu pode ser reconhecido mesmo sem observar
        // sua coleta.
        Update(box with {Day=3,Values=Values(("shippingGold",0)),Facts=Facts("binKnown")});
        Update(box with {Day=3,Values=Values(("shippingGold",50),("bin:88",1)),Facts=Facts("binKnown")});
        Check(Done("shipWild") && !Done("pick/88"),"venda não comprova coleta");
        Update(box with {Day=4,Values=Values(("shippingGold",0)),Bag=One(0x7A)});
        Update(box with {Day=4,Values=Values(("shippingGold",20)),Bag=new Dictionary<int,int>()});
        Check(Done("ship") && !Done("shipOre"),"depósito sem prova de item");
        // Verifique se rotina, roteiro e relacionamentos coexistem sem compartilhar uma chave de conclusão.
        foreach (var route in JourneyRoutes.Names)
        {
            h=new(){Route=route};
            last=null;
            Update(s);
            var plan=Build(h,s,new Dictionary<string,GameSession.VillagerReading>());
            Check(plan.Tasks.Select(t=>t.Key).Distinct().Count()==plan.Tasks.Count &&
                plan.Tasks.Any(t=>t.Routine) && plan.Tasks.Any(t=>t.Goal!=null) &&
                plan.Tasks.Any(t=>t.Person!=null),route+" preserva tarefas anteriores");
        }
        Console.WriteLine("Jornada · cuidados, campo, coletas, minérios, depósitos, estações e retornos verificados.");
    }
}
