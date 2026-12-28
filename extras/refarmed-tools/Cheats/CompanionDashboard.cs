using System.Windows.Input;
using CheatEffect = Refarmed.Tools.Cheats.Effect;

namespace Refarmed.Tools.Cheats;

// Acompanhamento do dashboard entre trocas de aba, mudanças de área e restaurações da partida.
internal sealed partial class Companion
{
    private string villagersQuery = "";
    private readonly Dictionary<GuideSection, string> guideQueries = [];
    private readonly Dictionary<GuideSection, GuideSection> guideSections = [];
    private readonly Dictionary<GuideSection, string> guideTitles = [];
    // O mesmo campo pode aparecer em comandos diferentes. A chave combina o comando e o endereço.
    private readonly Dictionary<(string, int), uint> fieldDrafts = [];
    private readonly Dictionary<string, int> selectedFields = [];
    private long? draftRestore;
    private bool dashboardManualSearch;
    private bool dashboardCanUpdate;

    /// <summary>Descarta filtros, seleções e edições pendentes ao encerrar o contexto do painel.</summary>
    private void ResetDashboardDrafts()
    {
        dashboardEntries = null;
        draftRestore = null;
        fieldDrafts.Clear();
        selectedFields.Clear();
        guideQueries.Clear();
        guideSections.Clear();
        guideTitles.Clear();
        villagersQuery = integratedCheatQuery = "";
        integratedCheatCategory = null;
        pinnedOnly = false;
        lastCatalogId = null;
        dashboardManualSearch = dashboardCanUpdate = false;
    }

    /// <summary>
    /// Invalida a prévia e os valores em edição ao voltar ao título ou restaurar um estado anterior.
    /// </summary>
    private void ObserveDraftSession(GameSession target)
    {
        bool title = target.JourneyAtTitle;
        if (draftRestore.HasValue && (title || draftRestore.Value != target.JourneyRestores))
        {
            fieldDrafts.Clear();
            selectedFields.Clear();
            batchPreview = null;
            dashboardContext.Reset();
            if (integratedEntry != null)
            {
                integratedTab = "Cheats";
                ShowIntegratedCheats(PrepareIntegratedPage("Cheats"));
                integrated?.SetStatus("A partida mudou. Confira os valores antes de aplicar.");
            }
        }
        draftRestore = title ? null : target.JourneyRestores;
    }

    /// <summary>Dá prioridade à escolha do usuário sobre qualquer sugestão aberta automaticamente.</summary>
    private void ManualNavigation()
    {
        if (openingContext) return;
        dashboardContext.Manual();
        integrated?.DashboardSuggestion("", null);
    }

    /// <summary>
    /// Evita trocar a aba durante um clique, consulta ou edição. A sugestão pode ser aceita mais tarde.
    /// </summary>
    private void UpdateDashboardContext()
    {
        if (!dual || integrated?.IsVisible != true || switching) return;
        // Considere também o intervalo entre pressionar e soltar o mouse. Trocar a árvore visual
        // nesse intervalo pode cancelar o clique ou direcioná-lo para outro controle.
        bool occupied = integrated.MapOpen || pendingLive != null || integratedEntry != null || dashboardManualSearch ||
            Mouse.Captured != null || Mouse.LeftButton == MouseButtonState.Pressed ||
            integratedTab is "Ajustes" or "Guia" or "Presentes" or "Cheats" ||
            integratedTab == "Jornada" && journeyView is not ("Hoje" or "Rotina" or "Jornadas") ||
            integratedTab == "Aldeões" && villagersQuery.Length > 0;
        var decision = dashboardContext.Update(dashboardCanUpdate ? game : null, integratedTab, occupied);
        integrated.DashboardSuggestion(decision.Suggestion, decision.Suggestion.Length == 0 ? null : () =>
        {
            if (dashboardContext.Accept() is { } tab)
                OpenContextPage(tab);
        });
        if (decision.OpenTab != null)
            OpenContextPage(decision.OpenTab);
    }

    /// <summary>
    /// Abre uma sugestão sem registrá-la como navegação manual. No abrigo, prioriza a rotina dos animais.
    /// </summary>
    private void OpenContextPage(string tab)
    {
        openingContext = true;
        try
        {
            integrated?.DashboardSuggestion("", null);
            if (tab == "Jornada" && dashboardContext.AnimalCare && journal != null)
                JourneyPage("Rotina");
            else
                OpenIntegratedTab(tab);
        }
        finally { openingContext = false; }
    }

    /// <summary>
    /// Sincroniza status, tarefas e favoritos com a leitura atual ou com a indicação de indisponibilidade.
    /// </summary>
    private void RefreshDashboard(GameSession? target, string? unavailable = null)
    {
        if (!dual || integrated == null) return;
        dashboardCanUpdate = target != null;
        if (target is null)
            integrated.DashboardStatus(unavailable ?? "Aguardando uma partida compatível");
        else
        {
            uint minute = target.Read(Catalog.Time, 2);
            string date = $"{target.Read(Catalog.Day, 2) + 1} de {JourneyBook.SeasonName((int)target.Read(Catalog.Season, 2))} · Ano {target.Read(Catalog.Year, 2) + 1}";
            integrated.DashboardStatus($"{date} · {PanelCatalog.FormatTime(minute, integratedClock24)}\n" +
                $"{target.Read(Catalog.Money, 4):N0} G   ·   Energia {target.Read(Catalog.Stamina, 2)}   ·   Fadiga {target.Read(Catalog.Fatigue, 2)}");
        }

        if (journal is { } history && snapshot is not null && target != null)
        {
            var next = plan.Next(history);
            int done = plan.Tasks.Count(t => t.Automatic || history.IsDone(t.Key));
            // As tarefas de rotina dispensadas deixam de contar para o total exibido no dia.
            int count = plan.Tasks.Count(t => !t.Routine || history.IsDone(t.Key) || !history.Skipped.Contains(t.Key));
            var day = history.Date;
            integrated.DashboardJourney(next?.Title ?? (done == count ? "Tarefas concluídas" : "Conferir agenda e pendências"),
                writeError.Length > 0 ? writeError : $"{history.Route} · {done}/{count} tarefas · {history.Peaks.Count}/5 recordes",
                next == null ? null : () =>
                {
                    // O clique pode chegar depois de uma releitura. Confirme a mesma jornada, data e tarefa.
                    if (history == journal && history.Date == day && plan.Next(history)?.Key == next.Key)
                    {
                        ToggleDaily(history, next);
                        nextIntegratedRefresh = 0;
                    }
                });
        }
        else
            integrated.DashboardJourney(journal == null ? "Escolha uma Jornada" : "Aguardando leitura da partida",
                journal == null ? "Abra Detalhes para escolher seu histórico." : readingError, null);

        dashboardEntries ??= preferences.Load().Select(id => PanelCatalog.Entries.FirstOrDefault(e => e.Id == id))
            .OfType<PanelEntry>().ToArray();
        var favorites = new List<(string, bool, bool, Action)>();
        foreach (var entry in dashboardEntries)
        {
            bool effect = entry.Effect != CheatEffect.None;
            bool active = effect && game?.Effects.HasFlag(entry.Effect) == true;
            // O usuário precisa conseguir desligar um efeito ativo mesmo sem uma nova leitura válida.
            bool enabled = !effect || active || target is { F7Open: false, Recording: false } && profile?.CanTrackStateLoads == true;
            favorites.Add((entry.Name, active, enabled, () => RunIntegrated(() =>
            {
                if (!dual || switching || Native.GetForegroundWindow() != integratedGame) return;
                if (effect)
                {
                    ExecuteIntegrated(entry, null, 0);
                    nextIntegratedRefresh = 0;
                }
                else OpenIntegratedCheat(entry, integratedTab == "Jornada" ? "Voltar à Jornada" : integratedTab);
            })));
        }
        integrated.DashboardFavorites(favorites);
    }
}
