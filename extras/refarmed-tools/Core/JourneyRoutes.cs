namespace Refarmed.Tools;

/// <summary>Datas inclusivas. Ano e dia começam em 1 e estações em 0.
/// Horas em minutos, início inclusivo e fim exclusivo. Null indica horário não especificado.</summary>
public sealed record RouteGoal(string Id, string Title, string Details, int Year, int Season,
    int StartDay, int EndDay, int? StartMinute = null, int? EndMinute = null,
    bool Spoiler = false, string? Condition = null);

/// <summary>Metas do roteiro original, independentes do progresso. A rotina adaptativa da Jornada
/// pode preencher dias sem etapas sem atribuir essas sugestões ao guia.</summary>
public static partial class JourneyRoutes
{
    /// <summary>Nomes canônicos usados tanto na seleção quanto na validação das Jornadas
    /// salvas.</summary>
    public static readonly string[] Names = ["Normal", "Expert", "Master", "Ultimate"];
    private static readonly Dictionary<string, RouteBook> Books = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Normal"] = new("normal", 360, Normal),
        ["Expert"] = new("expert", 120, Expert),
        ["Master"] = new("master", 120, Master),
        ["Ultimate"] = new("ultimate", 90, Ultimate)
    };

    /// <summary>Resolve o nome do roteiro sem distinguir maiúsculas e minúsculas. Um nome
    /// desconhecido representa erro de seleção.</summary>
    private static RouteBook Book(string route) => Books.TryGetValue(route, out var value)
        ? value : throw new ArgumentException("Detonado desconhecido.", nameof(route));

    /// <summary>Duração do calendário em dias, inclusive datas sem etapas específicas.</summary>
    public static int Days(string route) => Book(route).Calendar.Length;
    /// <summary>Endereço do detonado de referência. A consulta ao roteiro usa os dados
    /// locais.</summary>
    public static string Source(string route) => Book(route).Source;
    /// <summary>Lista ordenada de etapas sem duplicar as metas que abrangem várias
    /// datas.</summary>
    public static IReadOnlyList<RouteGoal> All(string route) => Book(route).Goals;

    /// <summary>Consulta as etapas do roteiro original. Fora do intervalo coberto, a Jornada ainda pode
    /// sugerir tarefas de rotina.</summary>
    public static IReadOnlyList<RouteGoal> ForDay(string route, int year, int season, int day)
    {
        var calendar = Book(route).Calendar;
        if (year < 1 || year > 3 || season is < 0 or > 3 || day is < 1 or > 30)
            return [];
        int index = (year - 1) * 120 + season * 30 + day - 1;
        return index < calendar.Length ? calendar[index] : [];
    }

    /// <summary>Índice de etapas por data. As chaves ligam o conteúdo editorial ao histórico do usuário e às
    /// regras do planejador.</summary>
    /// <remarks>Ao inserir etapas, mantenha os IDs já usados no histórico e no reagendamento.</remarks>
    private sealed class RouteBook
    {
        private readonly string slug;
        private readonly List<RouteGoal> entries = [];
        private int year, season;
        internal readonly IReadOnlyList<RouteGoal>[] Calendar;
        internal readonly IReadOnlyList<RouteGoal> Goals;
        /// <summary>Monta o endereço da página de referência a partir do identificador usado nas chaves
        /// do roteiro.</summary>
        internal string Source => "https://harvestmoonbtn.com.br/detonado-" + slug;

        /// <summary>Valida chaves e intervalos durante a montagem. Uma janela com vários dias referencia a
        /// mesma etapa em cada data.</summary>
        internal RouteBook(string slug, int days, Action<RouteBook> populate)
        {
            this.slug = slug;
            Calendar = new IReadOnlyList<RouteGoal>[days];
            populate(this);
            Goals = entries.OrderBy(x => x.Year).ThenBy(x => x.Season).ThenBy(x => x.StartDay)
                .ThenBy(x => x.StartMinute).ToList().AsReadOnly();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var byDay = Enumerable.Range(0, days).Select(_ => new List<RouteGoal>()).ToArray();
            foreach (var g in Goals)
            {
                int offset = (g.Year - 1) * 120 + 30 * g.Season;
                if (!keys.Add(g.Id) || g.Year < 1 || g.Season is < 0 or > 3 ||
                    g.StartDay < 1 || g.EndDay > 30 || g.StartDay > g.EndDay || offset + g.EndDay > days ||
                    g.StartMinute is < 0 or > 1439 || g.EndMinute is < 1 or > 1440 || g.EndMinute <= g.StartMinute)
                    throw new InvalidDataException($"Meta inválida no detonado {slug}: {g.Id}.");
                for (int day = g.StartDay; day <= g.EndDay; day++)
                    byDay[offset + day - 1].Add(g);
            }
            for (int i = 0; i < days; i++)
                Calendar[i] = byDay[i].AsReadOnly();
        }

        /// <summary>Cria um registro de rotina independente por dia. A primeira primavera reserva o dia 1
        /// para a apresentação.</summary>
        internal void Season(int y, int s, string routine)
        {
            year = y;
            season = s;
            int first = y == 1 && s == 0 ? 2 : 1;
            for (int day = first; day <= 30; day++)
                entries.Add(new($"routine-{slug}-{year}-{season}-{day}", "Rotina da fazenda", routine, y, s, day, day));
        }

        /// <summary>Cria uma etapa de data única com a mesma lógica de identificação usada pelas
        /// janelas de vários dias.</summary>
        internal void Day(string key, int day, string title, string details, string? condition = null,
            bool spoiler = false, int? at = null, int? until = null) =>
            Window(key, day, day, title, details, condition, spoiler, at, until);

        /// <summary>Registra uma meta que pode ser concluída uma única vez dentro de um intervalo inclusivo
        /// de dias.</summary>
        internal void Window(string key, int start, int end, string title, string details, string? condition = null,
            bool spoiler = false, int? at = null, int? until = null) =>
            entries.Add(new($"{slug}-{key}", title, details, year, season, start, end, at, until, spoiler, condition));

        /// <summary>Expande repetições em metas distintas para que a confirmação de uma data não encerre as
        /// seguintes.</summary>
        internal void Repeat(string key, int[] days, string title, string details, bool spoiler = false,
            int? at = null, int? until = null)
        {
            foreach (int day in days)
                Day($"{key}-{day}", day, title, details, spoiler: spoiler, at: at, until: until);
        }
    }

    // Use os trechos comuns na composição da rotina da estação. O registro gerado por Season é
    // individual por data.
    private const string Livestock = "Cuide do cão e do cavalo. Alimente os animais presentes, recolha a produção e incube ovos enquanto houver espaço. ";
    private const string Fieldwork = "Colha, reponha as sementes necessárias, regue os canteiros secos e corte o capim maduro. ";
    private const string Autumn = Livestock + Fieldwork + "Guarde alimentos silvestres e corte troncos. Priorize as colheitas sobre a mina.";
    private const string Winter = Livestock + "Corte madeira, explore a mina do lago e venda o minério excedente. Reserve adamantita para o ferreiro.";

    /// <summary>Reúne as recomendações de máquinas compartilhadas entre os roteiros no primeiro
    /// inverno.</summary>
    private static void FirstWinterMachines(RouteBook b)
    {
        b.Day("winter-mayo", 1, "Encomendar a máquina de maionese", "Leve adamantita à ferraria após ampliar o galinheiro.");
        b.Day("winter-cheese", 7, "Encomendar a máquina de queijo", "Reserve outra adamantita e verifique se o celeiro está ampliado.");
        b.Day("winter-yarn", 12, "Encomendar a máquina de novelos", "Use a terceira adamantita para processar lã no celeiro.");
    }
}
