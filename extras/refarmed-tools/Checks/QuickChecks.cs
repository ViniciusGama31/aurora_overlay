using Refarmed.Tools;
using Refarmed.Tools.Cheats;

/// <summary>Testes de navegação e intenção de efeito independentes do WPF e do processo do jogo.</summary>
internal static class QuickChecks
{
    internal static void Run()
    {
        static void Require(bool pass, string message)
        {
            if (!pass) throw new InvalidOperationException("Acesso rápido · " + message);
        }

        // T05 e T20. O índice combina termos, ignora acentos e preserva a referência ao renomear.
        var clock = PanelCatalog.Entries.Single(e => e.Effect == Effect.Clock);
        var first = new QuickDestination("cheat:" + clock.Id, clock.Name, "Cheats", clock.Aliases);
        var catalog = new QuickCatalog([first,
            new("person:Geral:Karen", "Karen", "Pessoas"),
            new("person:Presentes:Karen", "Karen · Presentes", "Pessoas"),
            new("tab:Personalizar", "Personalizar", "Ajustes", "configuração de tema"),
            new("tab:Mineração", "Mineração", "Ferramentas", "mapa minas")]);
        Require(catalog.Search("relogio").Single() == first && catalog.Search("CHEATS congelar").Single() == first,
            "busca pelo título, categoria e sinônimos");
        Require(catalog.Search("kaR").Length == 2 && catalog.Search("kar", "Cheats").Length == 0 &&
            catalog.Search("mineracao").Single().Id == "tab:Mineração" &&
            catalog.Search("configuracao tema").Single().Id == "tab:Personalizar", "filtros e termos múltiplos");
        Require(new QuickCatalog([first with { Title = "Novo nome" }]).Resolve(first.Id)?.Id == first.Id &&
            catalog.Resolve("retirado") == null && catalog.Search("inexistente").Length == 0,
            "a chave independe da legenda e um destino removido não abre outro comando");

        // T06, T09, T21 e T22. Não há callbacks de escrita no histórico.
        var navigation = new QuickNavigation();
        var search = new QuickVisit("tab:Buscar", "Kar", "Pessoas", "person:Geral:Karen", 73, 12);
        var karen = new QuickVisit("person:Geral:Karen", Offset: 48);
        var gifts = new QuickVisit("person:Presentes:Karen", Offset: 8);
        navigation.Enter(karen.Id, search, true);
        navigation.Enter(gifts.Id, karen, true);
        navigation.Enter(first.Id, gifts, true);
        navigation.Enter(first.Id, new(first.Id), true);
        Require(navigation.Recent.SequenceEqual([first.Id, gifts.Id, karen.Id]), "Recentes sem repetição");
        Require(navigation.Back() == gifts && navigation.Back() == karen && navigation.Back() == search &&
            !navigation.CanGoBack, "retorno em ordem inversa sem perder consulta nem rolagem");
        Require(search.Limit([karen.Id], 3).InnerOffset == 3 &&
            search.Limit([], 100) is { Selection: null, InnerOffset: 0 }, "remover seleção inválida");
        navigation.Enter("tab:Buscar", search, false);
        navigation.Reset();
        Require(navigation.Recent.Count == 0 && navigation.Back() == null, "não reutilizar ações entre partidas");

        // T07 e T08. Um atalho desliga antes da soltura do botão. Repetir o pedido nunca religa.
        bool active = true;
        int activations = 0;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var result = QuickEffects.Decide(true, true, active, false);
            if (result == EffectDecision.Start) activations++;
            if (result == EffectDecision.Stop) active = false;
        }
        Require(!active && activations == 0, "desligamento idempotente");
        Require(QuickEffects.Decide(false, true, false, true) == EffectDecision.Invalid &&
            QuickEffects.Decide(false, false, true, false) == EffectDecision.Invalid &&
            QuickEffects.Decide(true, false, true, false) == EffectDecision.Stop &&
            QuickEffects.Decide(true, false, false, true) == EffectDecision.Invalid &&
            QuickEffects.Decide(true, true, false, true) == EffectDecision.Start, "sessão e disponibilidade");
    }
}
