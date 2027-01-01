using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Fronteira com o Windows para identificar a janela do jogo, converter coordenadas e encaminhar atalhos.
/// </summary>
internal static class Native
{
    /// <summary>
    /// Limites de um retângulo nativo em pixels, com origem potencialmente negativa em vários monitores.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { internal int Left, Top, Right, Bottom; }
    /// <summary>Posição em pixels usada para converter a origem da área cliente em coordenadas da tela.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Point { internal int X, Y; }

    /// <summary>
    /// Registro de módulo devolvido pelo Windows quando a consulta direta ao processo não está disponível.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ModuleEntry
    {
        internal uint Size, ModuleId, ProcessId, GlobalUses, ProcessUses;
        internal nint BaseAddress;
        internal uint ImageSize;
        internal nint Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Path;
    }

    /// <summary>Procura o módulo pelo caminho completo do executável da instalação selecionada.</summary>
    internal static (nint Address, uint Size) FindModule(uint pid, string fullPath)
    {
        const uint modules = 0x00000008;
        const int badLength = 24, noMoreFiles = 18;

        for (int attempt = 0; ; attempt++)
        {
            using var snapshot = CreateToolhelp32Snapshot(modules, pid);
            if (snapshot.IsInvalid)
            {
                int error = Marshal.GetLastPInvokeError();
                if (error != badLength || attempt == 2)
                    throw new Win32Exception(error, $"Não foi possível consultar os módulos do ReFarmed (Windows {error}).");
                Thread.Sleep(15);
                continue;
            }

            var module = new ModuleEntry { Size = (uint)Marshal.SizeOf<ModuleEntry>(), Name = "", Path = "" };
            if (Module32First(snapshot, ref module))
            {
                do
                {
                    if (!string.IsNullOrEmpty(module.Path) &&
                        System.IO.Path.GetFullPath(module.Path).Equals(fullPath, StringComparison.OrdinalIgnoreCase))
                        return (module.BaseAddress, module.ImageSize);
                } while (Module32Next(snapshot, ref module));
            }
            int end = Marshal.GetLastPInvokeError();
            if (end == noMoreFiles)
                throw new InvalidOperationException("O módulo da instalação selecionada não foi encontrado no processo.");
            throw new Win32Exception(end, $"O Windows interrompeu a consulta dos módulos do ReFarmed (Windows {end}).");
        }
    }

    /// <summary>Mantém separados o retângulo total do monitor e a área livre da barra de tarefas.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { internal uint Size; internal Rect Monitor, Work; internal uint Flags; }

    /// <summary>
    /// Obtém a extensão total da tela associada à janela, inclusive as áreas reservadas pelo Windows.
    /// </summary>
    internal static bool TryGetMonitorBounds(nint window, out Rect bounds)
    {
        bool found = TryGetMonitorInfo(window, out var info);
        bounds = info.Monitor;
        return found;
    }

    /// <summary>Obtém a extensão disponível para o painel integrado sem cobrir a barra de tarefas.</summary>
    internal static bool TryGetMonitorWorkArea(nint window, out Rect bounds)
    {
        bool found = TryGetMonitorInfo(window, out var info);
        bounds = info.Work;
        return found && bounds.Right > bounds.Left && bounds.Bottom > bounds.Top;
    }

    /// <summary>Usa o monitor mais próximo se a janela estiver temporariamente fora das telas disponíveis.</summary>
    private static bool TryGetMonitorInfo(nint window, out MonitorInfo info)
    {
        info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(MonitorFromWindow(window, 2), ref info);
    }

    /// <summary>Campos do evento de teclado usados ao solicitar pausa ou alternância de tela pelo port.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        internal ushort Key, Scan;
        internal uint Flags, Time;
        internal nint Extra;
    }

    // No Windows x64, a união de INPUT também comporta MOUSEINPUT. O tamanho total de 40 bytes
    // precisa ser preservado mesmo quando o único membro preenchido é o teclado.
    /// <summary>Estrutura de entrada Win32 com o deslocamento da união exigido no Windows x64.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] internal uint Type;
        [FieldOffset(8)] internal KeyboardInput Keyboard;
    }

    /// <summary>Solicita ao port a alternância do painel nativo. O estado efetivo precisa ser relido.</summary>
    internal static bool SendF7(nint window) => SendScan(window, 0x41);
    /// <summary>Solicita a alternância de tela cheia para a janela do jogo em primeiro plano.</summary>
    internal static bool SendF11(nint window) => SendScan(window, 0x57);

    /// <summary>
    /// Envia um par de eventos de pressão e soltura à janela do jogo quando o contexto ainda permite.
    /// </summary>
    private static bool SendScan(nint window, ushort scan)
    {
        if (GetForegroundWindow() != window)
            return false;
        Input[] inputs =
        [
            new() { Type = 1, Keyboard = new() { Scan = scan, Flags = 0x0008 } },
            new() { Type = 1, Keyboard = new() { Scan = scan, Flags = 0x0008 | 0x0002 } }
        ];
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    }

    /// <summary>
    /// Identifica uma candidata a janela de jogo. A validação da instalação ocorre ao abrir a sessão.
    /// </summary>
    internal static bool LooksLikeGameWindow(nint window)
    {
        var title = new StringBuilder(160);
        _ = GetWindowText(window, title, title.Capacity);
        return title.ToString().StartsWith("Harvest Moon: Back to Nature  [Memory card ", StringComparison.Ordinal);
    }

    /// <summary>Inclui janelas auxiliares pertencentes ao painel ao verificar o foco atual.</summary>
    internal static bool IsWindowOrOwnedBy(nint window, nint owner)
    {
        if (owner == 0)
            return false;
        while (window != 0)
        {
            if (window == owner)
                return true;
            window = GetWindow(window, 4); // GW_OWNER
        }
        return false;
    }

    /// <summary>Prepara uma janela de consulta que deixa os cliques chegarem ao jogo.</summary>
    internal static void MakePassiveOverlay(nint window)
    {
        const int extendedStyle = -20;
        const int passive = 0x00000020 | 0x00000080 | 0x08000000; // WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
        _ = SetWindowLongPtr(window, extendedStyle, GetWindowLongPtr(window, extendedStyle) | passive);
    }

    /// <summary>Permite interação com a janela sem lhe transferir a ativação do teclado.</summary>
    internal static void MakeClickableOverlay(nint window)
    {
        const int extendedStyle = -20;
        const int noActivate = 0x08000000;
        _ = SetWindowLongPtr(window, extendedStyle,
            GetWindowLongPtr(window, extendedStyle) | noActivate);
    }

    /// <summary>Guarda o estilo nativo que deve ser restaurado ao desfazer o encaixe.</summary>
    internal static nint WindowStyle(nint window) => GetWindowLongPtr(window, -16);
    /// <summary>Pede ao Windows que recalcule a moldura, preservando posição, tamanho e ativação.</summary>
    internal static void ChangeWindowStyle(nint window, nint style)
    {
        _ = SetWindowLongPtr(window, -16, style);
        _ = SetWindowPos(window, 0, 0, 0, 0, 0, 0x0037); // Recalcula a moldura sem mover, redimensionar ou ativar.
    }
    /// <summary>
    /// Compara o retângulo real com o monitor inteiro para confirmar a transição de tela cheia.
    /// </summary>
    internal static bool IsFullscreenRect(nint window)
    {
        if (!GetWindowRect(window, out var rect) || !TryGetMonitorBounds(window, out var monitor))
            return false;
        return rect.Left == monitor.Left && rect.Top == monitor.Top &&
            rect.Right == monitor.Right && rect.Bottom == monitor.Bottom;
    }
    /// <summary>Obtém os limites externos da janela em coordenadas da tela, incluindo a moldura.</summary>
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(nint window, out Rect rect);
    /// <summary>Permite descartar referências a janelas que deixaram de existir durante uma transição.</summary>
    [DllImport("user32.dll")] internal static extern bool IsWindow(nint window);

    /// <summary>Impede a retomada pelo F7 enquanto o jogador ainda mantém Esc pressionado.</summary>
    internal static bool EscapeHeld => GetAsyncKeyState(0x1B) < 0;

    /// <summary>
    /// Associa a pressão de Esc à janela original até a soltura, mesmo se o foco mudar durante o gesto.
    /// </summary>
    internal sealed class EscapeGesture
    {
        /// <summary>Janela que recebeu o início do gesto ou zero quando Esc está livre.</summary>
        internal nint Owner { get; private set; }

        /// <summary>Ignora uma soltura isolada e produz um único encerramento por gesto completo.</summary>
        internal bool Consume(nint panel, bool up, out nint released)
        {
            released = 0;
            if (Owner == 0)
            {
                if (up || panel == 0)
                    return false;
                Owner = panel;
            }
            else if (up)
            {
                released = Owner;
                Owner = 0;
            }
            return true;
        }
    }

    /// <summary>Indica qual janela pode receber comandos de teclado neste instante.</summary>
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    /// <summary>Permite percorrer a cadeia de proprietários para reconhecer diálogos do painel.</summary>
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint command);
    /// <summary>Solicita a devolução do foco. O Windows pode recusar essa transição.</summary>
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint window);
    /// <summary>Resolve a instância do jogo a partir da janela antes de abrir uma sessão.</summary>
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint window, out uint process);
    /// <summary>Mede a área interna disponível para alinhar o painel ao conteúdo do jogo.</summary>
    [DllImport("user32.dll")] internal static extern bool GetClientRect(nint window, out Rect rect);
    /// <summary>Converte a origem local em coordenadas da área de trabalho entre monitores.</summary>
    [DllImport("user32.dll")] internal static extern bool ClientToScreen(nint window, ref Point point);
    /// <summary>Detecta a minimização para ocultar painéis que ficariam sem o jogo ao fundo.</summary>
    [DllImport("user32.dll")] internal static extern bool IsIconic(nint window);
    /// <summary>Fornece a escala efetiva da janela usada no dimensionamento dos controles.</summary>
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(nint window);
    /// <summary>Seleciona o monitor de referência ao recalcular o encaixe da janela.</summary>
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    /// <summary>Consulta os limites do monitor e a área reservada aos aplicativos.</summary>
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    /// <summary>Aplica posição, tamanho e ordem visual conforme as opções de ativação do chamador.</summary>
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    /// <summary>Consulta os estilos atuais para preservar as opções alheias ao encaixe.</summary>
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint window, int index);
    /// <summary>Aplica o estilo calculado ou restaura a configuração anterior da janela.</summary>
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLongPtr(nint window, int index, nint value);
    /// <summary>Obtém o título para a busca preliminar de uma janela candidata do port.</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint window, StringBuilder buffer, int length);
    /// <summary>Retorna quantos eventos do par de pressão e soltura o Windows aceitou.</summary>
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    /// <summary>O bit de sinal permite testar os modificadores pressionados no instante do gesto.</summary>
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    /// <summary>Obtém o módulo do aplicativo para o registro do callback de teclado.</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? module);
    /// <summary>Cria uma visão descartável dos módulos para a consulta alternativa da instalação.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);
    /// <summary>Inicia a enumeração que compara os caminhos completos dos módulos do processo.</summary>
    [DllImport("kernel32.dll", EntryPoint = "Module32FirstW", SetLastError = true)]
    private static extern bool Module32First(SafeFileHandle snapshot, ref ModuleEntry entry);
    /// <summary>Avança na enumeração. O erro final distingue fim da lista de uma consulta interrompida.</summary>
    [DllImport("kernel32.dll", EntryPoint = "Module32NextW", SetLastError = true)]
    private static extern bool Module32Next(SafeFileHandle snapshot, ref ModuleEntry entry);

    /// <summary>Ações do painel identificadas independentemente das teclas escolhidas pelo jogador.</summary>
    internal enum Shortcut
    {
        /// <summary>Nenhum atalho aplicável ao gesto.</summary>
        None,
        /// <summary>Abre ou fecha o catálogo de comandos.</summary>
        Cheats,
        /// <summary>Alterna o mapa da mina sem solicitar um novo sorteio.</summary>
        MineMap,
        /// <summary>Abre a consulta de presentes.</summary>
        Presents,
        /// <summary>Abre a seção de estratégias do guia.</summary>
        Strategies,
        /// <summary>Permite escolher o morador a acompanhar.</summary>
        VillagerSearch,
        /// <summary>Alterna a exibição do acompanhamento de moradores.</summary>
        VillagerCard,
        /// <summary>Alterna a consulta do terreno externo.</summary>
        FarmOverlay,
        /// <summary>Controla o encaixe da janela do jogo no Aurora.</summary>
        Integrated,
        /// <summary>Leva à Jornada durante o uso integrado.</summary>
        Journey,
        /// <summary>Alterna a disposição do painel entre monitores.</summary>
        DisplayMode,
        // Acrescentar ao final preserva os IDs numéricos de atalhos das instalações anteriores.
        Search, Back, Favorites, Recent, ActiveEffects, ShortcutCenter
    }
    /// <summary>
    /// Combina os modificadores e distingue explicitamente os lados esquerdo e direito de Ctrl.
    /// </summary>
    [Flags]
    internal enum ShortcutModifiers
    {
        /// <summary>Tecla principal sem modificadores.</summary>
        None = 0,
        /// <summary>Exige especificamente o Ctrl da esquerda.</summary>
        LeftControl = 1,
        /// <summary>Exige especificamente o Ctrl da direita.</summary>
        RightControl = 2,
        /// <summary>Aceita Shift de qualquer lado.</summary>
        Shift = 4,
        /// <summary>Aceita Alt de qualquer lado.</summary>
        Alt = 8
    }
    /// <summary>Representação persistível de uma tecla virtual do Windows e dos modificadores exigidos.</summary>
    internal sealed record KeyChord(int Key, ShortcutModifiers Modifiers)
    {
        // Esc fecha painéis e F7 controla a pausa do port. Reservar também os modificadores
        // evita que a própria pressão de Ctrl dispare uma ação antes da tecla principal.
        /// <summary>Reserva as teclas do sistema e do painel e rejeita combinações com bits desconhecidos.</summary>
        internal bool Valid => Key is > 0 and < 0xFF and not (0x1B or 0x76 or 0x10 or 0x11 or 0x12 or
            0x5B or 0x5C or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5) &&
            ((int)Modifiers & ~15) == 0;
    }

    /// <summary>Fornece um novo conjunto de padrões sem alterar as preferências carregadas do disco.</summary>
    internal static Dictionary<Shortcut, KeyChord> DefaultShortcuts() => new()
    {
        [Shortcut.Cheats] = new('M', ShortcutModifiers.LeftControl),
        [Shortcut.MineMap] = new('M', ShortcutModifiers.LeftControl | ShortcutModifiers.Shift),
        [Shortcut.VillagerSearch] = new('L', ShortcutModifiers.LeftControl | ShortcutModifiers.Shift),
        [Shortcut.VillagerCard] = new('L', ShortcutModifiers.LeftControl),
        [Shortcut.FarmOverlay] = new('F', ShortcutModifiers.LeftControl | ShortcutModifiers.Shift),
        [Shortcut.Integrated] = new('I', ShortcutModifiers.LeftControl | ShortcutModifiers.Shift)
    };

    /// <summary>
    /// Exige coincidência exata dos modificadores para distinguir atalhos que compartilham a mesma letra.
    /// </summary>
    internal static Shortcut ChooseShortcut(IReadOnlyDictionary<Shortcut, KeyChord> bindings, int key,
        ShortcutModifiers modifiers)
    {
        foreach (var (action, chord) in bindings)
            if (chord.Key == key && chord.Modifiers == modifiers)
                return action;
        return Shortcut.None;
    }

    /// <summary>
    /// Recebe eventos do teclado para acionar comandos habilitados conforme a janela em primeiro plano.
    /// </summary>
    internal sealed class Hotkey : IDisposable
    {
        /// <summary>Assinatura nativa do callback mantido vivo durante o registro de atalhos.</summary>
        private delegate nint HookProc(int code, nint message, nint data);
        private readonly HookProc callback;
        private readonly Func<nint, Shortcut, bool> accepts;
        private readonly Action<nint, Shortcut> pressed;
        private readonly Func<nint, nint> escapePanel;
        private readonly Action<nint> escapeReleased;
        private readonly nint hook;
        private int consumingKey;
        private readonly Func<IReadOnlyDictionary<Shortcut, KeyChord>> shortcuts;
        private readonly EscapeGesture escape = new();

        /// <summary>Registra uma única escuta de teclado. As combinações vigentes são consultadas a cada gesto.</summary>
        internal Hotkey(Func<nint, Shortcut, bool> accepts, Action<nint, Shortcut> pressed,
            Func<nint, nint> escapePanel, Action<nint> escapeReleased,
            Func<IReadOnlyDictionary<Shortcut, KeyChord>> shortcuts)
        {
            this.accepts = accepts;
            this.pressed = pressed;
            this.escapePanel = escapePanel;
            this.escapeReleased = escapeReleased;
            this.shortcuts = shortcuts;
            // Mantenha uma referência forte ao delegate enquanto o Windows puder chamar a função.
            callback = OnKey;
            hook = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
            if (hook == 0)
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "Não foi possível registrar os atalhos do complemento.");
        }

        /// <summary>
        /// Consome a repetição de uma tecla já tratada até sua soltura e encaminha os demais eventos ao
        /// Windows.
        /// </summary>
        private nint OnKey(int code, nint message, nint data)
        {
            if (code >= 0 && Marshal.ReadInt32(data) == 0x1B)
            {
                bool up = message == 0x101 || message == 0x105;
                nint foreground = !up && escape.Owner == 0 ? GetForegroundWindow() : 0;
                if (escape.Consume(foreground == 0 ? 0 : escapePanel(foreground), up, out nint owner))
                {
                    if (owner != 0)
                        escapeReleased(owner);
                    return 1;
                }
            }
            if (code >= 0)
            {
                int key = Marshal.ReadInt32(data);
                bool up = message == 0x101 || message == 0x105;
                // Depois de aceitar uma tecla, consuma também suas repetições e a soltura. Trocar de
                // aba com a tecla pressionada não deve disparar o mesmo comando outra vez.
                if (consumingKey != 0 && key == consumingKey)
                {
                    if (up)
                        consumingKey = 0;
                    return 1;
                }
                var shortcut = Shortcut.None;
                if (!up && consumingKey == 0)
                {
                    var modifiers = ShortcutModifiers.None;
                    if (GetAsyncKeyState(0xA2) < 0) modifiers |= ShortcutModifiers.LeftControl;
                    if (GetAsyncKeyState(0xA3) < 0) modifiers |= ShortcutModifiers.RightControl;
                    if (GetAsyncKeyState(0x10) < 0) modifiers |= ShortcutModifiers.Shift;
                    if (GetAsyncKeyState(0x12) < 0) modifiers |= ShortcutModifiers.Alt;
                    // Preserve os atalhos do sistema mesmo quando a letra também estiver configurada no Aurora.
                    if (GetAsyncKeyState(0x5B) >= 0 && GetAsyncKeyState(0x5C) >= 0)
                        shortcut = ChooseShortcut(shortcuts(), key, modifiers);
                }
                if (shortcut != Shortcut.None)
                {
                    nint foreground = GetForegroundWindow();
                    if (accepts(foreground, shortcut))
                    {
                        consumingKey = key;
                        pressed(foreground, shortcut);
                        return 1;
                    }
                }
            }
            return CallNextHookEx(hook, code, message, data);
        }

        /// <summary>Encerra a escuta quando o launcher termina, independentemente do estado do jogo.</summary>
        public void Dispose() => UnhookWindowsHookEx(hook);

        /// <summary>Registra a escuta que distingue modificadores e acompanha a soltura das teclas.</summary>
        [DllImport("user32.dll", SetLastError = true)]
        private static extern nint SetWindowsHookEx(int type, HookProc callback, nint module, uint thread);
        /// <summary>Encaminha os gestos que o Aurora não aceitou no contexto atual.</summary>
        [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
        /// <summary>Desfaz o registro de atalhos antes do encerramento do aplicativo.</summary>
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    }
}
