using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Refarmed.Tools;

/// <summary>Valida os quatro roteiros incorporados e oferece a exportação opcional do catálogo editorial para
/// auditoria.</summary>
internal static class JourneyRouteChecks
{
    /// <summary>Trata o modo de exportação separadamente e só gera o JSON depois de conferir o conteúdo dos
    /// roteiros.</summary>
    internal static bool TryExport(string[] args)
    {
        if (args.Length == 0 || args[0] != "--export-journeys")
            return false;

        try
        {
            if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1]))
                throw new ArgumentException("Indique um arquivo .json em build/refarmed-tools com --export-journeys.");

            string destination = ExportPath(args[1]);
            Run();
            FaithfulCatalogChecks.Run();
            // Exporte a referência editorial original. Datas adaptadas e marcações de cada jogador
            // ficam fora do catálogo.
            var catalog = new
            {
                versao = "2.3.0",
                idioma = "pt-BR",
                finalidade = "Catálogo de referência somente para auditoria. O Aurora utiliza os roteiros incorporados ao aplicativo.",
                convencoes = "Ano e dia começam em 1. Estações de 0 a 3 a partir da primavera. Dias inclusivos. Horários em minutos desde meia-noite, fim exclusivo. Campos ausentes indicam informação não especificada.",
                roteiros = JourneyRoutes.Names.Select(route => new
                {
                    nome = route,
                    fonte = JourneyRoutes.Source(route),
                    dias = JourneyRoutes.Days(route),
                    // A exportação preserva as fichas do modo adaptativo e identifica também
                    // as notas e as rotinas concretas do guia fiel, sem qualquer dado de partida.
                    fiel = FaithfulCatalog.All(route).Select(g=>new
                    {
                        id=g.Id, titulo=g.Title, detalhes=g.Details, ano=g.Year, estacao=g.Season,
                        diaInicial=g.StartDay, diaFinal=g.EndDay, inicioMinuto=g.StartMinute,
                        fimMinuto=g.EndMinute, spoiler=g.Spoiler, condicao=g.Condition,
                        tipo=FaithfulCatalog.IsNote(g) ? "nota" : FaithfulCatalog.IsRoutine(g) ? "rotina" : "etapa",
                        origem=FaithfulCatalog.SourceNote(g), equivalencia=FaithfulCatalog.RoutineKey(g)
                    }),
                    encerramento = FaithfulCatalog.Closing(route),
                    etapas = JourneyRoutes.All(route).Select(g => new
                    {
                        id = g.Id, titulo = g.Title, detalhes = g.Details,
                        ano = g.Year, estacao = g.Season, diaInicial = g.StartDay, diaFinal = g.EndDay,
                        inicioMinuto = g.StartMinute, fimMinuto = g.EndMinute,
                        spoiler = g.Spoiler, condicao = g.Condition
                    })
                })
            };
            byte[] json = JsonSerializer.SerializeToUtf8Bytes(catalog, new JsonSerializerOptions
            {
                // Arquivo JSON independente. Preserva acentos e os operadores das condições.
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });
            // Troca o arquivo pronto sem seguir links no destino ou deixar um catálogo parcial.
            string temporary = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
            var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write);
            try
            {
                using (file)
                    file.Write(json);
                File.Move(temporary, destination, overwrite: true);
            }
            catch
            {
                File.Delete(temporary);
                throw;
            }
            Console.WriteLine($"Catálogo da Jornada exportado para {destination}.");
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.Error.WriteLine($"Falha ao exportar a Jornada. {e.Message}");
            // Mesmo em caso de falha, sinalize que o argumento foi tratado para não cair no modo de
            // inspeção de cartão.
            Environment.ExitCode = 2;
        }
        return true;
    }

    /// <summary>Restringe o destino à árvore de build do projeto e rejeita caminhos que atravessem links ou
    /// junções.</summary>
    private static string ExportPath(string requested)
    {
        var root = new DirectoryInfo(Environment.CurrentDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "extras", "refarmed-tools", "Checks", "Checks.csproj")))
            root = root.Parent ?? throw new ArgumentException("Execute o exportador no repositório do Aurora.");

        // Resolva o caminho a partir do repositório antes de conferir a extensão e os limites da pasta
        // de saída.
        string output = Path.Combine(root.FullName, "build", "refarmed-tools");
        string relative = Path.GetRelativePath(output, Path.GetFullPath(requested, root.FullName));
        string[] parts = relative.Split(Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(relative) || parts[0] == ".." ||
            parts.Any(p => p.Length == 0 || p.EndsWith('.') || p.EndsWith(' ') || p.Contains(':')) ||
            !Path.GetExtension(relative).Equals(".json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("O arquivo .json deve ficar dentro de build/refarmed-tools.");

        // A validação textual não detecta uma junção em uma pasta intermediária. Confira cada
        // componente no disco.
        var current = root;
        foreach (string part in new[] { "build", "refarmed-tools" }.Concat(parts.SkipLast(1)))
        {
            current = new DirectoryInfo(Path.Combine(current.FullName, part));
            if (!current.Exists)
                current.Create();
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("O caminho de exportação não pode atravessar links ou junções.");
        }
        return Path.Combine(current.FullName, parts[^1]);
    }

    /// <summary>Confere chaves, datas, duração dos roteiros e presença das atividades específicas em cada
    /// marco.</summary>
    internal static void Run()
    {
        static void Check(bool ok, string subject)
        {
            if (!ok) throw new InvalidOperationException("Falha no roteiro de Jornada · " + subject);
        }

        // A unicidade dos IDs vale para o conjunto dos roteiros, pois o histórico identifica as metas
        // por essa chave.
        var ids = new HashSet<string>(StringComparer.Ordinal);
        int dates = 0, dated = 0, measurable = 0;
        Check(JourneyRoutes.Names.SequenceEqual(["Normal", "Expert", "Master", "Ultimate"]), "catálogo");
        foreach ((string route, int days) in new[] { ("Normal", 360), ("Expert", 120), ("Master", 120), ("Ultimate", 90) })
        {
            var all = JourneyRoutes.All(route);
            Check(JourneyRoutes.Source(route) == "https://harvestmoonbtn.com.br/detonado-" + route.ToLowerInvariant(), route);
            Check(JourneyRoutes.Days(route) == days && JourneyRoutes.Days(route.ToUpperInvariant()) == days, route);
            foreach (var g in all)
            {
                Check(ids.Add(g.Id) && !string.IsNullOrWhiteSpace(g.Title) && !string.IsNullOrWhiteSpace(g.Details), g.Id);
                Check(g.StartDay >= 1 && g.StartDay <= g.EndDay && g.EndDay <= 30 && g.Season is >= 0 and <= 3 &&
                    g.Year >= 1 && (g.Year - 1) * 120 + g.Season * 30 + g.EndDay <= days, g.Id);
                Check((g.StartMinute ?? 0) >= 0 && (g.EndMinute ?? 1440) <= 1440 &&
                    (g.StartMinute ?? 0) < (g.EndMinute ?? 1440), g.Id);
                if (g.Condition is not null)
                {
                    Check(!string.IsNullOrWhiteSpace(g.Condition), g.Id);
                    measurable++;
                }
            }
            for (int n = 0; n < days; n++)
            {
                // Faça a conversão inversa do índice diário para verificar também a consulta pública por
                // data.
                int year = n / 120 + 1, season = n / 30 % 4, day = n % 30 + 1;
                var at = JourneyRoutes.ForDay(route, year, season, day);
                string key = $"{route}/{year}/{season}/{day}";
                Check(at.SequenceEqual(all.Where(g => g.Year == year && g.Season == season && day >= g.StartDay && day <= g.EndDay)), key);
                Check(at.DistinctBy(g => g.Title).Count() == at.Count, key + " repetição");
                // O dia de abertura fica vazio. Os demais têm uma rotina por data, mesmo sem etapa
                // específica.
                Check(n == 0 ? at.Count == 0 : at.Count(g => g.Id.StartsWith("routine-")) == 1, key + " rotina");
                if (at.Any(g => !g.Id.StartsWith("routine-"))) dated++;
                dates++;
            }
            Check(JourneyRoutes.ForDay(route, days / 120 + 1, days / 30 % 4, 1).Count == 0, route + " fim");
            foreach (var (year, season, day) in new[] { (0,0,1), (1,-1,1), (1,4,1), (1,0,0), (1,0,31), (int.MaxValue,0,2) })
                Check(JourneyRoutes.ForDay(route, year, season, day).Count == 0, route + " data inválida");
        }
        Check(dates == 690, "abrangência dos quatro roteiros");
        // Dias citados nos panoramas finais dos quatro guias. Uma rotina, sozinha, não
        // satisfaz uma instrução de data marcada. As janelas resolvem datas discordantes.
        static void Milestones(string route, int season, int[] days, int year = 1)
        {
            foreach (int day in days)
                Check(JourneyRoutes.ForDay(route, year, season, day).Any(g => !g.Id.StartsWith("routine-")),
                    $"Falta uma etapa de {route}, ano {year}, estação {season}, dia {day}");
        }
        Milestones("Normal", 0, [2,3,4,6,12,15,17,19,21,29,30]);
        Milestones("Normal", 1, [1,2,7,16,22,23,26,29]);
        Milestones("Normal", 2, [1,7,10,12,13,16,17,20,22,24,25,28]);
        Milestones("Normal", 3, [1,7,15,22,29]);
        Milestones("Normal", 0, [2,3,21,30], 2);
        Milestones("Normal", 1, [1,2,7,20], 2);
        Milestones("Expert", 0, [2,3,16,17,22,29,30]);
        Milestones("Expert", 1, [1,2,8,9,21,22,28]);
        Milestones("Expert", 2, [1,7,10,13,16,22]);
        Milestones("Expert", 3, [1,7,12,17,21,25]);
        Milestones("Master", 0, [2,3,6,9,11,12,13,14,15,19,22,26,29]);
        Milestones("Master", 1, [1,2,6,13,14,22,28]);
        Milestones("Master", 2, [1,7,12,13,14,16,29]);
        Milestones("Master", 3, [1,7,12,15,26]);
        Milestones("Ultimate", 0, [2,3,4,5,6,7,10,11,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30]);
        Milestones("Ultimate", 1, [1,2,3,5,6,7,9,10,18,19,20,23,25,26,27,29,30]);
        Milestones("Ultimate", 2, [1,8,10,17,20,24,26,27,30]);
        // Nas estações sem instruções do detonado, a rotina preenche a agenda sem criar compromissos
        // editoriais.
        foreach (var (year, season) in new[] { (2,3), (3,2), (3,3) })
            for (int day = 1; day <= 30; day++)
                Check(JourneyRoutes.ForDay("Normal", year, season, day).Single().Id.StartsWith("routine-"),
                    "estação sem metas no detonado Normal");
        Check(JourneyRoutes.ForDay("Ultimate", 1, 3, 1).Count == 0, "inverno não faz parte do desafio");
        Check(JourneyRoutes.ForDay("Normal", 1, 0, 2).Any(g => g.Id == "normal-88"), "primeira plantação");
        Check(JourneyRoutes.ForDay("Expert", 1, 0, 2).Any(g => g.Id == "expert-91b"), "repolhos");
        Check(JourneyRoutes.ForDay("Master", 1, 3, 15).Single(g => g.Id == "master-508b").Spoiler, "pedido de casamento");
        Check(JourneyRoutes.ForDay("Ultimate", 1, 2, 30).Single(g => g.Id == "ultimate-745").Condition == "tool-id:57", "vara melhorada");
        // Uma compra em uma janela de dois dias usa uma só chave. Turnos de trabalho em dias sucessivos
        // usam chaves distintas.
        Check(JourneyRoutes.ForDay("Normal", 1, 0, 15).Single(g => g.Id == "normal-119") ==
            JourneyRoutes.ForDay("Normal", 1, 0, 16).Single(g => g.Id == "normal-119"), "compra compartilhada entre datas divergentes");
        foreach (string route in new[] { "Normal", "Master" })
        {
            var shifts = Enumerable.Range(15, 6).Select(day => JourneyRoutes.ForDay(route, 1, 2, day)
                .Single(g => g.StartMinute == 1005 && g.EndMinute == 1020)).ToList();
            Check(shifts.All(g => g.Spoiler) && shifts.DistinctBy(g => g.Id).Count() == 6, route + " turnos independentes");
        }
        Check(JourneyRoutes.All("Ultimate").Count(g => g.Title.Contains("duendes")) == 8, "contratações sem duplicar o índice");
        Console.WriteLine($"Jornada · {dates} datas verificadas, {dated} com etapas específicas, {ids.Count} registros, {measurable} condições.");
    }
}
