using System.Buffers.Binary;
using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;

/// <summary>Diagnósticos opcionais de compatibilidade. Os ensaios com processo em execução exigem seleção
/// explícita na linha de comando.</summary>
internal static class CompatibilityChecks
{
    /// <summary>Distingue verificação do arquivo, consulta de uma sessão e exercício de comandos em ambiente
    /// isolado.</summary>
    internal static bool TryRun(string[] args)
    {
        if (args is not ["--verify-port", _] && args is not ["--probe-port" or "--exercise-port", _, _])
            return false;

        string executable = Path.GetFullPath(args[1]);
        // Os dois modos com PID exigem o executável correspondente. Somente o ensaio explícito chama
        // Exercise.
        if (args[0] is "--probe-port" or "--exercise-port")
        {
            var profile = new ProfileStore(Path.GetTempPath()).Resolve(executable);
            using var process = Process.GetProcessById(int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture));
            if (args[0] == "--exercise-port")
            {
                Exercise(process, executable, profile);
                return true;
            }
            // O diagnóstico também funciona com cópias iniciadas sem janela de jogo.
            using var session = GameSession.OpenForDiagnostics(process.Id, executable, profile);
            string? reason = session.Unavailable();
            nint window = process.MainWindowHandle;
            Native.GetClientRect(window, out var client);
            var origin = new Native.Point();
            Native.ClientToScreen(window, ref origin);
            Native.Rect monitor = default;
            bool monitorFound = window != 0 && Native.TryGetMonitorBounds(window, out monitor);
            var map = session.MineHudFloor() is int floor ? session.ReadMineMap(floor) : null;
            var villager = session.ReadVillager(VillagerOverlay.People.Single(person => person.Id == 3));
            var farm = session.ReadFarmOverlay();
            // A saída JSON separa os recursos da versão dos dados observados. Dinheiro e energia
            // indisponíveis ficam nulos.
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                profile.Definition.BuildId, profile.CanTrackStateLoads, profile.CanUseLiveCommands,
                profile.CanUseJourney, profile.CanGiveJourneyGifts, profile.CanUseMineExact,
                session.F7Open, session.F7Paused, session.LocalCoop, session.Replay, session.Demo,
                session.OnlineRole, session.Recording, session.Frame, Unavailable = reason,
                GameForeground = window != 0 && Native.GetForegroundWindow() == window,
                Minimized = window != 0 && Native.IsIconic(window),
                AreaDoJogo = new { origin.X, origin.Y, Width = client.Right, Height = client.Bottom },
                CobreMonitor = monitorFound && origin.X == monitor.Left && origin.Y == monitor.Top &&
                    client.Right == monitor.Right - monitor.Left && client.Bottom == monitor.Bottom - monitor.Top,
                Money = reason is null ? session.Read(Catalog.Money, 4) : (uint?)null,
                Stamina = reason is null ? session.Read(Catalog.Stamina, 2) : (uint?)null,
                PontosMineEncontrados = profile.MineCodeCandidates.Count,
                PontosMineConferem = session.MineCodeMatchesLoadedImage(),
                Mina = session.InWaterfallMine() ? "Cachoeira" : session.InWinterMine() ? "Inverno" : null,
                Overlay = new { session.SupportsFarmOverlay, Area = session.Read(0xA0466, 2), Karen = villager,
                    Observados = VillagerOverlay.People.Where(person => session.ReadVillager(person)?.Observed == true)
                        .Select(person => person.Name).ToArray(),
                    Fazenda = farm is null ? null : new { farm.ToWater, farm.ToHarvest } },
                Minimapa = map is null ? null : new
                {
                    map.Floor, map.PlayerCell, Elegiveis = map.Tiles.Count(t => t == MineTile.TryDigging),
                    Cavados = map.Tiles.Count(t => t == MineTile.Dug), Escadas = map.Tiles.Count(t => t is MineTile.Downstairs or MineTile.Upstairs)
                }
            }));
            return true;
        }

        // Trabalhe em uma pasta temporária para que perfis simulados não contaminem a lista do usuário.
        string root = Directory.CreateTempSubdirectory("refarmed-compat-").FullName;
        try
        {
            var store = new ProfileStore(Path.Combine(root, "profiles"));
            var first = store.Inspect(executable);
            var original = first.Profile ?? throw new InvalidOperationException(first.Summary);
            if (first.State != InspectionState.Ready ||
                store.Inspect(executable).Identity != first.Identity ||
                store.Inspect(Path.Combine(root, "ausente.exe")).State != InspectionState.MissingExecutable)
                throw new InvalidOperationException("A inspeção não classificou corretamente a instalação.");
            // Um arquivo incompatível e um arquivo ocupado exigem orientações de recuperação diferentes
            // na interface.
            string bad = Path.Combine(root, "invalid.exe");
            File.WriteAllBytes(bad, new byte[128]);
            if (store.Inspect(bad).State != InspectionState.Incompatible)
                throw new InvalidOperationException("Um executável inválido não foi diagnosticado.");
            using (File.Open(bad, FileMode.Open, FileAccess.Read, FileShare.None))
                if (store.Inspect(bad).State != InspectionState.UnreadableExecutable)
                    throw new InvalidOperationException("Um arquivo bloqueado não foi diagnosticado.");
            Console.WriteLine($"Build {original.Definition.BuildId} · input_script +{original.Definition.InputScriptOffset} · PE validado.");
            Console.WriteLine(original.CanTrackStateLoads ? "Indicador nativo de carregamento validado no executável."
                : "Indicador de carregamento ausente ou incompatível. Efeitos contínuos indisponíveis.");
            Console.WriteLine(first.MineDiagnostic);
            if (original.Definition.BuildId == "ac93bee1")
            {
                // Confira as referências COFF da camada 1.22 PT-BR com valores independentes do perfil.
                if (!original.CanUseFarmOverlay || !original.CanUseJourney || !original.CanUseLiveCommands ||
                    !original.CanGiveJourneyGifts || !original.CanUseMineExact || original.Definition.LocalCoopValidated ||
                    original["g_cfg"] + original.Definition.InputScriptOffset != 0x1C02608 + 3352 ||
                    original["g_ram"] != 0x1C16200 || original["g_machine"] != 0x1BBEB20 ||
                    original["role"] != 0x1E59564 || original["g_p2_enabled"] != 0x1E5F058 ||
                    original["savestate_result"] != 0x209B040 || original["savestate_serial"] != 0x209B044 ||
                    original.MineCodeCandidates["savestate_point"].Offset != 0x1E8020 ||
                    original.MineCodeCandidates["oGF_FARM_80113310"].Offset + 0x6A4 != 0x555724 ||
                    original.MineCodeCandidates["oGF_FARM_80113310"].Offset + 0x8D4 != 0x555954 ||
                    original.MineCodeCandidates["oGF_FARM_80113A20"].Offset + 0x1E4 != 0x556484)
                    throw new InvalidOperationException("Perfil e camada Vulkan divergiram da build PT-BR 1.22.");
                if (!first.Capabilities(false, false).Contains("faltam arquivos") ||
                    !first.Capabilities(true, true).Contains("Comandos sem pausa · conexão ativa"))
                    throw new InvalidOperationException("A Central não distinguiu pacote incompleto e camada conectada.");
                Console.WriteLine("1.22 PT-BR · Jornada, fazenda, comandos e pontos das duas minas conferidos.");
            }

            // Use o executável original como referência. As cópias modificadas só serão lidas como dados.
            byte[] future = File.ReadAllBytes(executable);
            using var reader = new PEReader(new MemoryStream(future, writable: false));
            // O marcador é relativo ao início da imagem carregada. Converta sua posição para a seção
            // correspondente no arquivo.
            var marker = original.Evidence[1];
            var data = reader.PEHeaders.SectionHeaders.Single(s => s.Name == ".rdata");
            int location = data.PointerToRawData + marker.Offset - data.VirtualAddress;
            byte old = future[location + marker.Bytes.Length - 2];
            byte replacement = old == (byte)'0' ? (byte)'1' : (byte)'0';
            future[location + marker.Bytes.Length - 2] = replacement;

            string copy = Path.Combine(root, "candidate.bin");
            File.WriteAllBytes(copy, future);
            var candidate = original.Definition with
            {
                BuildId = original.Definition.BuildId[..^1] + (char)replacement,
                Sha256 = Convert.ToHexString(SHA256.HashData(future)),
                LocalCoopValidated = false,
                FarmOverlayLayout = null
            };
            // Uma identidade nova deve bloquear comandos até a importação de um perfil compatível com a
            // cópia.
            ExpectRejected(() => store.Resolve(copy));
            var unknown = store.Inspect(copy);
            if (unknown.State != InspectionState.MissingProfile || unknown.Identity != new PortIdentity(candidate.BuildId, candidate.Sha256) ||
                unknown.Diagnostic.Contains(root, StringComparison.OrdinalIgnoreCase) ||
                !unknown.Capabilities(true, false).Contains("bloqueados") || unknown.Profile is not null)
                throw new InvalidOperationException("O diagnóstico da build desconhecida está incorreto.");
            ExpectRejected(() => PortProfile.Load(copy, _ => candidate with { Sha256 = original.Definition.Sha256 }));
            string json = Path.Combine(root, "candidate.json");
            File.WriteAllText(json, JsonSerializer.Serialize(candidate, PortDefinition.Json));
            ExpectRejected(() => store.Import(json, executable));
            var imported = store.Import(json, copy);
            // Mesmo após aceitar a identidade, os recursos que exigem validação adicional continuam
            // desabilitados.
            if (imported.CanUseFarmOverlay || imported.CanUseJourney || imported.CanGiveJourneyGifts ||
                imported.CanUseLiveCommands || imported.CanUseMineExact ||
                imported.Definition != candidate || store.Resolve(copy).Definition != candidate ||
                imported["g_ram"] != original["g_ram"])
                throw new InvalidOperationException("O perfil da build simulada não foi reaplicado.");
            ExpectRejected(() => store.Import(candidate with { BuildId = original.Definition.BuildId }, copy));
            string brokenJson = Path.Combine(root, "broken.json");
            File.WriteAllText(brokenJson, "{}");
            ExpectRejected(() => store.Import(brokenJson, copy));
            if (store.Inspect(copy).Profile?.Definition != candidate)
                throw new InvalidOperationException("Uma importação recusada substituiu o perfil local válido.");

            // Recalcule a identidade depois de invalidar a contagem de símbolos. A rejeição precisa vir
            // do leitor COFF.
            int coff = reader.PEHeaders.CoffHeaderStartOffset;
            BinaryPrimitives.WriteInt32LittleEndian(future.AsSpan(coff + 8, 4), int.MaxValue);
            File.WriteAllBytes(copy, future);
            var malformed = candidate with { Sha256 = Convert.ToHexString(SHA256.HashData(future)) };
            ExpectRejected(() => PortProfile.Load(copy, _ => malformed));
            Console.WriteLine("Perfil futuro simulado aceito após importação. SHA divergente e COFF inválido rejeitados.");
        }
        finally
        {
            foreach (string file in Directory.GetFiles(root))
                File.Delete(file);
            string local = Path.Combine(root, "profiles");
            if (Directory.Exists(local))
            {
                foreach (string file in Directory.GetFiles(local))
                    File.Delete(file);
                Directory.Delete(local);
            }
            Directory.Delete(root);
        }
        return true;
    }

    /// <summary>Exige que dados de compatibilidade inválidos sejam rejeitados pelo fluxo real de
    /// validação.</summary>
    private static void ExpectRejected(Action operation)
    {
        try { operation(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("O teste deveria rejeitar o executável ou perfil.");
    }

    /// <summary>Exerce alterações em uma cópia de teste identificada pelo diretório. A instalação de uso
    /// diário deve ficar fora deste percurso.</summary>
    private static void Exercise(Process process, string executable, PortProfile profile)
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(executable)!);
        if (!folder.Name.StartsWith("refarmed-profile-test-", StringComparison.Ordinal) ||
            !string.Equals(folder.Parent?.FullName, Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("O teste de escrita exige uma instalação isolada na pasta temporária.");

        using var game = new GameSession(process.MainWindowHandle, executable, profile);
        var money = Catalog.Fields.Single(field => field.Address == Catalog.Money);
        var stamina = Catalog.Fields.Single(field => field.Address == Catalog.Stamina);
        if (game.Recording || game.LocalCoop || !game.Available(money) || !game.Available(stamina))
            throw new InvalidOperationException("Abra o painel sobre uma partida solo pausada e sem gravação na instalação de teste.");

        uint beforeMoney = game.Read(Catalog.Money, 4);
        uint beforeStamina = game.Read(Catalog.Stamina, 2);
        uint maximum = game.Read(Catalog.StaminaMax, 2);
        if (maximum is < 2 or > 200)
            throw new InvalidOperationException("Energia máxima inesperada na partida de teste.");

        try
        {
            // Use valores diferentes dos iniciais para que uma escrita ignorada não pareça bem-sucedida.
            uint moneyTest = beforeMoney == 1234 ? 1235u : 1234u;
            uint staminaTest = beforeStamina == 1 ? 0u : 1u;
            game.Apply(money, moneyTest);
            game.Apply(stamina, staminaTest);
            if (game.Read(Catalog.Money, 4) != moneyTest || game.Read(Catalog.Stamina, 2) != staminaTest)
                throw new InvalidOperationException("A leitura após aplicar o cheat não corresponde ao valor solicitado.");
            Console.WriteLine($"Escritas confirmadas · dinheiro {beforeMoney} → {moneyTest} · stamina {beforeStamina} → {staminaTest}.");
            // Uma edição inválida mantém o efeito ativo. Uma edição válida com autorização deve
            // desligá-lo e aplicar o valor.
            game.SetEffect(Effect.Stamina, true);
            uint beforeConflict = game.Read(Catalog.Stamina, 2);
            ExpectRejected(() => game.Apply(stamina, maximum + 1, Effect.Stamina));
            if (game.ConflictingEffect(stamina) != Effect.Stamina || game.Read(Catalog.Stamina, 2) != beforeConflict)
                throw new InvalidOperationException("Uma edição inválida alterou o efeito ou o valor da partida.");
            game.Apply(stamina, 2, Effect.Stamina);
            if (game.ConflictingEffect(stamina) != Effect.None || game.Read(Catalog.Stamina, 2) != 2)
                throw new InvalidOperationException("Desligar e aplicar não atualizou o valor e a ativação.");
            Console.WriteLine("Conflito confirmado · edição inválida preservou o efeito · edição válida desligou e aplicou.");
        }
        finally
        {
            game.SetEffect(Effect.Stamina, false);
            game.Apply(money, beforeMoney);
            game.Apply(stamina, beforeStamina);
        }

        // Esta segunda etapa altera a energia na cópia descartável. Aguarde um quadro após a retomada
        // para diferenciar a reposição contínua de uma leitura feita durante a pausa.
        if (game.Read(Catalog.Stamina, 2) >= maximum)
            game.Apply(stamina, maximum - 1);
        ulong pausedFrame = game.Frame;
        game.SetEffect(Effect.Stamina, true);
        Console.WriteLine("Aguardando retomar a partida para verificar o efeito contínuo.");
        for (int i = 0; i < 200 && game.Alive; i++)
        {
            game.Tick();
            if (!game.F7Open && game.Frame > pausedFrame && game.Read(Catalog.Stamina, 2) == maximum)
            {
                Console.WriteLine($"Partida retomada e efeito de stamina confirmado · {maximum}/{maximum}.");
                return;
            }
            Thread.Sleep(100);
        }
        throw new InvalidOperationException("A retomada ou o efeito contínuo não apareceu dentro do prazo do teste.");
    }
}
