namespace Refarmed.Tools;

/// <summary>
/// Somente escolhas explícitas são persistidas. Ausência de um atributo significa
/// herdar o do painel ou do tema. Isso permite voltar à base sem desfazer os demais ajustes.
/// </summary>
public sealed record AuroraPaint
{
    public string? Accent { get; init; }
    public string? Tone { get; init; }
    public string? Typeface { get; init; }
    public bool? Bold { get; init; }
    public int? Size { get; init; }
    public int? Spacing { get; init; }
    public int? Opacity { get; init; }
    public int? Border { get; init; }
    public bool? Shadow { get; init; }
    public bool? Icons { get; init; }
    public bool? Texture { get; init; }
    public bool? Illustration { get; init; }
    public int? Motion { get; init; }
    public bool? HighContrast { get; init; }

    /// <summary>O arquivo não permite carregar imagens, fontes nem recursos externos arbitrários.</summary>
    public AuroraPaint Normalize() => this with
    {
        Accent = Accent is "Floresta" or "Oceano" or "Ameixa" or "Mel" or "Cereja" ? Accent : null,
        Tone = Tone is "Claro" or "Escuro" ? Tone : null,
        Typeface = Typeface is "Aurora" or "Segoe UI" or "Verdana" or "Georgia" ? Typeface : null,
        Size = Size is 90 or 100 or 110 or 120 or 130 ? Size : null,
        Spacing = Spacing is 0 or 1 or 2 ? Spacing : null,
        Opacity = Opacity is 75 or 85 or 95 or 100 ? Opacity : null,
        Border = Border is 0 or 1 or 2 ? Border : null,
        Motion = Motion is 0 or 1 or 2 ? Motion : null
    };

    internal AuroraAppearance Over(AuroraAppearance basis) => new(
        Accent ?? basis.Accent, Tone ?? basis.Tone, Typeface ?? basis.Typeface, Bold ?? basis.Bold,
        Size ?? basis.Size, Spacing ?? basis.Spacing, Opacity ?? basis.Opacity, Border ?? basis.Border,
        Shadow ?? basis.Shadow, Icons ?? basis.Icons, Texture ?? basis.Texture,
        Illustration ?? basis.Illustration, Motion ?? basis.Motion, HighContrast ?? basis.HighContrast);
}

/// <summary>Após a resolução de herança, todo atributo tem um valor pronto para a interface.</summary>
public sealed record AuroraAppearance(
    string Accent, string Tone, string Typeface, bool Bold, int Size, int Spacing, int Opacity, int Border,
    bool Shadow, bool Icons, bool Texture, bool Illustration, int Motion, bool HighContrast);

/// <summary>Preferências de leitura, independentes da ordem e das dimensões dos módulos.</summary>
public sealed record AuroraStyle
{
    public const string Field = "Campo leve", Wood = "Madeira clássica", Focus = "Foco";
    public const string Mine = BoardLayout.Mine;
    public static IReadOnlyList<string> Themes { get; } = [Field, Wood, Focus];
    public static IReadOnlyList<string> Blocks => BoardLayout.Ids;

    public string Theme { get; init; } = Field;
    public AuroraPaint General { get; init; } = new();
    public Dictionary<string, AuroraPaint> Overrides { get; init; } = new();

    public AuroraStyle Normalize()
    {
        var changes = new Dictionary<string, AuroraPaint>();
        if (Overrides is not null)
            foreach (string key in Blocks)
                if (Overrides.GetValueOrDefault(key)?.Normalize() is { } value && value != new AuroraPaint())
                    changes[key] = value;
        return this with
        {
            Theme = Themes.Contains(Theme) ? Theme : Field,
            General = General?.Normalize() ?? new(),
            Overrides = changes
        };
    }

    public AuroraPaint Choices(string? block) => block is null ? General : Overrides.GetValueOrDefault(block) ?? new();

    /// <summary>Edição por cópia. Cancelar ou desfazer não pode alterar o perfil original.</summary>
    public AuroraStyle Edit(string? block, AuroraPaint choices)
    {
        if (block is null) return this with { General = choices.Normalize() };
        if (!Blocks.Contains(block)) return this;
        var result = new Dictionary<string, AuroraPaint>(Overrides);
        choices = choices.Normalize();
        if (choices == new AuroraPaint()) result.Remove(block);
        else result[block] = choices;
        return this with { Overrides = result };
    }

    public AuroraAppearance Resolve(string? block = null)
    {
        var basis = Theme switch
        {
            Wood => new AuroraAppearance("Floresta", "Escuro", "Aurora", false, 100, 1, 100, 1, true, true, true, false, 1, false),
            Focus => new AuroraAppearance("Oceano", "Escuro", "Segoe UI", false, 100, 1, 100, 1, false, false, false, false, 0, false),
            _ => new AuroraAppearance("Floresta", "Claro", "Aurora", false, 100, 1, 100, 1, false, true, false, true, 1, false)
        };
        var result = General.Over(basis);
        return block is null ? result : Choices(block).Over(result);
    }
}
