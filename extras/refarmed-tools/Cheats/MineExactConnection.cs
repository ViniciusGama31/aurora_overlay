using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Estados publicados pela camada nativa. Os valores numéricos fazem parte do protocolo binário.
/// </summary>
internal enum MineLayerState : uint
{
    /// <summary>Valor inicial, anterior à primeira publicação de estado da camada.</summary>
    Waiting,
    /// <summary>O jogo mantém o sorteio normal, sem uma grade exata confirmada.</summary>
    Normal,
    /// <summary>A grade aceita determina os achados deste andar.</summary>
    Exact,
    /// <summary>A grade continua válida até a saída do andar.</summary>
    Stopping,
    /// <summary>A camada informou uma condição incompatível com o modo exato.</summary>
    Unavailable,
    /// <summary>Terreno intacto e elegível para receber uma proposta de grade.</summary>
    Ready
}
/// <summary>Comandos do mapa exato, distintos dos lotes de alterações comuns.</summary>
internal enum MineLayerCommand : uint
{
    /// <summary>Submete a grade para validação no estágio informado.</summary>
    Apply = 1,
    /// <summary>Solicita o encerramento do modo exato quando o jogador sair do andar.</summary>
    Stop
}

/// <summary>
/// Leitura estável da camada para uma visita, andar e revisão, com grade apenas quando já confirmada.
/// </summary>
internal sealed record MineLayerStatus(MineLayerState State, uint Stage, int Floor, uint Command,
    uint Reason, uint Visit, uint Area, MineExactLayout? Layout);

// Cada processo iniciado pelo Aurora tem um mapeamento próprio. Os dois lados publicam
// mensagens completas com contadores separados para evitar a leitura de grades parciais.
/// <summary>
/// Canal compartilhado por instância do jogo. As revisões de grade e de comandos ao vivo são independentes.
/// </summary>
internal sealed class MineExactConnection : IDisposable
{
    internal const string LayerName = "VK_LAYER_REFarmed_MineExact";
    private const string MappingVariable = "REFARMED_MINE_MAPPING";
    private const uint Magic = 0x454E494D;
    // Contrato compartilhado com MineExactLayer/mine_exact.c, em bytes. Mantenha os limites,
    // a versão e a ordem dos campos em sincronia com o leitor nativo.
    private const int LiveOffset = 256, LiveHeader = 48, LiveCapacity = 65536;
    private const int MappingSize = LiveOffset + LiveHeader + LiveCapacity, CommandOffset = 8, StatusOffset = 128;
    private readonly string name = $"Local\\Refarmed.MineExact.{Guid.NewGuid():N}";
    private readonly MemoryMappedFile mapping;
    private readonly MemoryMappedViewAccessor view;
    private readonly string layerDirectory;
    private readonly byte[] grid = new byte[MineMap.CellCount];
    private uint sequence;
    private uint lastStatusSequence;
    private MineLayerStatus? last;
    private uint liveSequence;
    /// <summary>Indica que o executor confirmou a inicialização no processo criado pelo Aurora.</summary>
    internal bool LiveReady => view.ReadUInt32(LiveOffset + 36) == 1;
    /// <summary>Um novo lote só pode ocupar a área compartilhada após a resposta à última revisão enviada.</summary>
    internal bool LiveBusy => liveSequence != 0 && view.ReadUInt32(LiveOffset + 4) != liveSequence;

    /// <summary>Identifica a instância associada após a inicialização pelo launcher.</summary>
    internal int ProcessId { get; private set; }

    /// <summary>Inicializa os dados de identificação da conexão antes de iniciar a instância associada.</summary>
    internal MineExactConnection(string layerDirectory)
    {
        this.layerDirectory = Path.GetFullPath(layerDirectory);
        if (!FilesPresent(this.layerDirectory))
            throw new FileNotFoundException("Os arquivos da camada Vulkan do modo exato não foram encontrados.");

        mapping = MemoryMappedFile.CreateNew(name, MappingSize);
        try
        {
            view = mapping.CreateViewAccessor(0, MappingSize);
            view.Write(0, Magic);
            view.Write(4, 3u);
            view.Write(LiveOffset + 32, 1u);
        }
        catch
        {
            mapping.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Confere os arquivos essenciais da camada antes de oferecer as operações que dependem dela.
    /// </summary>
    internal static bool FilesPresent(string directory) =>
        File.Exists(Path.Combine(directory, LayerName + ".json")) &&
        File.Exists(Path.Combine(directory, "RefarmedMineExact.dll"));

    /// <summary>
    /// Configura a camada Vulkan no ambiente do processo a iniciar, sem alterar a preferência global do
    /// Windows.
    /// </summary>
    internal void ConfigureLaunch(ProcessStartInfo options, string? storage = null)
    {
        options.Environment[MappingVariable] = name;
        AddEnvironmentEntry(options, "VK_LAYER_PATH", LayerForLaunch(layerDirectory,storage));
        AddEnvironmentEntry(options, "VK_INSTANCE_LAYERS", LayerName);
    }

    // Carregadores antigos podem ignorar pastas com acentos. Quando necessário, separe os
    // dois arquivos por conteúdo no cache local e confira ambos em toda inicialização.
    /// <summary>
    /// Resolve uma pasta compatível com a camada para caminhos que contêm caracteres acentuados.
    /// </summary>
    internal static string LayerForLaunch(string directory, string? storage)
    {
        string preferred=VulkanDirectory(directory);
        static bool Plain(string path)=>path.All(char.IsAscii) && !path.Contains(';');
        if (Plain(preferred) || string.IsNullOrEmpty(storage)) return preferred;
        try
        {
            const string dll="RefarmedMineExact.dll";
            const string manifest=LayerName+".json";
            string root=Path.Combine(Path.GetFullPath(storage),"vulkan");
            if(!Plain(root)) return preferred;
            string Digest(string path)
            {
                using var stream=File.OpenRead(path);
                return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
            }
            string module=Digest(Path.Combine(directory,dll)), json=Digest(Path.Combine(directory,manifest));
            string destination=Path.Combine(root,module[..24]+"-"+json[..24]);
            Directory.CreateDirectory(destination);
            foreach(string file in new[]{dll,manifest})
            {
                string target=Path.Combine(destination,file);
                if(!File.Exists(target)) File.Copy(Path.Combine(directory,file),target);
                if(Digest(target)!=(file==dll?module:json)) return preferred;
            }
            if(Directory.EnumerateFileSystemEntries(destination).Count()!=2) return preferred;
            return destination;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            // Mesmo sem cache, carregadores modernos podem usar diretamente o caminho Unicode.
            return preferred;
        }
    }

    // Alguns carregadores interpretam VK_LAYER_PATH na página de códigos local.
    // Aceite um caminho curto em ASCII apenas se ele voltar à pasta do mesmo pacote.
    /// <summary>Seleciona um caminho compatível para o carregador Vulkan quando necessário.</summary>
    internal static string VulkanDirectory(string directory)
    {
        if (!OperatingSystem.IsWindows() || directory.All(char.IsAscii) || !FilesPresent(directory))
            return directory;
        var path = new StringBuilder(32768);
        uint size = GetShortPathNameW(directory, path, (uint)path.Capacity);
        if (size == 0 || size >= path.Capacity)
            return directory;
        string alias = path.ToString();
        if (!alias.All(char.IsAscii) || alias.Contains(';') || !FilesPresent(alias))
            return directory;
        path.Clear();
        size = GetLongPathNameW(alias, path, (uint)path.Capacity);
        if (size == 0 || size >= path.Capacity)
            return directory;
        string expanded = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.ToString()));
        string original = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        return string.Equals(expanded, original, StringComparison.OrdinalIgnoreCase) ? alias : directory;
    }

    /// <summary>Consulta um caminho curto para carregadores Vulkan com limitações de codificação.</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetShortPathNameW(string path, StringBuilder shortPath, uint capacity);
    /// <summary>Expande o nome curto para verificar se ele ainda identifica a pasta de origem.</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetLongPathNameW(string path, StringBuilder longPath, uint capacity);

    /// <summary>Acrescenta o componente da sessão sem descartar as entradas Vulkan herdadas.</summary>
    private static void AddEnvironmentEntry(ProcessStartInfo options, string variable, string entry)
    {
        options.Environment.TryGetValue(variable, out string? current);
        options.Environment[variable] = string.IsNullOrEmpty(current) ? entry : $"{entry};{current}";
    }

    /// <summary>Vincula a conexão à instância do jogo criada pelo launcher.</summary>
    internal void Bind(int processId) => ProcessId = processId;

    /// <summary>
    /// Só aceita uma revisão par estável antes e depois da cópia. Em caso de concorrência preserva o último
    /// estado completo.
    /// </summary>
    internal MineLayerStatus? Read()
    {
        uint before = view.ReadUInt32(StatusOffset);
        if (before == 0 || before == lastStatusSequence || (before & 1) != 0)
            return last;

        Thread.MemoryBarrier();
        uint area = view.ReadUInt32(120);
        var state = (MineLayerState)view.ReadUInt32(132);
        uint stage = view.ReadUInt32(136);
        int floor = view.ReadInt32(140);
        uint command = view.ReadUInt32(144), reason = view.ReadUInt32(148), visit = view.ReadUInt32(252);
        if (state is MineLayerState.Exact or MineLayerState.Stopping)
            view.ReadArray(152, grid, 0, grid.Length);
        Thread.MemoryBarrier();
        // A estrutura pode ter sido republicada enquanto a grade era copiada. Só substitua o cache
        // se as duas leituras delimitarem exatamente a mesma revisão.
        if (before != view.ReadUInt32(StatusOffset))
            return last;

        MineExactLayout? layout = state is MineLayerState.Exact or MineLayerState.Stopping
            ? MineExactLayout.ReadCommitted(floor, grid, winter: area == SceneCheats.WinterMineArea) : null;
        lastStatusSequence = before;
        return last = new(state, stage, floor, command, reason, visit, area, layout);
    }

    /// <summary>
    /// Publica primeiro a revisão ímpar de preparação e, depois dos dados, a revisão par que autoriza a
    /// leitura.
    /// </summary>
    internal uint Send(MineLayerCommand command, uint stage, MineExactLayout? layout = null)
    {
        // Reserve o zero para o canal ainda sem mensagem, inclusive quando o contador der a volta.
        sequence = sequence == uint.MaxValue - 1 ? 2 : sequence + 2;
        view.Write(CommandOffset, sequence - 1);
        Thread.MemoryBarrier();
        view.Write(12, (uint)command);
        view.Write(16, stage);
        if (layout is not null)
        {
            for (int index = 0; index < grid.Length; index++)
                grid[index] = (byte)layout.Tiles[index];
            view.WriteArray(20, grid, 0, grid.Length);
        }
        Thread.MemoryBarrier();
        view.Write(CommandOffset, sequence);
        return sequence;
    }

    /// <summary>
    /// Envia as condições e substituições no canal de comandos e retorna a revisão que o painel deverá
    /// acompanhar.
    /// </summary>
    internal uint SendLive(LiveBatch batch)
    {
        if (!LiveReady || LiveBusy)
            throw new InvalidOperationException("O executor ao vivo não está pronto ou já possui um comando pendente.");
        byte[] data = batch.Encode();
        if (data.Length > LiveCapacity)
            throw new InvalidOperationException("A alteração excede o limite do executor ao vivo.");
        liveSequence = liveSequence == uint.MaxValue - 1 ? 2 : liveSequence + 2;
        view.Write(LiveOffset, liveSequence - 1);
        Thread.MemoryBarrier();
        view.Write(LiveOffset + 12, batch.Serial);
        view.Write(LiveOffset + 16, batch.Area);
        view.Write(LiveOffset + 20, batch.Overlay);
        view.Write(LiveOffset + 24, (uint)data.Length);
        view.Write(LiveOffset + 28, (uint)batch.Entries.Count);
        view.WriteArray(LiveOffset + LiveHeader, data, 0, data.Length);
        Thread.MemoryBarrier();
        view.Write(LiveOffset, liveSequence);
        return liveSequence;
    }

    /// <summary>
    /// Identifica respostas da solicitação atual para não confundi-las com o resultado da operação anterior.
    /// </summary>
    internal uint? LiveResult(uint revision) => view.ReadUInt32(LiveOffset + 4) == revision
        ? view.ReadUInt32(LiveOffset + 8) : null;

    /// <summary>Libera a visualização antes do mapeamento que a mantém.</summary>
    public void Dispose()
    {
        view.Write(LiveOffset + 32, 0u);
        view.Dispose();
        mapping.Dispose();
    }
}
