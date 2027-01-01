using System.Text.Json;
using Refarmed.Tools;

/// <summary>Valida as regras compartilhadas pela miniatura e pelos cartões, sem ativar o WPF ou o jogo.</summary>
internal static class BoardChecks
{
    internal static void Run()
    {
        const string map = "Mapa da fazenda", journey = "Jornada";
        var general = BoardLayout.FromVisual(VisualLayout.FromPreset(VisualLayout.Complete));
        var draft = new BoardLayout();
        var preferences = general.Set(map, new BoardBlock { Width = 545, Y = 12, X = 75 });
        var local = new BoardLayout().Set(map, new BoardBlock { Width = 800, Height = 190, Hidden = false });
        var updated = preferences.Set(map, preferences.Get(map) with { X = 138, Hidden = true });
        var resolved = updated.Merge(local);
        Check(resolved.Get(map) is { X: 138, Y: 12, Width: 800, Height: 190, Hidden: false },
            "posição herdada com tamanho e visibilidade locais");
        var restored = updated.Merge(local.Set(map, local.Get(map) with { Width = null, Height = null }));
        Check(restored.Get(map) is { Width: 545, Height: null, Hidden: false }, "restauração isolada do tamanho");
        Check(updated.IsHidden(map) && updated.Get(map).Width == 545, "a base ficou intacta");
        Check(general.IsHidden(BoardLayout.Mine), "a mina só aparece por escolha explícita");
        Check(!general.Set(VisualLayout.Tool, new() { Hidden = true }).Normalize().IsHidden(VisualLayout.Tool),
            "não é possível perder o acesso à ferramenta");
        foreach (string preset in VisualLayout.Presets)
        {
            var old = VisualLayout.FromPreset(preset);
            var imported = BoardLayout.FromVisual(old);
            Check(Fit(imported).Slots.Select(item => item.Id).SequenceEqual(old.Visible(VisualLayout.Panels)),
                "ordem e visibilidade do perfil " + preset);
        }

        var move = draft.Move(general, map, 1);
        Check(Fit(general.Merge(move)).Slots[1].Id == map && move.Blocks.Count == 1,
            "uma movimentação mantém os outros blocos vinculados à base");
        var fixedCard = general.Set(journey, general.Get(journey) with { Pinned = true });
        Check(ReferenceEquals(draft.Move(fixedCard, map, 0), draft), "não atravessa uma posição fixada");
        Check(ReferenceEquals(draft.Move(fixedCard, journey, 0), draft), "não arrasta uma posição fixada");
        var group = move.Join(general, map, journey);
        var grouped = Fit(general.Merge(group));
        Check(grouped.Slots.Count == 5 && grouped.Slots.Single(s => s.Id == journey).Members.Contains(map),
            "apenas o agrupamento explícito cria uma aba");
        var nested = group.Join(general, "Status", map);
        Check(Fit(general.Merge(nested)).Slots.Single(s => s.Id == journey).Members.Length == 3,
            "entrar por uma aba existente reutiliza o conjunto");
        var separate = nested.Separate(general, journey);
        Check(Fit(general.Merge(separate)).Slots.Single(s => s.Id == journey).Members.Length == 1,
            "separar a aba que dava nome ao conjunto");
        Check(Fit(general.Merge(group.Separate(general, map))).Slots.Count == 6, "separação restaura os espaços");
        var json = JsonSerializer.Serialize(group);
        Check(JsonSerializer.Serialize(JsonSerializer.Deserialize<BoardLayout>(json)!.Normalize()) ==
            JsonSerializer.Serialize(group.Normalize()), "persistência das escolhas");
        var corrupt = JsonSerializer.Deserialize<BoardLayout>("""
            {"Blocks":{"Status":{"X":-500,"Y":9900,"Group":"inexistente"},"Jornada":null,"lixo":{}}}
            """)!.Normalize();
        Check(corrupt.Blocks.Count == 1 && corrupt.Get("Status") is { X: 0, Y: 1000, Group: null },
            "dados desconhecidos e coordenadas inválidas");

        var free = new BoardLayout { Free = true }
            .Set(journey, new() { Pinned = true, Width = 500, Height = 270, X = 0, Y = 0 })
            .Set(map, new() { Width = 500, Height = 270, X = 0, Y = 0 });
        var both = BoardArrangement.Fit(free, 1000, 1000, [map, journey]);
        Check(both.Slots.Count == 2 && both.Slots.Single(s => s.Id == journey).Bounds == new BoardRect(0, 0, 500, 270)
              && both.Slots.Single(s => s.Id == map).Adjusted, "encaixe automático sem cobrir o cartão protegido");
        var before = JsonSerializer.Serialize(free);
        CheckGeometry(BoardArrangement.Fit(free, 335, 410));
        Check(JsonSerializer.Serialize(free) == before &&
              BoardArrangement.Fit(free, 1000, 1000, [map, journey]).Slots.Select(s => s.Bounds)
                  .SequenceEqual(both.Slots.Select(s => s.Bounds)), "reduzir e ampliar não altera nada no perfil");

        // Tamanhos lógicos da matriz de aceitação e painel lateral estreito. A semente fixa
        // torna reproduzíveis colisões de grupos, bordas e posições protegidas.
        var random = new Random(721);
        foreach (var (width, height) in new[] { (1366, 720), (1092, 576), (1024, 1232), (819, 985), (325, 410) })
        for (int index = 0; index < 48; index++)
        {
            var sample = new BoardLayout { Free = index % 2 == 0 };
            foreach (string id in BoardLayout.Ids)
                sample = sample.Set(id, new()
                {
                    Order = random.Next(8), X = random.Next(1001), Y = random.Next(1001),
                    Width = random.Next(1, 1001), Height = random.Next(1, 1001),
                    Hidden = random.Next(5) == 0, Pinned = random.Next(4) == 0
                });
            sample = sample.Join(null, journey, map);
            var area = BoardArrangement.Fit(sample, width, height);
            CheckGeometry(area);
            Check(area.Slots.SelectMany(s => s.Members).Order().SequenceEqual(
                BoardLayout.Ids.Where(id => !sample.IsHidden(id)).Order()), "cada cartão visível aparece uma única vez");
        }
    }

    private static BoardArrangement Fit(BoardLayout layout) => BoardArrangement.Fit(layout, 950, 1170);

    private static void CheckGeometry(BoardArrangement fit)
    {
        for (int i = 0; i < fit.Slots.Count; i++)
        {
            var box = fit.Slots[i].Bounds;
            Check(box.X >= 0 && box.Y >= 0 && box.Width > 0 && box.Height > 0 &&
                  box.Right <= fit.Width && box.Bottom <= fit.Height, "retângulo dentro do painel");
            Check(!fit.Slots.Skip(i + 1).Any(other => box.Intersects(other.Bounds)), "cartões sem sobreposição");
        }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Blocos do painel · " + message);
    }
}
