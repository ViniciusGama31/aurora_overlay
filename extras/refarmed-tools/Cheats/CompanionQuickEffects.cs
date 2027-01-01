using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Refarmed.Tools.Cheats.IntegratedWindow;
using CheatEffect = Refarmed.Tools.Cheats.Effect;

namespace Refarmed.Tools.Cheats;

// A consulta, o comando e o retorno ao jogo são operações diferentes. Cada botão de efeito guarda
// a sessão em que o estado foi desenhado e o estado final solicitado, nunca uma instrução "inverter".
internal sealed partial class Companion
{
    private sealed record EffectRequest(GameSession Game, long Restore, bool TurnOn);
    private sealed record EffectControl(PanelEntry Entry, Button Switch, FrameworkElement? ActiveRow);
    private readonly List<EffectControl> pageEffects = [];
    private readonly List<EffectControl> footerEffects = [];
    private TextBlock? effectsMessage;
    private Button? stopExact, stopWinter;
    private MineExactUiState? quickExact;
    private GameSession? quickSession;
    private long quickRestore;
    private bool quickReadable;

    private void ClearEffectControls()
    {
        pageEffects.Clear();
        effectsMessage = null;
        stopExact = stopWinter = null;
    }

    /// <summary>Libera a captura quando a intenção original deixa de valer, inclusive no meio do clique.</summary>
    private static void SetEffectRequest(Button button, EffectRequest? request, string caption, string name)
    {
        if (!Equals(button.CommandParameter, request) || !Equals(button.Content, caption))
        {
            if (button.IsMouseCaptured) button.ReleaseMouseCapture();
            button.CommandParameter = request;
            button.Content = caption;
            button.Tag = request?.TurnOn == false;
            AutomationProperties.SetName(button, caption + " · " + name);
            button.ToolTip = caption + " · " + name;
        }
        button.IsEnabled = request != null;
    }

    private Button EffectButton(PanelEntry entry, bool footer = false, FrameworkElement? row = null)
    {
        var control = Button("Indisponível", () => { });
        control.IsEnabled = false;
        control.Click += (_, _) => RunIntegrated(() =>
        {
            if (control.CommandParameter is not EffectRequest request || !QuickSessionValid(request)) return;
            if (request.TurnOn && !quickReadable) return;
            request.Game.SetLiveEffect(entry.Effect, request.TurnOn, request.Restore);
            nextIntegratedRefresh = 0;
            RefreshIntegratedData();
            integrated?.SetStatus(entry.Name + (request.TurnOn ? " · ligado" : " · desligado"));
        });
        (footer ? footerEffects : pageEffects).Add(new(entry, control, row));
        return control;
    }

    private bool QuickSessionValid(EffectRequest request) =>
        game == request.Game && request.Game.Alive && request.Game.ProcessId == integratedPid &&
        request.Game.JourneyRestores == request.Restore && !switching &&
        Native.GetForegroundWindow() == integratedGame;

    /// <summary>O nome sempre consulta a ficha. O interruptor ao lado é o único atalho de execução.</summary>
    private FrameworkElement FavoriteControls(PanelEntry entry, bool footer, bool activeOnly = false)
    {
        var wrapper = new DockPanel();
        if (entry.Effect != CheatEffect.None)
        {
            var toggle = EffectButton(entry, footer, activeOnly ? wrapper : null);
            DockPanel.SetDock(toggle, Dock.Right);
            wrapper.Children.Add(toggle);
        }
        var open = Button(entry.Name, () => OpenIntegratedCheat(entry, integratedTab));
        open.ToolTip = "Abrir ficha · " + entry.Category;
        AutomationProperties.SetName(open, entry.Name);
        if (!footer) homeActions.Add((open, entry));
        wrapper.Children.Add(open);
        return wrapper;
    }

    private void ShowEffects(StackPanel body)
    {
        effectsMessage = Label("Conferindo a partida…");
        body.Children.Add(effectsMessage);
        foreach (var entry in PanelCatalog.Entries.Where(x => x.Effect != CheatEffect.None))
        {
            var row = FavoriteControls(entry, false, true);
            row.Visibility = Visibility.Collapsed;
            body.Children.Add(row);
        }
        stopExact = Link(body, "Mapa exato", () => RunIntegrated(() =>
        {
            if (stopExact?.CommandParameter is not EffectRequest request || !QuickSessionValid(request)) return;
            SetExact(request);
        }));
        stopWinter = Link(body, "Minérios de inverno", () => RunIntegrated(() =>
        {
            if (stopWinter?.CommandParameter is not EffectRequest request || !QuickSessionValid(request)) return;
            request.Game.RequireCurrent(request.Restore);
            if (request.Game.ActiveMine is null) return;
            ExecuteIntegrated(PanelCatalog.Mine, PanelCatalog.Mine.Fields[0], 0);
        }));
        stopExact.Visibility = stopWinter.Visibility = Visibility.Collapsed;
        Link(body, "Ver todos os cheats", () => OpenIntegratedTab("Cheats"));
    }

    private void SetExact(EffectRequest request)
    {
        var target = request.Game;
        target.RequireCurrent(request.Restore);
        var exact = ExactFor(target) ?? throw new InvalidOperationException("Mapa exato indisponível nesta sessão.");
        var state = exact.ReadUi(target);
        if (!state.Stopping && state.Active != request.TurnOn)
        {
            if (request.TurnOn && state.CanEnable && quickReadable) exact.Enable(target);
            else if (!request.TurnOn) exact.Disable();
        }
        nextIntegratedRefresh = 0;
        RefreshIntegratedData();
    }

    /// <summary>Leitura ausente invalida toda ativação. Uma interrupção puramente local continua segura.</summary>
    private void RefreshQuickEffects(GameSession? target)
    {
        if (integrated == null) return;
        quickReadable = target != null;
        if (quickSession != game || quickRestore != game?.JourneyRestores)
        {
            quickExact = null;
            quickSession = game;
            quickRestore = game?.JourneyRestores ?? 0;
        }
        var attached = game is { Alive: true } && game.ProcessId == integratedPid ? game : null;
        var bridge = target == null ? null : ExactFor(target);
        if (target != null) quickExact = bridge?.ReadUi(target);
        var exact = quickExact;
        bool pending = bridge?.PendingEnable == true;
        bool winter = attached?.ActiveMine != null;
        var mask = attached?.Effects ?? CheatEffect.None;
        int count = System.Numerics.BitOperations.PopCount((uint)mask) + (winter ? 1 : 0) +
            (exact?.Active == true && !pending ? 1 : 0);
        integrated.SetEffectCount(count);
        bool canStart = target is { F7Open: false, Recording: false } && profile?.CanTrackStateLoads == true;
        var start = canStart ? new EffectRequest(target!, target!.JourneyRestores, true) : null;
        var stop = attached == null ? null : new EffectRequest(attached, attached.JourneyRestores, false);
        void Update(EffectControl control)
        {
            bool enabled = mask.HasFlag(control.Entry.Effect);
            if (control.ActiveRow is { } row) row.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            var request = enabled ? stop : control.ActiveRow == null ? start : null;
            string caption = enabled ? "Desligar" : request == null ? "Indisponível" : "Ligar";
            SetEffectRequest(control.Switch, request, caption, control.Entry.Name);
        }
        foreach (var control in pageEffects) Update(control);
        if (dual || integrated.Modular) foreach (var control in footerEffects) Update(control);
        bool waiting = pendingLive != null;
        if (effectsMessage != null && stopExact != null && stopWinter != null)
        {
            effectsMessage.Text = target == null ? "Leitura indisponível. Somente efeitos locais podem ser interrompidos." :
                count == 0 ? pending ? "Aguardando confirmação do mapa." : "Nenhum efeito ligado." :
                count == 1 ? "1 efeito ligado" : $"{count} efeitos ligados";
            stopExact.Visibility = exact?.Active == true ? Visibility.Visible : Visibility.Collapsed;
            stopWinter.Visibility = winter ? Visibility.Visible : Visibility.Collapsed;
            bool ready = bridge?.LiveReady == true && !waiting;
            SetEffectRequest(stopWinter, ready && winter ? stop : null,
                waiting ? "Minérios de inverno · aguardando confirmação" : ready ? "Minérios de inverno · restaurar distribuição" :
                "Minérios de inverno · indisponível", "Minérios de inverno");
            SetEffectRequest(stopExact, target != null && exact is { Active: true, Stopping: false } ? stop : null,
                exact?.Stopping == true ? "Mapa exato · desligamento pendente até sair do andar" :
                pending ? "Mapa exato · cancelar pedido" : target == null ? "Mapa exato · indisponível" : "Mapa exato · desligar",
                "Mapa exato");
        }
        if (exactControl != null)
        {
            bool active = exact?.Active == true;
            var intent = waiting || target == null || exact?.Stopping == true ? null :
                active ? stop : exact?.CanEnable == true ? start : null;
            SetEffectRequest(exactControl, intent, exact?.Stopping == true ? "Desligamento pendente até sair do andar" :
                pending ? "Cancelar pedido de mapa exato" : active ? "Desligar mapa exato" :
                "Ativar mapa exato nesta visita", "Mapa exato");
        }
    }
}
