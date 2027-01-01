using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Coordena a ativação por visita e a passagem entre andares sem trocar os achados durante a escavação.
/// </summary>
internal sealed class MineExactSession(MineExactConnection connection, bool allowExact, bool allowCommands) : IDisposable
{
    private const int CollectedFlags = 0x6C844, PendingItemFlags = 0x6C87C;
    private const uint WaterfallBerry = 2, WinterBerry = 4, WinterSpecial = 1;
    // Uma visita pode conter vários andares. O estágio muda ao gerar um terreno, mesmo se o
    // número do andar se repetir. A revisão pendente identifica apenas o último pedido enviado.
    private uint visit;
    private uint attemptedStage;
    private uint pending;
    private bool stopping;
    private uint failedStage;

    /// <summary>A solicitação de ativação ainda aguarda resposta. Não contar a grade como confirmada.</summary>
    internal bool PendingEnable => pending != 0 && !stopping;

    /// <summary>Identifica a instância que pode receber as propostas desta visita.</summary>
    internal int ProcessId => connection.ProcessId;
    /// <summary>O mesmo canal atende às edições ao vivo em cenas sem relação com mineração.</summary>
    internal bool LiveReady => allowCommands && connection.LiveReady;
    /// <summary>Indica se o executor ainda precisa confirmar o lote anterior.</summary>
    internal bool LiveBusy => connection.LiveBusy;
    /// <summary>Verifica a disponibilidade da sessão antes de publicar uma edição geral.</summary>
    internal uint SendLive(LiveBatch batch) => LiveReady ? connection.SendLive(batch)
        : throw new InvalidOperationException("Comandos sem pausa indisponíveis nesta sessão.");
    /// <summary>Consulta somente a revisão solicitada. Nulo indica ausência de confirmação correspondente.</summary>
    internal uint? LiveResult(uint revision) => connection.LiveResult(revision);
    /// <summary>
    /// Bloqueia mudanças na distribuição de inverno enquanto a grade correspondente está em uso ou em
    /// trânsito.
    /// </summary>
    internal bool LocksWinterLoot => connection.Read() is { Area: SceneCheats.WinterMineArea } state &&
        (pending != 0 || state.State is MineLayerState.Exact or MineLayerState.Stopping);

    /// <summary>Traduz o estado confirmado da camada em ações disponíveis e orientações para o painel.</summary>
    internal MineExactUiState ReadUi(GameSession game)
    {
        if (!allowExact)
            return new(false, false, "O modo exato aguarda validação para esta build. O minimapa informativo continua disponível.");
        var state = connection.Read();
        if (state is null)
            return new(false, false, "A camada do modo exato ainda não respondeu. Confira se o Vulkan está ativo nesta sessão.");
        if (state.State == MineLayerState.Unavailable)
            return new(false, false, "Modo exato indisponível nesta sessão do jogo.");
        if (IsStopping(state))
            return new(true, true, "A grade permanece neste andar. O sorteio normal volta ao sair dele.");
        if (state.State == MineLayerState.Exact)
            return new(true, false, $"Mapa exato ativo no {state.Floor}º andar desta visita.");
        if (pending != 0)
            return new(true, false, "Grade enviada. Aguardando confirmação do jogo.");
        if (game.InWinterMine() && !game.WinterLootIsOriginal())
            return new(false, false, "Desligue Minérios e andares da mina de inverno para usar o sorteio original no mapa exato.");
        if (failedStage != 0 && failedStage == state.Stage)
            return new(false, false, "O jogo recusou a grade. O sorteio normal continua neste andar.",
                state.State == MineLayerState.Ready && game.MineExactFloor() == state.Floor);
        if (state.State == MineLayerState.Ready && game.MineExactFloor() == state.Floor)
            return new(false, false, "Ative antes de escavar. O complemento vai sortear os achados e a escada deste andar.", true);
        return new(false, false, "Disponível em um andar intacto da mina, no modo solo.");
    }

    /// <summary>
    /// Exige que a instância, o perfil e o andar intacto correspondam à leitura antes de ativar o sorteio da
    /// visita.
    /// </summary>
    internal void Enable(GameSession game)
    {
        if (!allowExact || !game.MineCodeMatchesLoadedImage())
            throw new InvalidOperationException("Os dados da mina divergem do perfil. O sorteio original foi mantido.");
        var state = connection.Read();
        if (state is not { State: MineLayerState.Ready } || state.Visit == 0 || state.Stage == 0 ||
            game.ProcessId != ProcessId || game.MineExactFloor() != state.Floor)
            throw new InvalidOperationException("O jogo ainda não confirmou um andar intacto para ativar o mapa exato.");

        if (!TryApply(game, state))
            throw new InvalidOperationException("A geometria ou a tabela de achados deste andar ainda não pôde ser validada.");

        visit = state.Visit;
        stopping = false;
        failedStage = 0;
    }

    /// <summary>
    /// Cancela a geração de grades futuras e conserva a grade aceita até o jogador sair do andar.
    /// </summary>
    internal void Disable()
    {
        var state = connection.Read();
        // Cancele a renovação local antes de aguardar a resposta do jogo. Caso contrário, uma
        // troca rápida de andar poderia iniciar outra grade durante o desligamento.
        visit = 0;
        failedStage = 0;
        if (state is not null && (pending != 0 || state.State == MineLayerState.Exact))
        {
            pending = connection.Send(MineLayerCommand.Stop, state.Stage);
            stopping = true;
        }
    }

    /// <summary>
    /// Acompanha confirmações e só tenta gerar a próxima grade quando o estágio mudou dentro da mesma visita.
    /// </summary>
    internal void Tick(GameSession game)
    {
        if (!allowExact || game.ProcessId != ProcessId || connection.Read() is not { } state)
            return;
        // O envio só indica que a mensagem foi publicada. A confirmação da mesma revisão informa
        // se a camada aceitou a proposta para o terreno que ainda estava carregado.
        if (pending != 0 && state.Command == pending)
        {
            if (!stopping && state.State != MineLayerState.Exact)
            {
                visit = 0;
                failedStage = attemptedStage;
            }
            pending = 0;
        }
        if (stopping && state.State != MineLayerState.Stopping && pending == 0)
            stopping = false;

        if (state.Visit != visit || state.State == MineLayerState.Unavailable)
            visit = 0;
        // Um novo sorteio automático exige uma visita já autorizada e um estágio ainda não tentado.
        if (visit != 0 && pending == 0 && state.State == MineLayerState.Ready &&
            state.Stage != attemptedStage && !game.F7Open && game.MineExactFloor() == state.Floor)
            _ = TryApply(game, state);
    }

    /// <summary>Retorna apenas a grade confirmada para a mina e o número de andar consultados.</summary>
    internal (MineExactLayout? Layout, bool Stopping) Map(int floor, bool winter = false)
    {
        var state = connection.Read();
        return state?.Layout is { } layout && layout.Floor == floor && layout.Winter == winter
            ? (layout, IsStopping(state)) : (null, false);
    }

    /// <summary>Inclui o intervalo entre o pedido de parada e a confirmação recebida da camada.</summary>
    private bool IsStopping(MineLayerStatus state) => state.State == MineLayerState.Stopping ||
        stopping && pending != 0;

    /// <summary>
    /// Combina geometria e pesos originais do andar com o estado dos achados únicos antes de enviar a grade.
    /// </summary>
    private bool TryApply(GameSession game, MineLayerStatus state)
    {
        bool winter = state.Area == SceneCheats.WinterMineArea;
        if (winter ? !game.InWinterMine() || !game.WinterLootIsOriginal() :
            state.Area != SceneCheats.WaterfallMineArea || !game.InWaterfallMine())
            return false;
        if (game.ReadMineMap(state.Floor, allowPaused: true) is not { } map)
            return false;

        Span<ushort> weights = stackalloc ushort[MineExactLayout.LootSlotCount];
        if (!game.ReadExactWeights(state.Floor, winter, weights))
            return false;

        Span<byte> entropy = stackalloc byte[sizeof(uint)];
        RandomNumberGenerator.Fill(entropy);
        // Um item já sorteado e ainda pendente também deve impedir uma segunda oferta na mesma mina.
        uint flags = game.Read(CollectedFlags, 4) | game.Read(PendingItemFlags, 4);
        bool berryAlreadyRolled = (flags & (winter ? WinterBerry : WaterfallBerry)) != 0;
        var layout = MineExactLayout.Generate(map, weights, BinaryPrimitives.ReadUInt32LittleEndian(entropy),
            berryAlreadyRolled, winter, specialAlreadyRolled: (flags & WinterSpecial) != 0);
        if (layout is null)
            return false;

        // Guarde a revisão da proposta. O minimapa usa apenas a grade devolvida pela camada.
        pending = connection.Send(MineLayerCommand.Apply, state.Stage, layout);
        attemptedStage = state.Stage;
        return true;
    }

    /// <summary>Solicita a parada antes de liberar o canal, inclusive se a conexão falhar durante a saída.</summary>
    public void Dispose()
    {
        try { Disable(); }
        finally { connection.Dispose(); }
    }
}
