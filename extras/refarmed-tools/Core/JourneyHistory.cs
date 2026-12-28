using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Refarmed.Tools;

/// <summary>Primeira confirmação de uma etapa. Uma marca em revisão deixa de contar como concluída até a
/// decisão do jogador.</summary>
public sealed record JourneyMark(int Date, int Minute, string Label, bool Review = false);
/// <summary>Objetivo identificado por chave estável, com dia de início absoluto e recorrência
/// opcional.</summary>
public sealed record JourneyGoal(string Id, string Label, int Date, bool Repeat);

/// <summary>Mantém a evolução de uma única Jornada, inclusive escolhas do jogador e recordes observados em
/// leituras válidas.</summary>
public sealed class JourneyHistory : IJsonOnDeserializing, IJsonOnDeserialized
{
    public static readonly string[] Candidates = ["Ann","Elli","Karen","Mary","Popuri"];
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Route { get; set; } = "Normal";
    public string RouteVersion { get; set; } = "1.0.0";
    public string LastBuild { get; set; } = "";
    public string FarmToken { get; set; } = "";
    public int Date { get; set; } = -1;
    public int StartedOn { get; set; } = -1;
    public int SkippedDays { get; set; }
    public HashSet<string> AutoGoals { get; set; } = [];
    // Só evidências da data ativa. Não guardar o inventário nem o estado do jogo.
    public HashSet<string> TodayObserved { get; set; } = [];
    public int Minute { get; set; } = -1;
    public Dictionary<string, JourneyMark> Done { get; set; } = [];
    public Dictionary<string, JourneyMark> Peaks { get; set; } = [];
    public Dictionary<string, int> Best { get; set; } = [];
    public int SpriteOrder { get; set; } = 2;

    // O histórico 2.1 guardava os máximos lidos na ordem antiga da RAM. Migrar só esses
    // valores, uma vez. As marcações pessoais foram feitas por nome e continuam válidas.
    void IJsonOnDeserializing.OnDeserializing() => SpriteOrder=1;
    void IJsonOnDeserialized.OnDeserialized()
    {
        if(SpriteOrder!=1 || Best is null) return;
        var old=new Dictionary<string,int>(Best);
        for(int i=0;i<Catalog.SpriteNames.Count;i++)
        {
            if(old.TryGetValue(Catalog.LegacySpriteNames[i],out int points)) Best[Catalog.SpriteNames[i]]=points;
            else Best.Remove(Catalog.SpriteNames[i]);
        }
        SpriteOrder=2;
    }
    public List<JourneyGoal> Personal { get; set; } = [];
    // Preferências de planejamento por Jornada. Nenhuma delas altera itens ou dinheiro.
    public Dictionary<int,int> IngredientReservations { get; set; } = [];
    public int SavingsTarget { get; set; }
    public HashSet<string> Skipped { get; set; } = [];
    public HashSet<string> Revealed { get; set; } = [];
    public bool Spoilers { get; set; }
    /// <summary>Converte ano e dia iniciados em 1 e estação iniciada em 0 para a linha do tempo do
    /// histórico.</summary>
    public static int DayIndex(int year,int season,int day) => (year - 1) * 120 + season * 30 + day - 1;
    public static string Stamp(int date) => date < 0 ? "sem data" : $"Ano {date / 120 + 1} · {date % 30 + 1}/{date / 30 % 4 + 1}";
    public bool IsDone(string key) => Done.TryGetValue(key, out var item) && !item.Review;
    /// <summary>Registra uma decisão manual e retira a associação anterior a uma conclusão detectada pelo
    /// jogo.</summary>
    public void Toggle(string key, string label)
    {
        AutoGoals.Remove(key);
        if (IsDone(key)) Done.Remove(key);
        else Done[key] = new(Date, Minute, label);
    }

    /// <summary>Incorpora uma leitura da mesma fazenda. O retorno indica alterações persistíveis além do
    /// avanço habitual do relógio.</summary>
    public bool Observe(JourneySnapshot s, bool restored)
    {
        int today = DayIndex(s.Year,s.Season,s.Day);
        if (FarmToken.Length!=0 && s.FarmToken!=FarmToken)
            throw new InvalidOperationException("A identificação da fazenda mudou. Escolha a Jornada correspondente.");
        bool changed = today != Date || FarmToken!=s.FarmToken;
        FarmToken=s.FarmToken;
        // O dia de trabalho começa às 06:00. A madrugada ainda pertence ao ciclo iniciado na manhã anterior.
        static int Order(int minute) => minute is >=0 and <360 ? minute+1440 : minute;
        int first = Math.Min(Date >= 0 ? Date : today, today);
        if (StartedOn < 0 || first < StartedOn)
        {
            StartedOn = first;
            changed = true;
        }
        bool rewind = restored || today < Date || today == Date && Order(s.Minute)<Order(Minute);
        if (today != Date || rewind)
        {
            TodayObserved.Clear();
            SkippedDays = Date < 0 ? 0 : Math.Max(0, today - Date - 1);
            changed = true;
        }
        // Ao voltar no tempo, preserve as confirmações em dúvida para revisão e mantenha os recordes já
        // observados.
        if (rewind)
        {
            foreach (var (key,value) in Done.ToArray())
                if (!value.Review && (value.Date > today || value.Date == today &&
                    (Order(value.Minute)>Order(s.Minute) || restored && Order(s.Minute)>=Order(Minute))))
                {
                    Done[key] = value with { Review = true };
                    changed = true;
                }
        }
        Date = today;
        Minute = s.Minute;
        // Leituras uniformes em 0xFFFF podem indicar dados indisponíveis. Evite conceder vários recordes por
        // engano.
        if (s.Affection.Count >= 5 && s.Affection.Values.All(v => v == 65535)) return changed;
        foreach (var (name,points) in s.Affection)
        {
            if (points < 0 || points > 65535) continue;
            if (points > Best.GetValueOrDefault(name,-1))
            {
                Best[name] = points;
                changed = true;
            }
            if (points == 65535 && Candidates.Contains(name))
                changed |= Peaks.TryAdd(name, new(today,s.Minute,name));
        }
        return changed;
    }
}

/// <summary>Guarda cada Jornada como documento JSON no SQLite do Windows e conserva uma revisão anterior por
/// identificador.</summary>
// SQLite ships with Windows 10/11. Keep writes atomic and retain the last valid
// revision in the same transaction. No paths to the port or its saves are used.
public sealed class JourneyStore(string path)
{
    private const string Lib = "winsqlite3.dll";
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string filename,out nint db,int flags,nint vfs);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_close(nint db);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_busy_timeout(nint db,int ms);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_prepare_v2(nint db,[MarshalAs(UnmanagedType.LPUTF8Str)] string sql,int len,out nint stmt,nint tail);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_bind_text(nint stmt,int index,[MarshalAs(UnmanagedType.LPUTF8Str)] string value,int len,nint destructor);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_step(nint stmt);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern nint sqlite3_column_text(nint stmt,int index);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_finalize(nint stmt);
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern nint sqlite3_errmsg(nint db);

    private static void Check(nint db,int code)
    {
        if (code != 0) throw new IOException("Histórico da Jornada · " + Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
    }
    /// <summary>Vincula os argumentos e entrega cada linha ao consumidor antes de liberar a instrução
    /// nativa.</summary>
    private static void Execute(nint db,string sql,Action<nint>? row = null,params string[] args)
    {
        Check(db,sqlite3_prepare_v2(db,sql,-1,out var st,0));
        try
        {
            for (int i=0;i<args.Length;i++) Check(db,sqlite3_bind_text(st,i+1,args[i],-1,-1));
            int result;
            while ((result=sqlite3_step(st))==100) row?.Invoke(st);
            if (result!=101) Check(db,result);
        }
        finally { sqlite3_finalize(st); }
    }
    private static string Column(nint st,int index) => Marshal.PtrToStringUTF8(sqlite3_column_text(st,index)) ?? "";
    /// <summary>Abre a base local, verifica o formato antes de qualquer migração e limita o tempo de espera
    /// por uma trava.</summary>
    private void Use(Action<nint> work)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        int result=sqlite3_open_v2(path,out var db,6,0);
        try
        {
            Check(db,result);
            Check(db,sqlite3_busy_timeout(db,500));
            string version="";
            Execute(db,"PRAGMA user_version",st=>version=Column(st,0));
            if (version is not ("0" or "1" or "2")) throw new IOException("Versão do histórico incompatível.");
            if (version!="2")
            {
                Execute(db,"BEGIN IMMEDIATE");
                if (version=="1")
                    File.Copy(path,path+".v1-"+Guid.NewGuid().ToString("N")+".bak");
                Execute(db,"CREATE TABLE IF NOT EXISTS journeys(id TEXT PRIMARY KEY, payload TEXT NOT NULL)");
                Execute(db,"ALTER TABLE journeys ADD COLUMN backup TEXT");
                Execute(db,"PRAGMA user_version=2");
                Execute(db,"COMMIT");
            }
            work(db);
        }
        finally { sqlite3_close(db); }
    }

    public string? Warning { get; private set; }
    /// <summary>Tenta a revisão anterior de cada registro se o conteúdo atual estiver ilegível. Preserva no
    /// disco os registros irrecuperáveis.</summary>
    public List<JourneyHistory> Load()
    {
        Warning=null;
        var all=new List<JourneyHistory>();
        if (!File.Exists(path)) return all;
        Use(db=>Execute(db,"SELECT id,payload,backup FROM journeys ORDER BY rowid DESC",st=>
        {
            for (int i=1;i<=2;i++)
            {
                try
                {
                    var h=JsonSerializer.Deserialize<JourneyHistory>(Column(st,i));
                    if (h is null || h.Id!=Column(st,0) || !Guid.TryParseExact(h.Id,"N",out _) ||
                        !JourneyRoutes.Names.Contains(h.Route) || h.FarmToken is null || h.Done is null || h.Peaks is null || h.Best is null ||
                        h.SpriteOrder!=2 || h.AutoGoals is null || h.TodayObserved is null || h.StartedOn is < -1 or >= 11880 ||
                        h.Skipped is null || h.Revealed is null || h.Personal is null || h.Done.Values.Any(x=>x is null) ||
                        h.Personal.Any(x=>x is null) || h.Peaks.Values.Any(x=>x is null) || h.Date is < -1 or >= 11880 ||
                        h.SavingsTarget is < 0 or > 9_999_999 || h.IngredientReservations is null ||
                        h.IngredientReservations.Any(r=>r.Key is <=0 or >=FarmOverlay.ItemCount || r.Value is <1 or >9999) ||
                        h.Peaks.Keys.Any(name=>!JourneyHistory.Candidates.Contains(name)) || h.Minute is < -1 or >= 1440) continue;
                    all.Add(h);
                    if(i==2) Warning="Recuperada a versão anterior da Jornada. Confira as últimas marcações.";
                    return;
                }
                catch (JsonException) { }
            }
            Warning="Histórico danificado. A Jornada afetada foi preservada e não será aberta.";
        }));
        return all;
    }
    public void Save(JourneyHistory h) => Save(h.Id,JsonSerializer.Serialize(h));
    /// <summary>Grava o novo documento e seu antecessor na mesma transação. Repetir um salvamento idêntico
    /// conserva a revisão útil.</summary>
    public void Save(string id,string payload) => Use(db=>
    {
        Execute(db,"BEGIN IMMEDIATE");
        Execute(db,"INSERT OR IGNORE INTO journeys(id,payload,backup) VALUES(?,?,?)",null,id,payload,payload);
        Execute(db,"UPDATE journeys SET backup=payload,payload=? WHERE id=? AND payload<>?",null,payload,id,payload);
        Execute(db,"COMMIT");
    });
}
