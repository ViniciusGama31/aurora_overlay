namespace Refarmed.Tools;

/// <summary>
/// Edição local dos detonados. O catálogo não consulta a partida nem o relógio, não desloca prazos e
/// não importa automaticamente etapas novas da Jornada adaptativa. Cada perfil escolhe explicitamente
/// quais fichas aprovadas pode compartilhar. Ver revisao-detonados.md para os critérios editoriais.
/// </summary>
public static partial class FaithfulCatalog
{
    private enum Kind { Step, Routine, Note }

    // A condição de exibição de uma rotina não prova a sua realização. Uma galinha existente, por
    // exemplo, habilita o lembrete diário, mas somente uma leitura da alimentação pode concluí-lo.
    private enum Needs { Always, Dog, GrownDog, Horse, Brush, AdultHorse, Chicken, Hen, Eggs, Cattle, Barn, Axe, Greenhouse }
    private sealed record Entry(RouteGoal Goal, Kind Kind, string Section, string? Key, Needs Requires);

    private static readonly Dictionary<string, Book> Books = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Normal"] = new("Normal", Normal),
        ["Expert"] = new("Expert", Expert),
        ["Master"] = new("Master", Master),
        ["Ultimate"] = new("Ultimate", Ultimate)
    };
    private static readonly Dictionary<string, Entry> Index = Books.Values
        .SelectMany(b => b.Entries).ToDictionary(e => e.Goal.Id, StringComparer.Ordinal);

    private static Book Find(string route) => Books.TryGetValue(route, out var book)
        ? book : throw new ArgumentException("Detonado desconhecido.", nameof(route));

    /// <summary>Devolve as etapas editoriais em ordem de leitura. A apresentação e datas sem cobertura não recebem tarefas.</summary>
    public static IReadOnlyList<RouteGoal> ForDay(string route, int year, int season, int day)
    {
        var calendar = Find(route).Calendar;
        if (year is < 1 or > 3 || season is < 0 or > 3 || day is < 1 or > 30) return [];
        int date = JourneyHistory.DayIndex(year, season, day);
        return date < calendar.Length ? calendar[date] : [];
    }

    /// <summary>Uma única ocorrência por ID, inclusive para compras com janela de vários dias.</summary>
    public static IReadOnlyList<RouteGoal> All(string route) => Find(route).Goals;

    /// <summary>Texto do balanço para consulta após a última data. Nunca gera novas tarefas.</summary>
    public static string Closing(string route) => Find(route).Ending;

    /// <summary>Rotinas expiram ao mudar o dia. Elas não geram pendências históricas.</summary>
    public static bool IsRoutine(RouteGoal goal) => Index.GetValueOrDefault(goal.Id)?.Kind == Kind.Routine;

    /// <summary>Projeções e dicas são material de consulta, sem marcação, cobrança ou pontuação.</summary>
    public static bool IsNote(RouteGoal goal) => Index.GetValueOrDefault(goal.Id)?.Kind == Kind.Note;

    /// <summary>Localiza a ficha na referência. A origem aponta ao trecho do detonado, sem armazenar a página original.</summary>
    public static string SourceNote(RouteGoal goal) => Index.GetValueOrDefault(goal.Id)?.Section ?? "";

    /// <summary>
    /// Chave da ação equivalente em JourneyRoutine, antes de receber a data. Null significa que não há
    /// equivalência exata. Recolher um produto não comprova a venda, por exemplo.
    /// </summary>
    public static string? RoutineKey(RouteGoal goal) => Index.GetValueOrDefault(goal.Id)?.Key;

    /// <summary>
    /// Omite lembretes impossíveis somente quando a mesma data dispõe de evidência. Na agenda futura e
    /// na consulta sem jogo, prevalecem as ressalvas escritas no próprio cartão. O chamador conserva as
    /// marcações já feitas se o pré-requisito deixar de existir durante o dia.
    /// </summary>
    public static bool Applies(RouteGoal goal, JourneySnapshot snapshot)
    {
        if (!Index.TryGetValue(goal.Id, out var entry) || entry.Kind != Kind.Routine ||
            snapshot.Year != goal.Year || snapshot.Season != goal.Season || snapshot.Day != goal.StartDay)
            return true;

        bool Available(string key) => !snapshot.Values.TryGetValue(key, out int count) || count != 0;
        bool Possible(string key) => !snapshot.Facts.TryGetValue(key, out bool fact) || fact;
        // ReadTools só insere uma chave quando encontra a ferramenta. A tabela de coleta, por outro
        // lado, distingue explicitamente uma contagem nula de uma leitura ausente.
        if (entry.Key == "harvest" && snapshot.ToHarvest == 0) return false;
        if (entry.Key == "water" && snapshot.ToWater == 0) return false;
        if (entry.Key?.StartsWith("pick/", StringComparison.Ordinal) == true &&
            !Available("spawn:" + entry.Key[5..])) return false;

        return entry.Requires switch
        {
            Needs.Dog => Available("dog"),
            Needs.GrownDog => Available("dog") && Possible("dogGrown"),
            Needs.Horse => Available("horse"),
            Needs.Brush => Available("horse") && (snapshot.Values.GetValueOrDefault("tool-id:28") > 0 || snapshot.Facts.GetValueOrDefault("horseBrushed")),
            Needs.AdultHorse => Available("horse") && Possible("horseGrown"),
            Needs.Chicken => Available("chickens"),
            Needs.Hen => Available("hens") && Available("chickens"),
            Needs.Eggs => Available("hens") && Available("chickens") && Available("eggsLeft"),
            Needs.Cattle => Available("cows"),
            Needs.Barn => Available("barnAnimals"),
            Needs.Axe => snapshot.Values.GetValueOrDefault("tool:axe") > 0,
            Needs.Greenhouse => Possible("greenhouse"),
            _ => true
        };
    }

    /// <summary>
    /// Índice materializado uma vez, reutilizado por Hoje, Agenda e consulta offline. Não há cruzamento
    /// com o plano do agricultor, agenda de aniversários ou tarefas extras da Jornada adaptativa.
    /// </summary>
    private sealed class Book
    {
        private readonly string name;
        private readonly string slug;
        private readonly IReadOnlyDictionary<string, RouteGoal> shared;
        private readonly List<Entry> entries = [];
        private int year, season;
        private string source = "";
        internal IReadOnlyList<Entry> Entries => entries;
        internal IReadOnlyList<RouteGoal>[] Calendar { get; }
        internal IReadOnlyList<RouteGoal> Goals { get; }
        internal string Ending { get; set; } = "";

        internal Book(string route, Action<Book> compose)
        {
            name = route;
            slug = name.ToLowerInvariant();
            shared = JourneyRoutes.All(route).Where(g => !g.Id.StartsWith("routine-", StringComparison.Ordinal))
                .ToDictionary(g => g.Id[(slug.Length + 1)..], StringComparer.Ordinal);
            compose(this);
            if (string.IsNullOrWhiteSpace(Ending)) throw new InvalidDataException($"Falta o balanço de {name}.");
            int length = JourneyRoutes.Days(route);
            var days = Enumerable.Range(0, length).Select(_ => new List<RouteGoal>()).ToArray();
            // Ordenação estável conserva a sequência editorial dentro de cada tipo e data.
            var ordered = entries.OrderBy(e => JourneyHistory.DayIndex(e.Goal.Year, e.Goal.Season, e.Goal.StartDay))
                .ThenBy(e => e.Kind).Select(e => e.Goal).ToList();
            foreach (var goal in ordered)
            {
                int first = JourneyHistory.DayIndex(goal.Year, goal.Season, goal.StartDay);
                if (first < 1 || first >= length || goal.StartDay < 1 || goal.EndDay > 30 ||
                    goal.StartDay > goal.EndDay || goal.Season is < 0 or > 3)
                    throw new InvalidDataException($"Prazo inválido em {goal.Id}.");
                for (int i = 0; i <= goal.EndDay - goal.StartDay; i++) days[first + i].Add(goal);
            }
            Goals = ordered.AsReadOnly();
            Calendar = days.Select(day => (IReadOnlyList<RouteGoal>)day.AsReadOnly()).ToArray();
        }

        internal void Season(int y, int s)
        {
            year = y;
            season = s;
            string[] seasons = ["Primavera", "Verão", "Outono", "Inverno"];
            source = $"{name} · {seasons[s]} do ano {y}";
        }

        private void Add(RouteGoal goal, Kind kind, string section, string? key = null, Needs needs = Needs.Always)
        {
            if (goal.Year != year || goal.Season != season)
                throw new InvalidDataException($"Confira a estação de {goal.Id}.");
            string range = goal.StartDay == goal.EndDay ? $"dia {goal.StartDay}" : $"dias {goal.StartDay}–{goal.EndDay}";
            entries.Add(new(goal, kind, $"{source} · {section} · {range}", key, needs));
        }

        /// <summary>Apenas IDs revisados entram no guia. Os intervalos preservam uma única chave de conclusão.</summary>
        internal void Include(string ids, string section = "Roteiro")
        {
            foreach (string id in ids.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                Add(shared[id], Kind.Step, section);
        }

        /// <summary>Ajusta o texto ou a janela só na edição fiel. Não altera o registro compartilhado.</summary>
        internal void Edit(string id, string title, string details, string section = "Roteiro",
            int? first = null, int? last = null, bool note = false)
        {
            var goal = shared[id];
            Add(goal with
            {
                Title = title, Details = details, StartDay = first ?? goal.StartDay, EndDay = last ?? goal.EndDay,
                Condition = note ? null : goal.Condition
            }, note ? Kind.Note : Kind.Step, section);
        }

        internal void Step(string id, int day, string title, string details, string? condition = null,
            int? at = null, bool spoiler = false, int? through = null, string section = "Roteiro")
            => Add(new($"{slug}-{id}", title, details, year, season, day, through ?? day, at,
                Spoiler: spoiler, Condition: condition), Kind.Step, section);

        internal void Note(string id, int day, string title, string details, int? through = null,
            string section = "Orientação do guia")
            => Add(new($"{slug}-{id}", title, details, year, season, day, through ?? day), Kind.Note, section);

        /// <summary>Uma marca do dia nunca é reutilizada em outra data ou outro detonado.</summary>
        internal void Daily(string id, string title, string details, string? key = null, Needs needs = Needs.Always,
            int from = 1, int to = 30, int? start = null, int? until = null, string section = "Tarefas diárias")
        {
            if (year == 1 && season == 0) from = Math.Max(2, from);
            for (int d = from; d <= to; d++)
            {
                int date = JourneyHistory.DayIndex(year, season, d);
                Add(new($"faithful-{slug}-routine-{date}-{id}", title, details, year, season, d, d,
                    start, until), Kind.Routine, section, key, needs);
            }
        }
    }
}
