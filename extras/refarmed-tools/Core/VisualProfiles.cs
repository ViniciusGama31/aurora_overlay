using System.Text.Json;

namespace Refarmed.Tools;

/// <summary>Posição de uma ferramenta no grupo. A posição no vetor é a ordem escolhida pelo jogador.</summary>
public sealed record VisualItem(string Id, bool Hidden = false, bool Pinned = false);

/// <summary>
/// Catálogo das escolhas de aparência. Os identificadores são estáveis e não vêm de títulos dinâmicos,
/// como o saldo atual, uma sugestão do assistente ou o nome de um aldeão.
/// </summary>
public sealed partial record VisualLayout(string Name, Dictionary<string, VisualItem[]> Groups)
{
    public const string Complete = "Completo";
    public const string Custom = "Personalizado";
    public const string Menu = "Menu principal";
    public const string Journey = "Jornada";
    public const string Panels = "Painéis";
    public const string Home = "Início";
    public const string Stats = "Indicadores";
    public const string Header = "Cabeçalho";
    public const string Actions = "Ações da Jornada";
    public const string Cheats = "Cheats";
    public const string Guide = "Guia e presentes";
    public const string Villagers = "Aldeões";
    public const string Field = "Fazenda";
    public const string Mine = "Mineração";
    public const string Tool = "Ferramenta ativa";

    public static IReadOnlyList<string> Presets { get; } =
        ["Essencial", "Detonado", "Relacionamentos", "Fazendeiro", Complete];

    // Os nove primeiros destinos já existiam. Os demais são atalhos opcionais para subpáginas.
    public static IReadOnlyList<string> MainTabs { get; } =
        ["Início", "Jornada", "Cheats", "Guia", "Aldeões", "Fazenda", "Mineração", "Presentes", "Ajustes"];

    private static readonly Dictionary<string, string[]> Catalog = new()
    {
        [Menu] = [..MainTabs, "Hoje", "Agenda", "Progresso", "Roteiro", "Pendências", "Eventos", "Economia", "Animais", "Plantações", "Teclas de atalho", "Buscar", "Recentes", "Efeitos ativos", "Favoritos", "Personalizar"],
        [Journey] = ["Hoje", "Agenda", "Pessoas", "Roteiro", "Presentes", "Progresso", "Eventos", "Metas", "Jornadas", "Rotina", "Atrasos", "Economia"],
        [Panels] = ["Status", "Jornada", "Aldeões", "Mapa da fazenda", Tool, "Favoritos"],
        [Home] = ["Data", "Indicadores", "Favoritos", "Acesso rápido", "Catálogo"],
        [Stats] = ["Horário", "Dinheiro", "Energia", "Fadiga"],
        [Header] = ["Recomendação", "Progresso"],
        [Actions] = ["Detalhes", "Concluir"],
        [Cheats] = ["Filtros", "Busca", "Quantidade", "Resultados"],
        [Guide] = ["Estratégias", "Dicas e mitos", "Por personagem", "Por item"],
        [Villagers] = ["Acompanhamento", "Instruções", "Alternar HUD", "Busca e seleção", "Presentes", "Enciclopédia"],
        [Field] = ["Regar", "Planejar", "Economia", "Ampliar mapa"],
        [Mine] = ["Andar", "Mapa", "Mapa exato", "Legenda", "Atalho", "Minérios de inverno"]
    };
    public static IEnumerable<string> Sections => Catalog.Keys;
    public IEnumerable<string> Visible(string group) =>
        Groups[group].Where(item => !item.Hidden).Select(item => item.Id);
    public bool Shows(string group, string key) =>
        Groups[group].Any(item => item.Id == key && !item.Hidden);
    [System.Text.Json.Serialization.JsonIgnore]
    public string StartTab => Visible(Menu).FirstOrDefault() ?? "Mais";

    /// <summary>No máximo três linhas na lateral. Mais nunca pode ficar oculto quando há abas guardadas.</summary>
    public string[] Toolbar()
    {
        var visible = Visible(Menu).ToArray();
        if (visible.Length <= 9 && MainTabs.All(visible.Contains)) return visible;
        return [..visible.Take(8), "Mais"];
    }

    /// <summary>Os atalhos manuais não usam esta verificação. Só a abertura contextual consulta o perfil.</summary>
    public bool AllowsAutomatic(string tab) => Shows(Menu, tab);

    /// <summary>Mantém botões legíveis em DPI misto. A dimensão é a largura lógica do WPF, não pixels físicos.</summary>
    public static int MenuColumns(bool dashboard, double logicalWidth, int count)
    {
        int limit = dashboard && logicalWidth >= 860 ? 9 : 3;
        return Math.Clamp(count, 1, limit);
    }

    /// <summary>Cria uma cópia independente do modelo inicial. Não há estado de partida nos perfis.</summary>
    public static VisualLayout FromPreset(string name)
    {
        if (!Presets.Contains(name)) throw new ArgumentOutOfRangeException(nameof(name));
        var result = new VisualLayout(name, Catalog.ToDictionary(pair => pair.Key,
            pair => pair.Value.Select(id => new VisualItem(id)).ToArray()));
        void ShowOnly(string group, params string[] keys)
        {
            result.Groups[group] = keys.Select(id => new VisualItem(id))
                .Concat(Catalog[group].Except(keys).Select(id => new VisualItem(id, true))).ToArray();
        }
        ShowOnly(Journey, Catalog[Journey][..10]);
        switch (name)
        {
            case "Essencial":
                ShowOnly(Menu, "Jornada", "Cheats");
                ShowOnly(Panels, "Status", "Jornada", Tool);
                ShowOnly(Home, "Data", "Indicadores");
                ShowOnly(Stats, "Horário", "Dinheiro");
                ShowOnly(Journey, "Hoje", "Agenda");
                break;
            case "Detonado":
                ShowOnly(Menu, "Hoje", "Agenda", "Progresso", "Roteiro", "Pendências");
                ShowOnly(Journey, "Hoje", "Agenda", "Roteiro", "Progresso", "Atrasos");
                ShowOnly(Panels, "Status", "Jornada", Tool, "Aldeões");
                break;
            case "Relacionamentos":
                ShowOnly(Menu, "Aldeões", "Presentes", "Eventos", "Agenda", "Jornada");
                ShowOnly(Journey, "Pessoas", "Presentes", "Eventos", "Agenda", "Hoje");
                ShowOnly(Panels, "Status", "Aldeões", "Jornada", Tool);
                ShowOnly(Guide, "Por personagem", "Por item");
                break;
            case "Fazendeiro":
                ShowOnly(Menu, "Fazenda", "Animais", "Plantações", "Economia", "Jornada");
                ShowOnly(Panels, "Status", "Mapa da fazenda", "Jornada", Tool, "Favoritos");
                ShowOnly(Journey, "Hoje", "Rotina", "Economia", "Metas");
                break;
            default:
                ShowOnly(Menu, MainTabs.ToArray());
                break;
        }
        return result;
    }

    /// <summary>Descarta itens duplicados ou desconhecidos e recupera a ordem dos que faltam.</summary>
    public VisualLayout Normalize()
    {
        var valid = FromPreset(Presets.Contains(Name) ? Name : Complete);
        if (Groups == null) return valid;
        foreach (var (section, keys) in Catalog)
        {
            if (!Groups.TryGetValue(section, out var input) || input is null) continue;
            var missing = keys.ToHashSet(StringComparer.Ordinal);
            var clean = new List<VisualItem>();
            foreach (var item in input)
            {
                if (item is null || !missing.Remove(item.Id)) continue;
                clean.Add(item.Hidden && item.Id != Tool ? item with { Pinned = false } : item with { Hidden = false });
            }
            clean.AddRange(valid.Groups[section].Where(item => missing.Contains(item.Id)));
            valid.Groups[section] = clean.OrderByDescending(item => item.Pinned).ToArray();
        }
        return this with { Name = Name == Custom ? Custom : valid.Name, Groups = valid.Groups };
    }

    /// <summary>Um item fixado fica antes dos itens comuns. A movimentação respeita essa fronteira.</summary>
    public VisualLayout Edit(string section, string id, Change command)
    {
        var entries = Groups[section].ToList();
        int at = entries.FindIndex(item => item.Id == id);
        if (at < 0) return this;
        var item = entries[at];
        switch (command)
        {
            case Change.Toggle:
                if (id == Tool) return this;
                entries[at] = item with { Hidden = !item.Hidden, Pinned = false };
                break;
            case Change.Pin:
                entries[at] = item with { Hidden = false, Pinned = !item.Pinned };
                break;
            case Change.Up:
            case Change.Down:
                int next = at + (command == Change.Up ? -1 : 1);
                if (next < 0 || next >= entries.Count || entries[next].Pinned != item.Pinned) return this;
                (entries[at], entries[next]) = (entries[next], entries[at]);
                break;
        }
        return this with { Name = Custom, Groups = new(Groups) { [section] = entries.OrderByDescending(entry => entry.Pinned).ToArray() } };
    }

    public enum Change { Toggle, Pin, Up, Down }
}

/// <summary>
/// O vínculo mantém uma terceira versão do arranjo. Desativá-lo conserva as edições na tela ativa
/// e recupera a última configuração independente do outro modo, sem sobrescrever preferências do jogo.
/// </summary>
public sealed partial record VisualProfiles(int Version, VisualLayout Integrated, VisualLayout Dashboard, VisualLayout? Shared = null)
{
    public static VisualProfiles Default() =>
        new(1, VisualLayout.FromPreset(VisualLayout.Complete), VisualLayout.FromPreset(VisualLayout.Complete));
    public VisualLayout For(bool dual) => Shared ?? (dual ? Dashboard : Integrated);
    public VisualProfiles WithLayout(bool dual, VisualLayout layout) => Shared != null
        ? this with { Shared = layout } : dual ? this with { Dashboard = layout } : this with { Integrated = layout };
    public VisualProfiles CopyFromOther(bool dual) =>
        Shared != null ? this : WithLayout(dual, For(!dual).Normalize());
    public VisualProfiles ToggleSync(bool dual) => Shared == null
        ? this with { Shared = For(dual).Normalize() }
        : (this with { Shared = null }).WithLayout(dual, Shared);

    /// <summary>Um arquivo visual inválido não prejudica atalhos, telas ou históricos, armazenados à parte.</summary>
    public static VisualProfiles Load(string file, out bool recovered)
    {
        recovered = false;
        try
        {
            if (!File.Exists(file)) return Default();
            var value = JsonSerializer.Deserialize<VisualProfiles>(File.ReadAllText(file));
            if (value is { Version: 1, Integrated.Groups: not null, Dashboard.Groups: not null })
                return new(1, value.Integrated.Normalize(), value.Dashboard.Normalize(), value.Shared?.Normalize());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
        recovered = true;
        return Default();
    }

    /// <summary>Publica o conjunto inteiro de uma só vez. Em caso de erro a versão anterior continua válida.</summary>
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, file, true);
        }
        finally { File.Delete(temporary); }
    }
}
