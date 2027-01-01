using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Máscara de efeitos ativos. Cada bit habilita um grupo independente de atualizações por quadro.
/// </summary>
[Flags]
internal enum Effect
{
    /// <summary>Nenhum efeito contínuo ativo.</summary>
    None = 0,
    /// <summary>Recupera a energia até o máximo válido do jogador e zera a fadiga.</summary>
    Stamina = 1,
    /// <summary>Mantém o minuto capturado ou escolhido enquanto a data permitir.</summary>
    Clock = 2,
    /// <summary>Mantém a quantidade configurada nos recursos acompanhados.</summary>
    Materials = 4,
    /// <summary>Eleva a experiência das cinco ferramentas acompanhadas.</summary>
    Tools = 8,
    /// <summary>Mantém o nível de mochila que oferece oito espaços.</summary>
    Bag = 16,
    /// <summary>Substitui apenas as previsões de tempestade selecionadas.</summary>
    Weather = 32,
    /// <summary>Repõe a carga dos regadores ainda presentes nos espaços verificados.</summary>
    Water = 64
}

/// <summary>
/// Sessão de uma instância validada do ReFarmed. Separa consultas, edições em pausa e comandos enviados ao
/// executor ao vivo.
/// </summary>
internal sealed partial class GameSession : IDisposable
{
    private const int VmOperation = 0x0008, VmRead = 0x0010, VmWrite = 0x0020;
    private const int GlobalFlags = 0x6C844;
    private const int ClockFrames = 0x6C90C;
    private const int WaterfallWeights = 0x127FE8;
    private const int SaveStateLoaded = 3;
    private static readonly byte[] ZeroWord = [0, 0, 0, 0];
    private const uint DemoFlags = (1u << 15) | (1u << 16);
    private readonly Process process;
    private readonly SafeProcessHandle handle;
    private readonly PortProfile profile;
    // Os símbolos do port são relativos à imagem do executável. Os campos do diário e da cena
    // usam a base da RAM do jogo. Trocar as duas bases pode produzir valores plausíveis e incorretos.
    private readonly nint image;
    private readonly nint ram;
    // O buffer de escalares pertence a esta sessão e é reutilizado a cada consulta.
    // As leituras precisam permanecer serializadas, mesmo se a UI passar a trabalhar em paralelo.
    private readonly byte[] readBuffer = new byte[8];
    private (uint Year, uint Season, uint Day, uint Minute)? clock;
    private ulong? observedFrame;
    private ulong? lastFrame;
    private uint? stateSerial;
    private MineSettings? activeMine;
    private bool restoreMine;
    private Effect effects;
    private EffectSettings effectSettings = new();
    /// <summary>Janela principal da sessão. No diagnóstico por processo este valor é zero.</summary>
    internal nint Window { get; }
    /// <summary>Vincula a sessão ao processo que também deve responder pela conexão Vulkan.</summary>
    internal int ProcessId => process.Id;
    /// <summary>Indica abertura com acesso limitado à consulta, sem permissões de escrita.</summary>
    internal bool ReadOnly { get; }
    /// <summary>Opções capturadas na conexão, usadas para interpretar estruturas dependentes do launcher.</summary>
    internal PortOptions Options { get; }
    /// <summary>Permite retirar a sessão do ciclo de atualização assim que o processo encerrar.</summary>
    internal bool Alive => !process.HasExited;
    /// <summary>Informa se o perfil reconhece a disposição dos dados externos e detecta recargas.</summary>
    internal bool SupportsFarmOverlay => profile.CanUseFarmOverlay;
    /// <summary>Visibilidade do painel nativo. A pausa efetiva é verificada por F7Paused.</summary>
    internal bool F7Open => Host("_ZL5open_", 1) != 0;
    /// <summary>O F7 visível só permite edição quando o port também confirma a pausa e não pede avanço.</summary>
    internal bool F7Paused => F7Open && Host("_ZL6pause_", 1) != 0 && Host("want") == uint.MaxValue;
    /// <summary>Permite ao painel avisar sobre gravação em andamento e bloquear comandos incompatíveis.</summary>
    internal bool Recording => ReadAt(image + profile["rec_file"], 8) != 0;
    /// <summary>Contador de quadros usado para detectar leituras cruzadas e retrocessos da partida.</summary>
    internal ulong Frame => ReadAt(image + profile["g_frame"], 8);
    /// <summary>Informa se o segundo jogador está habilitado na instância atual.</summary>
    internal bool LocalCoop => Host("g_p2_enabled") != 0;
    /// <summary>Detecta a reprodução de comandos configurada pelo port para suspender edições.</summary>
    internal bool Replay => ReadAt(image + profile["g_cfg"] + profile.Definition.InputScriptOffset, 1) != 0;
    /// <summary>Distingue a demonstração do título de uma partida controlada pelo jogador.</summary>
    internal bool Demo => (Read(GlobalFlags, 4) & DemoFlags) != 0;
    /// <summary>O valor zero indica ausência de função online, condição necessária para editar.</summary>
    internal uint OnlineRole => Host("role");
    /// <summary>Configuração temporária dos minérios de inverno aplicada nesta visita.</summary>
    internal MineSettings? ActiveMine => activeMine;
    /// <summary>Parâmetros do jogador. Trocar o minuto escolhido exige recalcular a referência do relógio.</summary>
    internal EffectSettings Settings
    {
        get => effectSettings;
        set
        {
            if (value.ClockMinute != effectSettings.ClockMinute)
                clock = null;
            effectSettings = value;
        }
    }
    /// <summary>Ligar ou desligar o efeito de relógio descarta o horário usado como referência.</summary>
    internal Effect Effects
    {
        get => effects;
        set
        {
            if ((effects & Effect.Clock) != (value & Effect.Clock))
                clock = null;
            effects = value;
        }
    }

    /// <summary>Abre uma sessão para a janela principal escolhida pelo jogador.</summary>
    internal GameSession(nint window, string exe, PortProfile profile, bool readOnly = false)
        : this(ProcessFromWindow(window), window, exe, profile, readOnly)
    {
    }

    /// <summary>
    /// Abre a conexão de diagnóstico por identificador do processo sem conceder capacidade de alteração.
    /// </summary>
    internal static GameSession OpenForDiagnostics(int pid, string exe, PortProfile profile) =>
        new(pid, 0, exe, profile, readOnly: true);

    /// <summary>Recusa janelas ausentes ou sem um processo de jogo identificável.</summary>
    private static int ProcessFromWindow(nint window)
    {
        if (window == 0 || Native.GetWindowThreadProcessId(window, out uint id) == 0 || id <= 4)
            throw new InvalidOperationException("A janela principal do ReFarmed ainda não está disponível.");
        return checked((int)id);
    }

    /// <summary>
    /// Confere a identidade do executável antes e depois da abertura. Em caso de falha, libera os recursos já
    /// obtidos.
    /// </summary>
    private GameSession(int pid, nint window, string exe, PortProfile profile, bool readOnly)
    {
        if (pid <= 4)
            throw new ArgumentOutOfRangeException(nameof(pid), "Informe o PID do processo do ReFarmed.");
        Window = window;
        ReadOnly = readOnly;
        process = Process.GetProcessById(pid);
        try
        {
            if (window != 0 && process.MainWindowHandle != window)
                throw new InvalidOperationException("Use o atalho na janela principal do jogo.");
            string fullPath = Path.GetFullPath(exe);
            var module = ReadGameModule(process, (uint)pid, fullPath);
            if (module.Address == 0 || module.Size != profile.ImageSize)
                throw new InvalidOperationException("O executável aberto difere da build que foi validada. Reinicie o jogo.");
            this.profile = profile;
            Options = PortOptions.Load(Path.GetDirectoryName(fullPath)!);
            image = module.Address;
            ram = image + profile["g_ram"];
            handle = OpenProcess(readOnly ? VmRead : VmRead | VmWrite | VmOperation, false, pid);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastPInvokeError();
                handle.Dispose();
                throw new Win32Exception(error, $"Não foi possível abrir o processo do jogo (Windows {error}).");
            }
            try
            {
                if (process.HasExited || (window != 0 && process.MainWindowHandle != window) ||
                    profile.Evidence.Any(check => !ReadBytes(image + check.Offset, check.Bytes.Length).AsSpan().SequenceEqual(check.Bytes)))
                    throw new InvalidOperationException("O executável aberto difere da build que foi validada. Reinicie o jogo.");
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }
        catch
        {
            process.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Obtém o módulo principal da instalação escolhida mesmo quando a consulta direta ao módulo falha.
    /// </summary>
    private static (nint Address, uint Size) ReadGameModule(Process process, uint id, string fullPath)
    {
        ProcessModule? module;
        try { module = process.MainModule; }
        catch (Win32Exception) when (!process.HasExited) { return Native.FindModule(id, fullPath); }

        if (module is null)
            return Native.FindModule(id, fullPath);
        if (!Path.GetFullPath(module.FileName).Equals(fullPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A janela pertence a outra instalação do jogo.");
        return (module.BaseAddress, (uint)module.ModuleMemorySize);
    }

    /// <summary>
    /// Retorna o motivo que impede edição na sessão atual ou nulo quando as regras gerais permitem
    /// prosseguir.
    /// </summary>
    internal string? Unavailable()
    {
        if (!Alive)
            return "Abra o jogo para usar o painel.";
        if (OnlineRole != 0)
            return "Cheats disponíveis apenas no jogo solo e no co-op local.";
        if (Replay)
            return "Cheats indisponíveis durante a reprodução.";
        if (LocalCoop && !profile.Definition.LocalCoopValidated)
            return $"O co-op local ainda está em validação para a build {profile.Definition.BuildId}.";
        if (!FarmLoaded() && !SceneCheats.IsFestival(Read))
            return "Entre numa partida para editar seus dados.";
        if (Demo)
            return "A demonstração da tela inicial não é uma partida editável.";
        return null;
    }

    /// <summary>
    /// Consulta os indicadores do jogo que distinguem uma fazenda carregada das telas de inicialização.
    /// </summary>
    private bool FarmLoaded() => Read(0xB7E20, 4) == 6 && Read(0xC162C, 4) == 0x27BDFFE0 &&
        Read(0xC1630, 4) == 0xAFB10014;

    /// <summary>
    /// Identifica se a cena permite a aplicação normal de alterações fora de eventos e transições.
    /// </summary>
    private bool Playable() => Read(0xA0466, 2) is > 0 and < 256 &&
        Read(0xA0490, 4) == 0 && (Read(GlobalFlags, 4) & (0x18800000 | DemoFlags)) == 0 && Read(0x6C904, 1) == 0 &&
        Read(0x12DDE8, 4) != 0x10 && Host("want") == uint.MaxValue &&
        Host("g_machine") == 0 && Host("g_view2_run") == 0 && Host("exchanged") == 0;

    /// <summary>Combina compatibilidade, cena carregada e condições de jogo para as leituras do HUD.</summary>
    internal bool OverlayPlayable() => SupportsFarmOverlay && Unavailable() is null && FarmLoaded() && Playable();

    /// <summary>Separa a presença comprovada na cena da posição atribuída e da previsão da rotina.</summary>
    internal sealed record VillagerReading(int Minute, string? Place, bool Observed,
        VillagerAccess Access = VillagerAccess.Unknown, string Detail = "", bool Assigned = false, string? NextPublic = null)
    {
        /// <summary>Informa se a localização foi observada, atribuída pelo port ou inferida da rotina.</summary>
        internal string Source => Observed ? "Observado agora" : Assigned ? "Local atribuído pelo jogo" : "Previsto pela rotina";
        /// <summary>Reutiliza a classificação de acesso do domínio no texto compacto do HUD.</summary>
        internal string AccessLabel => new VillagerLocation(Place ?? "", Access, Detail).AccessLabel;
        /// <summary>Expande a localização com procedência, restrições e próxima oportunidade pública conhecida.</summary>
        internal string Tooltip => $"{Place ?? "Local desconhecido"}\n{Source} · {AccessLabel}\n{Detail}" +
            (NextPublic is null ? "" : $"\n{NextPublic}");
    }

    /// <summary>
    /// Reutiliza a leitura agrupada para manter os critérios de localização de uma consulta individual.
    /// </summary>
    internal VillagerReading? ReadVillager(Villager person)
    {
        return ReadVillagers([person])?.GetValueOrDefault(person.Id);
    }

    /// <summary>
    /// Lê a faixa de atores uma vez por tentativa e só relaciona observações obtidas no mesmo quadro.
    /// </summary>
    internal IReadOnlyDictionary<short, VillagerReading>? ReadVillagers(IReadOnlyList<Villager> people)
    {
        if (people.Count == 0)
            return new Dictionary<short, VillagerReading>();
        int first = people.Min(person => person.Id), last = people.Max(person => person.Id);
        if (first <= 0 || last >= VillagerOverlay.ActorCount)
            throw new ArgumentOutOfRangeException(nameof(people));
        for (int attempt = 0; attempt < 2; attempt++)
        {
            ulong frame = Frame;
            uint? serial = SaveStateSerial;
            if (!OverlayPlayable())
                return null;
            uint minute = Read(Catalog.Time, 2);
            uint day = Read(Catalog.Day, 2);
            uint weekday = Read(0x70CF6, 2);
            uint season = Read(Catalog.Season, 2);
            uint weather = Read(0x7AD00, 2);
            uint area = RamPointer(0xA0378, 4) is int pointer ? Read(pointer, 4) : 0;
            byte[] actors = ReadBytes(ram + VillagerOverlay.Address + first * VillagerOverlay.ActorSize,
                (last - first + 1) * VillagerOverlay.ActorSize);
            if (SaveStateSerial != serial || minute >= 1440 || day >= 30 || weekday > 6 || season > 3)
                return null;
            if (Frame != frame)
                continue;
            var result = new Dictionary<short, VillagerReading>();
            bool festival = VillagerOverlay.Festival((int)season, (int)day + 1);
            foreach (var person in people)
            {
                var actor = actors.AsSpan((person.Id - first) * VillagerOverlay.ActorSize, VillagerOverlay.ActorSize);
                bool present = VillagerOverlay.Present(actor, person.Id, area);
                var assigned = VillagerLocations.Assigned(actor, person.Id, (int)weekday, (int)minute, (int)season);
                // A rotina cobre lacunas na atribuição. Uma sala privada pode pertencer à mesma área externa
                // registrada pelo motor.
                var location = assigned ?? VillagerLocations.Predicted(VillagerOverlay.Track(person.Id, (int)weekday,
                    (int)minute, (int)season, (int)weather, festival), person.Id, (int)weekday, (int)minute, (int)season);
                if (festival && location.Access == VillagerAccess.Public && location.Detail.StartsWith("Horário público", StringComparison.Ordinal))
                    location = location with { Access = VillagerAccess.Closed, Detail = "As lojas normalmente fecham em dias de festival; a entrada pode variar conforme o evento." };
                if (present && assigned?.Access == VillagerAccess.Restricted &&
                    (location.Place.StartsWith("Hospedaria", StringComparison.Ordinal) || person.Id == 10))
                    location = location with { Detail = "Personagem carregado na área atual. " + location.Detail };
                else if (present)
                    location = new(assigned?.Place ?? "Nesta área", VillagerAccess.Public, "Personagem carregado na área atual do jogador.");
                else if (assigned is not null && area != 0 && BinaryPrimitives.ReadUInt32LittleEndian(actor[44..]) == area && location.Access == VillagerAccess.Public)
                    location = location with { Access = VillagerAccess.Unknown, Detail = "Local atribuído pelo jogo, mas o personagem ainda não está visível nesta área." };
                string? next = festival || location.Access == VillagerAccess.Public ? null :
                    VillagerLocations.NextPublic(actor, person.Id, (int)weekday, (int)minute, (int)season);
                result[person.Id] = new((int)minute, location.Place, present, location.Access, location.Detail, assigned is not null, next);
            }
            return result;
        }
        return null;
    }

    /// <summary>
    /// Combina terreno, objetos e estágios de crescimento somente se o jogador continuar no campo durante a
    /// leitura.
    /// </summary>
    internal FarmOverlay? ReadFarmOverlay()
    {
        if (!OverlayPlayable() || !OutdoorWatering.InOutdoorFarm(Read))
            return null;
        ulong frame = Frame;
        uint? serial = SaveStateSerial;
        uint season = Read(Catalog.Season, 2);
        const int itemBytes = FarmOverlay.ItemCount * FarmOverlay.ItemSize;
        const int growthBytes = FarmOverlay.GrowthCount * FarmOverlay.GrowthSize;
        if (season > 3 || RamPointer(0x6C858, itemBytes) is not int items ||
            RamPointer(0x6C864, growthBytes) is not int growth)
            return null;
        byte[] field = ReadBytes(ram + OutdoorWatering.FieldAddress, OutdoorWatering.FieldSize);
        byte[] itemTable = ReadBytes(ram + items, itemBytes);
        byte[] growthTable = ReadBytes(ram + growth, growthBytes);
        if (Frame != frame || SaveStateSerial != serial || !OutdoorWatering.InOutdoorFarm(Read))
            return null;
        return FarmOverlay.Decode(field, itemTable, growthTable, season == 3);
    }

    /// <summary>
    /// Traduz um endereço do jogo em posição relativa à RAM após verificar todo o intervalo solicitado.
    /// </summary>
    private int? RamPointer(int address, int length)
    {
        uint pointer = Read(address, 4);
        return pointer >= 0x80000000u && pointer <= 0x80000000u + PortProfile.RamSize - length
            ? (int)(pointer - 0x80000000u) : null;
    }

    /// <summary>Consulta a regra do campo antes de oferecer sua edição ao jogador.</summary>
    internal bool Available(Field field) => BlockReason(field) is null;

    /// <summary>
    /// Acrescenta as restrições de uma sessão em movimento à validação específica de cada campo.
    /// </summary>
    internal string? LiveBlockReason(Field field)
    {
        if (!profile.CanTrackStateLoads || F7Open || ReadOnly)
            return "A partida deve estar ativa e o perfil validado.";
        if (Recording)
            return "Encerre a gravação antes de usar os cheats ao vivo.";
        return BlockReason(field, running: true);
    }

    /// <summary>Confere a linha do tempo de novo no clique, inclusive entre duas atualizações da interface.</summary>
    internal void RequireCurrent(long expectedRestore)
    {
        ObserveTimeline(Frame);
        if (JourneyRestores != expectedRestore || JourneyAtTitle)
            throw new InvalidOperationException("A partida mudou. Confira a ação antes de tentar novamente.");
    }

    /// <summary>
    /// O botão solicita um estado final explícito. Interromper a manutenção é uma operação local,
    /// possível mesmo sem uma leitura nova. A ativação exige a sessão validada no instante do clique.
    /// </summary>
    internal void SetLiveEffect(Effect effect, bool enabled, long expectedRestore)
    {
        if (enabled) RequireCurrent(expectedRestore);
        bool valid = !enabled || (!ReadOnly && profile.CanTrackStateLoads && !F7Open && !Recording &&
            Unavailable() is null && FarmLoaded() && Playable());
        switch (QuickEffects.Decide(JourneyRestores == expectedRestore, valid, Effects.HasFlag(effect), enabled))
        {
            case EffectDecision.Start: Effects |= effect; break;
            case EffectDecision.Stop: Effects &= ~effect; break;
            case EffectDecision.Invalid:
                throw new InvalidOperationException("O efeito exige uma partida ativa e validada, fora de gravações.");
        }
    }

    /// <summary>
    /// Prepara alterações e comparações para o executor ao vivo. A opção de conflito permite substituir um
    /// valor mantido por efeito.
    /// </summary>
    internal LiveBatch PrepareLive(Field field, uint value, bool disableConflict)
    {
        var identity = LiveIdentity();
        ObserveTimeline(Frame);
        if (LiveBlockReason(field) is { } reason)
            throw new InvalidOperationException(reason);
        Effect conflict = ConflictingEffect(field);
        if (conflict != Effect.None && !disableConflict)
            throw new InvalidOperationException("Desligue o efeito conflitante para aplicar.");
        var entries = new List<LiveEntry>();
        // Cada valor consultado na preparação também vira uma condição do lote. Um item usado
        // entre o clique e a aplicação deve invalidar o pedido, mesmo se a área continuar igual.
        uint ReadGuard(int address, int width)
        {
            byte[] data = ReadBytes(ram + address, width);
            entries.Add(new(address, data));
            return width switch { 1 => data[0], 2 => BinaryPrimitives.ReadUInt16LittleEndian(data),
                4 => BinaryPrimitives.ReadUInt32LittleEndian(data), _ => throw new InvalidOperationException() };
        }
        if (field.Rule is not (LiveRule.Swim or LiveRule.Sumo))
            AddPlayableGuards(ReadGuard);
        if (field.Address == Catalog.Weather)
        {
            // A previsão escolhida vale apenas para o dia observado. Inclua a data e o clima atual
            // nas comparações para impedir a aplicação após a virada.
            ReadGuard(Catalog.Year, 4);
            ReadGuard(Catalog.Day, 2);
            ReadGuard(Catalog.Weather - 2, 2);
        }
        var writes = GameFields.Prepare(field, value, ReadGuard);
        var batch = CompleteLive(identity, entries, writes);
        // Desligue o efeito só depois que o lote puder ser construído. O próximo Tick não deve
        // repor o valor anterior enquanto o comando aguarda a camada.
        Effects &= ~conflict;
        return batch;
    }

    /// <summary>Restringe a rega ao campo externo em uma partida ativa e fora do inverno.</summary>
    internal string? WateringBlockReason() =>
        ReadOnly || F7Open || Recording || !OverlayPlayable() || !OutdoorWatering.InOutdoorFarm(Read) ||
        Read(Catalog.Season, 2) == 3 ? "Use a rega na fazenda, durante uma partida ativa e fora do inverno." : null;

    /// <summary>
    /// Deriva o lote de rega dos canteiros secos cuja existência foi confirmada na leitura atual.
    /// </summary>
    internal LiveBatch PrepareLiveWatering()
    {
        var identity = LiveIdentity();
        if (WateringBlockReason() is { } reason)
            throw new InvalidOperationException(reason);
        byte[] data = ReadBytes(ram + OutdoorWatering.FieldAddress, OutdoorWatering.FieldSize);
        // A prévia depende do desenho inteiro do terreno. Valide inclusive os canteiros que
        // ficaram fora das substituições, pois podem ter mudado desde a amostra.
        var entries = new List<LiveEntry> { new(OutdoorWatering.FieldAddress, data) };
        foreach (int address in new[] { Catalog.Year, Catalog.Day, Catalog.Season, 0xA0466 })
            entries.Add(new(address, ReadBytes(ram + address, 2)));
        return CompleteLive(identity, entries, OutdoorWatering.Plan(data));
    }

    /// <summary>
    /// Prepara a distribuição da mina de inverno se a tabela for reconhecida e a grade exata não a estiver
    /// usando.
    /// </summary>
    internal LiveBatch PrepareLiveMine(Field field, MineSettings? settings)
    {
        var identity = LiveIdentity();
        if (LiveBlockReason(field) is { } reason)
            throw new InvalidOperationException(reason);
        if (WinterExactLocksLoot?.Invoke() == true || settings is { Valid: false })
            throw new InvalidOperationException("Desligue o mapa exato e confirme os minérios e andares.");
        byte[] table = ReadMineTable();
        if (!SceneCheats.RecognizedMineTable(table))
            throw new InvalidOperationException("Tabela da mina desconhecida.");
        var entries = new List<LiveEntry> { new(SceneCheats.MineWeights, table),
            new(0x12D110, ReadBytes(ram + 0x12D110, 2)), new(0x12D510, ReadBytes(ram + 0x12D510, 4)) };
        return CompleteLive(identity, entries, [SceneCheats.MineWrite(settings)]);
    }

    /// <summary>Atualiza o estado local da visita somente após confirmação do comando pelo jogo.</summary>
    internal void ConfirmLiveMine(MineSettings? settings)
    {
        activeMine = settings;
        restoreMine = false;
    }

    /// <summary>
    /// Valida as condições de cena que precisam continuar verdadeiras até o momento da aplicação.
    /// </summary>
    private static void AddPlayableGuards(Func<int, int, uint> read)
    {
        if (read(0xA0490, 4) != 0 || (read(GlobalFlags, 4) & (0x18800000 | DemoFlags)) != 0 ||
            read(0x6C904, 1) != 0 || read(0x12DDE8, 4) == 0x10)
            throw new InvalidOperationException("A partida não está em um estado seguro para edição.");
    }

    /// <summary>Identifica o contexto de uma operação por estado salvo, área e módulo de jogo ativo.</summary>
    private (uint Serial, uint Area, uint Overlay) LiveIdentity() =>
        (SaveStateSerial ?? throw new InvalidOperationException("Indicador de sessão indisponível."),
            Read(0xA0464, 4), Read(0xB7E20, 4));

    /// <summary>Fecha o lote apenas se a sessão e a cena ainda correspondem à amostra de origem.</summary>
    private LiveBatch CompleteLive((uint Serial, uint Area, uint Overlay) identity,
        List<LiveEntry> entries, IReadOnlyList<GameWrite> writes)
    {
        foreach (var write in writes)
            entries.Add(new(write.Address, ReadBytes(ram + write.Address, write.Bytes.Length), write.Bytes));
        if (identity != LiveIdentity() || F7Open || Recording)
            throw new InvalidOperationException("A partida mudou durante a preparação.");
        // As condições de leitura preservam as premissas do cálculo. As substituições também
        // levam o valor anterior do destino para detectar conflitos antes de gravar.
        return new(identity.Serial, identity.Area, identity.Overlay, entries);
    }

    /// <summary>Informa por que a sessão não pode acompanhar efeitos contínuos com segurança.</summary>
    internal string? ContinuousBlockReason() => !profile.CanTrackStateLoads
        ? "Esta build não tem um indicador de carregamento validado para efeitos contínuos."
        : Unavailable() ?? (!F7Paused ? "Abra o painel com a partida pausada pelo F7." : null);

    /// <summary>No painel clássico, exige pausa ao ligar e permite desligar sem revalidar a cena.</summary>
    internal void SetEffect(Effect effect, bool enabled)
    {
        ObserveTimeline(Frame);
        if (enabled && ContinuousBlockReason() is { } reason)
            throw new InvalidOperationException(reason);
        Effects = enabled ? Effects | effect : Effects & ~effect;
    }

    /// <summary>Consulta a sessão de mineração antes de aceitar mudanças que contrariem uma grade em uso.</summary>
    internal Func<bool>? WinterExactLocksLoot { get; set; }

    /// <summary>Combina a disponibilidade da mina de inverno com o bloqueio exclusivo do mapa exato.</summary>
    internal string? MineBlockReason(Field field) => WinterExactLocksLoot?.Invoke() == true
        ? "A grade exata está ativa neste andar. Desligue o mapa exato e saia do andar para ajustar os minérios extras."
        : ContinuousBlockReason() ?? BlockReason(field);

    /// <summary>Andar disponível para o HUD passivo, oculto durante a pausa nativa.</summary>
    internal int? MineHudFloor() => SceneCheats.CurrentMineFloor(Read) is int floor && !F7Open &&
        Unavailable() is null && Playable() ? floor : null;

    /// <summary>Permite consultar o andar também pelo painel pausado, excluindo partidas cooperativas.</summary>
    internal int? MineExactFloor() => InMappedMine() && !LocalCoop && Unavailable() is null && Playable()
        ? SceneCheats.CurrentMineFloor(Read) : null;

    /// <summary>Confere se a tabela de inverno ainda corresponde à distribuição esperada para o mapa exato.</summary>
    internal bool WinterLootIsOriginal() => SceneCheats.OriginalMineTable(ReadMineTable());

    /// <summary>
    /// Aceita a distribuição do andar apenas se os pesos individuais forem plausíveis e a soma for 100.
    /// </summary>
    internal bool ReadExactWeights(int floor, bool winter, Span<ushort> weights)
    {
        if (floor is < 1 or > MineMap.Size || weights.Length != MineExactLayout.LootSlotCount)
            return false;
        int bytesPerFloor = weights.Length * sizeof(ushort);
        int tableOffset = winter ? SceneCheats.MineWeights : WaterfallWeights;
        byte[] table = ReadBytes(ram + tableOffset + (floor - 1) * bytesPerFloor, bytesPerFloor);
        int sum = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            ushort weight = BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(i * sizeof(ushort)));
            if (weight > 100)
                return false;
            // Na mina de inverno, as entradas consomem o saldo na ordem da tabela. A última faixa
            // útil termina em 100, mesmo se ainda houver pesos depois dela.
            weights[i] = winter ? (ushort)Math.Min(weight, 100 - sum) : weight;
            sum += weights[i];
        }
        return sum == 100;
    }

    /// <summary>Confirma a cena da cachoeira antes de interpretar pesos e achados dessa mina.</summary>
    internal bool InWaterfallMine() => SceneCheats.InWaterfallMine(Read);
    /// <summary>Confirma a cena de inverno para delimitar a validade da distribuição temporária.</summary>
    internal bool InWinterMine() => SceneCheats.InWinterMine(Read);
    /// <summary>Restringe a visita às duas minas reconhecidas pelo minimapa.</summary>
    internal bool InMappedMine() => InWaterfallMine() || InWinterMine();
    /// <summary>Contador do port para operações com estados. Ausência de suporte é distinta do valor zero.</summary>
    internal uint? SaveStateSerial => profile.CanTrackStateLoads ? Host("savestate_serial") : null;

    /// <summary>Verifica se todos os trechos validados no arquivo continuam presentes no módulo em execução.</summary>
    internal bool MineCodeMatchesLoadedImage() => profile.MineCodeCandidates.Count > 0 &&
        profile.MineCodeCandidates.Values.All(candidate =>
            ReadBytes(image + candidate.Offset, candidate.Bytes.Length).AsSpan().SequenceEqual(candidate.Bytes));

    /// <summary>
    /// Lê a posição e a geometria escavável da mina, descartando endereços inválidos e cenas em transição.
    /// </summary>
    internal MineMapSnapshot? ReadMineMap(int floor, bool allowPaused = false)
    {
        bool waterfall = InWaterfallMine();
        if (!waterfall && !InWinterMine())
            return null;

        uint? serial = SaveStateSerial;
        byte[] geometry = ReadBytes(ram + MineMap.GeometryAddress, MineMap.GeometrySize);
        Span<int> addresses = stackalloc int[MineMap.CellCount];
        int first = PortProfile.RamSize, last = 0;
        for (int cell = 0; cell < addresses.Length; cell++)
        {
            uint pointer = MineMap.QuadPointer(geometry, cell);
            if (pointer < 0x80000000 || pointer > 0x80000000u + PortProfile.RamSize - sizeof(uint) || (pointer & 3) != 0)
            {
                addresses[cell] = -1;
                continue;
            }
            int offset = (int)(pointer - 0x80000000u);
            addresses[cell] = offset;
            first = Math.Min(first, offset);
            last = Math.Max(last, offset);
        }
        // Os quadriláteros de um andar ficam próximos. Uma extensão excessiva sugere cena
        // incompatível ou em transição.
        if (first > last || last - first > 128 * 1024)
            return null;
        byte[] headers = ReadBytes(ram + first, last - first + sizeof(uint));
        Span<bool?> diggable = stackalloc bool?[MineMap.CellCount];
        for (int cell = 0; cell < addresses.Length; cell++)
            diggable[cell] = addresses[cell] < 0 ? null : (headers[addresses[cell] - first] & 8) != 0;

        byte[] state = ReadBytes(ram + MineMap.StateAddress, MineMap.StateSize);
        int x = unchecked((int)Read(0x71B00, 4)), z = unchecked((int)Read(0x71B08, 4));
        if (!(waterfall ? InWaterfallMine() : InWinterMine()) ||
            (allowPaused ? MineExactFloor() : MineHudFloor()) != floor || SaveStateSerial != serial)
            return null;
        return MineMap.Decode(floor, state, diggable, x, z);
    }

    /// <summary>
    /// Fotografia dos canteiros e do contexto de jogo usada para confirmar a rega no painel clássico.
    /// </summary>
    internal sealed record WateringPreview(ulong Frame, uint? State, uint Year, uint Season, uint Day, byte[] Field,
        IReadOnlyList<GameWrite> Writes);

    /// <summary>Calcula alterações durante a pausa sem molhar o terreno antes da confirmação.</summary>
    internal WateringPreview PreviewWatering()
    {
        if (!F7Paused)
            throw new InvalidOperationException("Abra o painel com a partida pausada pelo F7.");
        if (Unavailable() is string reason)
            throw new InvalidOperationException(reason);
        if (!FarmLoaded() || !Playable() || !OutdoorWatering.InOutdoorFarm(Read))
            throw new InvalidOperationException("Use na área externa da fazenda, fora de eventos e transições.");

        ulong frame = Frame;
        uint? state = profile.CanTrackStateLoads ? Host("savestate_serial") : null;
        uint year = Read(Catalog.Year, 2), season = Read(Catalog.Season, 2), day = Read(Catalog.Day, 2);
        if (season == 3)
            throw new InvalidOperationException("O jogo bloqueia a rega externa no inverno.");
        if (season > 3 || day >= 30)
            throw new InvalidDataException("A data da partida não pôde ser validada.");
        byte[] field = ReadBytes(ram + OutdoorWatering.FieldAddress, OutdoorWatering.FieldSize);
        if (Frame != frame || !F7Paused || (profile.CanTrackStateLoads && Host("savestate_serial") != state))
            throw new InvalidOperationException("A partida mudou durante a leitura. Abra a prévia novamente.");
        return new(frame, state, year, season, day, field, OutdoorWatering.Plan(field));
    }

    /// <summary>
    /// Recalcula a prévia em pausa e verifica o resultado da rega antes de informar a quantidade aplicada.
    /// </summary>
    internal int ApplyWatering(WateringPreview preview)
    {
        var current = PreviewWatering();
        if (current.Frame != preview.Frame || current.State != preview.State || current.Year != preview.Year ||
            current.Season != preview.Season || current.Day != preview.Day || !current.Field.AsSpan().SequenceEqual(preview.Field))
            throw new InvalidOperationException("Os canteiros ou a partida mudaram. Confira a nova prévia antes de aplicar.");
        ApplyWrites(current.Writes, verify: true);
        return current.Writes.Count;
    }

    /// <summary>
    /// Troca a tabela apenas quando o conteúdo anterior é reconhecido e difere da distribuição pedida.
    /// </summary>
    internal void SetMine(Field field, MineSettings? settings)
    {
        ObserveTimeline(Frame);
        if (MineBlockReason(field) is { } reason)
            throw new InvalidOperationException(reason);
        if (settings is { Valid: false })
            throw new InvalidDataException("Escolha pelo menos um minério e uma faixa válida de andares.");
        var table = ReadMineTable();
        if (!SceneCheats.RecognizedMineTable(table))
            throw new InvalidDataException("A tabela da mina não foi reconhecida.");
        if (settings is null ? !SceneCheats.OriginalMineTable(table) : !SceneCheats.MatchesMineTable(table, settings))
            ApplyWrites([SceneCheats.MineWrite(settings)]);
        activeMine = settings;
        restoreMine = false;
    }

    /// <summary>
    /// Traduz as condições de cena, inventário, construção ou animal em uma justificativa específica para o
    /// bloqueio.
    /// </summary>
    internal string? BlockReason(Field field, bool running = false)
    {
        if (!running && !F7Paused)
            return "Abra o painel com a partida pausada pelo F7.";
        if (Unavailable() is { } reason)
            return reason;
        if (field.Rule is LiveRule.Swim or LiveRule.Sumo)
            return GameFields.Available(field, Read) ? null : field.Rule == LiveRule.Swim
                ? "Use durante a corrida de natação, antes que alguém termine."
                : "Use durante uma rodada de sumô de galinhas, antes da primeira queda.";
        if (!FarmLoaded())
            return "Volte à partida principal para usar este cheat.";
        if (!Playable())
            return "Aguarde o fim da transição ou do evento e abra o painel novamente.";
        if (GameFields.Available(field, Read))
            return null;
        if (field.Slot > 0 && field.Slot > 1 << (1 + (int)Math.Min(Read(Catalog.Bag, 2), 2)))
            return "Amplie a mochila para acessar este espaço.";
        return field.Rule switch
        {
            LiveRule.Water => "Coloque um regador neste espaço.",
            LiveRule.Seeds => "Coloque sementes neste espaço.",
            LiveRule.Icebox or LiveRule.Utensils => "Construa a cozinha para liberar esta opção.",
            LiveRule.House or LiveRule.Barn or LiveRule.Coop or LiveRule.Greenhouse =>
                Read(field.Address, field.Width) >= field.Maximum ? "Esta construção já está no nível máximo." : "Aguarde a conclusão da obra em andamento.",
            LiveRule.Mine => "Use dentro da mina de inverno, fora de uma transição e com a tabela da mina reconhecida.",
            _ => "O animal deste espaço ainda não está na fazenda."
        };
    }

    /// <summary>
    /// Extrai apenas os bits do campo selecionado, preservando o significado de valores compartilhados.
    /// </summary>
    internal uint ReadField(Field field) => LiveCheats.ReadValue(field, Read) & field.Mask;

    /// <summary>Data, clima de hoje e previsão de amanhã na mesma linha temporal da partida.</summary>
    internal readonly record struct Forecast(uint YearSeason, uint Day, uint Today, uint Tomorrow, long Timeline)
    {
        /// <summary>Combina os dois períodos na ficha para evitar confundir o clima atual com a previsão.</summary>
        internal string Summary => $"Hoje · {Describe(Today)}   Amanhã · {Describe(Tomorrow)}";
        /// <summary>Traduz o código de clima e sinaliza dados desconhecidos sem pressupor tempo ensolarado.</summary>
        internal static string Describe(uint value) => value switch
        {
            0=>"Sol", 1=>"Chuva", 2=>"Neve", 3=>"Furacão", 4=>"Nevasca", _=>"Indisponível"
        };
    }
    /// <summary>Lembra o valor anterior à primeira edição consecutiva da previsão na mesma data.</summary>
    internal sealed record ForecastChange(Forecast Applied,uint Original)
    {
        /// <summary>
        /// Mantém a origem da sequência enquanto o estado do jogo corresponde à última confirmação.
        /// </summary>
        internal static ForecastChange? Confirm(ForecastChange? previous,Forecast before,uint newValue)
        {
            uint original=previous?.Applied==before ? previous.Original : before.Tomorrow;
            return newValue==original ? null : new(before with { Tomorrow=newValue },original);
        }
    }
    private ForecastChange? lastForecast;
    /// <summary>Lê os dois climas juntos para evitar combinar dias diferentes em leituras separadas.</summary>
    internal Forecast ForecastNow()
    {
        uint pair=Read(Catalog.Weather-2,4);
        return new(Read(Catalog.Year,4),Read(Catalog.Day,2),pair&0xFFFF,pair>>16,JourneyRestores);
    }
    /// <summary>Invalida a opção de desfazer se o jogo já mudou a previsão ou o contexto da partida.</summary>
    internal uint? ForecastUndo(Forecast state)
    {
        if (lastForecast?.Applied!=state) lastForecast=null;
        return lastForecast?.Original;
    }
    /// <summary>
    /// Registra o histórico de desfazer somente quando a nova previsão é observada no mesmo dia.
    /// </summary>
    internal void ConfirmForecast(Forecast original,uint value)
    {
        var actual=ForecastNow();
        if (actual!=(original with {Tomorrow=value}))
            throw new InvalidOperationException("A previsão ou a data mudou. Confira o clima da partida.");
        lastForecast=ForecastChange.Confirm(lastForecast,original,value);
    }
    /// <summary>
    /// Devolve a proposta e uma confirmação diferida para separar o envio da validação do clima resultante.
    /// </summary>
    internal (LiveBatch Batch,Action Confirm) PrepareForecast(Field field,uint value,bool undo)
    {
        if (field.Address!=Catalog.Weather || field.Width!=2)
            throw new InvalidOperationException("O campo não é uma previsão.");
        ObserveTimeline(Frame);
        var before=ForecastNow();
        if (before.Today>4 || before.Tomorrow>4 || before.Day>=30 || before.YearSeason>>16>3)
            throw new InvalidOperationException("Previsão indisponível. Aguarde o fim da transição.");
        if (undo)
            value=ForecastUndo(before) ?? throw new InvalidOperationException("Não há alteração para desfazer neste dia e sessão.");
        var original=ForecastUndo(before)??before.Tomorrow;
        var batch=PrepareLive(field,value,true);
        if (ForecastNow()!=before)
            throw new InvalidOperationException("O dia mudou. Confira a previsão antes de aplicar.");
        return (batch,()=>ConfirmForecast(before with { Tomorrow=original },value));
    }

    /// <summary>Restringe o conflito aos efeitos realmente ligados para o campo solicitado.</summary>
    internal Effect ConflictingEffect(Field field) => Effects & EffectSettings.Conflict(field);

    /// <summary>Aplica o campo durante a pausa e respeita a escolha de desligar um efeito conflitante.</summary>
    internal void Apply(Field field, uint value, Effect disable = Effect.None)
    {
        ObserveTimeline(Frame);
        if (BlockReason(field) is { } reason)
            throw new InvalidOperationException(reason);
        Effect conflict = ConflictingEffect(field);
        if (conflict != Effect.None && conflict != disable)
            throw new InvalidOperationException($"Desligue {PanelCatalog.EffectName(conflict)} para aplicar esta alteração.");
        Forecast? forecast=field.Address==Catalog.Weather ? ForecastNow() : null;
        ApplyWrites(GameFields.Prepare(field, value, Read));
        Effects &= ~conflict;
        if (forecast is { } prior) ConfirmForecast(prior,value);
    }

    /// <summary>
    /// Preserva os valores anteriores para tentar reverter uma alteração incompleta se uma escrita falhar.
    /// </summary>
    private void ApplyWrites(IReadOnlyList<GameWrite> writes, bool verify = false)
    {
        var original = writes.Select(w => new GameWrite(w.Address, ReadBytes(ram + w.Address, w.Bytes.Length))).ToArray();
        int attempted = 0;
        try
        {
            foreach (var write in writes)
            {
                // Inclua a tentativa atual na recuperação, pois uma falha pode ocorrer após escrita parcial.
                attempted++;
                WriteRam(write.Address, write.Bytes);
                if (verify && !ReadBytes(ram + write.Address, write.Bytes.Length).AsSpan().SequenceEqual(write.Bytes))
                    throw new InvalidOperationException("A rega não pôde ser confirmada na memória do jogo.");
            }
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            bool restored = true;
            for (int i = attempted - 1; i >= 0; i--)
            {
                try { WriteRam(original[i].Address, original[i].Bytes); }
                catch (Win32Exception) { restored = false; }
            }
            if (!restored)
                throw new InvalidOperationException("A alteração falhou e a restauração completa da memória não pôde ser confirmada.", error);
            throw;
        }
    }

    /// <summary>
    /// Avança efeitos no máximo uma vez por quadro, suspendendo mudanças durante pausas e transições.
    /// </summary>
    internal void Tick()
    {
        ulong frame = Frame;
        ObserveTimeline(frame);
        if (frame == lastFrame)
            return;
        lastFrame = frame;
        if (Effects == Effect.None && activeMine is null && !restoreMine)
            return;
        if (Unavailable() is not null || !FarmLoaded() || !Playable() || F7Open)
            return;
        UpdateMine();

        if (Effects.HasFlag(Effect.Clock))
            UpdateClock();
        if (Effects.HasFlag(Effect.Materials))
            foreach (int address in EffectSettings.MaterialAddresses)
                SetHalf(ram + address, Settings.Materials);
        if (Effects.HasFlag(Effect.Weather))
        {
            uint weather = Read(Catalog.Weather, 2);
            if (Settings.AvoidStorm(weather))
                SetHalf(ram + Catalog.Weather, 0);
        }
        if (Effects.HasFlag(Effect.Water))
        {
            Refill(0x71A84);
            int slots = 1 << (1 + (int)Math.Min(Read(Catalog.Bag, 2), 2));
            for (int i = 0; i < slots; i++)
                Refill(0x71A90 + 6 * i);
        }

        if ((Effects & (Effect.Stamina | Effect.Bag | Effect.Tools)) != Effect.None)
        {
            ApplyPlayerEffects(ram + 0x71A00);
            if (LocalCoop && Host("placed") != 0 && Host("away") == 0)
                ApplyPlayerEffects(image + profile["me"]);
        }
    }

    /// <summary>
    /// Mantém o minuto selecionado sem reaplicar a virada do dia quando o relógio passa das 05:59.
    /// </summary>
    private void UpdateClock()
    {
        if (Read(ClockFrames, 4) != 0)
            WriteRam(ClockFrames, ZeroWord);
        uint year = Read(Catalog.Year, 2), season = Read(Catalog.Season, 2), day = Read(Catalog.Day, 2),
            now = Read(Catalog.Time, 2);
        uint minute = Settings.ClockMinute ?? now;
        if (clock is { } target)
        {
            bool sameDay = target.Year == year && target.Season == season && target.Day == day;
            // O dia começa às 06:00. Forçar 05:59 depois dessa virada avançaria a data repetidamente.
            if (!sameDay && target.Minute == 359 && Settings.ClockMinute == 359)
            {
                Effects &= ~Effect.Clock;
                return;
            }
            if (sameDay && (now == (target.Minute + 1) % 1440 || Settings.ClockMinute.HasValue))
                minute = target.Minute;
        }
        clock = (year, season, day, minute);
        if (minute != now && minute < 1440)
        {
            SetHalf(ram + Catalog.Time, minute);
            SetHalf(ram + Catalog.Hour, minute / 60);
            SetHalf(ram + Catalog.Hour + 2, minute % 60);
            SetHalf(ram + Catalog.Hour + 4, (minute / 60 + 18) % 24);
            SetHalf(ram + Catalog.Hour + 6, minute % 60);
        }
    }

    /// <summary>
    /// Observa restaurações e mudanças de dia para invalidar apenas os controles que perderam o contexto.
    /// </summary>
    private void ObserveTimeline(ulong frame)
    {
        uint? serial = profile.CanTrackStateLoads ? Host("savestate_serial") : null;
        uint result = serial.HasValue && serial != stateSerial ? Host("savestate_result") : 0;
        bool loaded = TimelineRestored(observedFrame, frame, stateSerial, serial, result);
        if (loaded)
            JourneyRestores++;
        if (loaded || lastForecast is { } recorded && (Read(0xB7E20,4)==12 || Demo ||
            recorded.Applied.Day!=Read(Catalog.Day,2) || recorded.Applied.YearSeason!=Read(Catalog.Year,4)))
            lastForecast=null;
        observedFrame = frame;
        stateSerial = serial;
        // O carregamento do diário passa pelo título. Abrir a tela de cartão para salvar durante
        // a partida usa o mesmo módulo e, por si só, deve preservar os efeitos ativos.
        if (loaded || ((Effects != Effect.None || activeMine is not null) && (Read(0xB7E20, 4) == 12 || Demo)))
        {
            Effects = Effect.None;
            activeMine = null;
            restoreMine = true;
        }
        if (activeMine is not null && !SceneCheats.InWinterMine(Read))
        {
            activeMine = null;
            restoreMine = true;
        }
    }

    /// <summary>
    /// Distingue o carregamento de um estado do avanço normal da partida e da criação de um novo estado.
    /// </summary>
    internal static bool TimelineRestored(ulong? previousFrame, ulong frame, uint? previousSerial, uint? serial, uint result) =>
        (previousFrame.HasValue && frame < previousFrame.Value) ||
        (serial.HasValue && serial != previousSerial && result == SaveStateLoaded);

    /// <summary>Lê de uma vez a tabela de pesos de inverno usada na comparação e na restauração.</summary>
    private byte[] ReadMineTable() => ReadBytes(ram + SceneCheats.MineWeights, SceneCheats.MineTableSize);

    /// <summary>
    /// Reconcilia a distribuição dos minérios com o estado da visita somente em andares estáveis.
    /// </summary>
    private void UpdateMine()
    {
        if (activeMine is null && !restoreMine)
            return;
        if (SceneCheats.InWinterMine(Read) && !SceneCheats.StableMineFloor(Read))
            return;
        var table = ReadMineTable();
        if (activeMine is { } settings && SceneCheats.MatchesMineTable(table, settings))
            return;
        if (SceneCheats.RecognizedMineTable(table))
        {
            if (activeMine is not null || !SceneCheats.OriginalMineTable(table))
                ApplyWrites([SceneCheats.MineWrite(activeMine)]);
        }
        else
        {
            activeMine = null;
        }
        restoreMine = false;
    }

    /// <summary>Repõe água apenas se a posição ainda contiver um regador.</summary>
    private void Refill(int slot)
    {
        if (LiveCheats.IsWateringCan(Read(slot, 2)))
            SetHalf(ram + slot + 4, Settings.Water);
    }

    /// <summary>Reaplica energia, capacidade e experiência na estrutura de um jogador elegível.</summary>
    private void ApplyPlayerEffects(nint player)
    {
        if (Effects.HasFlag(Effect.Stamina))
        {
            uint max = (uint)ReadAt(player + 0x14, 2);
            if (max is >= 1 and <= 200)
            {
                SetHalf(player + 0x12, max);
                SetHalf(player + 0x16, 0);
            }
        }
        if (Effects.HasFlag(Effect.Bag))
            SetHalf(player + 0x1E, 2);
        if (Effects.HasFlag(Effect.Tools))
            for (int offset = 0x40; offset <= 0x48; offset += 2)
                SetHalf(player + offset, ushort.MaxValue);
    }

    /// <summary>Evita regravar o campo quando a partida já contém o valor solicitado.</summary>
    private void SetHalf(nint address, uint value)
    {
        if (ReadAt(address, 2) != value)
            WriteAt(address, [(byte)value, (byte)(value >> 8)]);
    }

    /// <summary>Lê um símbolo do executável resolvido pelo perfil da instalação atual.</summary>
    private uint Host(string symbol, int width = 4) => (uint)ReadAt(image + profile[symbol], width);
    /// <summary>Lê um campo relativo à RAM lógica do jogo, com largura em bytes.</summary>
    internal uint Read(int address, int length) => (uint)ReadAt(ram + address, length);

    /// <summary>
    /// Lê um escalar na ordem de bytes do jogo e rejeita resultados parciais do sistema operacional.
    /// </summary>
    private ulong ReadAt(nint address, int length)
    {
        if (!ReadProcessMemory(handle, address, readBuffer, (nuint)length, out nuint read) || read != (nuint)length)
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "A leitura dos dados do jogo falhou.");
        return length switch
        {
            1 => readBuffer[0],
            2 => BinaryPrimitives.ReadUInt16LittleEndian(readBuffer),
            4 => BinaryPrimitives.ReadUInt32LittleEndian(readBuffer),
            8 => BinaryPrimitives.ReadUInt64LittleEndian(readBuffer),
            _ => throw new ArgumentOutOfRangeException(nameof(length))
        };
    }

    /// <summary>Exige uma leitura completa do bloco antes de entregá-lo aos decodificadores.</summary>
    private byte[] ReadBytes(nint address, int length)
    {
        var bytes = new byte[length];
        if (!ReadProcessMemory(handle, address, bytes, (nuint)length, out nuint read) || read != (nuint)length)
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "A leitura dos dados do jogo falhou.");
        return bytes;
    }

    /// <summary>Garante que o intervalo completo da alteração se encontra na RAM do jogo.</summary>
    private void WriteRam(int address, byte[] bytes)
    {
        if (address < 0 || address > PortProfile.RamSize - bytes.Length)
            throw new InvalidDataException("Campo fora da RAM do jogo.");
        WriteAt(ram + address, bytes);
    }

    /// <summary>Exige transferência completa. Em uma sessão de consulta o Windows só concede acesso de leitura.</summary>
    private void WriteAt(nint address, byte[] bytes)
    {
        if (!WriteProcessMemory(handle, address, bytes, (nuint)bytes.Length, out nuint written) || written != (nuint)bytes.Length)
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "A atualização dos dados do jogo falhou.");
    }

    /// <summary>
    /// Tenta restaurar a distribuição temporária de minérios quando a partida permite e sempre libera os
    /// recursos locais.
    /// </summary>
    public void Dispose()
    {
        try
        {
            if ((activeMine is not null || restoreMine) && Alive && Unavailable() is null && FarmLoaded() && Playable())
            {
                activeMine = null;
                restoreMine = true;
                UpdateMine();
            }
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException) { }
        finally
        {
            handle.Dispose();
            process.Dispose();
        }
    }

    /// <summary>Abre o identificador descartável com os direitos definidos pelo modo da sessão.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int processId);

    /// <summary>Devolve a quantidade lida para que a sessão recuse blocos incompletos.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(SafeProcessHandle process, nint address, [Out] byte[] bytes, nuint size, out nuint read);

    /// <summary>Informa a quantidade efetivamente transferida para detectar escritas parciais do lote.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(SafeProcessHandle process, nint address, byte[] bytes, nuint size, out nuint written);
}
