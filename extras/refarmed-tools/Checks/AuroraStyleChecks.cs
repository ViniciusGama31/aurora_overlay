using System.Text.Json;
using Refarmed.Tools;

/// <summary>Verifica a herança visual e a leitura de preferências sem exigir a execução do WPF.</summary>
internal static class AuroraStyleChecks
{
    public static void Run()
    {
        static void Verify(bool condition, string scenario)
        {
            if (!condition) throw new InvalidOperationException("Aparência · " + scenario);
        }

        var original = new AuroraStyle();
        Verify(original.Theme == AuroraStyle.Field && original.Resolve() is { Tone: "Claro", Illustration: true }, "primeira abertura");
        var names = AuroraStyle.Themes.ToArray();
        Verify(names.Length == 3 && names.Distinct().Count() == names.Length, "temas distintos");
        foreach (string theme in names)
        {
            var style = original with { Theme = theme };
            foreach (var key in AuroraStyle.Blocks)
            {
                var specific = style.Edit(key, new AuroraPaint
                {
                    Size = 130, Accent = "Ameixa", Opacity = 75, Motion = 0, HighContrast = true,
                    Texture = false, Shadow = false, Illustration = false, Icons = false, Border = 0
                });
                var edit = specific.Edit(null, new AuroraPaint
                {
                    Size = 110, Spacing = 2, Typeface = "Verdana", Accent = "Mel", Bold = true, Opacity = 85
                });
                Verify(edit.Resolve(key) is
                {
                    Size: 130, Spacing: 2, Typeface: "Verdana", Bold: true, Accent: "Ameixa", Opacity: 75,
                    Motion: 0, HighContrast: true, Texture: false, Shadow: false, Illustration: false,
                    Icons: false, Border: 0
                }, $"herança por propriedade em {key}");
                var cleared = edit.Edit(key, edit.Choices(key) with { Size = null });
                Verify(cleared.Resolve(key) == (edit.Resolve(key) with { Size = 110 }), "Usar base");
                Verify(specific.General == original.General && specific.Resolve(key).Size == 130,
                    "rascunho e desfazer");
                Verify(cleared.Edit(key, new()).Resolve(key) == cleared.Resolve(), "limpar somente o bloco");
                var next = JsonSerializer.Deserialize<AuroraStyle>(JsonSerializer.Serialize(cleared))!.Normalize();
                foreach (string id in AuroraStyle.Blocks)
                    Verify(next.Resolve(id) == (id == key ? cleared.Resolve(key) : cleared.Resolve()), "reabertura");
            }
        }

        var invalid = new AuroraStyle
        {
            Theme = "Ignorado", General = new() { Size = -5, Typeface = "externa", Spacing = 4 },
            Overrides = new() { ["desconhecido"] = new(), [VisualLayout.Villagers] = new() { Opacity = 0 } }
        }.Normalize();
        Verify(invalid.Resolve() == original.Resolve() && invalid.Overrides.Count == 0, "valores fora dos limites");
        Verify(original.Overrides.Count == 0, "imutabilidade do modelo inicial");
    }
}
