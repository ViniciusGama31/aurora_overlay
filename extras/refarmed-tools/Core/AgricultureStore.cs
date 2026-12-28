using System.Text.Json;

namespace Refarmed.Tools;

// O nome do arquivo combina Jornada e estação absoluta. FarmToken protege contra a troca de fazenda.
// Use Save para editar o rascunho e apply somente depois da confirmação do jogador.
public static partial class AgriculturePlanner
{
    /// <summary>Plano aceito pelo jogador e data que serve de origem para todas as previsões.</summary>
    public sealed record Selection(AgricultureLayout Layout, int Date);
    /// <summary>Um rascunho pode divergir da seleção ativa. Salvar uma edição não troca as metas já
    /// publicadas.</summary>
    public sealed record Saved(int Version, string JourneyId, string FarmToken, int Season,
        AgricultureLayout? Draft, Selection? Active);

    /// <summary>Diretório base dos planos. Os testes podem apontá-lo para uma pasta
    /// isolada.</summary>
    public static string Storage { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RefarmedTools");
    // Leitura, substituição do arquivo e atualização do cache compartilham esta trava dentro do
    // processo.
    private static readonly object Gate = new();
    private static (string File, Saved Value)? cached;

    /// <summary>Cria o caminho local somente para identificadores de Jornada em formato válido.</summary>
    private static string Location(string id, int season)
    {
        if (!Guid.TryParseExact(id, "N", out _) || season is < 0 or >= 396)
            throw new ArgumentException("Selecione uma Jornada válida.");
        return Path.Combine(Storage, "agricultura", $"{id}-{season}.json");
    }

    /// <summary>Valida identidade, versão e estrutura antes de usar o arquivo. Apenas a ausência do arquivo
    /// inicia um plano vazio.</summary>
    private static Saved Read(string id, string token, int season)
    {
        string path = Location(id, season);
        if (cached is { } previous && previous.File == path && previous.Value.FarmToken == token)
            return previous.Value;
        Saved? value;
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 256 * 1024) throw new InvalidDataException("Plano agrícola excedeu o tamanho esperado.");
            value = JsonSerializer.Deserialize<Saved>(stream);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            value = new(1, id, token, season, null, null);
        }
        if (value is null || value.Version != 1 || value.JourneyId != id || value.FarmToken != token ||
            value.Season != season || value.Draft != null && !WellFormed(value.Draft) ||
            value.Active is { } selected && (selected.Date < 0 || selected.Date / 30 != season ||
                !WellFormed(selected.Layout) || selected.Layout.Beds.Any(b => Crop(b.Seed).Season != season % 4)))
            throw new InvalidDataException("O plano salvo está inválido ou pertence a outra partida. Foi preservado.");
        cached = (path, value);
        return value;
    }

    /// <summary>Abre os planos da estação da leitura vinculada, sob a mesma trava usada na
    /// gravação.</summary>
    public static Saved Load(AgricultureInput input)
    {
        if (!input.Valid || !input.Linked) throw new ArgumentException("Conecte a partida à Jornada.");
        lock (Gate) return Read(input.JourneyId, input.FarmToken, input.Date / 30);
    }

    /// <summary>Guarda o rascunho e, quando solicitado, publica ou retira a seleção ativa. Somente um plano
    /// viável pode gerar tarefas.</summary>
    public static Saved Save(AgricultureInput input, AgricultureLayout draft, bool apply = false, bool withdraw = false)
    {
        if (!WellFormed(draft) || apply && (withdraw || !Evaluate(input, draft).Valid))
            throw new ArgumentException("Resolva os avisos antes de enviar à Jornada.");
        lock (Gate)
        {
            var current = Load(input);
            var value = current with
            {
                Draft = draft,
                Active = withdraw ? null : apply ? new Selection(draft, input.Date) : current.Active
            };
            var path = Location(input.JourneyId, input.Date / 30);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // O temporário fica no diretório de destino. A memória só reflete a nova versão após a
            // substituição no disco.
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(value));
                File.Move(temp, path, true);
                cached = (path, value);
                return value;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    /// <summary>Gera tarefas apenas da seleção publicada. Leituras indisponíveis e datas anteriores
    /// à publicação não acrescentam tarefas à Jornada.</summary>
    public static IReadOnlyList<JourneyGoal> Goals(string journeyId, string farmToken, int date)
    {
        if (date is < 0 or >= 11880 || !Guid.TryParseExact(journeyId, "N", out _) || string.IsNullOrWhiteSpace(farmToken))
            return [];
        Selection? selection;
        try
        {
            lock (Gate) selection = Read(journeyId, farmToken, date / 30).Active;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return [];
        }
        if (selection == null || date < selection.Date) return [];
        // O primeiro ciclo é contado a partir do dia de publicação. Os ciclos seguintes partem da primeira
        // colheita.
        int elapsed = date - selection.Date;
        var goals = new List<JourneyGoal>();
        void Add(string key, string title) => goals.Add(new($"agri/{date}/{key}", title, date, false));
        var crops = selection.Layout.Beds.GroupBy(b => Crop(b.Seed)).ToArray();
        if (elapsed == 0) Add("plant", "Plano · semear " + string.Join(", ", crops.Select(g => $"{g.Count()} × {g.Key.Name}")));
        if (crops.Any(g => g.Key.LastDay(selection.Date % 30 + 1) > date % 30 + 1))
            Add("water", "Plano · verificar a rega dos canteiros");
        // Em culturas recorrentes, o primeiro ciclo tem duração própria. Só o excedente entra no
        // módulo.
        var ripe = crops.Select(g => g.Key).Where(c => elapsed == c.Days ||
            c.Repeat > 0 && elapsed > c.Days && (elapsed - c.Days) % c.Repeat == 0).ToArray();
        if (ripe.Length > 0) Add("harvest", "Colheita prevista · " + string.Join(", ", ripe.Select(c => c.Name)));
        return goals;
    }
}
