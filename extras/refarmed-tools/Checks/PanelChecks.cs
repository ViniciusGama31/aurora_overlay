using Refarmed.Tools;
using Refarmed.Tools.Cheats;

/// <summary>Testes de comandos, busca e persistência que não precisam abrir a janela WPF.</summary>
internal static class PanelChecks
{
    /// <summary>Valida atalhos próprios do painel, agrupamento de fichas e restauração de
    /// preferências.</summary>
    internal static void Run()
    {
        var escape = new Native.EscapeGesture();
        var chords = Native.DefaultShortcuts();
        var control = Native.ShortcutModifiers.LeftControl;
        var shift = Native.ShortcutModifiers.Shift;
        // Os mesmos caracteres abrem ferramentas diferentes conforme a combinação exata de modificadores.
        Require(Native.ChooseShortcut(chords, 'L', control | shift) == Native.Shortcut.VillagerSearch &&
            Native.ChooseShortcut(chords, 'L', control) == Native.Shortcut.VillagerCard &&
            Native.ChooseShortcut(chords, 'F', control | shift) == Native.Shortcut.FarmOverlay, "Atalhos do overlay");
        OverlayChecks.Run();
        Require(Native.ChooseShortcut(chords, 'M', control) == Native.Shortcut.Cheats &&
            Native.ChooseShortcut(chords, 'M', control | shift) == Native.Shortcut.MineMap &&
            Native.ChooseShortcut(chords, 'M', shift) == Native.Shortcut.None, "Atalhos independentes para mapa e cheats");
        chords[Native.Shortcut.Presents] = new('P', control);
        Require(Native.ChooseShortcut(chords, 'P', control) == Native.Shortcut.Presents &&
            !new Native.KeyChord(0x76, control).Valid, "Atalho do Guia e F7 reservado");
        // Percorra as duas direções do índice de presentes, partindo da pessoa e depois do produto.
        var people = GuideCatalog.Articles(GuideSection.People);
        var wine = GuideCatalog.Articles(GuideSection.Items).Single(article => article.Title == "Vinho");
        Require(people.Count >= 30 &&
            people.Single(article => article.Title == "Karen").Body.StartsWith("Ama", StringComparison.Ordinal) &&
            wine.Body.Contains("Karen", StringComparison.Ordinal) && wine.Body.Contains("Popuri", StringComparison.Ordinal),
            "Consulta do mesmo presente por pessoa e item");
        // Simule o ciclo de Esc, inclusive a repetição de tecla, para evitar fechar duas janelas em
        // sequência.
        Require(!escape.Consume(0, false, out _) && !escape.Consume(42, true, out _), "Esc fora do painel");
        Require(escape.Consume(42, false, out var early) && early == 0 &&
            escape.Consume(0, false, out var repeat) && repeat == 0 &&
            escape.Consume(0, true, out var released) && released == 42 &&
            !escape.Consume(0, true, out _), "Pressionar e segurar Esc fecha uma única vez ao soltar");
        // Conte fichas e campos separadamente. Uma ficha de armazenamento reúne várias posições do jogo.
        var entries = PanelCatalog.Entries;
        Require(entries.Select(e => e.Id).Distinct().Count() == entries.Count, "Identificadores únicos");
        var fields = entries.SelectMany(e => e.Fields).ToArray();
        Require(fields.Length == Catalog.LiveFields.Count && fields.ToHashSet().SetEquals(Catalog.LiveFields), "Catálogo completo");
        Require(PanelCatalog.QuickAccess.Count == 4, "Atalhos");
        Require(PanelCatalog.Search("grana", null).First().Fields[0].Address == Catalog.Money, "Busca por sinônimo");
        Require(PanelCatalog.Search("cansaco", null).Any(e => e.Name == "Fadiga"), "Busca sem acento");
        Require(PanelCatalog.Search("direita inexistente", null).Count == 0, "Busca vazia");
        Require(PanelCatalog.Search("dinheiro", null).First().Name == "Dinheiro", "Ordem por nome exato");
        Require(PanelCatalog.Search("CALENDARIO horario", null).Any(e => e.Fields.FirstOrDefault()?.Rule == LiveRule.Clock), "Termos em nome e categoria");
        Require(PanelCatalog.Search("", "Armazenamento").Count == 3, "Armazenamento agrupado");
        // A categoria restringe os resultados mesmo quando o termo coincide exatamente com outra categoria.
        Require(PanelCatalog.Search("dinheiro", "Jogador").Single().Name == "Dinheiro" &&
            PanelCatalog.Search("dinheiro", "Relacionamentos").Count == 0 &&
            PanelCatalog.Entries.Select(entry => entry.Category).Distinct().All(category =>
                PanelCatalog.Search("", category).All(entry => entry.Category == category)), "Busca combinada com todas as categorias");
        Require(PanelCatalog.Search("molhar canteiros", "Fazenda").Contains(PanelCatalog.OutdoorWater) &&
            PanelCatalog.Mine.Fields.Single().Rule == LiveRule.Mine, "Busca da rega e atalho contextual da mina");
        var toolbox = PanelCatalog.Search("caixa de ferramentas", null).First();
        Require(toolbox.Fields.Count == 64 && toolbox.Fields[8].Address == 0x70EF2 &&
            toolbox.Fields[63].Address == 0x7103C, "Espaços das oito caixas");
        // A entrada exige HH:mm. A representação no painel acompanha a convenção de 12 ou 24 horas do port.
        Require(PanelCatalog.TryTime("17:42", out uint minute) && minute == 1062 &&
            !PanelCatalog.TryTime("24:00", out _) && !PanelCatalog.TryTime("6:00", out _), "Validação de horário");
        Require(PanelCatalog.FormatTime(0, false) == "AM 12:00" && PanelCatalog.FormatTime(720, false) == "PM 12:00" &&
            PanelCatalog.FormatTime(1062, false) == "PM 5:42" && PanelCatalog.FormatTime(1062, true) == "17:42" &&
            PanelCatalog.FormatTime(1440, false) == "--:--", "Formato de relógio compatível e limites");
        // Cubra a mudança de escala e as coordenadas negativas no espaço de trabalho de vários monitores.
        Require(PanelCatalog.Fit(0, 0, new() { Right = 1920, Bottom = 1080 }, 96) == (1472, 0, 448, 730), "Tela cheia");
        Require(PanelCatalog.Fit(-1920, 30, new() { Right = 1040, Bottom = 800 }, 144) == (-1552, 30, 672, 800), "Monitor à esquerda em 150%");
        Require(PanelCatalog.Fit(200, 50, new() { Right = 360, Bottom = 270 }, 192) == (200, 50, 360, 270), "Janela pequena em 200%");
        Require(PanelCatalog.FitVisible(1000, -50, new() { Right = 600, Bottom = 500 }, 96,
            new() { Right = 1366, Bottom = 768 }) == (1000, 0, 366, 450), "Janela parcialmente fora do monitor");
        Require(EffectSettings.Conflict(Catalog.Fields.Single(f => f.Address == Catalog.Money)) == Effect.None &&
            EffectSettings.Conflict(Catalog.Fields.Single(f => f.Address == Catalog.Stamina)) == Effect.Stamina &&
            EffectSettings.Conflict(Catalog.Fields.Single(f => f.Address == Catalog.StaminaMax)) == Effect.None &&
            EffectSettings.Conflict(Catalog.LiveFields.First(f => f.Rule == LiveRule.Water)) == Effect.Water &&
            EffectSettings.Conflict(Catalog.LiveFields.First(f => f.Rule == LiveRule.Seeds)) == Effect.None,
            "Conflitos apenas nos campos controlados por cada efeito");
        Require(GameSession.TimelineRestored(1200, 2000, 7, 8, 3) &&
            GameSession.TimelineRestored(1200, 1200, 7, 8, 3) &&
            GameSession.TimelineRestored(1200, 200, 7, 7, 0) &&
            !GameSession.TimelineRestored(1200, 2000, 7, 8, 2) &&
            !GameSession.TimelineRestored(1200, 2000, 7, 7, 3), "Distinguir carregamentos de gravações");
        // As preferências temporárias permitem testar a recuperação sem alterar as teclas e favoritos reais.
        var directory = Directory.CreateTempSubdirectory("refarmed-panel-");
        string file = Path.Combine(directory.FullName, "ui-settings.json");
        try
        {
            Require(new PanelPreferences(file).Load().Count == 0 && new PanelPreferences(file).LoadMineHud(), "Preferências iniciais");
            string favorite = PanelCatalog.QuickAccess[0].Id;
            // Versões anteriores armazenavam apenas uma lista de IDs. Salvar os demais ajustes deve
            // preservá-la.
            File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(new[] { favorite }));
            Require(new PanelPreferences(file).Load().SequenceEqual([favorite]), "Compatibilidade com favoritos anteriores");
            var settings = new EffectSettings(720, 125, 20, Storms.Hurricane);
            var mine = new MineSettings(MineOre.Orichalcum, 1, 3);
            new PanelPreferences(file).SaveEffects(settings);
            new PanelPreferences(file).SaveMine(mine);
            new PanelPreferences(file).SaveMineHud(false);
            new PanelPreferences(file).SaveShortcuts(chords);
            new PanelPreferences(file).Save([favorite, favorite, "removido"]);
            Require(new PanelPreferences(file).Load().SequenceEqual([favorite]), "Favoritos após reinício");
            Require(new PanelPreferences(file).LoadEffects() == settings &&
                new PanelPreferences(file).LoadMine() == mine && !new PanelPreferences(file).LoadMineHud(),
                "Ajustes e opção do HUD persistidos junto dos favoritos");
            Require(new PanelPreferences(file).LoadShortcuts()[Native.Shortcut.Presents] == chords[Native.Shortcut.Presents],
                "Atalhos personalizados persistidos");
            // As opções são duráveis. Efeitos ligados pertencem somente à sessão em que foram ativados.
            Require(!File.ReadAllText(file).Contains("Active", StringComparison.Ordinal), "Ativações não são persistidas");
            File.WriteAllText(file, "{");
            Require(new PanelPreferences(file).Load().Count == 0, "Preferências inválidas");
        }
        finally
        {
            File.Delete(file);
            File.Delete(file + ".tmp");
            directory.Delete();
        }
        Console.WriteLine("Verificações de busca, favoritos, armazenamento, horário e posição do painel concluídas.");
    }

    /// <summary>Inclui a regra do painel na exceção para localizar falhas mesmo sem abrir a janela.</summary>
    private static void Require(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException($"Falha na verificação do painel: {label}.");
    }
}
