using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using static Refarmed.Tools.Cheats.IntegratedWindow;
using CheatEffect = Refarmed.Tools.Cheats.Effect;

namespace Refarmed.Tools.Cheats;

// Integração da janela SDL ao painel WPF e coordenação das alterações solicitadas durante a partida.
internal sealed partial class Companion
{
    private IntegratedWindow? integrated;
    private nint integratedGame;
    private int integratedPid;
    // Os valores originais servem para sair do Aurora. A geometria em modo janela é capturada
    // depois de sair da tela cheia e pode mudar durante a troca de monitor.
    private nint originalStyle, windowedStyle;
    private Native.Rect originalBounds, windowedBounds;
    private bool originalFullscreen, expanded, switching, requestIntegrated;
    private bool integratedClock24;
    private Native.Rect? lastWorkArea;
    private string integratedTab = "Início";
    private long nextIntegratedRefresh;
    // Uma resposta só pertence a este envio quando a ponte, a sessão e a revisão ainda coincidem.
    private (MineExactSession Session, GameSession Game, long Restore, uint Revision, Action? Confirm, string Label)? pendingLive;
    private readonly List<LiveBinding> liveBindings = new();
    private Dictionary<Native.Shortcut, Native.KeyChord> combinedBindings = new();
    private readonly Dictionary<Native.Shortcut, LiveBinding> bindingActions = new();
    /// <summary>Arquivo de atalhos associados a valores, separado das teclas de navegação do painel.</summary>
    private static string LivePreferences => Path.Combine(Refarmed.Tools.Desktop.DesktopUi.Storage, "live-shortcuts.json");
    /// <summary>
    /// Associa uma combinação de teclas à ficha, ao campo de destino e ao valor configurado pelo usuário.
    /// </summary>
    private sealed record LiveBinding(string Entry, int Address, uint Value, Native.KeyChord Chord);
    private const string ExactAction = "exact-mine";

    /// <summary>
    /// Carrega os atalhos persistidos e traduz as referências salvas para os campos da versão atual.
    /// </summary>
    private void LoadLiveBindings()
    {
        try
        {
            if (File.Exists(LivePreferences))
                liveBindings.AddRange((JsonSerializer.Deserialize<LiveBinding[]>(File.ReadAllText(LivePreferences)) ?? [])
                    .Where(binding => binding is { Chord.Valid: true } && !string.IsNullOrWhiteSpace(binding.Entry))
                    .Select(binding => binding with { Address = PanelCatalog.ResolveBindingAddress(binding.Entry, binding.Address) }));
        }
        catch (Exception error) when (Expected(error)) { status.Text = error.Message; }
        RebuildBindings();
    }

    /// <summary>Reconstrói o vínculo entre as combinações de teclas e os comandos rápidos disponíveis.</summary>
    private void RebuildBindings()
    {
        // Reserve primeiro os atalhos de navegação. Ao carregar preferências antigas, ignore combinações duplicadas.
        combinedBindings = new(shortcuts);
        bindingActions.Clear();
        for (int index = 0; index < liveBindings.Count; index++)
        {
            LiveBinding binding = liveBindings[index];
            if (!binding.Chord.Valid || combinedBindings.Values.Contains(binding.Chord))
                continue;
            // Os códigos a partir de 1000 só valem nesta tabela. No arquivo, a identidade é a ficha com o endereço.
            var action = (Native.Shortcut)(1000 + index);
            bindingActions[action] = binding;
            combinedBindings[action] = binding.Chord;
        }
    }

    /// <summary>Verifica conflitos antes de substituir ou remover o vínculo de uma posição específica.</summary>
    private void SaveBinding(string entry, int address, uint value, Native.KeyChord? chord)
    {
        if (chord is not null && (!chord.Valid || chord.Modifiers == Native.ShortcutModifiers.None ||
            shortcuts.Values.Contains(chord) || liveBindings.Any(x => (x.Entry != entry || x.Address != address) && x.Chord == chord) ||
            IsGameChord(chord)))
            throw new InvalidOperationException("Esta combinação conflita com o jogo ou outro atalho.");
        var updated = liveBindings.Where(x => x.Entry != entry || x.Address != address).ToList();
        if (chord is not null)
            updated.Add(new(entry, address, value, chord));
        Directory.CreateDirectory(Path.GetDirectoryName(LivePreferences)!);
        string temporary = LivePreferences + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(updated));
            File.Move(temporary, LivePreferences, overwrite: true);
        }
        finally { File.Delete(temporary); }
        // Substitua o mapa de teclas ativo apenas depois da gravação bem-sucedida das preferências.
        liveBindings.Clear();
        liveBindings.AddRange(updated);
        RebuildBindings();
    }

    /// <summary>Reserva combinações que pertencem ao jogo e não podem acionar uma edição por engano.</summary>
    private bool IsGameChord(Native.KeyChord chord)
    {
        // O interceptador consome a tecla final, mas os modificadores chegam ao SDL.
        // Verifique se o jogador já os associou aos comandos do ReFarmed.
        string ini = Path.Combine(port, "hmbtn.ini");
        if (!File.Exists(ini))
            return false;
        var modifiers = chord.Modifiers;
        foreach (string line in File.ReadLines(ini))
        {
            string[] parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !parts[0].StartsWith("key_", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (string key in parts[1].ToLowerInvariant().Replace(" ", "").Split(','))
            if (key is "leftctrl" or "leftcontrol" && modifiers.HasFlag(Native.ShortcutModifiers.LeftControl) ||
                key is "rightctrl" or "rightcontrol" && modifiers.HasFlag(Native.ShortcutModifiers.RightControl) ||
                key is "leftshift" && modifiers.HasFlag(Native.ShortcutModifiers.Shift) ||
                key is "leftalt" or "rightalt" && modifiers.HasFlag(Native.ShortcutModifiers.Alt))
                return true;
        }
        return false;
    }

    /// <summary>Exige que a janela em foco pertença ao executável selecionado pelo usuário.</summary>
    private bool MatchInstallation(nint window, out int pid)
    {
        pid = 0;
        if (!Native.IsWindow(window) || Native.GetWindowThreadProcessId(window, out uint id) == 0)
            return false;
        try
        {
            using var candidate = Process.GetProcessById((int)id);
            if (candidate.MainWindowHandle != window ||
                Native.FindModule(id, Path.GetFullPath(Executable)).Address == 0)
                return false;
            pid = (int)id;
            return true;
        }
        catch (Exception error) when (Expected(error)) { return false; }
    }

    /// <summary>Solicita o encaixe agora ou assim que o jogo correto estiver em primeiro plano.</summary>
    private void RequestIntegrated()
    {
        requestIntegrated = true;
        status.Text = "Coloque o jogo em foco para conectar o Aurora.";
        if (Native.LooksLikeGameWindow(Native.GetForegroundWindow()))
            ProcessIntegrated();
    }

    /// <summary>
    /// Coordena anexação, troca de modo e atualização da moldura sem sobrepor transições assíncronas.
    /// </summary>
    private async void ProcessIntegrated()
    {
        if (switching || shuttingDown)
            return;
        if (integratedGame != 0 && !Native.IsWindow(integratedGame))
        {
            CloseIntegratedWindow();
            return;
        }
        nint foreground = Native.GetForegroundWindow();
        if (requestIntegrated && integratedGame == 0 && Native.LooksLikeGameWindow(foreground) &&
            MatchInstallation(foreground, out int pid))
        {
            requestIntegrated = false;
            switching = true;
            try
            {
                integratedGame = foreground;
                integratedPid = pid;
                // Capture a configuração inicial antes de qualquer F11 ou remoção de borda, inclusive para desfazer falhas.
                originalStyle = Native.WindowStyle(foreground);
                Native.GetWindowRect(foreground, out originalBounds);
                originalFullscreen = Native.IsFullscreenRect(foreground);
                originalMonitorId = AuroraDisplays.ForWindow(foreground, AuroraDisplays.All())?.Id;
                if (displayChoice.Dual)
                {
                    var attached = await DockDashboard(displayChoice);
                    if (attached != displayChoice) RememberDisplay(attached);
                    PositionDashboard(true);
                }
                else await DockIntegrated();
            }
            catch (Exception error) when (Expected(error))
            {
                status.Text = error.Message;
                await UndoFailedAttachment();
            }
            finally { switching = false; }
        }
        if (integratedGame == 0 || switching)
            return;
        // Acompanhe respostas e histórico mesmo com a moldura oculta. O limite de atualização
        // de 200 ms abaixo se aplica à interface e não bloqueia o recebimento de confirmações.
        RunIntegrated(PollLive);
        JourneyTick();
        if (closeOnGameFocus && Native.GetForegroundWindow() == integratedGame)
        {
            LeaveIntegrated();
            return;
        }
        if (requestedDisplay is { } request && Native.GetForegroundWindow() == integratedGame)
        {
            SwitchDisplayAsync(request);
            return;
        }
        if (dual)
        {
            RunIntegrated(() => PositionDashboard());
            if (integrated?.IsVisible == true && Environment.TickCount64 >= nextIntegratedRefresh)
            {
                nextIntegratedRefresh = Environment.TickCount64 + 200;
                RunIntegrated(RefreshIntegratedData);
                RunIntegrated(UpdateDashboardContext);
            }
            return;
        }
        if (expanded)
            return;
        // O jogador também pode acionar o F11 diretamente pelo port. Evite reposicionar essa tela cheia.
        if (Native.IsFullscreenRect(integratedGame))
        {
            expanded = true;
            integrated?.Hide();
            return;
        }
        if (foreground != integratedGame || Native.IsIconic(integratedGame))
        {
            integrated?.Hide();
            return;
        }
        if (integrated is null)
            return;
        if (!integrated.IsVisible)
        {
            integrated.Show();
            lastWorkArea = null;
        }
        RunIntegrated(PositionIntegrated);
        if (Environment.TickCount64 < nextIntegratedRefresh)
            return;
        nextIntegratedRefresh = Environment.TickCount64 + 200;
        RunIntegrated(RefreshIntegratedData);
        RunIntegrated(UpdateDashboardContext);
    }

    /// <summary>Aguarda o modo janela antes de encaixar o jogo no espaço central do painel integrado.</summary>
    private async Task DockIntegrated()
    {
        if (Native.IsFullscreenRect(integratedGame))
        {
            if (!Native.SendF11(integratedGame) || !await WaitWindowMode(false))
                throw new InvalidOperationException("O ReFarmed não confirmou o modo janela. Pressione F11 no jogo e tente novamente.");
        }
        if (Native.GetForegroundWindow() != integratedGame)
            throw new InvalidOperationException("Retorne ao jogo para encaixar a janela.");
        windowedStyle = Native.WindowStyle(integratedGame);
        Native.GetWindowRect(integratedGame, out windowedBounds);
        // A janela SDL permanece independente. Remova a moldura nativa apenas em modo janela.
        Native.ChangeWindowStyle(integratedGame, windowedStyle & ~(nint)0x00CF0000);
        EnsureShell(false);
        integrated!.Show();
        PositionIntegrated();
        status.Text = "Janela integrada conectada.";
    }

    /// <summary>Lê a proporção configurada no port, com retorno a 4:3 quando o valor não é válido.</summary>
    private double ReadGameAspect()
    {
        string file = Path.Combine(port, "hmbtn.ini");
        if (!File.Exists(file))
            return 4d / 3;
        foreach (string line in File.ReadLines(file))
        {
            string[] parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !parts[0].Equals("widescreen", StringComparison.OrdinalIgnoreCase))
                continue;
            string[] ratio = parts[1].Split(':');
            if (ratio.Length == 2 && int.TryParse(ratio[0], out int a) && int.TryParse(ratio[1], out int b) && b > 0)
                return (double)a / b;
        }
        return 4d / 3;
    }

    /// <summary>Alinha o seletor ao relógio do port, incluindo a apresentação japonesa em 24 horas.</summary>
    private bool ReadGameClock24()
    {
        string file = Path.Combine(port, "hmbtn.ini");
        if (!File.Exists(file))
            return false;
        bool clock24 = false, japanese = false;
        foreach (string line in File.ReadLines(file))
        {
            string[] parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2)
                continue;
            if (parts[0].Equals("clock24", StringComparison.OrdinalIgnoreCase))
                clock24 = int.TryParse(parts[1], out int value) && value != 0;
            if (parts[0].Equals("game_lang", StringComparison.OrdinalIgnoreCase))
                japanese = parts[1].Equals("ja", StringComparison.OrdinalIgnoreCase);
        }
        return clock24 || japanese;
    }

    /// <summary>
    /// Usa a área útil do monitor e a geometria calculada pelo WPF para alinhar a janela real do jogo.
    /// </summary>
    private void PositionIntegrated()
    {
        if (integrated is null || !Native.TryGetMonitorWorkArea(integratedGame, out var workArea))
            return;
        int width = workArea.Right - workArea.Left, height = workArea.Bottom - workArea.Top;
        // Posicione a moldura logo atrás da partida na ordem das janelas, sem mantê-las sobre outros aplicativos.
        if (lastWorkArea is not { } previous || previous.Left != workArea.Left || previous.Top != workArea.Top ||
            previous.Right != workArea.Right || previous.Bottom != workArea.Bottom)
        {
            if (!Native.SetWindowPos(integrated.Handle, integratedGame, workArea.Left, workArea.Top, width, height, 0x0010))
                return;
            // Conclua a medição do WPF antes de converter a área de jogo em pixels físicos.
            integrated.UpdateLayout();
            lastWorkArea = workArea;
        }
        if (integrated.TargetRect() is { } rect &&
            Native.GetWindowRect(integratedGame, out var existing) &&
            (existing.Left != rect.Left || existing.Right != rect.Right || existing.Top != rect.Top || existing.Bottom != rect.Bottom))
            _ = Native.SetWindowPos(integratedGame, 0, rect.Left, rect.Top,
                rect.Right - rect.Left, rect.Bottom - rect.Top, 0x0014);
    }

    /// <summary>
    /// Espera que o próprio jogo conclua a troca de modo antes de medir ou reposicionar a janela.
    /// </summary>
    private async Task<bool> WaitWindowMode(bool fullscreen)
    {
        for (int i = 0; i < 25 && Native.IsWindow(integratedGame); i++)
        {
            if (Native.IsFullscreenRect(integratedGame) == fullscreen)
                return true;
            await Task.Delay(45);
        }
        return false;
    }

    /// <summary>Restitui a moldura da janela do jogo quando ela deixa o espaço reservado pelo Aurora.</summary>
    private void RestoreWindowed()
    {
        Native.ChangeWindowStyle(integratedGame, windowedStyle);
        _ = Native.SetWindowPos(integratedGame, 0, windowedBounds.Left, windowedBounds.Top,
            windowedBounds.Right - windowedBounds.Left, windowedBounds.Bottom - windowedBounds.Top, 0x0014);
    }

    /// <summary>
    /// Alterna a área integrada e a tela cheia. A disposição em dois monitores tem fluxo próprio.
    /// </summary>
    private async void ToggleIntegrated()
    {
        if (integratedGame == 0)
        {
            RequestIntegrated();
            return;
        }
        if (dual || switching || Native.GetForegroundWindow() != integratedGame)
            return;
        switching = true;
        try
        {
            if (expanded)
            {
                await DockIntegrated();
                if (pendingNavigation is { } tab)
                {
                    pendingNavigation = null;
                    OpenIntegratedTab(tab);
                }
            }
            else
            {
                integrated?.Hide();
                RestoreWindowed();
                if (!Native.SendF11(integratedGame) || !await WaitWindowMode(true))
                    throw new InvalidOperationException("O jogo não confirmou a expansão.");
                expanded = true;
            }
        }
        catch (Exception error) when (Expected(error))
        {
            status.Text = error.Message;
            await UndoFailedAttachment();
        }
        finally { switching = false; }
    }

    /// <summary>
    /// Desfaz uma integração incompleta e libera a janela auxiliar mesmo se a restauração falhar.
    /// </summary>
    private async Task UndoFailedAttachment()
    {
        try { await RestoreIntegrated(); }
        catch (Exception ex) when (Expected(ex)) { status.Text = ex.Message; }
        finally { CloseIntegratedWindow(); }
    }

    /// <summary>
    /// Recupera monitor, estilo e modo de exibição anteriores quando a janela original ainda existe.
    /// </summary>
    private async Task RestoreIntegrated()
    {
        if (!Native.IsWindow(integratedGame))
            return;
        integrated?.Hide();
        // A saída em tela cheia depende do monitor original ainda estar conectado e do jogo estar em foco.
        if (movedGame && originalFullscreen && Native.GetForegroundWindow() == integratedGame &&
            AuroraDisplays.All().FirstOrDefault(d => d.Id == originalMonitorId) is { } original)
        {
            await FullscreenOn(original);
            return;
        }
        if (windowedStyle == 0) return;
        bool fullscreen = Native.IsFullscreenRect(integratedGame);
        if (fullscreen && !originalFullscreen && Native.GetForegroundWindow() == integratedGame)
        {
            _ = Native.SendF11(integratedGame);
            await WaitWindowMode(false);
        }
        if (!Native.IsFullscreenRect(integratedGame))
        {
            RestoreWindowed();
            if (originalFullscreen && Native.GetForegroundWindow() == integratedGame)
            {
                _ = Native.SendF11(integratedGame);
                await WaitWindowMode(true);
            }
            else if (!originalFullscreen)
            {
                Native.ChangeWindowStyle(integratedGame, originalStyle);
                _ = Native.SetWindowPos(integratedGame, 0, originalBounds.Left, originalBounds.Top,
                    originalBounds.Right - originalBounds.Left, originalBounds.Bottom - originalBounds.Top, 0x0014);
            }
        }
    }

    /// <summary>Solicita o retorno da janela do port e encerra os efeitos ao dispensar o painel.</summary>
    private async void LeaveIntegrated()
    {
        if (switching)
            return;
        // O F11 precisa do jogo em primeiro plano. Um segundo pedido permite sair sem forçar essa transição.
        if (!closeOnGameFocus && Native.IsWindow(integratedGame) && Native.GetForegroundWindow() != integratedGame &&
            (originalFullscreen != Native.IsFullscreenRect(integratedGame) || originalFullscreen && movedGame))
        {
            closeOnGameFocus = true;
            status.Text = "Volte ao jogo para restaurar a janela e sair ou feche novamente para sair sem alternar a tela cheia.";
            return;
        }
        switching = true;
        try
        {
            await Task.Yield(); // WPF must finish its Closing event before invoking Close again.
            try { await RestoreIntegrated(); }
            catch (Exception ex) when (Expected(ex)) { status.Text = ex.Message; }
            if (game is not null)
                game.Effects = CheatEffect.None;
            exactMine?.Disable();
            CloseIntegratedWindow();
            Close();
        }
        finally { switching = false; }
    }

    /// <summary>Desmonta as referências à janela integrada sem fechar o processo do jogo.</summary>
    private void CloseIntegratedWindow()
    {
        DisconnectJourney();
        if (integrated is { } window)
        {
            window.ClosingAllowed = true;
            window.Close();
        }
        integrated = null;
        requestedDisplay = null;
        pendingNavigation = null;
        appearanceDraft = null;
        originalMonitorId = null;
        panelCandidate = null;
        dual = movedGame = closeOnGameFocus = recoveringLayout = false;
        dashboardContext.Reset();
        ResetDashboardDrafts();
        refreshVillagerPicker = null;
        integratedGame = 0;
        integratedPid = 0;
        expanded = false;
        requestIntegrated = false;
        windowedStyle = 0;
        lastWorkArea = null;
        pendingLive = null;
    }

    /// <summary>
    /// Distingue atalhos de navegação e de edição. Uma tela ausente adia apenas a abertura de ferramentas.
    /// </summary>
    private bool HandleIntegratedShortcut(nint foreground, Native.Shortcut shortcut)
    {
        if (shortcut == Native.Shortcut.Integrated)
        {
            ToggleIntegrated();
            return true;
        }
        if (integratedGame == 0 || foreground != integratedGame)
            return false;
        if (shortcut == Native.Shortcut.DisplayMode)
        {
            ToggleDisplay();
            return true;
        }
        // Atalhos de valor continuam disponíveis com a moldura oculta. Para abrir uma ferramenta,
        // aguarde a tela do painel ou retorne ao modo integrado.
        if (bindingActions.TryGetValue(shortcut, out var binding))
        {
            if (binding.Entry.StartsWith("open:", StringComparison.Ordinal))
            {
                string destination = "cheat:" + binding.Entry[5..];
                if (dual && integrated?.IsVisible != true) pendingNavigation = destination;
                else if (expanded) { pendingNavigation = destination; ToggleIntegrated(); }
                else OpenDestination(destination);
            }
            else ExecuteBinding(binding);
            return true;
        }
        if (shortcut == Native.Shortcut.VillagerCard)
        {
            if (dual && integrated?.IsVisible != true)
                pendingNavigation = "Aldeões";
            else if (trackedVillagers.Count == 0 && !expanded)
                OpenIntegratedTab("Aldeões");
            else
                ToggleVillagerHud();
            return true;
        }
        string tab = shortcut switch
        {
            Native.Shortcut.Search => "Buscar", Native.Shortcut.Back => "Voltar",
            Native.Shortcut.Recent => "Recentes", Native.Shortcut.Favorites => "Favoritos",
            Native.Shortcut.ActiveEffects => "Efeitos ativos", Native.Shortcut.ShortcutCenter => "Teclas de atalho",
            Native.Shortcut.Journey => "Jornada",
            Native.Shortcut.Cheats => "Cheats", Native.Shortcut.Presents => "Presentes",
            Native.Shortcut.Strategies => "Guia", Native.Shortcut.VillagerSearch => "Aldeões",
            Native.Shortcut.FarmOverlay => "Fazenda", Native.Shortcut.MineMap => "Mineração", _ => ""
        };
        if (tab.Length == 0)
            return false;
        if (dual && integrated?.IsVisible != true)
            pendingNavigation = tab;
        else if (expanded)
        {
            pendingNavigation = tab;
            ToggleIntegrated();
        }
        else
            OpenIntegratedTab(tab);
        return true;
    }

    /// <summary>
    /// Confirma o perfil e reutiliza a conexão somente quando o processo da janela continua sendo o mesmo.
    /// </summary>
    private GameSession? IntegratedGameSession()
    {
        if (profile is null || integratedGame == 0)
            return null;
        // Um cartão clássico pode ter aberto uma conexão somente de leitura. Reabra a sessão
        // para habilitar os comandos do painel integrado com o perfil validado do executável.
        if (game?.ProcessId == integratedPid && game.Alive && !game.ReadOnly)
            return game;
        game?.Dispose();
        game = null;
        game = new GameSession(integratedGame, Executable, profiles.Resolve(Executable));
        game.Settings = preferences.LoadEffects();
        var attached = game;
        game.WinterExactLocksLoot = () => ExactFor(attached)?.LocksWinterLoot == true;
        return game;
    }

    /// <summary>
    /// Traduz falhas previstas de uma ação em mensagens do painel em vez de interromper a interface.
    /// </summary>
    private void RunIntegrated(Action action)
    {
        try { action(); }
        catch (Exception error) when (Expected(error))
        {
            integrated?.SetStatus(error.Message);
            status.Text = error.Message;
        }
    }

    /// <summary>Envia um único lote por vez e considera uma operação sem mudanças concluída localmente.</summary>
    private void SubmitLive(GameSession target, LiveBatch batch, string label, Action? confirm = null)
    {
        if (pendingLive is not null)
            throw new InvalidOperationException("Aguarde a confirmação do comando anterior.");
        // Entradas de verificação não alteram o jogo. Um lote formado apenas por elas dispensa o envio.
        if (batch.Entries.All(x => x.Replacement is null))
        {
            integrated?.SetStatus("O valor já está aplicado.");
            return;
        }
        if (ExactFor(target) is not { LiveReady: true } bridge)
            throw new InvalidOperationException("Inicie o jogo pelo complemento com Vulkan e perfil validado para escritas ao vivo.");
        uint revision = bridge.SendLive(batch);
        pendingLive = (bridge, target, target.JourneyRestores, revision, confirm, label);
        integrated?.SetStatus("Aguardando confirmação do jogo…");
    }

    /// <summary>
    /// Espera a resposta da revisão enviada e só confirma a alteração se a sessão de origem permanecer
    /// válida.
    /// </summary>
    private void PollLive()
    {
        if (pendingLive is not { } pending)
            return;
        if (!pending.Game.Alive || game != pending.Game || pending.Game.JourneyRestores != pending.Restore ||
            pending.Game.JourneyAtTitle || ExactFor(pending.Game) != pending.Session)
        {
            pendingLive = null;
            return;
        }
        if (pending.Session.LiveResult(pending.Revision) is not uint result)
            return;
        // Libere o pedido antes de chamar a confirmação, que pode provocar outra leitura da interface.
        pendingLive = null;
        if (result == 1)
            pending.Confirm?.Invoke();
        string message = result == 1 ? $"{pending.Label}: aplicado." : "A partida mudou antes da alteração. Tente novamente.";
        integrated?.SetStatus(message);
        status.Text = message;
    }

    /// <summary>Resolve novamente a ficha e o campo salvos para aplicar o valor vinculado ao atalho.</summary>
    private void ExecuteBinding(LiveBinding binding)
    {
        RunIntegrated(() =>
        {
            if (binding.Entry == ExactAction)
            {
                ToggleExact();
                return;
            }
            var entry = PanelCatalog.Entries.FirstOrDefault(x => x.Id == binding.Entry)
                ?? throw new InvalidOperationException("Cheat indisponível. Remova o atalho antigo em Ajustes.");
            var selected = entry.Fields.FirstOrDefault(x => x.Address == binding.Address);
            ExecuteIntegrated(entry, selected, binding.Value);
        });
    }

    /// <summary>Separa efeitos contínuos das edições que exigem confirmação pelo canal Vulkan.</summary>
    private void ExecuteIntegrated(PanelEntry entry, Field? field, uint value)
    {
        var target = IntegratedGameSession() ?? throw new InvalidOperationException("Build sem perfil validado.");
        if (entry.Effect != CheatEffect.None)
        {
            // Somente uma tecla de execução explícita alterna o estado. Os botões visuais
            // enviam um estado final por SetLiveEffect, inclusive na lista de favoritos.
            target.SetLiveEffect(entry.Effect, !target.Effects.HasFlag(entry.Effect), target.JourneyRestores);
            nextIntegratedRefresh = 0;
            integrated?.SetStatus(target.Effects.HasFlag(entry.Effect) ? $"{entry.Name}: ligado" : $"{entry.Name}: desligado");
            return;
        }
        if (pendingLive is not null)
            throw new InvalidOperationException("Aguarde a confirmação do comando anterior.");
        if (ExactFor(target) is not { LiveReady: true })
            throw new InvalidOperationException("Inicie o jogo pelo complemento com Vulkan e perfil validado para escritas ao vivo.");
        // A rega modifica várias células. Invalide a leitura do terreno apenas depois da resposta positiva.
        if (entry == PanelCatalog.OutdoorWater)
        {
            var water = target.PrepareLiveWatering();
            int count = water.Entries.Count(x => x.Replacement != null);
            SubmitLive(target, water, $"Rega de {count} " + (count == 1 ? "canteiro" : "canteiros"), target.ClearSurvey);
            return;
        }
        if (field is null)
            throw new InvalidOperationException("Selecione o campo.");
        if (field.Rule == LiveRule.Mine)
        {
            MineSettings? settings = value == 0 ? null : preferences.LoadMine();
            SubmitLive(target, target.PrepareLiveMine(field, settings), entry.Name, () => target.ConfirmLiveMine(settings));
            return;
        }
        if (field.Address==Catalog.Weather)
        {
            SendForecast(target,field,value,false);
            return;
        }
        SubmitLive(target, target.PrepareLive(field, value, disableConflict: true), field.Name);
    }

    /// <summary>Associa a opção de desfazer à previsão original e à resposta da alteração em andamento.</summary>
    private void SendForecast(GameSession target,Field field,uint value,bool undo)
    {
        if (pendingLive!=null) throw new InvalidOperationException("Aguarde a conclusão do comando anterior.");
        var request=target.PrepareForecast(field,value,undo);
        SubmitLive(target,request.Batch,undo ? "Previsão restaurada" : "Clima só para amanhã",()=>
        {
            // Somente aqui a previsão pode ser registrada como aplicada ou desfeita na sessão.
            request.Confirm();
            if (integratedField?.Address==Catalog.Weather && fieldChoices is { } list)
                list.SelectedItem=field.Choices!.FirstOrDefault(c=>c.Value==target.ReadField(field));
            RunIntegrated(RefreshIntegratedData);
        });
    }

    /// <summary>Alterna o mapa da visita e atualiza a indicação de desligamento ao sair do andar.</summary>
    private void ToggleExact()
    {
        var target = IntegratedGameSession() ?? throw new InvalidOperationException("Build sem perfil validado.");
        var exact = ExactFor(target) ?? throw new InvalidOperationException("Inicie o jogo pelo complemento para habilitar o mapa exato.");
        var state = exact.ReadUi(target);
        if (state.Stopping) return;
        if (state.Active)
            exact.Disable();
        else
            exact.Enable(target);
        if (integratedTab == "Mineração")
        {
            integrated?.SetStatus("");
            RefreshIntegratedData();
        }
        else
            integrated?.SetStatus(exact.ReadUi(target).Message);
    }
}
