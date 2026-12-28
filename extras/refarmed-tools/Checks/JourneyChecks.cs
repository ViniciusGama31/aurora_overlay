using Refarmed.Tools;
using System.Runtime.InteropServices;
using System.Text.Json;
using Refarmed.Tools.Cheats;
using static Refarmed.Tools.Cheats.JourneyPlanner;
using static Refarmed.Tools.Cheats.JourneyBook;

/// <summary>Cenários integrados do planejador diário, marcos de relacionamento e persistência de
/// históricos.</summary>
internal static class JourneyChecks
{
    /// <summary>Identifica em qual etapa do planejamento diário ou da persistência houve
    /// divergência.</summary>
    private static void Require(bool ok,string step)
    {
        if (!ok) throw new InvalidOperationException("Jornada · "+step);
    }
    /// <summary>Simula a evolução de uma partida, inclusive alterações de horário e escolhas de
    /// casamento.</summary>
    internal static void Run()
    {
        var s=new JourneySnapshot { Year=1,Season=0,Day=8,Minute=490,Weekday=0,PlayerBirthdayDay=16,PlayerBirthdaySeason=0,
            Stamina=12,Fatigue=0,Married=false,Engaged=false,FreeSlots=2,Capacity=2,InventoryComplete=true,ToWater=12,ToHarvest=5 };
        var h=new JourneyHistory();
        h.Observe(s,false);
        Require(Heart(4999)=="Preto" && Heart(5000)=="Roxo" && Heart(59999)=="Laranja" && Heart(60000)=="Vermelho","cores");
        // O primeiro 65.535 registra um único recorde. Uma leitura repetida ou uma queda posterior
        // preserva o marco.
        foreach(var points in new[]{60000,65534,65535,65535,65335})
        {
            h.Observe(s with {Affection=new Dictionary<string,int>{{"Karen",points}}},false);
            Require(h.Peaks.Count==(points is 65535 or 65335 ? 1 : 0),"máximo não equivale ao vermelho");
        }
        h.Observe(s with {Affection=JourneyHistory.Candidates.ToDictionary(x=>x,x=>65535)},false);
        Require(h.Peaks.Count==1,"bloco inválido");
        // Faça uma marcação antes e outra depois do horário restaurado para testar revisão seletiva.
        h.Toggle("first","Conversa");
        h.Observe(s with {Minute=540},false);
        h.Toggle("second","Presente");
        h.Observe(s with {Minute=500},true);
        Require(h.Peaks.Count==1 && h.IsDone("first") && h.Done["second"].Review,"revisão seletiva");
        h.Toggle("second","Presente");
        Require(h.IsDone("second"),"decisão manual");
        var elli=People.Single(x=>x.Name=="Elli");
        Require(Birthday(elli,s)==20 && Birthday(elli,s with {PlayerBirthdayDay=15})==16 && Birthday(elli,null)<0,"aniversário alternativo");
        var places=VillagerOverlay.People.ToDictionary(p=>p.Name,p=>new GameSession.VillagerReading(490,"Praça",false,VillagerAccess.Public));
        // Os limites do festival são inclusivos. Compare também instantes logo antes e depois da janela.
        foreach(int m in new[]{590,600,890,900})
        {
            var task=Build(h,s with {Minute=m},places).Tasks.Single(t=>t.Event=="festival-0-08");
            Require(task.Later==(m<600 || m>890),"limites do festival");
        }
        var b=Build(h,s,places);
        Require(b.Next(h)?.Key.EndsWith("/rest")==true && b.Tasks.SequenceEqual(Build(h,s,places).Tasks),"prioridade estável");
        Require(b.Tasks.Any(t=>t.Key.EndsWith("/water")) && b.Tasks.Any(t=>t.Key.EndsWith("/harvest")),"fazenda");
        h.Personal.Add(new("test","Visitar",h.Date,false));
        h.Personal.Add(new("daily","Cuidar",h.Date,true));
        h.Observe(s with {Day=9},false);
        var tomorrow=Build(h,s with {Day=9},places);
        Require(!tomorrow.Tasks.Any(t=>t.Key.EndsWith("/test")) && tomorrow.Tasks.Any(t=>t.Key.EndsWith("/daily")),"metas renovadas");
        // Duas pessoas gostam do mesmo item e há apenas uma unidade confirmada. A segunda visita exige
        // conferir o estoque.
        var shared=Gifts("Karen").Where(g=>g.Reaction<2).Select(g=>g.Id)
            .Intersect(Gifts("Ann").Where(g=>g.Reaction<2).Select(g=>g.Id)).First();
        var gifts=Allocate(["Karen","Ann"],s with {Bag=new Dictionary<int,int>{{shared,1}},InventoryComplete=false},places);
        Require(gifts.Count==2 && gifts.Count(x=>x.From=="Com você")==1 && gifts.Count(x=>x.From=="Conferir estoque")==1,"reserva de unidade");
        places["Karen"]=new(660,"Residência",false,VillagerAccess.Restricted);
        Require(!Build(h,s,places).Gifts.Any(g=>g.Person=="Karen"),"local privado");
        Require(Satisfied(new("test","","",1,0,1,1,Condition:"bag>=1"),s with {Capacity=4}),"mochila média");
        // Mesmo quando o roteiro inclui o pedido de casamento, a decisão deve continuar com o jogador.
        h.Route="Master";
        s=s with {Season=3,Day=15};
        h.Observe(s,false);
        Require(Build(h,s,places).Tasks.Single(t=>t.Key=="master-508b").Later,"adiar proposta");
        Require(Build(h,s with {Engaged=true},places).Tasks.All(t=>t.Key!="master-508b"),"compromisso anterior");
        h.Route="Normal";
        s=s with {Year=3,Season=2,Day=20};
        h.Observe(s,false);
        Require(JourneyRoutes.ForDay("Normal",3,2,20).All(g=>g.Id.StartsWith("routine-")) && Build(h,s,places).Tasks.Any(t=>t.Key.EndsWith("/season")),"lacuna editorial");
        h.Route="Ultimate";
        s=s with {Year=1,Season=0,Day=2};
        h.Observe(s,false);
        foreach(var minute in new[]{390,400,600,1000})
            Require(Build(h,s with {Minute=minute},places).Tasks.Single(t=>t.Key=="ultimate-49").Later==(minute<400 || minute>=960),"janela da mina");
        Store(h);
        Console.WriteLine("Jornada · agenda, calendário, prioridades, recordes, estoques e histórico SQLite verificados.");
    }

    /// <summary>Exercita isolamento, recuperação e migração em uma base SQLite exclusiva da
    /// verificação.</summary>
    private static void Store(JourneyHistory h)
    {
        if(!OperatingSystem.IsWindows()) return;
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root!=null && !Directory.Exists(Path.Combine(root.FullName,"extras","refarmed-tools"))) root=root.Parent;
        if(root==null) throw new Exception("Use o repositório para testar a Jornada.");
        string dir=Path.Combine(root.FullName,"scratch","refarmed-tools","journey-checks",Guid.NewGuid().ToString("N"));
        var path=Path.Combine(dir,"teste.sqlite3");
        var store=new JourneyStore(path);
        Require(store.Load().Count==0 && !File.Exists(path),"consulta sem gravação");
        // Duas gravações da mesma Jornada guardam revisões. Outra Jornada na mesma data precisa de
        // identidade própria.
        store.Save(h);
        store.Save(h);
        store.Save(new JourneyHistory{Date=h.Date,Route=h.Route});
        var all=store.Load();
        Require(all.Count==2 && all.Single(x=>x.Id==h.Id).Peaks.Count==1 && all.Single(x=>x.Id!=h.Id).Peaks.Count==0,"históricos isolados");
        // Corrompa a revisão atual para que o próximo carregamento precise recuperar a versão anterior.
        store.Save(h.Id,"{");
        Require(store.Load().Count==2 && store.Warning!=null,"revisão anterior recuperada");
        bool failed=false;
        try { new JourneyStore(Path.Combine(path,"falha")).Save(h); }
        catch(IOException) {failed=true;}
        Require(failed,"erro de gravação");
        // Monte diretamente o esquema anterior para conferir a migração e a criação de uma cópia de
        // segurança.
        var prior=Path.Combine(dir,"v1.sqlite3");
        var history=JsonSerializer.Serialize(h).Replace("'","''");
        Sql(prior,$"CREATE TABLE journeys(id TEXT PRIMARY KEY,payload TEXT NOT NULL); INSERT INTO journeys VALUES('{h.Id}','{history}'); PRAGMA user_version=1;");
        var upgraded=new JourneyStore(prior);
        Require(upgraded.Load().Single().Peaks.Count==1 && Directory.GetFiles(dir,"*.bak").Length==1,"migração de v1 preserva versão anterior");
        // Fechar a conexão antes do COMMIT simula a interrupção de uma gravação.
        Sql(prior,"BEGIN IMMEDIATE; DELETE FROM journeys;");
        Require(upgraded.Load().Single().Id==h.Id,"interrupção sem COMMIT");
        var linked=new JourneyHistory {FarmToken="original"};
        bool refused=false;
        try { linked.Observe(new(){FarmToken="outra"},false); }
        catch(InvalidOperationException) {refused=true;}
        Require(refused && linked.Date==-1,"vínculo de outra fazenda");
    }
    /// <summary>Abre a base descartável com o SQLite do Windows usando um caminho em UTF-8.</summary>
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_open([MarshalAs(UnmanagedType.LPUTF8Str)]string path,out nint db);
    /// <summary>Executa instruções de preparação da base sem passar pelo migrador em teste.</summary>
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_exec(nint db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,nint callback,nint context,nint error);
    /// <summary>Encerra a conexão de teste, inclusive no cenário de transação interrompida.</summary>
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_close(nint db);
    /// <summary>Prepara casos de erro diretamente na base de teste, fora da camada de validação normal da
    /// Jornada.</summary>
    private static void Sql(string path,string sql)
    {
        Require(sqlite3_open(path,out var db)==0,"abrir base de teste");
        try { Require(sqlite3_exec(db,sql,0,0,0)==0,"preparar migração"); }
        finally {sqlite3_close(db);}
    }
}
