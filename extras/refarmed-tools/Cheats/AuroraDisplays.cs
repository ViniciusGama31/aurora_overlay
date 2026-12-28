using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Preferências de exibição por identidade de monitor. IDs vazios permitem a escolha inicial automática.
/// </summary>
internal sealed record DisplayChoice(bool Dual = false, string GameId = "", string PanelId = "")
{
    /// <summary>Caminho da preferência de telas por usuário, compartilhado pelo launcher e pela aba Ajustes.</summary>
    private static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RefarmedTools", "display.json");

    /// <summary>Lê a preferência do usuário atual no diretório local do Aurora.</summary>
    internal static DisplayChoice Load() => Load(SettingsFile);

    /// <summary>
    /// Recupera a configuração local. Arquivo ausente, inválido ou inacessível volta ao modo integrado.
    /// </summary>
    internal static DisplayChoice Load(string file)
    {
        try
        {
            var choice = JsonSerializer.Deserialize<DisplayChoice>(File.ReadAllText(file));
            return choice is { GameId: not null, PanelId: not null } ? choice : new();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    /// <summary>Grava a seleção de telas para a próxima abertura do launcher.</summary>
    internal void Save() => Save(SettingsFile);

    /// <summary>Publica o JSON somente após gravar o arquivo temporário por inteiro no mesmo diretório.</summary>
    internal void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, file, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}

/// <summary>
/// Geometria em pixels da área de trabalho virtual. Bounds inclui a barra de tarefas e Work a exclui.
/// </summary>
internal sealed record AuroraDisplay(string Id, string Name, Native.Rect Bounds, Native.Rect Work, bool Primary)
{
    /// <summary>Largura total do monitor em pixels, inclusive quando a origem da tela é negativa.</summary>
    private int Width => Bounds.Right - Bounds.Left;
    /// <summary>Altura física em pixels antes de descontar a área da barra de tarefas.</summary>
    private int Height => Bounds.Bottom - Bounds.Top;
    /// <summary>A orientação usa as dimensões após a rotação aplicada pelo Windows.</summary>
    internal bool Portrait => Height > Width;
    /// <summary>Descrição para a interface. O nome pode mudar e não serve de identificador.</summary>
    internal string Label => $"{Name} · {Width} × {Height} · {(Portrait ? "Retrato" : "Paisagem")}" +
        (Primary ? " · Principal" : "");
}

/// <summary>Resolve as saídas físicas do Windows para manter o painel separado da janela do jogo.</summary>
internal static class AuroraDisplays
{
    private const uint PrimaryMonitor = 1, ActiveDevice = 1, MirroringDriver = 8, GetDeviceInterfaceName = 1;

    /// <summary>
    /// Espelho de MONITORINFOEX com o nome GDI necessário para consultar os dispositivos associados.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        internal uint Size;
        internal Native.Rect Bounds, Work;
        internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Device;
    }

    /// <summary>
    /// Dados de uma saída de vídeo. A enumeração usa o caminho da interface como chave persistente.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        internal uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
        internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Key;
    }

    /// <summary>
    /// Assinatura de enumeração nativa. Retornar verdadeiro permite visitar o monitor seguinte.
    /// </summary>
    private delegate bool MonitorCallback(nint monitor, nint dc, nint bounds, nint context);
    /// <summary>Percorre os monitores do desktop virtual e entrega cada identificador ao callback.</summary>
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint context);
    /// <summary>Obtém os limites da tela, a área útil e o nome GDI usado na consulta das saídas.</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfoEx info);
    /// <summary>Consulta uma saída do adaptador por índice para identificar o monitor mesmo após uma reconexão.</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string adapter, uint index, ref DisplayDevice device, uint flags);

    /// <summary>Enumera monitores ativos e reúne as saídas clonadas que compartilham o mesmo retângulo.</summary>
    internal static IReadOnlyList<AuroraDisplay> All()
    {
        var screens = new List<AuroraDisplay>();
        bool complete = EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfoEx { Size = (uint)Marshal.SizeOf<MonitorInfoEx>() };
            if (!GetMonitorInfo(monitor, ref info) || !Valid(info.Bounds, info.Work))
                return true;

            // Ao reconectar um monitor, o Windows pode trocar DISPLAY1 por DISPLAY2.
            // Os caminhos de interface ordenados identificam o conjunto de saídas clonadas.
            var ids = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            string description = "";
            for (uint index = 0; ; index++)
            {
                var device = new DisplayDevice { Size = (uint)Marshal.SizeOf<DisplayDevice>() };
                if (!EnumDisplayDevices(info.Device, index, ref device, GetDeviceInterfaceName))
                    break;
                if ((device.Flags & (ActiveDevice | MirroringDriver)) != ActiveDevice || string.IsNullOrWhiteSpace(device.Id))
                    continue;
                ids.Add(device.Id);
                description = device.Description;
            }
            if (ids.Count == 0)
                return true;
            string name = info.Device.Replace(@"\\.\DISPLAY", "Tela ", StringComparison.OrdinalIgnoreCase);
            if (ids.Count == 1 && !string.IsNullOrWhiteSpace(description) && !description.Contains("PnP", StringComparison.OrdinalIgnoreCase))
                name += " · " + description;
            screens.Add(new(string.Join("|", ids), name, info.Bounds, info.Work, (info.Flags & PrimaryMonitor) != 0));
            return true;
        }, 0);
        if (!complete)
            return [];
        return screens.OrderByDescending(s => s.Primary).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .DistinctBy(s => s.Bounds).ToArray();
    }

    /// <summary>
    /// Aceita apenas uma área útil não vazia e inteiramente contida na tela, inclusive em coordenadas
    /// negativas.
    /// </summary>
    private static bool Valid(Native.Rect bounds, Native.Rect work) =>
        work.Left >= bounds.Left && work.Top >= bounds.Top && work.Right <= bounds.Right && work.Bottom <= bounds.Bottom &&
        work.Right > work.Left && work.Bottom > work.Top;

    /// <summary>
    /// Localiza o monitor da janela na lista já capturada. A janela pode ter sumido desde a enumeração.
    /// </summary>
    internal static AuroraDisplay? ForWindow(nint hwnd, IReadOnlyList<AuroraDisplay> screens)
    {
        if (hwnd == 0 || !Native.IsWindow(hwnd) || !Native.TryGetMonitorBounds(hwnd, out var bounds))
            return null;
        return screens.FirstOrDefault(s => s.Bounds.Equals(bounds));
    }

    /// <summary>
    /// Retorna destinos distintos e sem sobreposição. Uma seleção ambígua ou desconectada fica pendente.
    /// </summary>
    internal static (AuroraDisplay? Game, AuroraDisplay? Panel) Resolve(
        IReadOnlyList<AuroraDisplay> screens, DisplayChoice choice, AuroraDisplay? current)
    {
        // Um identificador repetido seria ambíguo. Se uma escolha salva sumiu,
        // o painel deve aguardar a reconexão em vez de cobrir o jogo.
        var available = screens.Where(s => Valid(s.Bounds, s.Work))
            .GroupBy(s => s.Id, StringComparer.OrdinalIgnoreCase)
            .Where(g => !string.IsNullOrWhiteSpace(g.Key) && g.Count() == 1)
            .Select(g => g.Single()).ToArray();
        AuroraDisplay? Find(string id) =>
            available.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
        // Quando não há escolha salva, a posição atual do jogo tem precedência sobre a orientação.
        var game = !string.IsNullOrEmpty(choice.GameId) ? Find(choice.GameId)
            : current is not null ? Find(current.Id)
            : available.OrderBy(s => s.Portrait).ThenByDescending(s => s.Primary).FirstOrDefault();
        if (game is null)
            return (null, null);

        // Bordas adjacentes são válidas. Uma interseção com área positiva cobriria a partida.
        bool Separate(AuroraDisplay s) => s.Bounds.Right <= game.Bounds.Left || s.Bounds.Left >= game.Bounds.Right ||
            s.Bounds.Bottom <= game.Bounds.Top || s.Bounds.Top >= game.Bounds.Bottom;
        if (!string.IsNullOrEmpty(choice.PanelId))
            return (game, Find(choice.PanelId) is { } target && Separate(target) ? target : null);

        var others = available.Where(Separate).DistinctBy(s => s.Bounds).ToArray();
        if (others.Length == 1)
            return (game, others[0]);
        // Entre várias telas livres, a seleção automática só desempata se houver uma única vertical.
        var portrait = others.Where(s => s.Portrait).ToArray();
        return (game, portrait.Length == 1 ? portrait[0] : null);
    }
}
