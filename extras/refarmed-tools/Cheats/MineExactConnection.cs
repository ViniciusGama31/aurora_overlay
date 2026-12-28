using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Estados publicados pela camada nativa. Os valores numéricos fazem parte do protocolo binário.
/// </summary>
internal enum MineLayerState : uint { Waiting, Normal, Exact, Stopping, Unavailable, Ready }
/// <summary>Comandos do mapa exato, distintos dos lotes de alterações comuns.</summary>
internal enum MineLayerCommand : uint { Apply = 1, Stop }

/// <summary>
/// Leitura estável da camada para uma visita, andar e revisão, com grade apenas quando já confirmada.
/// </summary>
internal sealed record MineLayerStatus(MineLayerState State, uint Stage, int Floor, uint Command,
    uint Reason, uint Visit, uint Area, MineExactLayout? Layout);

// One mapping per ReFarmed process started with the explicit layer. The two writers have separate
// sequence counters and publish whole messages, so neither side can apply a partially read grid.
/// <summary>
/// Canal compartilhado por instância do jogo. As revisões de grade e de comandos ao vivo são independentes.
/// </summary>
internal sealed class MineExactConnection : IDisposable
{
    internal const string LayerName = "VK_LAYER_REFarmed_MineExact";
    private const string MappingVariable = "REFARMED_MINE_MAPPING";
    private const uint Magic = 0x454E494D;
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
    internal bool LiveReady => view.ReadUInt32(LiveOffset + 36) == 1;
    internal bool LiveBusy => liveSequence != 0 && view.ReadUInt32(LiveOffset + 4) != liveSequence;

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

    // A legacy loader can start the game but silently skip a non-ASCII directory.
    // Only the two packaged files go into Aurora's user-owned cache. Use a
    // content-specific directory and verify both files before every launch.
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
            // Failing to cache should not prevent a modern loader from using Unicode.
            return preferred;
        }
    }

    // Some older Windows Vulkan loaders interpret VK_LAYER_PATH in an ANSI code page.
    // Use an existing ASCII alias only if it round-trips to this exact package.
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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetShortPathNameW(string path, StringBuilder shortPath, uint capacity);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetLongPathNameW(string path, StringBuilder longPath, uint capacity);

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
