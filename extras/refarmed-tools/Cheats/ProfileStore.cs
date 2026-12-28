using System.IO;
using System.Text.Json;

namespace Refarmed.Tools.Cheats;

/// <summary>Identificação do arquivo selecionado para conferir a correspondência entre versão e perfil.</summary>
internal sealed record PortIdentity(string Build, string Sha256);

/// <summary>
/// Resultado da inspeção local, com falhas distintas para arquivo ausente, perfil ausente e
/// incompatibilidade.
/// </summary>
internal enum InspectionState
{
    /// <summary>Arquivo identificado com perfil válido. A conexão ainda precisa ser verificada.</summary>
    Ready,
    /// <summary>A instalação selecionada não contém o executável esperado.</summary>
    MissingExecutable,
    /// <summary>A inspeção não obteve a identidade do arquivo por falha de acesso ou leitura.</summary>
    UnreadableExecutable,
    /// <summary>A identidade é conhecida, mas falta uma definição correspondente.</summary>
    MissingProfile,
    /// <summary>O arquivo ou seu perfil falhou nas verificações de compatibilidade.</summary>
    Incompatible
}

/// <summary>
/// Diagnóstico da instalação para o launcher, inclusive quando ainda não existe perfil aprovado.
/// </summary>
internal sealed record PortInspection(InspectionState State, PortIdentity? Identity, PortProfile? Profile, string? Detail = null)
{
    /// <summary>Mensagem curta que orienta a próxima ação na Central de compatibilidade.</summary>
    internal string Summary => State switch
    {
        InspectionState.Ready => "Instalação validada",
        InspectionState.MissingExecutable => "Executável não encontrado",
        InspectionState.UnreadableExecutable => "Executável inacessível",
        InspectionState.MissingProfile => "Build sem perfil validado",
        _ => "Executável ou perfil incompatível"
    };

    /// <summary>Identifica a disponibilidade do mapa exato na build inspecionada.</summary>
    internal string MineDiagnostic => Profile?.CanUseMineExact == true
        ? "Mapa exato das minas da Cachoeira e de Inverno disponível no Vulkan ao iniciar o jogo pelo complemento."
        : "O mapa exato das minas aguarda validação para esta build.";

    // A inspeção do arquivo descreve a capacidade da build. A conexão com a camada confirma
    // se o processo em execução dispõe do executor Vulkan.
    /// <summary>
    /// Distingue suporte previsto pelo perfil de disponibilidade real da camada na sessão do jogo.
    /// </summary>
    internal string Capabilities(bool layerFiles, bool layerConnected)
    {
        const string offline = "Guia e Jornada offline · disponíveis";
        if (Profile is not { } p)
            return offline + (State == InspectionState.MissingProfile ? "\nModo integrado e dois monitores · interface disponível" : "") +
                "\nLeitura da partida, cheats e mapas · bloqueados até validar o executável";

        string Native(bool supported) => !supported ? "aguarda validação" :
            layerConnected ? "conexão ativa" : !layerFiles ? "faltam arquivos da camada Vulkan" : "inicie pelo Aurora com Vulkan";
        static string Feature(bool supported) => supported ? "compatível" : "aguarda validação";
        return string.Join("\n", offline,
            "Partida solo e minimapa informativo · compatíveis",
            $"Carregamento de estados e efeitos contínuos · {Feature(p.CanTrackStateLoads)}",
            $"Plantações e aldeões · {Feature(p.CanUseFarmOverlay)}",
            $"Mapa da fazenda e planejamento agrícola · {Feature(p.CanUseJourney)}",
            $"Jornada automática e economia · {Feature(p.CanUseJourney)}",
            $"Comandos sem pausa · {Native(p.CanUseLiveCommands)}",
            $"Presentes na mochila · {Native(p.CanGiveJourneyGifts)}",
            $"Mapa exato da Cachoeira · {Native(p.CanUseMineExact)}",
            $"Mapa exato de Inverno · {Native(p.CanUseMineExact)}",
            $"Co-op local · {Feature(p.Definition.LocalCoopValidated)}");
    }

    /// <summary>Formata a identidade e o resultado da inspeção para o relatório copiável.</summary>
    internal string Diagnostic => $"{Profile?.Edition ?? "ReFarmed"} · build {Identity?.Build ?? "indisponível"}\n" +
        $"SHA-256 · {Identity?.Sha256 ?? "indisponível"}\nResultado · {Summary}";
}

/// <summary>
/// Resolve os perfis incorporados ao aplicativo e os arquivos adicionais importados pelo usuário.
/// </summary>
internal sealed class ProfileStore(string directory)
{
    private const string ResourcePrefix = "RefarmedTools.Compatibility.";
    private static readonly IReadOnlyDictionary<string, PortDefinition> Bundled = LoadBundled();

    /// <summary>Revalida o executável para uso imediato. Propaga a falha se o perfil deixou de corresponder.</summary>
    internal PortProfile Resolve(string exe) => PortProfile.Load(exe, Find);

    /// <summary>
    /// Classifica a instalação e retém a identidade do executável para orientar uma eventual importação.
    /// </summary>
    internal PortInspection Inspect(string exe, CancellationToken cancellation = default)
    {
        PortIdentity? identity = null;
        bool missing = false;
        try
        {
            // Identidade ausente aponta para uma falha anterior à identificação do executável.
            // A falta de definição só pode ser diagnosticada após uma busca bem-sucedida pelo hash.
            var verified = PortProfile.Load(exe, hash =>
            {
                var definition = Find(hash);
                missing = definition is null;
                return definition;
            }, found => identity = found, cancellation);
            return new(InspectionState.Ready, identity, verified);
        }
        catch (Exception error) when (identity is null && error is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(InspectionState.MissingExecutable, null, null);
        }
        catch (Exception error) when (error is InvalidDataException or JsonException)
        {
            return new(missing ? InspectionState.MissingProfile : InspectionState.Incompatible, identity, null,
                missing ? null : error.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new(identity is null ? InspectionState.UnreadableExecutable : InspectionState.Incompatible, identity, null);
        }
    }

    /// <summary>
    /// Abre a definição de perfil para validar sua estrutura antes de vinculá-la à instalação escolhida.
    /// </summary>
    internal static PortDefinition ReadImport(string source)
    {
        using var json = File.OpenRead(source);
        return PortDefinition.Read(json);
    }

    /// <summary>Valida o arquivo escolhido e confere a correspondência com a instalação antes de guardar o perfil.</summary>
    internal PortProfile Import(string source, string exe) => Import(ReadImport(source), exe);

    /// <summary>
    /// Confere a definição contra o executável e grava perfis adicionais sem substituir uma definição
    /// incorporada.
    /// </summary>
    internal PortProfile Import(PortDefinition definition, string exe)
    {
        if (Bundled.TryGetValue(definition.Sha256, out var bundled) && bundled != definition)
            throw new InvalidDataException("Um perfil local não pode substituir um perfil incluído no complemento.");
        var verified = PortProfile.Load(exe, hash => hash == definition.Sha256
            ? definition : throw new InvalidDataException("O SHA-256 do perfil não corresponde ao executável selecionado."));
        if (Bundled.ContainsKey(definition.Sha256))
            return verified;

        // Grave a representação já validada. O nome final deriva do hash do executável, evitando
        // que o nome fornecido na importação decida onde o perfil ficará armazenado.
        Directory.CreateDirectory(directory);
        string target = Path.Combine(directory, definition.Sha256 + ".json");
        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                JsonSerializer.Serialize(output, definition, PortDefinition.Json);
            File.Move(temporary, target, overwrite: true);
        }
        finally { File.Delete(temporary); }
        return verified;
    }

    /// <summary>
    /// Prioriza o recurso interno. O perfil local deve identificar o mesmo arquivo indicado pelo nome do
    /// JSON.
    /// </summary>
    private PortDefinition? Find(string hash)
    {
        if (Bundled.TryGetValue(hash, out var bundled))
            return bundled;
        try
        {
            using var json = File.OpenRead(Path.Combine(directory, hash + ".json"));
            var local = PortDefinition.Read(json);
            if (local.Sha256 != hash)
                throw new InvalidDataException("O SHA-256 do perfil local difere do nome do arquivo.");
            return local;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    /// <summary>
    /// Indexa as definições distribuídas pelo conteúdo do executável e rejeita identificações duplicadas.
    /// </summary>
    private static IReadOnlyDictionary<string, PortDefinition> LoadBundled()
    {
        var assembly = typeof(ProfileStore).Assembly;
        var profiles = new Dictionary<string, PortDefinition>(StringComparer.Ordinal);
        foreach (string name in assembly.GetManifestResourceNames().Where(name =>
                     name.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
        {
            using Stream json = assembly.GetManifestResourceStream(name)!;
            var definition = PortDefinition.Read(json);
            if (!profiles.TryAdd(definition.Sha256, definition))
                throw new InvalidDataException("Perfis incorporados contêm o mesmo SHA-256.");
        }
        return profiles;
    }
}
