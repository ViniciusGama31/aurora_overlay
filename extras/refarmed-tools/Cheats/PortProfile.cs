using System.Buffers.Binary;
using System.IO;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Refarmed.Tools.Cheats;

/// <summary>
/// Perfil carregado do executável conferido. Relaciona recursos permitidos às evidências da versão
/// selecionada.
/// </summary>
internal sealed class PortProfile
{
    internal const int RamSize = 0x200000;
    // O perfil JSON identifica o formato dos campos. Jornada, comandos e minas dependem de
    // validação separada por binário, pois podem mudar sem alterar o formato do diário.
    /// <summary>Capacidades avaliadas separadamente para cada binário revisado pela equipe.</summary>
    [Flags]
    private enum Validated
    {
        /// <summary>Estruturas da Jornada revisadas para o binário.</summary>
        Journey = 1,
        /// <summary>Executor de edições ao vivo revisado para a versão.</summary>
        Commands = 2,
        /// <summary>Integração de sorteio das duas minas revisada para a versão.</summary>
        Mines = 4,
        /// <summary>Reúne as três revisões, preservando as verificações de símbolos exigidas por cada recurso.</summary>
        AllThree = Journey | Commands | Mines
    }
    private static readonly IReadOnlyDictionary<string, Validated> Reviewed = new Dictionary<string, Validated>(StringComparer.OrdinalIgnoreCase)
    {
        ["094B255879B771B8B733A31DA0419DE4DE6C2BF21757EAACBD182B57877FEE1F"] = Validated.AllThree,
        ["AD4A85455BFE1C4DEDA70FE9B252F89F1D8DCF639406233CDD8928AFC3C876A2"] = Validated.AllThree,
        ["4F8BA9E08C3961A32C15EDCAA5B0A04FAB2905293F9FA6AC5B8927B4E34E36DC"] = Validated.AllThree
    };
    private const int InputScriptLength = 65536;
    private const int SymbolSize = 18;
    private const int MineCodeSampleSize = 32;
    private static readonly string[] MineCodeSymbols =
    ["oGF_FARM_80113310", "oGF_FARM_80113A20", "oGF_FARM_80112FA8", "oGF_FARM_80112D10", "savestate_point"];
    // Tamanhos mínimos exigidos para cada símbolo de dados. Os recursos opcionais seguem
    // validações próprias para que sua ausência não impeça o uso do catálogo básico.
    private static readonly Dictionary<string, int> SymbolSizes = new(StringComparer.Ordinal)
    {
        ["g_ram"] = RamSize, ["g_cfg"] = 1, ["g_frame"] = 8, ["g_view2_run"] = 4, ["g_machine"] = 4,
        ["g_p2_enabled"] = 4, ["role"] = 4, ["rec_file"] = 8, ["_ZL5open_"] = 1, ["_ZL6pause_"] = 1,
        ["want"] = 4, ["placed"] = 4, ["away"] = 4, ["exchanged"] = 4, ["me"] = 0x4A
    };

    private readonly Dictionary<string, int> offsets;
    /// <summary>Definição selecionada pela identidade do arquivo inspecionado.</summary>
    internal PortDefinition Definition { get; }
    /// <summary>Tamanho da imagem carregada, que pode diferir do tamanho do arquivo em disco.</summary>
    internal int ImageSize { get; }
    /// <summary>Trechos usados para conferir se a sessão corresponde à imagem inspecionada.</summary>
    internal IReadOnlyList<ImageEvidence> Evidence { get; }
    /// <summary>Conjunto completo de evidências da mineração ou coleção vazia quando a validação falha.</summary>
    internal IReadOnlyDictionary<string, ImageEvidence> MineCodeCandidates { get; }
    /// <summary>Deslocamento do símbolo em relação à base da imagem carregada, em bytes.</summary>
    internal int this[string symbol] => offsets[symbol];
    /// <summary>Indica se o perfil permite distinguir restaurações de estados durante a execução.</summary>
    internal bool CanTrackStateLoads => offsets.ContainsKey("savestate_serial");
    /// <summary>Exige leitura conhecida do terreno e detecção de trocas de estado.</summary>
    internal bool CanUseFarmOverlay => CanTrackStateLoads && Definition.FarmOverlayLayout == "outdoor-v1";
    private readonly Validated validated;
    /// <summary>Exibe a edição conhecida quando a build passou pela revisão específica do Aurora.</summary>
    internal string Edition => (validated, Definition.BuildId) switch
    {
        (0, _) => "ReFarmed",
        (_, "ac93bee1") => "ReFarmed 1.22 · PT-BR",
        (_, "546c8427") => "ReFarmed 1.21 · PT-BR",
        _ => "ReFarmed"
    };
    /// <summary>Requer a leitura externa da fazenda e a revisão das estruturas da Jornada.</summary>
    internal bool CanUseJourney => CanUseFarmOverlay && validated.HasFlag(Validated.Journey);
    /// <summary>Capacidade do binário. A sessão ainda precisa receber a confirmação do executor.</summary>
    internal bool CanUseLiveCommands { get; }
    /// <summary>Adicionar presentes depende tanto da leitura do inventário quanto da execução ao vivo.</summary>
    internal bool CanGiveJourneyGifts => CanUseJourney && CanUseLiveCommands;
    /// <summary>Habilita a consulta de mapas exatos somente com identificação completa da mineração.</summary>
    internal bool CanUseMineExact => CanTrackStateLoads && validated.HasFlag(Validated.Mines) &&
        MineCodeCandidates.Count == MineCodeSymbols.Length;

    /// <summary>Calcula capacidades independentes a partir da definição e das evidências encontradas.</summary>
    private PortProfile(PortDefinition definition, int imageSize, Dictionary<string, int> offsets,
        IReadOnlyList<ImageEvidence> evidence, IReadOnlyDictionary<string, ImageEvidence> mineCodeCandidates)
    {
        Definition = definition;
        validated = Reviewed.GetValueOrDefault(definition.Sha256);
        ImageSize = imageSize;
        this.offsets = offsets;
        Evidence = evidence;
        CanUseLiveCommands = CanTrackStateLoads && validated.HasFlag(Validated.Commands) &&
            mineCodeCandidates.ContainsKey("savestate_point");
        // A consulta dos comandos acima usa apenas o ponto de sincronização. Para as minas,
        // exponha evidências somente se o conjunto completo tiver sido validado.
        MineCodeCandidates = mineCodeCandidates.Count == MineCodeSymbols.Length
            ? mineCodeCandidates : new Dictionary<string, ImageEvidence>();
    }

    /// <summary>
    /// Valida formato, versão e definição do executável antes de disponibilizar o perfil para uma sessão.
    /// </summary>
    internal static PortProfile Load(string path, Func<string, PortDefinition?> find,
        Action<PortIdentity>? identified = null, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        using var stream = File.OpenRead(path);
        if (stream.Length is < 64 or > 256 * 1024 * 1024)
            throw new InvalidDataException("O tamanho do executável do ReFarmed é inválido.");
        byte[] file = new byte[stream.Length];
        stream.ReadExactly(file);
        cancellation.ThrowIfCancellationRequested();

        try
        {
            using var image = new PEReader(new MemoryStream(file, writable: false));
            var headers = image.PEHeaders;
            var pe = headers.PEHeader;
            if (headers.CoffHeader.Machine != Machine.Amd64 || pe?.Magic != PEMagic.PE32Plus ||
                pe.SizeOfImage <= 0 || headers.IsDll)
                throw new InvalidDataException("Selecione um executável Windows x64 do ReFarmed.");

            var (build, marker) = ReadBuild(file, headers);
            string hash = Convert.ToHexString(SHA256.HashData(file));
            // Informe a identidade antes de procurar o JSON. Assim a Central ainda pode indicar qual
            // perfil deve ser importado se o executável for desconhecido.
            identified?.Invoke(new(build, hash));
            cancellation.ThrowIfCancellationRequested();
            var definition = find(hash);
            if (definition is null)
                throw new InvalidDataException($"Build {build} sem perfil validado. SHA-256 {hash}. " +
                    "Importe um perfil correspondente ou use F5 no jogo.");
            if (!hash.Equals(definition.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("O SHA-256 do perfil não corresponde ao executável.");
            if (!build.Equals(definition.BuildId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"O perfil é da build {definition.BuildId} e o executável é da build {build}.");

            var mineCodeCandidates = new Dictionary<string, ImageEvidence>(StringComparer.Ordinal);
            var offsets = ReadSymbols(file, headers, pe.SizeOfImage, definition.InputScriptOffset, mineCodeCandidates);
            var evidence = new List<ImageEvidence>
            {
                new(headers.CoffHeaderStartOffset - 4, file.AsSpan(headers.CoffHeaderStartOffset - 4, 24).ToArray()),
                marker
            };
            // A nota do vinculador é independente do identificador de versão exibido pelo ReFarmed.
            var linkNote = headers.SectionHeaders.FirstOrDefault(section => section.Name == ".buildid");
            if (linkNote.VirtualSize is > 0 and <= 4096)
                evidence.Add(new(linkNote.VirtualAddress, RawSection(file, linkNote).Slice(0, linkNote.VirtualSize).ToArray()));
            return new(definition, pe.SizeOfImage, offsets, evidence, mineCodeCandidates);
        }
        catch (BadImageFormatException ex)
        {
            throw new InvalidDataException("O arquivo não é um executável PE válido.", ex);
        }
    }

    /// <summary>
    /// Localiza o marcador de versão e conserva a evidência necessária para conferir a imagem em uso.
    /// </summary>
    private static (string Build, ImageEvidence Marker) ReadBuild(byte[] file, PEHeaders headers)
    {
        ReadOnlySpan<byte> prefix = "HMBTN-BUILD 0x"u8;
        ImageEvidence? found = null;
        string? build = null;
        foreach (var section in headers.SectionHeaders.Where(s => s.Name == ".rdata"))
        {
            var raw = RawSection(file, section);
            int start = 0;
            while (start < raw.Length)
            {
                int match = raw[start..].IndexOf(prefix);
                if (match < 0)
                    break;
                int offset = start + match;
                start = offset + prefix.Length;
                if (raw.Length - start < 9 || raw[start + 8] != 0)
                    continue;
                string id = Encoding.ASCII.GetString(raw.Slice(start, 8));
                if (!id.All(Uri.IsHexDigit))
                    continue;
                if (found is not null)
                    throw new InvalidDataException("O executável contém mais de um identificador de build.");
                build = id.ToLowerInvariant();
                found = new(section.VirtualAddress + offset, raw.Slice(offset, prefix.Length + 9).ToArray());
            }
        }
        return found is not null && build is not null ? (build, found)
            : throw new InvalidDataException("Identificador HMBTN-BUILD ausente no executável.");
    }

    /// <summary>
    /// Interpreta a tabela de símbolos do executável para verificar os dados exigidos pelas funções do
    /// complemento.
    /// </summary>
    private static Dictionary<string, int> ReadSymbols(byte[] file, PEHeaders headers, int imageSize, int inputScriptOffset,
        Dictionary<string, ImageEvidence> mineCodeCandidates)
    {
        int table = headers.CoffHeader.PointerToSymbolTable;
        int count = headers.CoffHeader.NumberOfSymbols;
        long end = table + (long)count * SymbolSize;
        if (table <= 0 || count <= 0 || end > file.Length - 4)
            throw new InvalidDataException("A build não tem uma tabela COFF utilizável para o complemento.");

        int strings = (int)end;
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(strings));
        if (length < 4 || length > file.Length - strings)
            throw new InvalidDataException("A tabela de nomes COFF é inválida.");
        var names = file.AsSpan(strings, (int)length);
        var offsets = new Dictionary<string, int>(StringComparer.Ordinal);
        var stateStatuses = new HashSet<int>();
        var duplicateMineSymbols = new HashSet<string>(StringComparer.Ordinal);
        int stateSerial = -1, stateFunction = -1, stateFileOffset = -1;
        for (int index = 0; index < count;)
        {
            var symbol = file.AsSpan(table + index * SymbolSize, SymbolSize);
            int step = 1 + symbol[17];
            if (step > count - index)
                throw new InvalidDataException("Registro auxiliar COFF inválido.");
            index += step;
            int number = BinaryPrimitives.ReadInt16LittleEndian(symbol[12..]);
            if (number <= 0 || number > headers.SectionHeaders.Length)
                continue;

            string name = ReadName(symbol, names);
            var section = headers.SectionHeaders[number - 1];
            uint relative = BinaryPrimitives.ReadUInt32LittleEndian(symbol[8..]);
            long rva = section.VirtualAddress + (long)relative;
            long raw = section.PointerToRawData + (long)relative;
            if (MineCodeSymbols.Contains(name, StringComparer.Ordinal) && !duplicateMineSymbols.Contains(name))
            {
                const SectionCharacteristics code = SectionCharacteristics.MemRead | SectionCharacteristics.MemExecute;
                if (section.Name == ".text" && (section.SectionCharacteristics & code) == code &&
                    (section.SectionCharacteristics & SectionCharacteristics.MemWrite) == 0 &&
                    rva > 0 && rva + MineCodeSampleSize <= imageSize &&
                    relative + (long)MineCodeSampleSize <= Math.Min(section.VirtualSize, section.SizeOfRawData) &&
                    raw >= 0 && raw + MineCodeSampleSize <= file.Length &&
                    mineCodeCandidates.TryAdd(name, new((int)rva, file.AsSpan((int)raw, MineCodeSampleSize).ToArray())))
                    continue;
                // Uma referência ambígua invalida a evidência opcional sem descartar o perfil básico.
                duplicateMineSymbols.Add(name);
                mineCodeCandidates.Remove(name);
            }
            if (name is "status" or "serial" && rva > 0 && rva + 4 <= imageSize &&
                relative + 4L <= section.VirtualSize &&
                (section.SectionCharacteristics & (SectionCharacteristics.MemWrite | SectionCharacteristics.MemExecute)) == SectionCharacteristics.MemWrite)
            {
                if (name == "status")
                    stateStatuses.Add((int)rva);
                else
                    stateSerial = stateSerial == -1 ? (int)rva : -2;
            }
            if (name == "savestate_status" && rva > 0 && rva + 192 < imageSize &&
                (section.SectionCharacteristics & SectionCharacteristics.MemExecute) != 0 &&
                relative + 192L <= section.SizeOfRawData && section.PointerToRawData + (long)relative + 192 <= file.Length)
            {
                stateFunction = (int)rva;
                stateFileOffset = section.PointerToRawData + (int)relative;
            }
            if (!SymbolSizes.TryGetValue(name, out int size))
                continue;
            // Uma função estática e um dado de outra unidade de compilação podem ter o mesmo nome
            // COFF, como want em farmmix e savestate. Só ignore uma função explicitamente
            // identificada como tal em uma seção executável.
            ushort type = BinaryPrimitives.ReadUInt16LittleEndian(symbol[14..]);
            if ((type & 0x30) == 0x20 && (section.SectionCharacteristics & SectionCharacteristics.MemExecute) != 0)
                continue;
            if (name == "g_cfg")
                size = inputScriptOffset + InputScriptLength;
            const SectionCharacteristics required = SectionCharacteristics.MemRead | SectionCharacteristics.MemWrite;
            if ((section.SectionCharacteristics & required) != required ||
                (section.SectionCharacteristics & SectionCharacteristics.MemExecute) != 0 ||
                relative + (long)size > section.VirtualSize || rva <= 0 || rva + size > imageSize)
                throw new InvalidDataException($"O símbolo {name} está fora de uma seção de dados válida.");
            if (!offsets.TryAdd(name, (int)rva))
                throw new InvalidDataException($"O executável contém mais de um símbolo {name}.");
        }

        var missing = SymbolSizes.Keys.Where(name => !offsets.ContainsKey(name)).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException($"Símbolos necessários ausentes: {string.Join(", ", missing)}.");
        if (stateSerial > 0 && stateFileOffset >= 0)
        {
            // Confira se os candidatos de serial e resultado correspondem ao par consultado por
            // savestate_status. Os nomes isolados são compartilhados por vários módulos.
            var code = file.AsSpan(stateFileOffset, 192);
            for (int i = 0; i < code.Length - 13; i++)
            {
                if (code[i] != 0x8B || code[i + 1] != 0x05 || code[i + 6] != 0x89 || code[i + 7] != 0x06 ||
                    code[i + 8] != 0x8B || code[i + 9] != 0x05)
                    continue;
                long serialTarget = stateFunction + i + 6L + BinaryPrimitives.ReadInt32LittleEndian(code[(i + 2)..]);
                long statusTarget = stateFunction + i + 14L + BinaryPrimitives.ReadInt32LittleEndian(code[(i + 10)..]);
                if (serialTarget != stateSerial || statusTarget is <= 0 or > int.MaxValue || !stateStatuses.Contains((int)statusTarget))
                    continue;
                offsets.Add("savestate_serial", stateSerial);
                offsets.Add("savestate_result", (int)statusTarget);
                break;
            }
        }
        return offsets;
    }

    /// <summary>Interpreta nomes curtos ou referências à tabela de nomes longos do formato COFF.</summary>
    private static string ReadName(ReadOnlySpan<byte> symbol, ReadOnlySpan<byte> names)
    {
        ReadOnlySpan<byte> bytes;
        if (BinaryPrimitives.ReadUInt32LittleEndian(symbol) == 0)
        {
            uint offset = BinaryPrimitives.ReadUInt32LittleEndian(symbol[4..]);
            if (offset < 4 || offset >= names.Length)
                throw new InvalidDataException("Nome COFF fora da tabela de strings.");
            bytes = names[(int)offset..];
            int end = bytes.IndexOf((byte)0);
            if (end < 0)
                throw new InvalidDataException("Nome COFF sem terminador.");
            bytes = bytes[..end];
        }
        else
        {
            bytes = symbol[..8];
            int end = bytes.IndexOf((byte)0);
            if (end >= 0)
                bytes = bytes[..end];
        }
        return Encoding.ASCII.GetString(bytes);
    }

    /// <summary>
    /// Limita a leitura ao intervalo da seção presente no arquivo e representado na imagem carregada.
    /// </summary>
    private static ReadOnlySpan<byte> RawSection(byte[] file, SectionHeader section)
    {
        int length = Math.Min(section.VirtualSize, section.SizeOfRawData);
        if (length < 0 || section.PointerToRawData < 0 || section.PointerToRawData > file.Length - length)
            throw new InvalidDataException("Seção PE fora do executável.");
        return file.AsSpan(section.PointerToRawData, length);
    }
}

/// <summary>Trecho de referência associado a um deslocamento relativo à imagem do executável.</summary>
internal sealed record ImageEvidence(int Offset, byte[] Bytes);

/// <summary>Contrato do perfil offline. Recursos nativos passam por validação adicional no Aurora.</summary>
internal sealed record PortDefinition(int SchemaVersion, string BuildId, string Sha256, string RamLayout,
    int InputScriptOffset, bool LocalCoopValidated, string? FarmOverlayLayout = null)
{
    // Aceitar chaves desconhecidas ou repetidas poderia esconder um erro de digitação em um
    // perfil local e deixar o autor acreditar que a opção teve efeito.
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    /// <summary>
    /// Limita o tamanho de entrada e rejeita esquemas, campos, identificadores ou formatos de RAM
    /// incompatíveis.
    /// </summary>
    internal static PortDefinition Read(Stream file)
    {
        if (file.Length is < 1 or > 16 * 1024)
            throw new InvalidDataException("Tamanho de perfil de compatibilidade inválido.");
        var definition = JsonSerializer.Deserialize<PortDefinition>(file, Json);
        if (definition is not { SchemaVersion: 1, BuildId.Length: 8, Sha256.Length: 64,
                RamLayout: "slus-01115-refarmed-v1", InputScriptOffset: >= 1 and <= 16384 } ||
            !definition.BuildId.All(Uri.IsHexDigit) || !definition.Sha256.All(Uri.IsHexDigit) ||
            definition.FarmOverlayLayout is not (null or "outdoor-v1"))
            throw new InvalidDataException("Perfil inválido ou formato de RAM ainda não suportado.");
        return definition with { BuildId = definition.BuildId.ToLowerInvariant(), Sha256 = definition.Sha256.ToUpperInvariant() };
    }
}
