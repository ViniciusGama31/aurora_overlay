using System.Text.Json;
using System.Text.Json.Serialization;

namespace Refarmed.Tools;

/// <summary>Regras de apresentação nunca representam um pedido para executar um cheat.</summary>
public enum AreaReaction { Automatic, Suggest, LayoutOnly, KeepBase }
public sealed record AreaLayout(BoardLayout Board, AreaReaction Reaction = AreaReaction.Automatic, string? Destination = null);

public sealed partial record VisualLayout
{
    public const string Compact = "Barra compacta", Rail = "Menu lateral", Icons = "Grade de ícones";
    public static IReadOnlyList<string> NavigationModes { get; } = [Compact, Rail, Icons];
    public string Navigation { get; init; } = Compact;
    public AuroraStyle Style { get; init; } = new();
    public BoardLayout Board { get; init; } = new();
    public Dictionary<string, AreaLayout> Areas { get; init; } = [];
    public Guid? ActiveProfile { get; init; }

    /// <summary>Uma preferência herdada fica ausente no JSON. Mudar a base nunca materializa uma cópia local.</summary>
    public BoardLayout ResolveBoard(string? place)
    {
        var common = BoardLayout.FromVisual(this).Merge(Board);
        return place != null && Areas.TryGetValue(place, out var local) && local.Reaction != AreaReaction.KeepBase
            ? common.Merge(local.Board) : common;
    }

    public VisualLayout Clean()
    {
        var rules = new Dictionary<string, AreaLayout>();
        foreach (var (id, rule) in Areas ?? [])
            if (rule?.Board is not null && Enum.IsDefined(rule.Reaction))
                rules[id] = rule with { Board = rule.Board.Normalize(),
                    Destination = rule.Destination != null && MainTabs.Contains(rule.Destination) ? rule.Destination : null };
        return Normalize() with
        {
            Navigation = NavigationModes.Contains(Navigation) ? Navigation : Compact,
            Board = Board?.Normalize() ?? new(), Areas = rules, Style = Style?.Normalize() ?? new()
        };
    }
}

public sealed record InterfacePreset(Guid Id, string Name, VisualLayout Layout, bool Theme);

/// <summary>Os modos retêm suas áreas de trabalho mesmo enquanto a organização compartilhada está ativa.</summary>
public sealed partial record VisualProfiles
{
    public InterfacePreset[] Library { get; init; } = [];
    [JsonIgnore] private string? Original { get; init; }
    [JsonIgnore] private bool Protected { get; init; }

    private string Unique(string name, Guid? except = null)
    {
        var clean = name.Trim().Normalize();
        if (clean.Length == 0 || clean.Any(char.IsControl))
            throw new InvalidOperationException("Digite um nome para o perfil.");
        if (Library.Any(p => p.Id != except && string.Equals(clean, p.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Este nome já existe. Escolha outro.");
        return clean;
    }

    public VisualProfiles Capture(bool dual, string name, bool theme, InterfacePreset? source = null)
    {
        var value = source?.Layout ?? For(dual);
        var id = Guid.NewGuid();
        var copy = new InterfacePreset(id, Unique(name), value with { ActiveProfile = null }, theme);
        var book = this with { Library = [..Library, copy] };
        return book.Activate(dual, id);
    }

    public VisualProfiles Activate(bool dual, Guid id)
    {
        var saved = Library.Single(p => p.Id == id);
        return WithLayout(dual, saved.Layout with { ActiveProfile = id, Style = saved.Theme ? saved.Layout.Style : For(dual).Style });
    }

    public VisualProfiles Rename(Guid id, string name)
    {
        string clean = Unique(name, id);
        return this with { Library = Library.Select(p => p.Id == id ? p with { Name = clean } : p).ToArray() };
    }

    public VisualProfiles Remove(Guid id)
    {
        VisualLayout Clear(VisualLayout layout) => layout.ActiveProfile == id ? layout with { ActiveProfile = null } : layout;
        return this with { Library = Library.Where(p => p.Id != id).ToArray(), Integrated = Clear(Integrated),
            Dashboard = Clear(Dashboard), Shared = Shared is null ? null : Clear(Shared) };
    }

    public VisualProfiles UpdateSaved(bool dual, Guid id, bool theme)
    {
        var snapshot = For(dual) with { ActiveProfile = null };
        return this with { Library = Library.Select(p => p.Id == id ? p with { Layout = snapshot, Theme = theme } : p).ToArray() };
    }

    // O arquivo v1 permanece intocado para que seja possível executar a versão anterior.
    public static VisualProfiles ReadInterface(string file, string legacy, out bool recovered)
    {
        recovered = false;
        if (!File.Exists(file))
        {
            var old = Load(legacy, out recovered);
            return old with { Version = 2 };
        }
        string? raw = null;
        bool future = false;
        try
        {
            raw = File.ReadAllText(file);
            if (Parse(raw, out future) is { } loaded) return loaded with { Original = raw };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        recovered = true;
        if (!future && File.Exists(file + ".bak"))
        {
            try
            {
                if (Parse(File.ReadAllText(file + ".bak"), out _) is { } backup)
                    return backup with { Original = raw };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return Default() with { Version = 2, Original = raw, Protected = future || raw == null };
    }

    private static VisualProfiles? Parse(string raw, out bool future)
    {
        future = false;
        using var document = JsonDocument.Parse(raw);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("Version", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int format) || format != 2)
        {
            future = true;
            return null;
        }
        var data = JsonSerializer.Deserialize<VisualProfiles>(raw);
        if (data is not { Integrated.Groups: not null, Dashboard.Groups: not null, Library: not null } ||
            data.Library.Any(p => p?.Layout?.Groups == null || string.IsNullOrWhiteSpace(p.Name) || p.Id == Guid.Empty) ||
            data.Library.Select(p => p.Id).Distinct().Count() != data.Library.Length) return null;
        return data with { Integrated = data.Integrated.Clean(), Dashboard = data.Dashboard.Clean(),
            Shared = data.Shared?.Clean(), Library = data.Library.Select(p => p with { Layout = p.Layout.Clean() }).ToArray() };
    }

    /// <summary>Compara a revisão sob trava e substitui no mesmo volume. A cópia válida só gira após nova validação.</summary>
    public VisualProfiles Persist(string file)
    {
        if (Protected) throw new InvalidOperationException("Formato de perfil desconhecido ou sem acesso. O arquivo foi preservado.");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var guard = new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        string? observed = File.Exists(file) ? File.ReadAllText(file) : null;
        if (!string.Equals(Original, observed, StringComparison.Ordinal))
            throw new InvalidOperationException("Outra janela salvou alterações. Cancele e reabra o editor para recarregar os perfis.");
        string raw = JsonSerializer.Serialize(this with { Version = 2 });
        var verified = Parse(raw, out _) ?? throw new InvalidOperationException("Revise os perfis antes de salvar.");
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = File.Create(temp))
            {
                output.Write(System.Text.Encoding.UTF8.GetBytes(raw));
                output.Flush(true);
            }
            if (observed == null) File.Move(temp, file);
            else
            {
                bool valid;
                try { valid = Parse(observed, out _) != null; }
                catch (JsonException) { valid = false; }
                File.Replace(temp, file, valid ? file + ".bak" : file + "." + Guid.NewGuid().ToString("N") + ".invalid");
            }
            return verified with { Original = raw };
        }
        finally { File.Delete(temp); }
    }
}
