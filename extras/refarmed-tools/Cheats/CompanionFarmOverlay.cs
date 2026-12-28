using System.Windows;
using System.Windows.Controls;

namespace Refarmed.Tools.Cheats;

// No modo clássico, a pesquisa recebe o foco e os cartões de aldeão e cultivo são passivos.
internal sealed partial class Companion
{
    private FarmOverlayWindow? villagerCard, farmWindow, villagerSearch;
    private TextBlock? villagerTitle, villagerDetails, farmSummary;
    private CropGrid? cropGrid;
    private Villager? selectedVillager;
    private bool showVillager, showFarm;
    // Uma pausa já existente pertence ao jogador. A busca só pode desfazer a que ela própria solicitou.
    private bool searchOwnsPause;
    private GameSession? searchSession;
    private (GameSession Session, ulong Frame)? pendingSearchResume;
    private int resumeAttempts;
    private long nextResumeAttempt;
    private long nextCompanionRefresh;
    private long searchOpenedAt;

    /// <summary>Verifica se a sessão pode receber um atalho do acompanhamento clássico.</summary>
    private bool AcceptsCompanion(nint foreground) =>
        profile is not null && panel is null && !busy && !resuming &&
        (villagerSearch?.Handle == foreground || villagerSearch is null && Native.LooksLikeGameWindow(foreground));

    /// <summary>Alterna o HUD solicitado sem abrir o catálogo geral de cheats.</summary>
    private async void ToggleCompanion(nint foreground, Native.Shortcut shortcut)
    {
        if (!AcceptsCompanion(foreground) || foreground != Native.GetForegroundWindow() || importing || inspection is not null)
            return;
        if (villagerSearch is not null)
        {
            if (shortcut == Native.Shortcut.VillagerSearch)
                CloseVillagerSearch(null);
            return;
        }
        if (profile?.CanUseFarmOverlay != true)
        {
            status.Text = "Esta build ainda não tem perfil validado para Aldeões e Fazenda.";
            return;
        }
        try
        {
            if (game is null || game.Window != foreground || !game.Alive)
            {
                StopCompanionOverlays();
                game?.Dispose();
                game = null;
                // Consultar os cartões por atalho não exige abrir uma sessão com permissão de escrita.
                game = new GameSession(foreground, Executable, profiles.Resolve(Executable), readOnly: true);
            }
            var target = game;
            if (!target.OverlayPlayable())
            {
                status.Text = "Entre numa partida para consultar Aldeões ou Fazenda.";
                return;
            }
            if (shortcut == Native.Shortcut.FarmOverlay)
                showFarm = !showFarm;
            else if (shortcut == Native.Shortcut.VillagerCard && selectedVillager is not null)
                showVillager = !showVillager;
            else
                await OpenVillagerSearch(target);
            nextCompanionRefresh = 0;
            UpdateCompanionOverlays();
        }
        catch (Exception error) when (Expected(error))
        {
            status.Text = error.Message;
            CloseVillagerSearch(null);
        }
    }

    /// <summary>
    /// Aguarda a confirmação da pausa e de um quadro estável antes de transferir a digitação para a busca.
    /// </summary>
    private async Task OpenVillagerSearch(GameSession target)
    {
        if (pendingSearchResume is not null)
            return;
        busy = true;
        searchSession = target;
        try
        {
            HideCompanionOverlays();
            mineMap?.Hide();
            mineHud?.Hide();
            if (!target.F7Open)
            {
                if (!Native.SendF7(target.Window))
                    throw new InvalidOperationException("Não foi possível pausar para buscar um aldeão.");
                searchOwnsPause = true;
            }
            // O F7 é assíncrono. Depois de cada espera confirme a sessão antes de consultar o quadro.
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (shuttingDown || target != game || !target.Alive)
                    return;
                ulong frame = target.Frame;
                await Task.Delay(35);
                if (shuttingDown || target != game || !target.Alive)
                    return;
                if (target.F7Paused && target.Frame == frame)
                {
                    if (Native.GetForegroundWindow() != target.Window)
                    {
                        CloseVillagerSearch(null);
                        return;
                    }
                    var (window, search) = FarmOverlayWindow.CreateSearch(CloseVillagerSearch);
                    villagerSearch = window;
                    searchOpenedAt = Environment.TickCount64;
                    if (!window.Present(target.Window, 340, 272, right: true, bottom: false))
                        throw new InvalidOperationException("A janela do jogo está pequena demais para a busca.");
                    window.FocusSearch(search);
                    return;
                }
            }
            // O F7 pode estar configurado para deixar o tempo correr. Feche apenas o menu aberto pela busca.
            if (searchOwnsPause && target.F7Open)
                _ = Native.SendF7(target.Window);
            searchOwnsPause = false;
            throw new InvalidOperationException("Ative a opção de pausar do painel F7 para buscar aldeões.");
        }
        finally { busy = false; }
    }

    /// <summary>
    /// Encerra a busca, guarda o morador escolhido e libera só a pausa adquirida por esta janela.
    /// </summary>
    private void CloseVillagerSearch(Villager? person)
    {
        var window = villagerSearch;
        var target = searchSession;
        bool resume = searchOwnsPause;
        villagerSearch = null;
        searchSession = null;
        searchOwnsPause = false;
        if (person is not null)
        {
            selectedVillager = person;
            showVillager = true;
        }
        try
        {
            if (target?.Alive == true)
            {
                if (window is not null && Native.GetForegroundWindow() == window.Handle)
                    _ = Native.SetForegroundWindow(target.Window);
                if (resume && target.F7Paused)
                {
                    if (shuttingDown || target != game)
                        _ = Native.SendF7(target.Window);
                    else
                    {
                        // A janela de busca ainda está sendo fechada. Adie a retomada até o jogo receber o foco.
                        pendingSearchResume = (target, target.Frame);
                        resumeAttempts = 0;
                        nextResumeAttempt = 0;
                    }
                }
            }
        }
        catch (Exception error) when (Expected(error)) { status.Text = error.Message; }
        finally { window?.Close(); }
        nextCompanionRefresh = 0;
    }

    /// <summary>Atualiza ou oculta as janelas conforme o foco, a pausa e a disponibilidade da leitura.</summary>
    private void UpdateCompanionOverlays()
    {
        nint foreground = Native.GetForegroundWindow();
        if (villagerSearch is { } search && searchSession is { } owner)
        {
            if (!owner.F7Paused || Native.IsIconic(owner.Window) ||
                foreground != search.Handle && Environment.TickCount64 - searchOpenedAt > 250 ||
                !search.Present(owner.Window, 340, 272, right: true, bottom: false))
                CloseVillagerSearch(null);
            HideCompanionOverlays();
            return;
        }
        if (pendingSearchResume is { } pending)
        {
            // Um avanço de quadro ou troca de sessão invalida a retomada. Enviar outro F7
            // nesse caso poderia pausar uma partida que já voltou a rodar.
            if (pending.Session != game || !pending.Session.Alive ||
                !pending.Session.F7Paused || pending.Session.Frame != pending.Frame)
                pendingSearchResume = null;
            else if (foreground == pending.Session.Window && !Native.EscapeHeld &&
                Environment.TickCount64 >= nextResumeAttempt)
            {
                if (resumeAttempts < 2)
                {
                    _ = Native.SendF7(foreground);
                    resumeAttempts++;
                    nextResumeAttempt = Environment.TickCount64 + 180;
                }
                else
                {
                    pendingSearchResume = null;
                    status.Text = "Pressione F7 no jogo para retomar a partida.";
                }
            }
        }
        if ((!showVillager && !showFarm) || panel is not null || resuming ||
            game is not { SupportsFarmOverlay: true } target || foreground != target.Window || Native.IsIconic(target.Window))
        {
            HideCompanionOverlays();
            return;
        }
        long now = Environment.TickCount64;
        if (now < nextCompanionRefresh)
            return;
        // Limite a quatro consultas por segundo. As verificações de foco e de retomada continuam acima.
        nextCompanionRefresh = now + 250;
        if (showVillager && selectedVillager is { } person)
            PresentVillager(target, person);
        else
            villagerCard?.Hide();
        if (showFarm)
            PresentFarm(target);
        else
            farmWindow?.Hide();
    }

    /// <summary>Apresenta o cartão de localização do morador selecionado sobre o jogo.</summary>
    private void PresentVillager(GameSession target, Villager person)
    {
        if (target.ReadVillager(person) is not { } reading)
        {
            villagerCard?.Hide();
            return;
        }
        if (villagerCard is null)
        {
            villagerTitle = FarmOverlayWindow.Label("", 17);
            villagerDetails = FarmOverlayWindow.Label("");
            villagerCard = new FarmOverlayWindow("Aldeões · ReFarmed",
                new StackPanel { Children = { villagerTitle, villagerDetails } }, true);
        }
        villagerTitle!.Text = $"{person.Name} · {reading.Minute / 60:00}:{reading.Minute % 60:00}";
        villagerDetails!.Text = $"{reading.Place ?? "Local desconhecido"}\n{reading.Source} · {reading.AccessLabel}" +
            (reading.NextPublic is null ? "" : $"\n{reading.NextPublic}");
        villagerDetails.ToolTip = reading.Tooltip;
        if (!villagerCard.Present(target.Window, 320, 125, right: true, bottom: false))
            villagerCard.Hide();
    }

    /// <summary>Posiciona o quadro de culturas externas quando há terreno válido para mostrar.</summary>
    private void PresentFarm(GameSession target)
    {
        if (target.ReadFarmOverlay() is not { } reading)
        {
            cropGrid?.SetTiles(null);
            farmWindow?.Hide();
            return;
        }
        if (farmWindow is null)
        {
            farmSummary = FarmOverlayWindow.Label("");
            cropGrid = new CropGrid { Height = 149, Margin = new Thickness(0, 6, 0, 6) };
            farmWindow = new FarmOverlayWindow("Fazenda · ReFarmed", new StackPanel { Children =
            {
                FarmOverlayWindow.Label("Plantações externas", 17), farmSummary, cropGrid,
                FarmOverlayWindow.Label("▬ Regar   ● Regado   ■ Colher   · Crescendo", 11)
            } }, true);
        }
        farmSummary!.Text = $"{reading.ToWater} para regar · {reading.ToHarvest} para colher";
        cropGrid!.SetTiles(reading.Tiles);
        if (!farmWindow.Present(target.Window, 308, 244, right: false, bottom: true))
            farmWindow.Hide();
    }

    /// <summary>Oculta os HUDs durante uma indisponibilidade temporária sem descartar as escolhas.</summary>
    private void HideCompanionOverlays()
    {
        farmWindow?.Hide();
        villagerCard?.Hide();
    }

    /// <summary>Finaliza as janelas auxiliares e a pesquisa ativa ao encerrar o acompanhamento.</summary>
    private void StopCompanionOverlays()
    {
        CloseVillagerSearch(null);
        if (pendingSearchResume is { } pending)
        {
            try
            {
                if (pending.Session.Alive && pending.Session.F7Paused && pending.Session.Frame == pending.Frame)
                    _ = Native.SendF7(pending.Session.Window);
            }
            catch (Exception error) when (Expected(error)) { status.Text = error.Message; }
        }
        pendingSearchResume = null;
        HideCompanionOverlays();
        showVillager = showFarm = false;
        selectedVillager = null;
        cropGrid?.SetTiles(null);
    }
}
