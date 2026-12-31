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
public sealed partial class JourneyHistory : IJsonOnDeserializing, IJsonOnDeserialized
{
    /// <summary>Nomes do catálogo que podem receber uma marca em <see cref="Peaks"/>.</summary>
    public static readonly string[] Candidates = ["Ann","Elli","Karen","Mary","Popuri"];
    /// <summary>Identificador da Jornada em formato GUID sem separadores. Também separa os planos
    /// agrícolas no disco.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Nome de um dos roteiros de <see cref="JourneyRoutes.Names"/>.</summary>
    public string Route { get; set; } = "Normal";
    /// <summary>Versão do roteiro registrada no histórico. A versão da estrutura do SQLite é
    /// independente.</summary>
    public string RouteVersion { get; set; } = "1.0.0";
    /// <summary>Identificador da última versão do port usada pela Jornada.</summary>
    public string LastBuild { get; set; } = "";
    /// <summary>Identidade da fazenda associada no primeiro registro. Uma divergência interrompe
    /// as atualizações.</summary>
    public string FarmToken { get; set; } = "";
    /// <summary>Último dia absoluto confirmado a partir de zero, ou -1 antes da primeira
    /// observação.</summary>
    public int Date { get; set; } = -1;
    /// <summary>Menor data observada, inclusive ao retornar a um estado mais antigo.</summary>
    public int StartedOn { get; set; } = -1;
    /// <summary>Dias sem leitura no último avanço de data. Uma volta no tempo zera essa
    /// lacuna.</summary>
    public int SkippedDays { get; set; }
    /// <summary>Chaves de conclusões automáticas, separadas das decisões manuais para possibilitar
    /// a revisão.</summary>
    public HashSet<string> AutoGoals { get; set; } = [];
    /// <summary>Evidências do dia ativo. O histórico não precisa armazenar uma cópia do inventário.</summary>
    public HashSet<string> TodayObserved { get; set; } = [];
    /// <summary>Minutos desde a meia-noite na leitura mais recente, ou -1 antes da
    /// conexão.</summary>
    public int Minute { get; set; } = -1;
    /// <summary>Confirmações por chave de tarefa, inclusive as que aguardam revisão após uma
    /// restauração.</summary>
    public Dictionary<string, JourneyMark> Done { get; set; } = [];
    /// <summary>Primeira vez em que cada pretendente alcançou 65.535 pontos nas leituras
    /// aceitas.</summary>
    public Dictionary<string, JourneyMark> Peaks { get; set; } = [];
    /// <summary>Maior pontuação observada por nome. Uma queda posterior não apaga o
    /// recorde.</summary>
    public Dictionary<string, int> Best { get; set; } = [];
    /// <summary>Versão da ordem dos duendes usada na leitura dos recordes. O formato atual é
    /// 2.</summary>
    public int SpriteOrder { get; set; } = 2;

    /// <summary>Parte da ordem de duendes da versão 2.1 para reconhecer históricos sem o campo <see
    /// cref="SpriteOrder"/>. Arquivos mais recentes substituem esse valor durante a
    /// leitura.</summary>
    void IJsonOnDeserializing.OnDeserializing() => SpriteOrder=1;
    /// <summary>Migra uma única vez os recordes dos duendes pela posição original na RAM. As
    /// marcações pessoais já foram feitas por nome e permanecem intactas.</summary>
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
    /// <summary>Metas criadas pelo jogador, com datas próprias independentes do roteiro.</summary>
    public List<JourneyGoal> Personal { get; set; } = [];
    /// <summary>Quantidades reservadas por ID de item. O planejamento preserva essas unidades para outros usos.</summary>
    public Dictionary<int,int> IngredientReservations { get; set; } = [];
    /// <summary>Meta de economia em G. A preferência não altera o saldo da fazenda.</summary>
    public int SavingsTarget { get; set; }
    /// <summary>Etapas dispensadas sem confirmação. Para tarefas diárias, a chave inclui o
    /// dia.</summary>
    public HashSet<string> Skipped { get; set; } = [];
    /// <summary>Identificadores de conteúdo revelado individualmente pelo jogador.</summary>
    public HashSet<string> Revealed { get; set; } = [];
    /// <summary>Preferência de exibição dos detalhes de eventos desta Jornada.</summary>
    public bool Spoilers { get; set; }
    /// <summary>Converte ano e dia iniciados em 1 e estação iniciada em 0 para a linha do tempo do
    /// histórico.</summary>
    public static int DayIndex(int year,int season,int day) => (year - 1) * 120 + season * 30 + day - 1;
    /// <summary>Formata o dia absoluto como ano, dia e estação, ou indica que a data está
    /// ausente.</summary>
    public static string Stamp(int date) => date < 0 ? "sem data" : $"Ano {date / 120 + 1} · {date % 30 + 1}/{date / 30 % 4 + 1}";
    /// <summary>Considera concluída somente uma marca existente e sem revisão pendente.</summary>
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
        if (today>=0 && today<JourneyRoutes.Days(Route)) changed |= ObservedDates.Add(today);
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
            ReviewRoutes(today,s.Minute,restored);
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
public sealed class JourneyStore(string path)
{
    // A biblioteca do Windows recebe texto em UTF-8. O banco da Jornada é separado dos arquivos
    // do jogo.
    private const string Lib = "winsqlite3.dll";
    /// <summary>Abre o arquivo pelo nome em UTF-8 e retorna a conexão usada nas operações da
    /// Jornada.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string filename,out nint db,int flags,nint vfs);
    /// <summary>Libera a conexão ao fim de cada operação, depois da finalização das
    /// instruções.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_close(nint db);
    /// <summary>Limita em milissegundos a espera por um bloqueio da base local.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_busy_timeout(nint db,int ms);
    /// <summary>Compila a instrução SQL antes de associar os valores. O chamador libera a instrução
    /// com <c>sqlite3_finalize</c>.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_prepare_v2(nint db,[MarshalAs(UnmanagedType.LPUTF8Str)] string sql,int len,out nint stmt,nint tail);
    /// <summary>Associa texto UTF-8 a um parâmetro numerado a partir de um. O modo transitório copia
    /// o conteúdo para o SQLite.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_bind_text(nint stmt,int index,[MarshalAs(UnmanagedType.LPUTF8Str)] string value,int len,nint destructor);
    /// <summary>Avança a instrução e informa se há uma linha disponível, se o comando terminou ou se
    /// ocorreu um erro.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_step(nint stmt);
    /// <summary>Fornece o ponteiro UTF-8 da coluna na linha atual, com índices iniciados em
    /// zero.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern nint sqlite3_column_text(nint stmt,int index);
    /// <summary>Libera a instrução preparada mesmo quando a leitura de uma linha falha.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_finalize(nint stmt);
    /// <summary>Devolve a descrição UTF-8 do erro da conexão para compor a mensagem do
    /// histórico.</summary>
    [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] private static extern nint sqlite3_errmsg(nint db);

    /// <summary>Converte um resultado diferente de SQLITE_OK em erro de leitura ou gravação. <see
    /// cref="Execute"/> trata os códigos de linha e conclusão antes desta verificação.</summary>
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
            // Os parâmetros começam em 1. O último -1 (SQLITE_TRANSIENT) pede ao SQLite uma cópia do
            // texto.
            for (int i=0;i<args.Length;i++) Check(db,sqlite3_bind_text(st,i+1,args[i],-1,-1));
            int result;
            // SQLITE_ROW (100) disponibiliza uma linha até o próximo passo. SQLITE_DONE (101) encerra o
            // comando.
            while ((result=sqlite3_step(st))==100) row?.Invoke(st);
            if (result!=101) Check(db,result);
        }
        finally { sqlite3_finalize(st); }
    }
    /// <summary>Copia o texto da linha antes de avançar ou liberar a instrução. Uma coluna nula
    /// resulta em texto vazio.</summary>
    private static string Column(nint st,int index) => Marshal.PtrToStringUTF8(sqlite3_column_text(st,index)) ?? "";
    /// <summary>Abre a base local, verifica o formato antes de qualquer migração e limita o tempo de espera
    /// por uma trava.</summary>
    private void Use(Action<nint> work)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        // Abra para leitura e escrita (2), criando a base se necessário (4).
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

    /// <summary>Aviso da última leitura sobre recuperação pela revisão anterior ou registro que
    /// não pôde ser aberto.</summary>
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
                        !JourneyRoutes.Names.Contains(h.Route) || !h.ValidRoutes || h.FarmToken is null || h.Done is null || h.Peaks is null || h.Best is null ||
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
    /// <summary>Serializa o histórico usando seu próprio identificador como chave da
    /// linha.</summary>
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
