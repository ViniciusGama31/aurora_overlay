using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Refarmed.Tools.Desktop;

namespace Refarmed.Tools.Cheats;

/// <summary>Ponto de entrada do aplicativo gráfico do Aurora.</summary>
internal static class Program
{
    /// <summary>
    /// Mantém uma única instância do complemento por sessão local do Windows e inicia a janela principal WPF.
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        using var instance = new Mutex(true, "Local\\RefarmedCheats.D5D09827", out bool owner);
        if (!owner)
        {
            MessageBox.Show("O complemento já está em execução.", "Cheats · ReFarmed");
            return;
        }
        new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }.Run(new Companion(args.FirstOrDefault()));
    }
}

/// <summary>
/// Coordena o launcher e o ciclo de vida das ferramentas. As outras partes da classe organizam cada módulo
/// visual.
/// </summary>
internal sealed partial class Companion : Window
{
    private readonly TextBlock path = DesktopUi.Text("");
    private readonly TextBlock status = DesktopUi.Text("");
    private readonly TextBlock validation = DesktopUi.Text("");
    private readonly TextBlock identity = DesktopUi.Text("");
    private readonly TextBlock lastCheck = DesktopUi.Text("", 13);
    private readonly TextBlock featureReport = DesktopUi.Text("", 13);
    private readonly TextBlock installationOptions = DesktopUi.Text("", 13);
    private readonly TextBlock installationSummary = DesktopUi.Text("", 15);
    private readonly Button connectToGame;
    private readonly Button revalidate;
    private readonly Button choosePort;
    private readonly Button import;
    private readonly Button copyDiagnosis;
    private readonly Button startWithOverlay;
    // A inspeção pode durar mais que uma troca de pasta. O semáforo serializa o trabalho em disco,
    // enquanto o token de cada pedido impede que uma resposta antiga substitua a seleção atual.
    private readonly SemaphoreSlim inspectionGate = new(1);
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private readonly ProfileStore profiles = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RefarmedTools", "profiles"));
    private readonly PanelPreferences preferences = new(Path.Combine(DesktopUi.Storage, "ui-settings.json"));
    private string port;
    private PortProfile? profile;
    private GameSession? game;
    private CheatPanel? panel;
    private MineHud? mineHud;
    private readonly TextBlock shortcutHint = DesktopUi.Text("");
    private Dictionary<Native.Shortcut, Native.KeyChord> shortcuts = Native.DefaultShortcuts();
    private MineMapWindow? mineMap;
    private MineExactSession? exactMine;
    private bool mineHudEnabled;
    private bool mineMapRequested;
    // A janela, o quadro e a geração do save delimitam a visita. Um retrocesso pode levar
    // a outro terreno mesmo quando o número do andar continua igual.
    private nint mineMapTarget;
    private ulong? mineMapFrame;
    private uint? mineMapSaveSerial;
    private long nextHudRefresh;
    private long nextPassiveAttach;
    private Native.Hotkey? hotkey;
    private bool busy;
    private bool ownsPause;
    private bool warnedRecording;
    private bool resuming;
    private bool shuttingDown;
    private bool importing;
    private CancellationTokenSource? inspection;
    private PortInspection? diagnosis;

    /// <summary>
    /// Prepara a configuração local, as ações do launcher e o acompanhamento da sessão do ReFarmed.
    /// </summary>
    internal Companion(string? portPath)
    {
        port = portPath ?? DesktopUi.PortPath();
        Title = "Aurora 2.4.0 · ReFarmed";
        Width = 568;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        DesktopUi.Theme(this);
        UseLayoutRounding = true;
        var body = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
        LimitToWorkArea(this);
        SizeChanged += (_, _) => Dispatcher.InvokeAsync(KeepLauncherVisible);
        var heading = DesktopUi.Heading(Title);
        heading.Foreground = DesktopUi.Brush("#20482F");
        heading.Margin = new Thickness(0, 0, 0, 6);
        body.Children.Add(heading);
        body.Children.Add(DesktopUi.Text("Use Ampliar para localizar animais no mapa. Na aba Fazenda, você pode planejar o plantio e conferir o orçamento.", 13));
        launcherDisplays = new DisplayPicker(this, overlay: false);
        Activated += (_, _) => launcherDisplays.CheckMonitors();
        var launch = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        startWithOverlay = DesktopUi.Button("Iniciar jogo com o Aurora", async () =>
        {
            if (launcherDisplays.Apply())
                await StartWithOverlay();
        });
        startWithOverlay.ToolTip = "Use esta opção com Vulkan para ativar os comandos sem pausa e os mapas exatos.";
        startWithOverlay.FontWeight = FontWeights.SemiBold;
        startWithOverlay.Background = DesktopUi.Brush("#C9E2BD");
        startWithOverlay.BorderBrush = DesktopUi.Brush("#48734E");
        launch.Children.Add(startWithOverlay);
        connectToGame = DesktopUi.Button("Conectar ao jogo aberto", () =>
        {
            if (launcherDisplays.Apply())
                RequestIntegrated();
        });
        connectToGame.ToolTip = "Conecta à sessão atual. Os comandos sem pausa e os mapas exatos exigem iniciar o jogo pelo Aurora com Vulkan.";
        launch.Children.Add(connectToGame);
        foreach (Button command in launch.Children)
        {
            string caption = (string)command.Content;
            System.Windows.Automation.AutomationProperties.SetName(command, caption);
            command.Content = new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
            command.MinHeight = 38;
        }
        body.Children.Add(launch);
        var info = new StackPanel();
        installationSummary.FontWeight = FontWeights.SemiBold;
        installationSummary.Margin = new Thickness(0, 0, 0, 3);
        validation.FontSize = 13;
        validation.Margin = new Thickness(0);
        lastCheck.Margin = new Thickness(0, 5, 0, 0);
        info.Children.Add(installationSummary);
        info.Children.Add(validation);
        info.Children.Add(lastCheck);
        body.Children.Add(new Border
        {
            Background = DesktopUi.Brush("#FFFCF1"), BorderBrush = DesktopUi.Brush("#C3B99B"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(11, 8, 11, 8), Margin = new Thickness(0, 6, 8, 0), Child = info
        });
        status.Margin = new Thickness(0, 4, 0, 4);
        status.Foreground = DesktopUi.Brush("#63380F");
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        body.Children.Add(status);
        body.Children.Add(launcherDisplays);
        shortcuts = preferences.LoadShortcuts();
        LoadLiveBindings();
        RefreshShortcutHint();
        var guides = new WrapPanel();
        guides.Children.Add(DesktopUi.Button("Personalizar interface", OpenOfflineAppearance));
        guides.Children.Add(DesktopUi.Button("Abrir Guia", OpenOfflineGuide));
        guides.Children.Add(DesktopUi.Button("Jornada offline", OpenOfflineJourney));
        guides.Children.Add(DesktopUi.Button("Editor de saves", LaunchSaveEditor));
        body.Children.Add(guides);
        var keys = new StackPanel { Margin = new Thickness(12, 6, 0, 4) };
        keys.Children.Add(shortcutHint);
        keys.Children.Add(DesktopUi.Button("Configurar atalhos…", ConfigureShortcuts));
        body.Children.Add(new Expander { Header = "Atalhos de teclado", Content = keys, Margin = new Thickness(0, 6, 0, 0) });
        path.FontSize = 13;
        path.Margin = new Thickness(0, 10, 0, 2);
        body.Children.Add(path);
        choosePort = DesktopUi.Button("Escolher pasta do port…", async () => await SelectPort());
        var compatibility = new WrapPanel();
        revalidate = DesktopUi.Button("Revalidar instalação", async () => await LoadProfile());
        import = DesktopUi.Button("Importar perfil…", async () => await ImportProfile());
        copyDiagnosis = DesktopUi.Button("Copiar diagnóstico", CopyDiagnosis);
        compatibility.Children.Add(revalidate);
        compatibility.Children.Add(choosePort);
        compatibility.Children.Add(import);
        body.Children.Add(compatibility);
        var details = new StackPanel { Margin = new Thickness(8, 4, 0, 4) };
        details.Children.Add(featureReport);
        details.Children.Add(installationOptions);
        identity.FontSize = 13;
        details.Children.Add(identity);
        details.Children.Add(copyDiagnosis);
        var center = new Expander
        {
            Header = "Central de compatibilidade",
            Content = details,
            Margin = new Thickness(0, 8, 0, 0)
        };
        center.Expanded += (_, _) =>
        {
            RefreshFeatureReport();
            Dispatcher.InvokeAsync(() => center.BringIntoView());
        };
        body.Children.Add(center);
        Activated += (_, _) => { if (center.IsExpanded) RefreshFeatureReport(); };

        mineHudEnabled = preferences.LoadMineHud();
        var hudOption = new CheckBox
        {
            Content = "Mostrar HUD nas minas", IsChecked = mineHudEnabled, Margin = new Thickness(0, 8, 0, 0)
        };
        hudOption.Checked += (_, _) => SetMineHud(true);
        hudOption.Unchecked += (_, _) => SetMineHud(false);
        body.Children.Add(hudOption);
        Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Loaded += async (_, _) =>
        {
            await LoadProfile();
            if (shuttingDown)
                return;
            try
            {
                // O callback do teclado deve retornar logo. Ao executar a ação na fila do WPF,
                // confira o foco de novo para descartar atalhos que ficaram pendentes durante Alt+Tab.
                hotkey = new(Accepts, (foreground, shortcut) =>
                {
                    _ = Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (shuttingDown || foreground == 0 || foreground != Native.GetForegroundWindow() || !Accepts(foreground, shortcut))
                            return;
                        if (HandleIntegratedShortcut(foreground, shortcut))
                            return;
                        if (shortcut == Native.Shortcut.MineMap)
                            ToggleMineMap(foreground);
                        else if (shortcut is Native.Shortcut.VillagerSearch or Native.Shortcut.VillagerCard or Native.Shortcut.FarmOverlay)
                            ToggleCompanion(foreground, shortcut);
                        else
                            Toggle(foreground, shortcut);
                    }));
                }, EscapePanel, owner =>
                {
                    _ = Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (villagerSearch?.Handle == owner)
                            CloseVillagerSearch(null);
                        else if (EscapePanel(Native.GetForegroundWindow()) == owner)
                            panel!.OnEscapeReleased();
                    }));
                }, () => combinedBindings);
            }
            catch (Win32Exception ex) { status.Text = ex.Message; }
            timer.Start();
        };
        timer.Tick += (_, _) => Update();
        // O primeiro fechamento durante o encaixe devolve a janela do jogo ao usuário.
        // Só Closed encerra os temporizadores e libera os recursos da sessão.
        Closing += (_, args) =>
        {
            if (integratedGame != 0 && !shuttingDown)
            {
                args.Cancel = true;
                LeaveIntegrated();
            }
        };
        Closed += (_, _) =>
        {
            shuttingDown = true;
            inspection?.Cancel();
            timer.Stop();
            hotkey?.Dispose();
            StopCompanionOverlays();
            villagerCard?.Close();
            farmWindow?.Close();
            ClosePanel(retiring: true);
            mineHud?.Close();
            mineMap?.Close();
            exactMine?.Dispose();
            game?.Dispose();
        };
    }

    /// <summary>Caminho do executável da instalação selecionada, atualizado a cada troca de pasta.</summary>
    private string Executable => Path.Combine(port, "HarvestMoonBTN.exe");
    /// <summary>Local da camada distribuída junto ao Aurora, independente da pasta do jogo.</summary>
    private static string MineLayerDirectory => Path.Combine(AppContext.BaseDirectory, "MineExactLayer");

    // SizeToContent expande a janela para baixo. A correção usa pixels físicos do monitor
    // atual para respeitar a barra de tarefas inclusive quando a escala muda.
    /// <summary>
    /// Mantém os controles do launcher acessíveis quando a área útil ou a escala do monitor muda.
    /// </summary>
    private void KeepLauncherVisible()
    {
        if (shuttingDown || !IsVisible || WindowState != WindowState.Normal)
            return;
        nint handle = new WindowInteropHelper(this).Handle;
        if (handle == 0 || !Native.TryGetMonitorWorkArea(handle, out var work) ||
            !Native.GetWindowRect(handle, out var rect))
            return;
        int x = Math.Clamp(rect.Left, work.Left, Math.Max(work.Left, work.Right - (rect.Right - rect.Left)));
        int y = Math.Clamp(rect.Top, work.Top, Math.Max(work.Top, work.Bottom - (rect.Bottom - rect.Top)));
        if (x != rect.Left || y != rect.Top)
            Native.SetWindowPos(handle, 0, x, y, 0, 0, 0x15); // NOSIZE | NOZORDER | NOACTIVATE
    }

    /// <summary>Abre o editor de cartão em um processo separado da leitura ao vivo.</summary>
    private void LaunchSaveEditor() => RunIntegrated(() =>
    {
        string editor = Path.Combine(AppContext.BaseDirectory, "RefarmedSaveEditor.exe");
        if (!File.Exists(editor))
            throw new InvalidOperationException("O editor de saves não está neste pacote.");
        using var process = Process.Start(editor);
    });

    /// <summary>
    /// Verifica se a instalação pode ser trocada sem deixar uma operação ou janela associada ao perfil
    /// antigo.
    /// </summary>
    private bool CanChangeProfile()
    {
        if (pendingLive == null && exactMine?.LiveBusy != true && game is not { Effects: not Refarmed.Tools.Cheats.Effect.None })
            return true;
        status.Text = "Aguarde o comando pendente e desligue os efeitos antes de revalidar ou trocar a instalação.";
        integrated?.SetStatus(status.Text);
        return false;
    }

    /// <summary>
    /// Inspeciona o executável sem bloquear a interface e só publica o resultado correspondente à seleção
    /// atual.
    /// </summary>
    private async Task LoadProfile()
    {
        if (busy || resuming || importing || shuttingDown || !CanChangeProfile())
            return;
        var request = new CancellationTokenSource();
        inspection?.Cancel();
        inspection = request;
        CancellationToken cancellation = request.Token;
        string executable = Executable;
        try
        {
            Disconnect();
            profile = null;
            diagnosis = null;
            path.Text = executable;
            identity.Text = "";
            featureReport.Text = "Verificando os recursos desta instalação…";
            installationOptions.Text = "";
            installationSummary.Text = "Verificando instalação…";
            installationSummary.Foreground = DesktopUi.Brush("#4B4D32");
            status.Text = "";
            validation.Text = "Conferindo o executável e o perfil local.";
            RefreshCommands();

            await inspectionGate.WaitAsync(cancellation);
            PortInspection result;
            try { result = await Task.Run(() => profiles.Inspect(executable, cancellation), cancellation); }
            finally { inspectionGate.Release(); }
            if (!cancellation.IsCancellationRequested && !shuttingDown)
                SetResult(result);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (Expected(error) && !cancellation.IsCancellationRequested && !shuttingDown)
        {
            SetResult(new(InspectionState.Incompatible, null, null, error.Message));
        }
        finally
        {
            // Um pedido cancelado pode terminar depois do início da próxima inspeção.
            if (inspection == request)
                inspection = null;
            request.Dispose();
            if (!shuttingDown)
                RefreshCommands();
        }
    }

    /// <summary>Atualiza a identificação e as orientações mostradas no launcher após uma inspeção.</summary>
    private void SetResult(PortInspection result)
    {
        diagnosis = result;
        profile = result.Profile;
        installationSummary.Text = result.State == InspectionState.Ready
            ? $"{profile!.Edition} · build {profile.Definition.BuildId} validada"
            : result.Summary;
        installationSummary.Foreground = DesktopUi.Brush(result.State == InspectionState.Ready ? "#20482F" : "#863C10");
        validation.Text = result.State switch
        {
            InspectionState.Ready =>
                (profile!.Definition.LocalCoopValidated ? "Modo solo e co-op local." : "Use o modo solo.") +
                (profile!.CanTrackStateLoads ? "" : " Efeitos contínuos e mineração por visita indisponíveis nesta build."),
            InspectionState.MissingExecutable => "Escolha a pasta que contém HarvestMoonBTN.exe.",
            InspectionState.UnreadableExecutable => "Aguarde o fim da atualização e clique em Revalidar instalação.",
            InspectionState.MissingProfile => $"Build {result.Identity?.Build} sem perfil. Interface e guias disponíveis. " +
                "Importe o perfil local correspondente para acessar a partida.",
            _ => result.Detail ?? "Confira a pasta ou o perfil local e tente novamente."
        };
        if (result.State == InspectionState.Ready)
        {
            string detail = (profile!.CanUseLiveCommands || profile.CanUseMineExact) && !MineExactConnection.FilesPresent(MineLayerDirectory)
                ? "Faltam os arquivos Vulkan. Confira a pasta MineExactLayer do pacote."
                : (profile.CanUseLiveCommands, profile.CanUseMineExact) switch
                {
                    (true, true) => "Inicie pelo Aurora com Vulkan para usar comandos sem pausa e mapas exatos.",
                    (true, _) => "Inicie pelo Aurora com Vulkan para usar comandos sem pausa.",
                    (_, true) => "Inicie pelo Aurora com Vulkan para usar mapas exatos.",
                    _ => "Consulte os recursos disponíveis na Central de compatibilidade."
                };
            validation.Text += $" {detail}";
        }
        identity.Text = result.Identity is { } build ? $"Build {build.Build}\nSHA-256 {build.Sha256}" : "";
        RefreshFeatureReport();
        lastCheck.Text = $"Verificação concluída às {DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.GetCultureInfo("pt-BR"))}";
    }

    /// <summary>Reflete as capacidades da versão e o estado da sessão na Central de compatibilidade.</summary>
    private void RefreshFeatureReport()
    {
        if (diagnosis is null)
            return;
        var attached = game is { Alive: true } ? game : null;
        featureReport.Text = diagnosis.Capabilities(MineExactConnection.FilesPresent(MineLayerDirectory),
            attached is not null && ExactFor(attached)?.LiveReady == true);
        if (diagnosis.Profile is null)
        {
            installationOptions.Text = "";
            return;
        }
        var saved = PortOptions.Load(port);
        var options = attached?.Options ?? saved;
        string activeOptions = attached is null ? "Opções salvas no port" : "Opções lidas na conexão";
        installationOptions.Text = $"{activeOptions} · {(options.HardMode ? "modo difícil" : "modo normal")}" +
            $" · relógio {options.ClockSpeed}% · {(options.CropWalk ? "passagem livre" : "plantio com corredores")}";
        if (options.Warning.Length > 0)
            installationOptions.Text += $"\n{options.Warning}";
        if (attached is not null && options.ChangedSinceConnection(saved))
            installationOptions.Text += "\nAs opções do port mudaram. Salve a partida e reinicie o jogo para aplicá-las.";
    }

    /// <summary>
    /// Bloqueia ações concorrentes durante validação, importação, pausa ou retomada da partida.
    /// </summary>
    private void RefreshCommands()
    {
        revalidate.IsEnabled = inspection is null && !importing && !busy && !resuming;
        choosePort.IsEnabled = !importing && !busy && !resuming;
        import.IsEnabled = inspection is null && !importing && !busy && !resuming;
        copyDiagnosis.IsEnabled = diagnosis is not null && inspection is null && !importing;
        startWithOverlay.IsEnabled = diagnosis?.State is InspectionState.Ready or InspectionState.MissingProfile &&
            File.Exists(Executable) && inspection is null && !importing && !busy && !resuming;
        connectToGame.IsEnabled = startWithOverlay.IsEnabled;
    }

    /// <summary>
    /// Revalida a instalação antes de iniciar o jogo. Se o processo já existe, solicita apenas o encaixe da
    /// interface.
    /// </summary>
    private async Task StartWithOverlay()
    {
        if (!File.Exists(Executable) || inspection is not null || importing || busy || resuming)
            return;
        var running = Process.GetProcessesByName("HarvestMoonBTN");
        MineExactConnection? connection = null;
        try
        {
            if (running.Length != 0)
            {
                RequestIntegrated();
                return;
            }
            // O atualizador pode substituir o executável com o launcher aberto. Confira a nova
            // identidade antes de habilitar a camada, preservando a interface offline se faltar perfil.
            string selected = Executable;
            if (!CanChangeProfile())
                return;
            await LoadProfile();
            if (shuttingDown || inspection is not null || selected != Executable ||
                diagnosis?.State is not (InspectionState.Ready or InspectionState.MissingProfile))
                return;
            var options = new ProcessStartInfo(Executable)
            {
                WorkingDirectory = Path.GetDirectoryName(Executable)!,
                UseShellExecute = false
            };
            options.Environment["HMBTN_VK_COPY"] = "1";
            exactMine?.Dispose();
            exactMine = null;
            var currentProfile = profile;
            if (currentProfile is { CanUseLiveCommands: true } or { CanUseMineExact: true } &&
                MineExactConnection.FilesPresent(MineLayerDirectory))
            {
                connection = new(MineLayerDirectory);
                connection.ConfigureLaunch(options, DesktopUi.Storage);
            }

            using var launched = Process.Start(options) ?? throw new InvalidOperationException("Não foi possível iniciar o ReFarmed.");
            if (connection is not null)
            {
                connection.Bind(launched.Id);
                exactMine = new(connection, currentProfile!.CanUseMineExact, currentProfile.CanUseLiveCommands);
                // A partir daqui, a sessão assume a conexão. Em falhas anteriores o finally a libera.
                connection = null;
            }
            status.Text = "Jogo iniciado. Coloque o ReFarmed em foco para conectar o Aurora.";
            requestIntegrated = true;
        }
        catch (Exception error) when (Expected(error)) { status.Text = error.Message; }
        finally
        {
            connection?.Dispose();
            foreach (var process in running)
                process.Dispose();
        }
    }

    /// <summary>
    /// Coloca na área de transferência o diagnóstico que o usuário decidiu copiar para investigar
    /// compatibilidade.
    /// </summary>
    private void CopyDiagnosis()
    {
        if (diagnosis is null)
            return;
        try
        {
            RefreshFeatureReport();
            Clipboard.SetText($"{diagnosis.Diagnostic}\n{featureReport.Text}");
            status.Text = "Diagnóstico copiado.";
        }
        catch (ExternalException) { status.Text = "Não foi possível copiar o diagnóstico. Tente novamente."; }
    }

    /// <summary>Atualiza a pasta do port usada na próxima validação do launcher.</summary>
    private async Task SelectPort()
    {
        if (busy || resuming || importing || !CanChangeProfile())
            return;
        if (integratedGame != 0)
        {
            status.Text = "Feche a sessão do Aurora antes de escolher outra instalação.";
            return;
        }
        try
        {
            if (DesktopUi.SelectPort(this, port) is not string selected)
                return;
            if (!Path.GetFullPath(selected).Equals(Path.GetFullPath(port), StringComparison.OrdinalIgnoreCase))
            {
                exactMine?.Dispose();
                exactMine = null;
            }
            port = selected;
            await LoadProfile();
        }
        catch (Exception ex) when (Expected(ex)) { status.Text = ex.Message; }
    }

    /// <summary>Orienta a escolha e a validação de um perfil JSON para o executável selecionado.</summary>
    private async Task ImportProfile()
    {
        if (inspection is not null || importing || busy || resuming || !CanChangeProfile())
            return;
        var dialog = new OpenFileDialog
        {
            Title = "Importar perfil de compatibilidade do ReFarmed",
            Filter = "Perfil de compatibilidade (*.json)|*.json",
            CheckFileExists = true
        };
        importing = true;
        RefreshCommands();
        string executable = Executable;
        try
        {
            if (dialog.ShowDialog(this) != true)
                return;
            var definition = await Task.Run(() => ProfileStore.ReadImport(dialog.FileName));
            if (shuttingDown)
                return;
            if (MessageBox.Show(this, $"Perfil da build {definition.BuildId}. Verificar e importar para a instalação selecionada?",
                    "Importar perfil", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK)
                return;
            status.Text = $"Verificando perfil da build {definition.BuildId}…";
            var verified = await Task.Run(() => profiles.Import(definition, executable));
            if (shuttingDown)
                return;
            Disconnect();
            SetResult(new(InspectionState.Ready, new(verified.Definition.BuildId, verified.Definition.Sha256), verified));
            status.Text = $"Perfil da build {verified.Definition.BuildId} validado para esta instalação.";
        }
        catch (Exception ex) when (Expected(ex)) { status.Text = $"Perfil recusado. {ex.Message}"; }
        finally
        {
            importing = false;
            if (!shuttingDown)
                RefreshCommands();
        }
    }

    /// <summary>Encerra o vínculo com a sessão anterior antes de adotar outra instalação.</summary>
    private void Disconnect()
    {
        pendingLive = null;
        StopCompanionOverlays();
        mineHud?.Hide();
        ResetMineMap();
        nextPassiveAttach = 0;
        ClosePanel(retiring: true);
        game?.Dispose();
        game = null;
    }

    /// <summary>Restringe o tratamento de atalhos à janela e ao contexto de uso apropriados.</summary>
    private bool Accepts(nint foreground, Native.Shortcut shortcut)
    {
        if (integratedGame == 0 && shortcut is Native.Shortcut.Journey or Native.Shortcut.DisplayMode)
            return false;
        if (!Native.LooksLikeGameWindow(foreground) && integratedGame == 0)
            return panel is not null && panel.Handle == foreground;
        if (shortcut == Native.Shortcut.Integrated)
            return !switching && (integratedGame == foreground || integratedGame == 0 && Native.LooksLikeGameWindow(foreground));
        if (integratedGame != 0)
            return foreground == integratedGame && !switching && !busy && !resuming;
        if (bindingActions.ContainsKey(shortcut))
            return false;
        return shortcut switch
        {
        Native.Shortcut.VillagerSearch or Native.Shortcut.VillagerCard or Native.Shortcut.FarmOverlay => AcceptsCompanion(foreground),
        Native.Shortcut.MineMap => mineMapTarget != 0 && foreground == mineMapTarget && panel is null &&
            villagerSearch is null && !busy && !resuming,
        Native.Shortcut.Cheats or Native.Shortcut.Presents or Native.Shortcut.Strategies when panel is { } current
            => current.Handle == foreground || game?.Window == foreground,
        Native.Shortcut.Cheats or Native.Shortcut.Presents or Native.Shortcut.Strategies
            => profile is not null && villagerSearch is null && pendingSearchResume is null && Native.LooksLikeGameWindow(foreground),
            _ => false
        };
    }

    /// <summary>Identifica o painel que deve receber a soltura de Esc.</summary>
    private nint EscapePanel(nint foreground)
    {
        if (villagerSearch is { IsVisible: true } search && search.Handle == foreground)
            return search.Handle;
        return panel is { IsVisible: true } current && (current.Handle == foreground || game?.Window == foreground)
            ? current.Handle : 0;
    }

    /// <summary>Abre a consulta local do guia sem depender do processo do jogo.</summary>
    private void OpenOfflineGuide()
    {
        var guide = new Window
        {
            Title = "Guia · ReFarmed", Owner = this, Width = 520, Height = 590,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = new GuideView()
        };
        DesktopUi.Theme(guide);
        guide.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        guide.Show();
    }

    /// <summary>Edita teclas em uma janela separada e propaga as combinações confirmadas.</summary>
    private void ConfigureShortcuts()
    {
        string? Conflict(Native.KeyChord chord)
        {
            if (liveBindings.Any(binding => binding.Chord == chord))
                return "Essa combinação já está atribuída a um cheat. Escolha outra ou remova a anterior em Ajustes.";
            try
            {
                return IsGameChord(chord) ? "Essa combinação interfere nos controles do ReFarmed." : null;
            }
            catch (Exception error) when (Expected(error))
            {
                return "Não foi possível verificar os controles do jogo. Confira a pasta do ReFarmed.";
            }
        }
        var settings = new ShortcutSettingsWindow(this, shortcuts, Conflict);
        if (settings.ShowDialog() != true)
            return;
        try
        {
            preferences.SaveShortcuts(settings.Bindings);
            shortcuts = settings.Bindings;
            RebuildBindings();
            RefreshShortcutHint();
        }
        catch (Exception error) when (Expected(error)) { status.Text = "Não foi possível salvar os atalhos."; }
    }

    /// <summary>Resolve o rótulo do atalho atualmente configurado para uma ação do launcher.</summary>
    private string ShortcutText(Native.Shortcut action) => ShortcutSettingsWindow.Describe(shortcuts.GetValueOrDefault(action));

    /// <summary>Recompõe o lembrete do launcher após carregar ou substituir as combinações.</summary>
    private void RefreshShortcutHint() =>
        shortcutHint.Text = $"Aurora · {ShortcutText(Native.Shortcut.Integrated)}\nJornada · {ShortcutText(Native.Shortcut.Journey)}\n" +
            $"Painel · {ShortcutText(Native.Shortcut.Cheats)}\nMinimapa · {ShortcutText(Native.Shortcut.MineMap)}\n" +
            $"Presentes · {ShortcutText(Native.Shortcut.Presents)}\nEstratégias · {ShortcutText(Native.Shortcut.Strategies)}\n" +
            $"Buscar aldeão · {ShortcutText(Native.Shortcut.VillagerSearch)}\nCartão · {ShortcutText(Native.Shortcut.VillagerCard)}\n" +
            $"Plantações · {ShortcutText(Native.Shortcut.FarmOverlay)}\n" +
            $"Integrado / Dois monitores · {ShortcutText(Native.Shortcut.DisplayMode)}";

    /// <summary>Abre o painel clássico somente depois de confirmar a pausa na janela correta.</summary>
    private async void Toggle(nint foreground, Native.Shortcut shortcut)
    {
        if (busy || resuming || importing || inspection is not null)
            return;
        GuideSection? guide = shortcut switch
        {
            Native.Shortcut.Presents => GuideSection.People,
            Native.Shortcut.Strategies => GuideSection.Strategies,
            _ => null
        };
        if (panel is not null)
        {
            if (guide is { } section)
                panel.ShowGuide(section);
            else
                ClosePanel();
            return;
        }
        if (profile is null || foreground != Native.GetForegroundWindow())
            return;
        busy = true;
        HideCompanionOverlays();
        mineHud?.Hide();
        mineMap?.Hide();
        RefreshCommands();
        try
        {
            if (game?.Window != foreground || !game.Alive || game.ReadOnly)
            {
                game?.Dispose();
                game = null;
                // O launcher do port pode ter atualizado o arquivo desde a última conexão.
                var currentProfile = profiles.Resolve(Executable);
                game = new GameSession(foreground, Executable, currentProfile);
                warnedRecording = false;
            }
            if (game.Unavailable() is string reason)
                throw new InvalidOperationException(reason);

            // Um F7 já aberto pertence ao jogador. Nesse caso, o fechamento do painel deve manter a pausa.
            if (!game.F7Open)
            {
                if (!Native.SendF7(game.Window))
                    throw new InvalidOperationException("Não foi possível abrir a pausa do jogo.");
                ownsPause = true;
            }

            bool paused = false;
            for (int attempt = 0; attempt < 8 && game.Alive; attempt++)
            {
                ulong frame = game.Frame;
                await Task.Delay(40);
                if (game.F7Paused && game.Frame == frame)
                {
                    paused = true;
                    break;
                }
            }
            if (!paused)
            {
                // Deixe o F7 aberto para que o jogador possa marcar a opção de pausa.
                ownsPause = false;
                throw new InvalidOperationException("Ative a opção de pausar no painel F7 e use o atalho novamente.");
            }

            var attached = game;
            attached.WinterExactLocksLoot = () => ExactFor(attached)?.LocksWinterLoot == true;
            panel = new CheatPanel(attached, ClosePanel, ConfirmRecording, ownsPause, ExactMineControls(attached),
                ShortcutText(Native.Shortcut.MineMap));
            if (guide is { } destination)
                panel.ShowGuide(destination);
            PositionPanel();
            status.Text = "Conectado ao jogo.";
        }
        catch (Exception ex) when (Expected(ex))
        {
            ClosePanel();
            status.Text = ex.Message;
        }
        finally
        {
            busy = false;
            if (!shuttingDown)
                RefreshCommands();
        }
    }

    /// <summary>Solicita confirmação se a gravação da partida puder divergir das alterações desejadas.</summary>
    private bool ConfirmRecording()
    {
        if (warnedRecording || game?.Recording != true)
            return true;
        warnedRecording = MessageBox.Show(panel,
            "A gravação continuará. Ela guarda os comandos do jogo, mas não registra os cheats externos. O replay desta sessão pode divergir.",
            Title, MessageBoxButton.OKCancel, MessageBoxImage.Information, MessageBoxResult.Cancel) == MessageBoxResult.OK;
        return warnedRecording;
    }

    /// <summary>
    /// Vincula o controle de sorteio exato da interface clássica à sessão que está sendo exibida.
    /// </summary>
    private MineExactControls ExactMineControls(GameSession attached)
    {
        if (ExactFor(attached) is { } mode)
            return new(() => mode.ReadUi(attached), () => mode.Enable(attached), mode.Disable);

        string reason = profile?.CanUseMineExact != true
            ? "O modo exato aguarda validação para esta build. O minimapa informativo está disponível."
            : !MineExactConnection.FilesPresent(MineLayerDirectory)
                ? "Arquivos da camada Vulkan do modo exato ausentes neste pacote."
                : "Para usar o modo exato, inicie uma sessão Vulkan pelo botão Iniciar jogo com o Aurora.";
        return new(() => new(false, false, reason), () => { }, () => { });
    }

    /// <summary>Retorna a comunicação da camada somente para o processo associado à sessão.</summary>
    private MineExactSession? ExactFor(GameSession session) => exactMine?.ProcessId == session.ProcessId ? exactMine : null;

    /// <summary>
    /// Coordena a atualização periódica dos painéis e o encerramento de sessões que ficaram indisponíveis.
    /// </summary>
    private void Update()
    {
        if (busy || importing || inspection is not null || shuttingDown)
            return;
        try
        {
            if (game is { Alive: false })
            {
                StopCompanionOverlays();
                ClosePanel();
                if (ExactFor(game) is { } exact)
                {
                    exact.Dispose();
                    exactMine = null;
                }
                game.Dispose();
                game = null;
                ResetMineMap();
                status.Text = "O jogo foi fechado.";
            }
            // Atualize a sessão antes das telas. Uma restauração pode invalidar efeitos e a grade
            // que os painéis mostravam no ciclo anterior.
            if (game is { ReadOnly: false })
                game.Tick();
            if (game is not null)
                ExactFor(game)?.Tick(game);
            if (panel is not null && game?.F7Paused != true)
                ClosePanel();
            else if (panel is not null)
                PositionPanel();
            ProcessIntegrated();
            if (integratedGame == 0)
            {
                UpdateMineHud();
                UpdateCompanionOverlays();
            }
            else
            {
                mineHud?.Hide();
                mineMap?.Hide();
                HideCompanionOverlays();
            }
        }
        catch (Exception ex) when (Expected(ex))
        {
            StopCompanionOverlays();
            ClosePanel();
            mineHud?.Hide();
            ResetMineMap();
            game?.Dispose();
            game = null;
            status.Text = ex.Message;
        }
    }

    /// <summary>Guarda a escolha de visibilidade do indicador do andar.</summary>
    private void SetMineHud(bool visible)
    {
        mineHudEnabled = visible;
        if (!visible)
            mineHud?.Hide();
        try { preferences.SaveMineHud(visible); }
        catch (Exception error) when (Expected(error)) { status.Text = "Não foi possível salvar a preferência do HUD."; }
    }

    /// <summary>Confere a visita atual antes de mostrar informações da mina sobre o jogo.</summary>
    private void UpdateMineHud()
    {
        nint foreground = Native.GetForegroundWindow();
        if (game is { } attached && !attached.InMappedMine())
            ResetMineMap();
        if (panel is not null || villagerSearch is not null || resuming || profile is null || foreground == 0 ||
            (game is not null && (foreground != game.Window || Native.IsIconic(game.Window))))
        {
            mineHud?.Hide();
            mineMap?.Hide();
            mineMapTarget = 0;
            return;
        }

        long now = Environment.TickCount64;
        // Separe o ritmo de desenho do HUD das tentativas, mais caras, de encontrar o jogo.
        if (now < nextHudRefresh)
            return;
        nextHudRefresh = now + 100;
        if (game is null && now >= nextPassiveAttach && Native.LooksLikeGameWindow(foreground))
        {
            nextPassiveAttach = now + 2000;
            try { game = new GameSession(foreground, Executable, profile, readOnly: true); }
            catch (Exception error) when (Expected(error)) { return; }
        }
        if (game?.MineHudFloor() is not int floor)
        {
            mineHud?.Hide();
            mineMap?.Hide();
            mineMapTarget = 0;
            return;
        }
        bool winter = game.InWinterMine();
        if (mineHudEnabled)
        {
            mineHud ??= new MineHud();
            var (layout, stopping) = ExactFor(game)?.Map(floor, winter) ?? (null, false);
            mineHud.Present(game.Window, floor, winter, game.ActiveMine, layout is not null, stopping,
                ShortcutText(Native.Shortcut.MineMap));
        }
        UpdateMineMap(game, floor, winter);
    }

    /// <summary>Alterna a exibição do minimapa clássico sem ligar o sorteio exato.</summary>
    private void ToggleMineMap(nint foreground)
    {
        if (foreground != Native.GetForegroundWindow() || !Accepts(foreground, Native.Shortcut.MineMap))
            return;
        mineMapRequested = !mineMapRequested;
        if (!mineMapRequested)
            mineMap?.Hide();
        nextHudRefresh = 0;
        Update();
    }

    /// <summary>Combina a leitura do terreno com uma eventual grade aceita para o mesmo andar.</summary>
    private void UpdateMineMap(GameSession session, int floor, bool winter)
    {
        ulong frame = session.Frame;
        uint? serial = session.SaveStateSerial;
        if ((mineMapFrame is ulong previous && frame < previous) ||
            (mineMapSaveSerial is uint previousSerial && serial != previousSerial))
            ResetMineMap();
        mineMapFrame = frame;
        mineMapSaveSerial = serial;
        mineMapTarget = session.Window;
        if (!mineMapRequested)
            return;
        if (session.ReadMineMap(floor) is not { } snapshot)
        {
            mineMap?.Hide();
            return;
        }
        mineMap ??= new MineMapWindow();
        var (layout, stopping) = ExactFor(session)?.Map(floor, winter) ?? (null, false);
        mineMap.Present(session.Window, snapshot, layout, stopping);
    }

    /// <summary>Encerra a exibição do mapa ao invalidar a visita ou desconectar a sessão.</summary>
    private void ResetMineMap()
    {
        mineMapRequested = false;
        mineMapTarget = 0;
        mineMapFrame = null;
        mineMapSaveSerial = null;
        mineMap?.Hide();
    }

    /// <summary>Recalcula os limites do painel clássico com a posição e a escala da janela em uso.</summary>
    private void PositionPanel()
    {
        if (game is null || panel is null)
            return;
        nint foreground = Native.GetForegroundWindow();
        if (Native.IsIconic(game.Window) || (foreground != game.Window && !Native.IsWindowOrOwnedBy(foreground, panel.Handle)))
        {
            panel.Hide();
            return;
        }
        if (!Native.GetClientRect(game.Window, out var client))
            return;
        var origin = new Native.Point();
        if (!Native.ClientToScreen(game.Window, ref origin))
            return;
        if (!panel.Fit(game.Window, origin, client))
        {
            panel.Hide();
            return;
        }
        if (!panel.IsVisible && foreground == game.Window)
            panel.Present();
    }

    /// <summary>Solicita o fechamento normal com retomada diferida quando a pausa pertence ao Aurora.</summary>
    private void ClosePanel() => ClosePanel(retiring: false);

    /// <summary>
    /// Devolve o foco apenas se ainda estiver sob controle do painel e retoma somente a pausa adquirida pelo
    /// Aurora.
    /// </summary>
    private void ClosePanel(bool retiring)
    {
        var closing = panel;
        panel = null;
        bool resume = ownsPause;
        ownsPause = false;
        var target = game;
        ulong? pausedFrame = null;
        try
        {
            if (target?.Alive == true)
            {
                // Devolva o foco enquanto o painel ainda o possui, sem interromper outro aplicativo.
                if (closing is not null && Native.IsWindowOrOwnedBy(Native.GetForegroundWindow(), closing.Handle))
                    _ = Native.SetForegroundWindow(target.Window);
                if (resume && target.F7Paused)
                    pausedFrame = target.Frame;
            }
        }
        catch (Exception ex) when (Expected(ex)) { status.Text = ex.Message; }
        finally { closing?.Dismiss(); }
        if (pausedFrame is not ulong frame || target is null)
            return;
        if (retiring)
        {
            if (!Native.EscapeHeld && !Native.SendF7(target.Window))
                status.Text = "Pressione F7 no jogo para retomar a partida.";
            return;
        }
        ResumeOwnedPause(target, frame);
    }

    /// <summary>
    /// Aguarda condições seguras para liberar a pausa sem interferir em outra janela ou partida.
    /// </summary>
    private async void ResumeOwnedPause(GameSession target, ulong frame)
    {
        resuming = true;
        RefreshCommands();
        try
        {
            await Task.Delay(35);
            // Se o clique de fechar ocorreu com Esc pressionado, aguarde a soltura antes de enviar F7.
            for (int i = 0; Native.EscapeHeld && i < 25; i++)
                await Task.Delay(20);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (shuttingDown || game != target || !target.Alive || target.Frame != frame)
                    return;
                if (!target.F7Paused || Native.EscapeHeld || Native.GetForegroundWindow() != target.Window)
                    break;
                _ = Native.SendF7(target.Window);
                await Task.Delay(120);
            }
            if (!shuttingDown && game == target && target.Alive && target.F7Paused && target.Frame == frame)
                status.Text = "Pressione F7 na janela do jogo para retomar a partida.";
        }
        catch (Exception ex) when (Expected(ex)) { status.Text = ex.Message; }
        finally
        {
            resuming = false;
            if (!shuttingDown)
                RefreshCommands();
        }
    }

    /// <summary>Identifica falhas de instalação, configuração e sessão que o launcher pode apresentar ao jogador.</summary>
    private static bool Expected(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception or InvalidOperationException
            or ArgumentException or JsonException;
}
