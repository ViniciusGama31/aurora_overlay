using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Refarmed.Tools.Cheats.IntegratedWindow;

namespace Refarmed.Tools.Cheats;

// Todos os caminhos reconduzem às fichas existentes. A busca não precisa de um leitor do jogo e
// o histórico guarda só o necessário para renderizar novamente os dados da sessão atual.
internal sealed partial class Companion
{
    private static readonly QuickCatalog Destinations = new(BuildDestinations());
    private readonly QuickNavigation navigation = new();
    private string activeDestination = "", quickQuery = "";
    private string? quickFilter, lastQuickId, savedJourneyQuery;
    private bool returning;
    private ListBox? navigationList;
    private Action? clearRecentRows;
    private int quickGeneration;

    private static bool IsQuickTab(string name) =>
        name is "Buscar" or "Favoritos" or "Voltar" or "Recentes" or "Teclas de atalho" or "Efeitos ativos";

    /// <summary>Excluir títulos de eventos e fatos de jogo evita revelar spoilers no índice ou em Recentes.</summary>
    private static IEnumerable<QuickDestination> BuildDestinations()
    {
        foreach (var tab in VisualLayout.FromPreset(VisualLayout.Complete).Groups[VisualLayout.Menu])
        {
            string aliases = tab.Id switch
            {
                "Ajustes" => "configurações monitores exibição telas instalação",
                EditorTab => "configuração de tema temas layout perfis aparência cores fonte blocos menu",
                "Teclas de atalho" => "configuração painel vínculo execução",
                "Mineração" => "minas mina inverno cachoeira mapa exato",
                "Início" => "painel principal status",
                "Aldeões" => "local rastrear acompanhar",
                "Buscar" => "busca universal procurar",
                _ => ""
            };
            yield return new("tab:" + tab.Id, tab.Id,
                tab.Id is "Ajustes" or EditorTab or "Teclas de atalho" ? "Ajustes" : "Ferramentas", aliases);
        }
        yield return new("journey:Pessoas", "Pessoas", "Ferramentas", "personagens pretendentes enciclopédia");
        yield return new("journey:Jornadas", "Históricos da Jornada", "Ferramentas", "partida detonado");
        yield return new("journey:Itens", "Presentes por item", "Ferramentas", "itens");
        foreach (var person in JourneyBook.People.OrderBy(p => p.Name))
        {
            string name = person.Name;
            string aliases = VillagerOverlay.People.FirstOrDefault(x => x.Name == name)?.Aliases ?? "";
            yield return new("person:Geral:" + name, name, "Pessoas", "ficha aldeão " + aliases);
            yield return new("person:Presentes:" + name, name + " · Presentes", "Pessoas", aliases);
            yield return new("person:Progresso:" + name, name + " · Relacionamento", "Pessoas", "afeto amizade coração " + aliases);
            yield return new("person:Rotina:" + name, name + " · Rotina", "Pessoas", "localização " + aliases);
            yield return new("person:Cheats:" + name, name + " · Cheats", "Pessoas", aliases);
        }
        foreach (var item in PanelCatalog.Entries)
            yield return new("cheat:" + item.Id, item.Name, "Cheats", item.Category + " " + item.Aliases);
    }

    /// <summary>A Jornada limpa o texto ao mudar de seção. Guardar a origem antes dessa limpeza.</summary>
    private void RememberJourneyQuery() => savedJourneyQuery = searchText;

    private void ClearQuickNavigation()
    {
        navigation.Reset();
        activeDestination = quickQuery = "";
        quickFilter = savedJourneyQuery = lastQuickId = null;
        clearRecentRows?.Invoke();
        quickGeneration++;
    }

    private string DestinationId(string title, string? cheat)
    {
        if (cheat is not null) return "cheat:" + cheat;
        if (integratedTab == "Fazenda" && title == "Planejar") return "farm:planner";
        if (integratedTab != "Jornada") return "tab:" + integratedTab;
        return journeyView switch
        {
            "Ficha" => $"person:{section}:{selectedPerson}",
            "Item" => $"gift:{selectedGift}:{giftFor}",
            // A prévia de envio não é navegável. Ao retornar, refazer a escolha antes de enviar.
            "Confirmar" => "journey:Presentes",
            _ => "journey:" + journeyView
        };
    }

    /// <summary>Conserva a rolagem da janela e a da lista virtualizada separadamente.</summary>
    private static ScrollViewer? FindListScroll(DependencyObject? node)
    {
        if (node is null or ScrollViewer) return node as ScrollViewer;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (FindListScroll(VisualTreeHelper.GetChild(node, i)) is { } scroll) return scroll;
        return null;
    }

    private QuickVisit CaptureVisit()
    {
        var visit = new QuickVisit(activeDestination, Offset: integrated!.PageOffset,
            InnerOffset: FindListScroll(navigationList)?.VerticalOffset ?? 0);
        return activeDestination switch
        {
            "tab:Buscar" => visit with { Query = quickQuery, Filter = quickFilter, Selection = lastQuickId },
            "tab:Cheats" => visit with { Query = integratedCheatQuery, Filter = integratedCheatCategory,
                Selection = lastCatalogId, FavoritesOnly = pinnedOnly },
            "tab:Aldeões" => visit with { Query = villagersQuery },
            "tab:Guia" or "tab:Presentes" => CaptureGuide(visit, activeDestination == "tab:Guia"
                ? GuideSection.Strategies : GuideSection.People),
            "journey:Evento" => visit with { Selection = activeEvent },
            "journey:Tarefa" => visit with { Selection = focusKey, Filter = taskSource },
            "journey:Eventos" => visit with { Query = savedJourneyQuery ?? searchText, Filter = eventFilter, Page = eventPage },
            _ => visit with { Query = savedJourneyQuery ?? searchText, Page = giftPage }
        };
    }

    private QuickVisit CaptureGuide(QuickVisit visit, GuideSection origin)
    {
        var leaf = guideSections.GetValueOrDefault(origin, origin);
        return visit with { Query = guideQueries.GetValueOrDefault(origin, ""), Filter = leaf.ToString(),
            Selection = guideTitles.GetValueOrDefault(leaf) };
    }

    /// <summary>O redesenho periódico da mesma tela não cria entradas no histórico.</summary>
    private void VisitPage(string title, string? cheat)
    {
        string id = DestinationId(title, cheat);
        if (activeDestination != id)
        {
            // Edições pertencem ao editor aberto. Não criar um rascunho invisível nem
            // devolver Voltar a uma tela de edição que já foi encerrada.
            bool leavingEditor = activeDestination == "tab:" + EditorTab;
            if (leavingEditor)
            {
                appearanceDraft = null;
                selectedSection = "Interface";
            }
            var origin = activeDestination.Length > 0 && !returning && !leavingEditor ? CaptureVisit() : null;
            navigation.Enter(id, origin, Destinations.Resolve(id) is not null && !IsQuickTab(integratedTab) && !openingContext);
            activeDestination = id;
        }
        savedJourneyQuery = null;
        navigationList = null;
        clearRecentRows = null;
        ClearEffectControls();
    }

    /// <summary>O botão Voltar sempre recupera a origem sem confirmar edições ou reaplicar atalhos.</summary>
    private void OpenQuick(string name)
    {
        if (integrated == null) return;
        ManualNavigation();
        if (name == "Voltar")
        {
            if (integrated.MapOpen) { integrated.HideFarmMap(); return; }
            if (integratedTab == EditorTab && selectedSection != "Interface")
            {
                selectedSection = "Interface";
                ShowAppearanceEditor(PrepareIntegratedPage(EditorTab));
                return;
            }
            var visit = navigation.Back();
            if (visit == null) { integrated.SetStatus("Você já está na primeira tela."); return; }
            returning = true;
            try { RestoreVisit(visit); }
            finally { returning = false; }
            return;
        }
        if (!IsQuickTab(name)) { OpenIntegratedTab(name); return; }
        integratedTab = name;
        var body = PrepareIntegratedPage(name == "Buscar" ? "Busca universal" : name);
        switch (name)
        {
            case "Buscar": ShowQuickSearch(body); break;
            case "Recentes": ShowRecent(body); break;
            case "Favoritos":
                var entries = preferences.Load().Select(id => PanelCatalog.Entries.FirstOrDefault(e => e.Id == id))
                    .OfType<PanelEntry>().ToArray();
                if (entries.Length == 0) Note(body, "Abra um cheat e escolha Favoritar.");
                HomeGroup(body, entries);
                Link(body, "Abrir catálogo", () => OpenIntegratedTab("Cheats"));
                break;
            case "Teclas de atalho": ShowShortcuts(body); break;
            case "Efeitos ativos": ShowEffects(body); break;
        }
        nextIntegratedRefresh = 0;
        RunIntegrated(RefreshIntegratedData);
    }

    private void RestoreVisit(QuickVisit visit)
    {
        if (integrated == null) return;
        switch (visit.Id)
        {
            case "tab:Buscar":
                quickQuery = visit.Query;
                quickFilter = visit.Filter;
                lastQuickId = visit.Selection;
                break;
            case "tab:Cheats":
                integratedCheatQuery = visit.Query;
                integratedCheatCategory = visit.Filter;
                pinnedOnly = visit.FavoritesOnly;
                lastCatalogId = visit.Selection;
                break;
            case "tab:Aldeões":
                villagersQuery = visit.Query;
                break;
            case "tab:Guia" or "tab:Presentes":
                var origin = visit.Id == "tab:Guia" ? GuideSection.Strategies : GuideSection.People;
                guideQueries[origin] = visit.Query;
                if (Enum.TryParse<GuideSection>(visit.Filter, out var leaf))
                {
                    guideSections[origin] = leaf;
                    if (visit.Selection != null) guideTitles[leaf] = visit.Selection;
                }
                break;
        }
        OpenDestination(visit.Id, visit);
        integrated.PageOffset = visit.Offset;
        // O ListBox só tem ScrollViewer depois de aplicar seu modelo. Um segundo clique ou uma
        // restauração da partida antes desse momento invalida a correção de rolagem.
        if (navigationList is not { } list) return;
        int generation = quickGeneration;
        list.Dispatcher.InvokeAsync(() =>
        {
            if (generation != quickGeneration || navigationList != list || FindListScroll(list) is not { } inner) return;
            var ids = list.Items.Cast<object>().Select(x => x switch
            {
                QuickDestination dest => dest.Id,
                CatalogRow row => row.Entry.Id,
                GuideArticle article => article.Title,
                _ => ""
            });
            inner.ScrollToVerticalOffset(visit.Limit(ids, inner.ScrollableHeight).InnerOffset);
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Resolver o endereço levanta somente uma tela de consulta. Edições possuem botões próprios.</summary>
    private void OpenDestination(string id, QuickVisit? restore = null)
    {
        ManualNavigation();
        if (integrated == null) return;
        string[] parts = id.Split(':', 3);
        switch (parts)
        {
            case ["tab", var tab] when Destinations.Resolve(id) != null || tab == "Mais":
                OpenIntegratedTab(tab);
                return;
            case ["farm", "planner"]:
                integratedTab = "Fazenda";
                ShowAgriculture(PrepareIntegratedPage("Planejar"));
                return;
            case ["cheat", var key] when PanelCatalog.Entries.FirstOrDefault(x => x.Id == key) is { } entry:
                OpenIntegratedCheat(entry, integratedTab);
                return;
            case ["person", var area, var name] when JourneyBook.People.Any(p => p.Name == name):
                selectedPerson = name;
                section = area;
                giftPage = restore?.Page ?? 0;
                JourneyPage("Ficha");
                return;
            case ["gift", var number, var recipient] when int.TryParse(number, out var item):
                selectedGift = item;
                giftFor = recipient;
                JourneyPage("Item");
                return;
            case ["journey", var page]:
                if (restore is null) { JourneyPage(page); return; }
                integratedTab = "Jornada";
                journeyView = page;
                searchText = restore.Query;
                if (page == "Evento") activeEvent = restore.Selection ?? "";
                if (page == "Eventos") { eventFilter = restore.Filter ?? ""; eventPage = restore.Page; }
                if (page == "Tarefa") { focusKey = restore.Selection ?? ""; taskSource = restore.Filter ?? "Hoje"; }
                DrawJourney();
                return;
            default:
                integrated.SetStatus("Este destino não está mais disponível. Use Voltar para continuar.");
                return;
        }
    }

    private void ShowQuickSearch(StackPanel body)
    {
        var groups = Row(body, 3);
        var statusLine = Label("");
        var results = List(Array.Empty<object>(), item =>
        {
            lastQuickId = ((QuickDestination)item).Id;
            OpenDestination(lastQuickId);
        }, 370);
        navigationList = results;
        System.Windows.Automation.AutomationProperties.SetName(results, "Resultados da busca universal");
        var filters = new List<(Button Control, string? Group)>();
        void Refresh()
        {
            foreach (var (control, group) in filters) control.Tag = quickFilter == group;
            var matches = Destinations.Search(quickQuery, quickFilter);
            results.ItemsSource = matches;
            results.Visibility = matches.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            statusLine.Text = matches.Length switch
            {
                0 => "Nada encontrado. Limpe a busca ou selecione outro filtro.",
                1 => "1 resultado · abrir para consultar",
                _ => $"{matches.Length} resultados · abrir para consultar"
            };
            if (matches.Length > 0)
                results.ScrollIntoView(matches.FirstOrDefault(x => x.Id == lastQuickId) ?? matches[0]);
        }
        foreach (string? group in new string?[] { null, "Ferramentas", "Pessoas", "Cheats", "Ajustes" })
            filters.Add((Link(groups, group ?? "Tudo", () => { quickFilter = group; lastQuickId = null; Refresh(); }), group));
        Link(groups, "Limpar", () =>
        {
            quickQuery = "";
            quickFilter = lastQuickId = null;
            OpenQuick("Buscar");
        });
        AddVirtualKeyboard(body, value => { quickQuery = value; lastQuickId = null; Refresh(); }, quickQuery);
        body.Children.Add(statusLine);
        body.Children.Add(results);
        Refresh();
    }

    private void ShowRecent(StackPanel body)
    {
        var empty = Label("As fichas e ferramentas que você consultar aparecerão aqui.");
        var links = new StackPanel();
        body.Children.Add(empty);
        body.Children.Add(links);
        int generation = quickGeneration;
        foreach (string id in navigation.Recent)
            if (Destinations.Resolve(id) is { } current)
                Link(links, current.ToString(), () => { if (generation == quickGeneration) OpenDestination(id); });
        empty.Visibility = links.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        clearRecentRows = () => { links.Children.Clear(); empty.Visibility = Visibility.Visible; };
    }
}

internal sealed partial class IntegratedWindow
{
    internal void HideFarmMap() => mapPage.Visibility = Visibility.Collapsed;
}
