using System.Windows;
using System.Windows.Interop;

namespace Refarmed.Tools.Cheats;

// Coordenação dos dois modos de exibição e recuperação quando a configuração física das telas muda.
internal sealed partial class Companion
{
    private readonly Action<DisplayChoice> saveDisplay = choice => choice.Save();
    private bool dual, closeOnGameFocus, recoveringLayout;
    private DisplayChoice? requestedDisplay;
    private string? pendingNavigation;
    private AuroraDisplay? panelCandidate;
    private long nextDisplayCheck;
    private readonly DashboardContext dashboardContext = new();
    private bool openingContext;
    private string? originalMonitorId;
    private bool movedGame;
    private PanelEntry[]? dashboardEntries;

    /// <summary>Guarda o modo confirmado e sincroniza os seletores da central e do launcher.</summary>
    private void RememberDisplay(DisplayChoice choice)
    {
        displayChoice = choice;
        RefreshDisplayPicker();
        RunIntegrated(() => saveDisplay(choice));
    }

    /// <summary>
    /// Decide entre aplicar a preferência local, aguardar o foco da partida ou iniciar a troca de tela.
    /// </summary>
    private void ChangeDisplay(DisplayChoice choice)
    {
        if (switching || shuttingDown) return;
        if (integratedGame == 0)
        {
            RememberDisplay(choice);
            return;
        }
        if (Native.GetForegroundWindow() != integratedGame)
        {
            // O launcher pode ter o foco. O laço de atualização só executará o pedido ao voltar ao jogo.
            requestedDisplay = choice;
            status.Text = "Volte ao jogo para aplicar a exibição escolhida.";
            return;
        }
        SwitchDisplayAsync(choice);
    }

    /// <summary>Alterna o modo ativo, conservando o último par de monitores escolhido.</summary>
    private void ToggleDisplay() => ChangeDisplay(displayChoice with { Dual = !dual });

    /// <summary>
    /// Serializa trocas de exibição e tenta restaurar a configuração anterior se o encaixe falhar.
    /// </summary>
    private async void SwitchDisplayAsync(DisplayChoice choice)
    {
        if (switching || integratedGame == 0 || shuttingDown) return;
        requestedDisplay = null;
        bool recovering = recoveringLayout;
        recoveringLayout = false;
        // Na recuperação, mesmo uma preferência idêntica pode exigir reposicionar as janelas.
        if (!recovering && dual == choice.Dual && (!dual || choice == displayChoice))
        {
            RememberDisplay(choice);
            return;
        }
        switching = true;
        var previous = displayChoice;
        bool wasDual = dual, wasExpanded = expanded;
        try
        {
            if (choice.Dual)
            {
                var screens = AuroraDisplays.All();
                var selected = AuroraDisplays.Resolve(screens, choice, AuroraDisplays.ForWindow(integratedGame, screens));
                if (selected.Panel == null || selected.Game == null)
                    throw new InvalidOperationException("Escolha duas telas disponíveis e distintas no launcher do Aurora.");
                choice = await DockDashboard(choice);
            }
            else
            {
                integrated?.Hide();
                await DockIntegrated();
                pendingNavigation = null;
            }
            RememberDisplay(choice);
            if (dual) PositionDashboard(true);
        }
        catch (Exception ex) when (Expected(ex))
        {
            // Sem foco, a recuperação fica pendente até o jogo aceitar novamente os comandos de janela.
            if (!recovering && Native.IsWindow(integratedGame) && Native.GetForegroundWindow() != integratedGame)
            {
                recoveringLayout = true;
                requestedDisplay = previous;
            }
            try
            {
                if (!recovering && Native.IsWindow(integratedGame) && Native.GetForegroundWindow() == integratedGame)
                {
                    if (wasDual)
                    {
                        await DockDashboard(previous);
                        PositionDashboard(true);
                    }
                    else if (!wasExpanded && (dual || integrated?.IsVisible != true))
                        await DockIntegrated();
                }
            }
            catch (Exception rollback) when (Expected(rollback))
            {
                integrated?.Hide();
                status.Text = rollback.Message;
            }
            integrated?.SetStatus(ex.Message);
            status.Text = ex.Message;
        }
        finally { switching = false; }
    }

    /// <summary>
    /// Reaproveita a mesma janela do Aurora nos dois modos e instala o observador de monitores uma única vez.
    /// </summary>
    private void EnsureShell(bool dashboard)
    {
        bool first = integrated == null;
        bool changedMode = dual != dashboard;
        if (integrated == null)
        {
            integrated = new IntegratedWindow(OpenIntegratedTab, ToggleIntegrated, LeaveIntegrated)
            {
                QuickNavigate = OpenQuick, TogglePin = PinTool, OpenPerson = OpenPerson, SwitchDisplay = ToggleDisplay
            };
            integrated.SourceInitialized += (_, _) =>
                HwndSource.FromHwnd(integrated.Handle)?.AddHook(DisplayMessage);
        }
        dual = dashboard;
        expanded = false;
        if (first) dashboardContext.Reset();
        panelCandidate = null;
        nextDisplayCheck = 0;
        lastWorkArea = null;
        integrated.SetDashboard(dashboard);
        integrated.DashboardSuggestion("", null);
        SetVillagerHudSelection();
        integrated.SetAspect(ReadGameAspect());
        integratedClock24 = ReadGameClock24();
        ApplyAppearance(first, changedMode);
        if (!first) FitToolMaps();
        nextIntegratedRefresh = 0;
    }

    /// <summary>Escolhe a primeira ferramenta exibida após o encaixe das janelas.</summary>
    private void OpenInitialPage()
    {
        openingContext = true;
        try { OpenIntegratedTab(integratedTab); }
        finally { openingContext = false; }
    }

    /// <summary>
    /// Oculta o dashboard durante a mudança de geometria para que o Windows não o reposicione sobre a
    /// partida.
    /// </summary>
    private nint DisplayMessage(nint hwnd, int msg, nint wp, nint lp, ref bool handled)
    {
        // WM_DISPLAYCHANGE indica troca de resolução ou monitor. WM_SETTINGCHANGE com
        // SPI_SETWORKAREA também ocorre ao mudar a área reservada à barra de tarefas.
        if (dual && (msg == 0x007e || msg == 0x001a && wp == 0x002f))
        {
            panelCandidate = null;
            nextDisplayCheck = 0;
            integrated?.Hide();
        }
        return 0;
    }

    /// <summary>
    /// Resolve os destinos e mantém o jogo em tela cheia mesmo se o painel precisar aguardar reconexão.
    /// </summary>
    private async Task<DisplayChoice> DockDashboard(DisplayChoice choice)
    {
        var screens = AuroraDisplays.All();
        var current = AuroraDisplays.ForWindow(integratedGame, screens);
        var (destination, panelScreen) = AuroraDisplays.Resolve(screens, choice, current);
        if (current is null)
            throw new InvalidOperationException("Não foi possível identificar o monitor do jogo.");
        // Se a tela preferida sumiu antes da abertura, mantenha a partida na tela atual.
        // Preserve o identificador salvo para a próxima tentativa de conexão.
        integrated?.Hide();
        if (!dual && !expanded && integrated is not null && windowedStyle != 0 && !Native.IsFullscreenRect(integratedGame))
            RestoreWindowed();
        await FullscreenOn(destination ?? current);
        EnsureShell(true);
        _ = new WindowInteropHelper(integrated!).EnsureHandle();
        status.Text = panelScreen == null ? "Monitor do Aurora indisponível. O jogo continua em tela cheia."
            : "Dois monitores · painel no monitor escolhido.";
        return choice with { GameId = destination?.Id ?? choice.GameId, PanelId = panelScreen?.Id ?? choice.PanelId };
    }

    /// <summary>Posiciona o jogo na tela escolhida antes de solicitar a tela cheia ao próprio ReFarmed.</summary>
    private async Task FullscreenOn(AuroraDisplay destination)
    {
        bool onTarget = Native.TryGetMonitorBounds(integratedGame, out var initial) && initial.Equals(destination.Bounds);
        if (Native.IsFullscreenRect(integratedGame))
        {
            if (onTarget) return;
            if (!Native.SendF11(integratedGame) || !await WaitWindowMode(false))
                throw new InvalidOperationException("O jogo não confirmou o modo janela para trocar de monitor.");
        }
        if (Native.GetForegroundWindow() != integratedGame)
            throw new InvalidOperationException("Retorne ao jogo e tente novamente.");
        windowedStyle = Native.WindowStyle(integratedGame);
        Native.GetWindowRect(integratedGame, out windowedBounds);
        if (!onTarget)
        {
            var work = destination.Work;
            int w = Math.Min(work.Right - work.Left, windowedBounds.Right - windowedBounds.Left);
            int h = Math.Min(work.Bottom - work.Top, windowedBounds.Bottom - windowedBounds.Top);
            if (!Native.SetWindowPos(integratedGame, 0, work.Left, work.Top, w, h, 0x0014))
                throw new InvalidOperationException("Não foi possível mover o jogo para a tela escolhida.");
            movedGame = true;
            await Task.Delay(100);
        }
        // A entrega do F11 não comprova a mudança. Confirme também o foco e o monitor de destino.
        if (!Native.SendF11(integratedGame) || !await WaitWindowMode(true) ||
            Native.GetForegroundWindow() != integratedGame || !Native.TryGetMonitorBounds(integratedGame, out var monitor) || !monitor.Equals(destination.Bounds))
            throw new InvalidOperationException("O jogo não confirmou a tela cheia no monitor escolhido. Confira a exibição no launcher.");
    }

    /// <summary>Reavalia os destinos do dashboard e encaminha o painel ao monitor disponível.</summary>
    private void PositionDashboard(bool initial = false)
    {
        if (!dual || integrated == null) return;
        if (Native.GetForegroundWindow() != integratedGame || Native.IsIconic(integratedGame))
        {
            if (integrated.IsVisible) integrated.Hide();
            nextDisplayCheck = 0;
            return;
        }
        var now = Environment.TickCount64;
        if (!initial && now < nextDisplayCheck) return;
        var screens = AuroraDisplays.All();
        var current = AuroraDisplays.ForWindow(integratedGame, screens);
        var (gameScreen, panelScreen) = AuroraDisplays.Resolve(screens, displayChoice, current);
        if (current == null || current != gameScreen || !Native.IsFullscreenRect(integratedGame))
            panelScreen = null;
        PositionPanelScreen(panelScreen, initial, now);
    }

    /// <summary>
    /// Reposiciona o painel na área útil e executa o último pedido de navegação guardado durante a ausência
    /// da tela.
    /// </summary>
    private void PositionPanelScreen(AuroraDisplay? screen, bool initial, long now)
    {
        if (!dual || integrated == null) return;
        nextDisplayCheck = now + 900;
        // Após a conexão, aguarde uma segunda leitura da mesma geometria. No primeiro encaixe
        // a seleção foi resolvida imediatamente antes da chamada e o painel pode abrir direto.
        if (screen == null || !initial && screen != panelCandidate)
        {
            integrated.Hide();
            panelCandidate = screen;
            nextDisplayCheck = now + 400;
            status.Text = screen is null ? "Dashboard oculto. Confira o monitor escolhido e a tela cheia do jogo."
                : "Verificando a área útil da tela do Aurora…";
            return;
        }
        panelCandidate = screen;
        var r = screen.Work;
        bool reveal = !integrated.IsVisible;
        bool Fit() => Native.SetWindowPos(integrated.Handle, integratedGame, r.Left, r.Top,
            r.Right - r.Left, r.Bottom - r.Top, 0x0010);
        if (reveal || !Native.GetWindowRect(integrated.Handle, out var actual) || !actual.Equals(r))
        {
            if (!Fit()) { integrated.Hide(); return; }
            if (reveal) integrated.Show();
            integrated.UpdateLayout();
            // O WPF pode recalcular o tamanho ao exibir a janela em uma tela com outro DPI.
            if (!Native.GetWindowRect(integrated.Handle, out actual) || !actual.Equals(r))
            {
                if (!Fit() || !Native.GetWindowRect(integrated.Handle, out actual) || !actual.Equals(r))
                {
                    integrated.Hide();
                    status.Text = "Confira a área útil da tela do Aurora.";
                    return;
                }
            }
            status.Text = "Dois monitores · " + screen.Label;
            nextIntegratedRefresh = 0;
        }
        if (pendingNavigation is { } tab)
        {
            pendingNavigation = null;
            OpenIntegratedTab(tab);
        }
    }
}
