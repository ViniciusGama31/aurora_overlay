namespace Refarmed.Tools.Cheats;

/// <summary>A mudança de local só pode sugerir ou abrir uma aba. Não executa ações no jogo.</summary>
internal sealed class DashboardContext
{
    /// <summary>Áreas relevantes para escolher uma ferramenta de consulta sem intervir na partida.</summary>
    internal enum Place { Home, Field, Coop, Barn, Village, Waterfall, Winter, Other }

    /// <summary>Abertura automática ou sugestão de navegação que o usuário pode aceitar.</summary>
    internal readonly record struct Decision(string? OpenTab, string Suggestion);
    private static readonly Decision NoChange = new(null, "");

    private (int Process, long Restores)? session;
    private Place? candidate, current;
    private ulong candidateFrame;
    private bool manualDuringTransition;
    private string? autoTab, returnTab, offered;
    internal bool AnimalCare => current is Place.Coop or Place.Barn;

    /// <summary>Encerra o acompanhamento da área e descarta ofertas vinculadas à sessão anterior.</summary>
    internal void Reset()
    {
        session = null;
        current = candidate = null;
        autoTab = returnTab = offered = null;
        manualDuringTransition = false;
    }

    // Os cliques e atalhos explícitos vencem inclusive entre as duas leituras de uma transição.
    internal void Manual()
    {
        autoTab = returnTab = offered = null;
        manualDuringTransition = current is null || (candidate is not null && candidate != current);
    }

    /// <summary>
    /// Consome a sugestão apenas se a área observada ainda coincide com a que originou o convite.
    /// </summary>
    internal string? Accept()
    {
        if (candidate != current || offered is null)
            return null;
        string tab = offered;
        Manual();
        return tab;
    }

    /// <summary>
    /// Valida local, quadro e estado salvo em torno da leitura antes de decidir sobre a mudança de aba.
    /// </summary>
    internal Decision Update(GameSession? target, string activeTab, bool busy)
    {
        if (target is null || !target.Alive || !target.SupportsFarmOverlay)
            return Missing();
        if (target.JourneyAtTitle)
        {
            Reset();
            return NoChange;
        }
        if (target.F7Open || target.LocalCoop || !target.OverlayPlayable() ||
            target.SaveStateSerial is not uint serial)
            return Missing();

        ulong frame = target.Frame;
        uint location = target.Read(0xA0464, 4);
        uint map = location & 0xffff;
        int? floor = map is SceneCheats.WaterfallMineArea or SceneCheats.WinterMineArea
            ? target.MineHudFloor() : null;
        if (location != target.Read(0xA0464, 4) || target.SaveStateSerial != serial ||
            frame != target.Frame || target.F7Open)
            return Missing();
        // O número de série também pode mudar ao salvar. Só uma restauração inicia outra sessão.
        return Observe(target.ProcessId, target.JourneyRestores, frame, Identify(location, floor), activeTab, busy);
    }

    // GameSessionJourney e VillagerLocations.Assigned usam o mesmo par mapa/área.
    // runtime/edgefill.c e runtime/sprites.c diferenciam galinheiro (4) e celeiro (5).
    // Os dois mapas de mina compartilham a aba, mas cada um inicia uma visita própria.
    internal static Place? Identify(uint location, int? floor)
    {
        uint map = location & 0xffff, area = location >> 16;
        if (area is 0 or >= 256)
            return null;
        return (map, area) switch
        {
            (0, 1) => Place.Field,
            (0, 2) => Place.Home,
            (0, 4) => Place.Coop,
            (0, 5) => Place.Barn,
            (7, >= 8 and <= 10) or (19, >= 20 and <= 42) or (47, >= 48 and <= 50) => Place.Village,
            (SceneCheats.WaterfallMineArea, not 0x42) when floor is >= 1 and <= 10 => Place.Waterfall,
            (SceneCheats.WinterMineArea, not 0x42) when floor is >= 1 and <= 10 => Place.Winter,
            (0, 3 or 6) or (11, >= 12 and <= 15) or (43, >= 44 and <= 46) or
                (51, 52 or 53) => Place.Other,
            _ => null
        };
    }

    private Decision Missing()
    {
        // A pausa, uma leitura incompleta ou um andar em transição não encerram a visita.
        candidate = null;
        return NoChange;
    }

    /// <summary>Exige leituras em quadros distintos e respeita a navegação manual durante a transição.</summary>
    internal Decision Observe(int process, long restores, ulong frame, Place? sample, string activeTab, bool busy)
    {
        if (session is { } previous && previous != (process, restores))
            Reset();
        session = (process, restores);
        if (sample is not { } place)
            return Missing();
        if (candidate != place)
        {
            candidate = place;
            candidateFrame = frame;
            return NoChange;
        }
        if (candidateFrame == frame)
            return NoChange;

        string hint = place switch
        {
            Place.Field or Place.Waterfall or Place.Winter => "Ver mapa",
            Place.Village => "Ver aldeões",
            Place.Coop or Place.Barn => "Ver cuidados",
            Place.Home => "Ver Jornada",
            _ => ""
        };
        if (place == current)
        {
            manualDuringTransition = false;
            return offered is null ? NoChange : new(null, hint);
        }

        current = place;
        offered = null;
        if (manualDuringTransition)
        {
            manualDuringTransition = false;
            return NoChange;
        }

        string? desired = place switch
        {
            Place.Waterfall or Place.Winter => "Mineração",
            Place.Field => "Fazenda",
            Place.Village => "Aldeões",
            Place.Home or Place.Coop or Place.Barn => "Jornada",
            _ => null
        };

        // Restaura somente o que o próprio Aurora abriu e que o jogador não substituiu.
        string? restore = autoTab == activeTab ? returnTab : null;
        autoTab = returnTab = null;
        if (busy)
        {
            if (desired is null || desired == activeTab)
                return NoChange;
            offered = desired;
            return new(null, hint);
        }
        if (desired is null)
            return restore is not null && restore != activeTab ? new(restore, "") : NoChange;

        autoTab = desired;
        returnTab = restore ?? activeTab;
        if (desired == activeTab && desired != "Jornada")
            return NoChange;
        return new(desired, "");
    }
}
