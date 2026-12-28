using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Refarmed.Tools.Cheats;

/// <summary>Entrada navegável do catálogo. Uma ficha pode agrupar várias posições de armazenamento.</summary>
internal sealed record PanelEntry(string Id, string Name, string Category, string Aliases,
    IReadOnlyList<Field> Fields, Effect Effect = Effect.None)
{
    /// <summary>Distingue uma ficha com seletor de posições de uma edição de campo único.</summary>
    internal bool IsStorage => Fields.Count > 1;
    /// <summary>Usa a legenda da ficha nas listas que não fornecem um modelo visual.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// Catálogo compartilhado pelos painéis integrado e clássico, com identificadores estáveis para favoritos.
/// </summary>
internal static class PanelCatalog
{
    private static readonly CompareInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
    private const CompareOptions SearchOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    /// <summary>Ação coletiva vinculada à prévia do terreno e sem um campo escalar associado.</summary>
    internal static PanelEntry OutdoorWater { get; } = new("action-water-outdoors", "Regar plantações externas", "Fazenda",
        "rega lavoura horta cultivos solo terra molhar canteiros campo", []);
    /// <summary>Materializa o catálogo uma vez para preservar identificadores e a ordem da navegação.</summary>
    internal static IReadOnlyList<PanelEntry> Entries { get; } = Build().ToArray();
    /// <summary>Ficha da distribuição de inverno, separada da ativação do minimapa exato.</summary>
    internal static PanelEntry Mine { get; } = Entries.Single(e => e.Fields.FirstOrDefault()?.Rule == LiveRule.Mine);
    /// <summary>Atalhos sugeridos pelo catálogo, independentes dos favoritos persistidos.</summary>
    internal static IReadOnlyList<PanelEntry> QuickAccess { get; } =
    [
        Entries.Single(e => e.Fields.FirstOrDefault()?.Address == Catalog.Money),
        Entries.Single(e => e.Fields.FirstOrDefault()?.Rule == LiveRule.Clock),
        Entries.Single(e => e.Effect == Effect.Water),
        Entries.Single(e => e.Effect == Effect.Clock)
    ];

    /// <summary>
    /// Organiza os campos editáveis, os efeitos e as ações por ficha para alimentar o catálogo.
    /// </summary>
    private static IEnumerable<PanelEntry> Build()
    {
        // Cada móvel oferece uma ficha única. A ordem dos campos dentro do grupo determina
        // qual posição o seletor de armazenamento vai editar.
        var storage = Catalog.LiveFields.Where(f => f.Rule is LiveRule.Toolbox or LiveRule.Cabinet or LiveRule.Icebox)
            .GroupBy(f => f.Rule).ToDictionary(group => group.Key, group => group.ToArray());
        foreach (var field in Catalog.LiveFields)
        {
            if (storage.TryGetValue(field.Rule, out var slots))
            {
                if (field != slots[0])
                    continue;
                yield return new($"storage-{field.Rule}", field.Category, "Armazenamento",
                    field.Rule switch { LiveRule.Icebox => "comida frigorífico", LiveRule.Cabinet => "estoque despensa", _ => "equipamento ferramentas" }, slots);
                continue;
            }
            string aliases = field.Address switch
            {
                Catalog.Money => "grana ouro saldo",
                Catalog.Fatigue => "cansaço",
                Catalog.Stamina or Catalog.StaminaMax => "energia",
                _ => field.Rule switch
                {
                    LiveRule.Clock => "hora tempo relógio",
                    LiveRule.Mine => "minério cachoeira adamantita oricalco mystrile",
                    LiveRule.Sumo => "festival galinha rinha",
                    LiveRule.Swim => "corrida piscina festival",
                    LiveRule.MysticBerry => "fruta mística cansaço",
                    _ => ""
                }
            };
            // Os favoritos e atalhos referenciam este identificador. O texto traduzido e os termos
            // de pesquisa podem mudar sem quebrar preferências já gravadas.
            yield return new($"field-{field.Rule}-{PreferenceAddress(field.Address):X}-{field.Width}", field.Name, field.Category, aliases, [field]);
        }
        yield return OutdoorWater;
        yield return Continuous(Effect.Stamina, "Stamina infinita", "energia fadiga cansaço");
        yield return Continuous(Effect.Clock, "Congelar relógio", "hora horário tempo");
        yield return Continuous(Effect.Bag, "Mochila de 8 espaços", "inventário slots bolsa");
        yield return Continuous(Effect.Materials, "Manter quantidade de materiais", "madeira feno ração recursos materiais em 999");
        yield return Continuous(Effect.Tools, "Ferramentas no máximo", "experiência nível");
        yield return Continuous(Effect.Weather, "Evitar tempestades", "clima furacão nevasca");
        yield return Continuous(Effect.Water, "Regador sempre cheio", "água rega abastecer carga");
    }

    // As preferências da versão 2.1 têm o endereço embutido no ID. Mantemos
    // esse ID por personagem, sem reutilizar o endereço legado no jogo.
    /// <summary>
    /// Traduz um endereço de duende em sua identidade histórica para preservar favoritos de versões
    /// anteriores.
    /// </summary>
    internal static int PreferenceAddress(int address)
    {
        int offset = address - Catalog.SpriteAddress;
        if (offset < 0 || offset >= Catalog.SpriteNames.Count * Catalog.SpriteSize ||
            offset % Catalog.SpriteSize is not (22 or 174 or 176 or 178 or 180 or 184))
            return address;
        string name=Catalog.SpriteNames[offset / Catalog.SpriteSize];
        int oldIndex=Catalog.LegacySpriteNames.TakeWhile(s=>s!=name).Count();
        return Catalog.SpriteAddress + oldIndex * Catalog.SpriteSize + offset % Catalog.SpriteSize;
    }

    /// <summary>
    /// Reconcilia a chave persistida com o campo atual somente quando a entrada identifica um destino único.
    /// </summary>
    internal static int ResolveBindingAddress(string entry, int saved)
    {
        var item = Entries.FirstOrDefault(e => e.Id == entry);
        if (item?.Fields.Count == 1 && PreferenceAddress(item.Fields[0].Address) == saved)
            return item.Fields[0].Address;
        return saved;
    }

    /// <summary>Produz uma ficha de efeito identificada pelo tipo, sem duplicar campos do diário.</summary>
    private static PanelEntry Continuous(Effect effect, string name, string aliases) =>
        new($"effect-{effect}", name, "Efeitos contínuos", aliases, [], effect);

    /// <summary>Obtém o mesmo nome do catálogo para os avisos de conflito em uma edição.</summary>
    internal static string EffectName(Effect effect) => Entries.First(e => e.Effect == effect).Name;

    /// <summary>
    /// Exige todos os termos e ordena por correspondência de título, prefixo e ocorrência parcial dentro da
    /// categoria.
    /// </summary>
    internal static IReadOnlyList<PanelEntry> Search(string query, string? category)
    {
        query = query.Trim();
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var candidates = Entries.Where(e => category is null || e.Category == category);
        if (terms.Length == 0)
            return candidates.ToArray();
        return candidates.Where(e => terms.All(term => Contains(e.Name, term) || Contains(e.Category, term) || Contains(e.Aliases, term)))
            .OrderBy(e => Portuguese.Compare(e.Name, query, SearchOptions) == 0 ? 0 :
                Portuguese.IsPrefix(e.Name, query, SearchOptions) ? 1 : Contains(e.Name, query) ? 2 : 3)
            .ToArray();
    }

    /// <summary>Pesquisa em português mesmo quando o jogador omite acentos ou muda as maiúsculas.</summary>
    private static bool Contains(string text, string term) => Portuguese.IndexOf(text, term, SearchOptions) >= 0;

    /// <summary>Interpreta horas e minutos do painel clássico como minutos desde a meia-noite.</summary>
    internal static bool TryTime(string text, out uint value)
    {
        bool valid = TimeOnly.TryParseExact(text.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time);
        value = valid ? (uint)(time.Hour * 60 + time.Minute) : 0;
        return valid;
    }

    /// <summary>Apresenta o mesmo minuto em 12 ou 24 horas de acordo com a preferência da partida.</summary>
    internal static string FormatTime(uint minute, bool clock24)
    {
        if (minute >= 1440)
            return "--:--";
        uint hour = minute / 60;
        if (clock24)
            return $"{hour:00}:{minute % 60:00}";
        // Em 12 horas, meia-noite e meio-dia compartilham o número 12. Calcule AM/PM antes da redução.
        uint displayHour = hour % 12;
        return $"{(hour < 12 ? "AM" : "PM")} {(displayHour == 0 ? 12 : displayHour)}:{minute % 60:00}";
    }

    /// <summary>
    /// Dimensiona o painel clássico conforme o DPI e o ancora na borda direita do cliente do jogo.
    /// </summary>
    internal static (int X, int Y, int Width, int Height) Fit(int x, int y, Native.Rect client, uint dpi)
    {
        double scale = (dpi == 0 ? 96 : dpi) / 96.0;
        int width = Math.Min(client.Right, (int)Math.Round(448 * scale));
        int height = Math.Min(client.Bottom, (int)Math.Round(730 * scale));
        return (x + client.Right - width, y, width, height);
    }

    /// <summary>Calcula o encaixe somente na interseção visível da janela com o monitor.</summary>
    internal static (int X, int Y, int Width, int Height) FitVisible(int x, int y, Native.Rect client, uint dpi, Native.Rect monitor)
    {
        int left = Math.Max(x, monitor.Left);
        int top = Math.Max(y, monitor.Top);
        var visible = new Native.Rect
        {
            Right = Math.Max(0, Math.Min(x + client.Right, monitor.Right) - left),
            Bottom = Math.Max(0, Math.Min(y + client.Bottom, monitor.Bottom) - top)
        };
        return Fit(left, top, visible, dpi);
    }
}

/// <summary>Mantém preferências do painel independentes da instalação e dos dados do diário.</summary>
internal sealed class PanelPreferences(string file)
{
    /// <summary>
    /// Formato do arquivo de preferências. Membros opcionais permitem recuperar configurações de versões
    /// anteriores.
    /// </summary>
    private sealed record Settings(string[]? Favorites = null, EffectSettings? Effects = null, MineSettings? Mine = null,
        bool? MineHud = null, Dictionary<Native.Shortcut, Native.KeyChord>? Shortcuts = null,
        bool OverlayShortcutsConfigured = false, bool IntegratedShortcutConfigured = false);

    /// <summary>Descarta favoritos desconhecidos e reconcilia os identificadores antigos das fichas.</summary>
    internal IReadOnlyList<string> Load() => (Read().Favorites ?? [])
        .Select(id => PanelCatalog.Entries.FirstOrDefault(e => e.Id == id ||
            e.Id.StartsWith("field-None-", StringComparison.Ordinal) && e.Id.EndsWith("-2", StringComparison.Ordinal) &&
            id == e.Id[..^1] + "1")?.Id)
        .OfType<string>().Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>Recupera parâmetros válidos. O estado ligado é exclusivo da sessão.</summary>
    internal EffectSettings LoadEffects() => Read().Effects is { Valid: true } settings ? settings : new();

    /// <summary>Recupera os minérios e a faixa de andares para a próxima ativação manual.</summary>
    internal MineSettings LoadMine() => Read().Mine is { Valid: true } settings ? settings : new();
    /// <summary>Mostra o indicador em instalações que ainda não gravaram uma escolha.</summary>
    internal bool LoadMineHud() => Read().MineHud ?? true;
    /// <summary>
    /// Recupera as combinações válidas respeitando as escolhas do usuário durante a migração dos padrões.
    /// </summary>
    internal Dictionary<Native.Shortcut, Native.KeyChord> LoadShortcuts()
    {
        var settings = Read();
        var saved = settings.Shortcuts;
        var defaults = Native.DefaultShortcuts();
        if (saved is null || !saved.All(pair => pair.Key != Native.Shortcut.None && Enum.IsDefined(pair.Key) &&
            pair.Value is { Valid: true }) || saved.Values.Distinct().Count() != saved.Count)
            return defaults;
        // Sem a marca de migração, a ausência de um atalho pode significar uma versão antiga.
        // Depois da primeira configuração explícita, preserve também as teclas removidas.
        if (!settings.OverlayShortcutsConfigured)
            foreach (var (action, chord) in defaults)
                if (action is Native.Shortcut.VillagerSearch or Native.Shortcut.VillagerCard or Native.Shortcut.FarmOverlay or Native.Shortcut.Integrated &&
                    !saved.ContainsKey(action) && !saved.ContainsValue(chord))
                    saved.Add(action, chord);
        if (!settings.IntegratedShortcutConfigured && !saved.ContainsKey(Native.Shortcut.Integrated) &&
            !saved.ContainsValue(defaults[Native.Shortcut.Integrated]))
            saved.Add(Native.Shortcut.Integrated, defaults[Native.Shortcut.Integrated]);
        return saved;
    }

    /// <summary>
    /// Interpreta o arquivo de opções sem exigir que o usuário possua uma configuração anterior.
    /// </summary>
    private Settings Read()
    {
        try
        {
            string json = File.ReadAllText(file);
            // O formato inicial era um vetor de favoritos. Aceite-o até a primeira gravação do objeto completo.
            return json.TrimStart().StartsWith('[')
                ? new(JsonSerializer.Deserialize<string[]>(json))
                : JsonSerializer.Deserialize<Settings>(json) ?? new();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    // Cada editor salva só sua parte sobre a última leitura do arquivo compartilhado.
    /// <summary>Salva os identificadores de favoritos na ordem escolhida pelo jogador.</summary>
    internal void Save(IReadOnlyList<string> ids) => Save(Read() with { Favorites = ids.ToArray() });
    /// <summary>Persiste parâmetros para a próxima ativação manual dos efeitos.</summary>
    internal void SaveEffects(EffectSettings settings) => Save(Read() with { Effects = settings });
    /// <summary>Lembra minérios e andares entre visitas sem ativar a alteração da tabela.</summary>
    internal void SaveMine(MineSettings settings) => Save(Read() with { Mine = settings });
    /// <summary>Preserva a visibilidade do indicador separadamente do sorteio exato.</summary>
    internal void SaveMineHud(bool visible) => Save(Read() with { MineHud = visible });
    /// <summary>Registra inclusive escolhas vazias para diferenciar remoção intencional de configuração antiga.</summary>
    internal void SaveShortcuts(Dictionary<Native.Shortcut, Native.KeyChord> shortcuts) =>
        Save(Read() with { Shortcuts = shortcuts, OverlayShortcutsConfigured = true, IntegratedShortcutConfigured = true });

    /// <summary>Centraliza a gravação dos vários tipos de preferência no mesmo arquivo.</summary>
    private void Save(Settings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temporary = file + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings));
        File.Move(temporary, file, overwrite: true);
    }
}
