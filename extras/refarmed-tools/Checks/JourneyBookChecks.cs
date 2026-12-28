using Refarmed.Tools;
using Refarmed.Tools.Cheats;

/// <summary>Valida a cobertura das fichas de moradores, eventos e reações a variantes de presentes.</summary>
internal static class JourneyBookChecks
{
    /// <summary>Compara o material editorial com os identificadores usados pelos leitores e pelo inventário
    /// do painel.</summary>
    internal static void Run()
    {
        string[] helpers = ["Chef", "Nappy", "Timid", "Hoggy", "Staid", "Bold", "Aqua"];
        var people = JourneyBook.People.ToDictionary(p => p.Name);
        // Inclua personagens sem cartão de localização próprio na conferência das fichas de relacionamento.
        foreach (string name in VillagerOverlay.People.Select(v => v.Name).Concat(helpers).Append("Bebê"))
            Require(people.ContainsKey(name), $"Falta ficha de {name}");
        foreach (var person in people.Values)
        {
            Require(Complete(person.Bio, person.Routine) && HasSource(person.Source), person.Name);
            // O bebê nasce conforme o progresso da partida. Os demais aniversários devem ter uma data
            // definida.
            Require(person.Name == "Bebê" ? person.Season == -1 && person.Birthday == -1 :
                person.Season is >= 0 and <= 3 && person.Birthday is >= 1 and <= 30, "Aniversário de " + person.Name);
            Require(person.Alternative == -1 || person.Alternative is >= 1 and <= 30 && person.Alternative != person.Birthday,
                "Data alternativa de " + person.Name);
        }
        Require(people["Ann"].Alternative == 22 && people["Karen"].Alternative == 22 &&
            people["Mary"].Alternative == 25 && people["Popuri"].Alternative == 10 &&
            people["Elli"].Alternative == 20, "Aniversários alternativos");

        // A criação do índice também rejeita IDs repetidos, que confundiriam as marcações do histórico.
        var events = JourneyBook.Events.ToDictionary(e => e.Id);
        foreach (var e in events.Values)
        {
            Require(Complete(e.Id, e.Title, e.Place, e.Requirements, e.Story, e.Answers, e.Consequences)
                && HasSource(e.Source) && (e.Person.Length == 0 || people.ContainsKey(e.Person)), e.Id);
            Require((e.Year == -1 || e.Year > 0) && e.Season is >= -1 and <= 3 &&
                (e.Day == -1 && e.EndDay == -1 || e.Day >= 1 && e.EndDay >= e.Day && e.EndDay <= 30) &&
                (!e.Scheduled || e.Season >= 0 && e.Day >= 1), "Datas de " + e.Id);
            Require(e.StartMinute is >= -1 and < 1440 && e.EndMinute is >= -1 and < 1440 &&
                (e.EndMinute == -1 || e.StartMinute <= e.EndMinute), "Horários de " + e.Id);
        }
        // Percorra o ano inteiro para encontrar divergências entre a agenda e as exceções de rotina dos
        // aldeões.
        for (int season = 0; season < 4; season++)
            for (int day = 1; day <= 30; day++)
            {
                var id = $"festival-{season}-{day:00}";
                Require(VillagerOverlay.Festival(season, day) == events.ContainsKey(id), id);
                if (events.TryGetValue(id, out var festival))
                    Require(festival.Scheduled && festival.Season == season && festival.Day == day && festival.EndDay == day, id);
            }
        Require(events["festival-0-18"] is { StartMinute: 600, EndMinute: 890 } &&
            events["festival-3-30"] is { StartMinute: 0, EndMinute: 290 }, "Limites inclusivos dos festivais");
        Require(events["cliff-job"] is { Season: 2, Day: 14, Year: 1, Scheduled: true }, "Prazo de Cliff");

        // A escolha zero representa um espaço vazio. Cada outro ID da mochila precisa de uma reação por
        // personagem.
        var inventory = Catalog.LiveFields.Single(f => f.Address == 0x71A8A && f.Rule == LiveRule.None)
            .Choices!.Where(c => c.Value != 0).Select(c => (int)c.Value).ToHashSet();
        foreach (var name in people.Keys)
        {
            var gifts = JourneyBook.Gifts(name);
            Require(inventory.Count == gifts.Count && inventory.SetEquals(gifts.Select(g => g.Id)), "Variantes de " + name);
            foreach (var gift in gifts)
                Require(gift.Reaction is >= 0 and <= 4 && Complete(gift.Name, gift.Obtain) &&
                    gift.Name == JourneyBook.ItemName(gift.Id) && gift.Obtain != JourneyBook.Obtain(-1) &&
                    JourneyBook.MatchesItem(gift, gift.Name), $"Presente de {name} 0x{gift.Id:X}");
        }
        Require(JourneyBook.Gifts("ausente").Count == 0, "Pessoa desconhecida");
        // A comparação de alguns pares conhecidos detecta deslocamentos de coluna que uma contagem não
        // revelaria.
        Require(Gift("Karen", 0x9F).Reaction == 0 && Gift("Popuri", 0x9F).Reaction == 4 &&
            Gift("Karen", 0xD8).Reaction == 0, "Reações a vinho e pizza");
        Require(helpers.All(name => Gift(name, 0xA6).Reaction == 0), "Farinha para os sete duendes");
        Require(Gift("Ann", 0xA1).Reaction == 1 && Gift("Ann", 0xA2).Reaction == 3, "Tamanho do peixe");
        Require(Gift("Karen", 0x122).Reaction == 1 && Gift("Karen", 0x125).Reaction == 2 &&
            Gift("Popuri", 0x125).Reaction == 0, "Variantes de ovos");
        Require(JourneyBook.MatchesItem(Gift("Karen", 0x87), "SPA-BOILED EGG") &&
            JourneyBook.MatchesItem(Gift("Karen", 0x57), "maca") &&
            JourneyBook.MatchesItem(Gift("Karen", 0x61), "oricalco") &&
            JourneyBook.MatchesItem(Gift("Karen", 0xC9), "bolo de queijo") &&
            !JourneyBook.MatchesItem(Gift("Karen", 0xD8), "wine"), "Busca em português e inglês");
    }

    /// <summary>Consulta pela variante exata para que nomes semelhantes e diferenças de qualidade não ocultem
    /// regressões.</summary>
    private static JourneyGift Gift(string name, int id) => JourneyBook.Gifts(name).Single(g => g.Id == id);
    /// <summary>Exige conteúdo visível em todos os campos editoriais obrigatórios.</summary>
    private static bool Complete(params string[] values) => !values.Any(string.IsNullOrWhiteSpace);
    /// <summary>Verifica a forma do endereço de referência sem acessar a rede ou validar o conteúdo da
    /// página.</summary>
    private static bool HasSource(string source) => Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.Scheme == "https";
    /// <summary>Inclui a ficha ou o caso de busca responsável pela falha no diagnóstico da
    /// enciclopédia.</summary>
    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException("Enciclopédia da Jornada · " + detail);
    }
}
