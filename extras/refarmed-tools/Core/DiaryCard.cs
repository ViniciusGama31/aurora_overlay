using System.Buffers.Binary;

namespace Refarmed.Tools;

/// <summary>Número exibido ao jogador e cadeia de blocos físicos do diário, na ordem lógica de
/// leitura.</summary>
public sealed record Diary(int Number, IReadOnlyList<int> Blocks)
{
    /// <summary>Mostra o número do diário no jogo, sem expor os blocos físicos do
    /// cartão.</summary>
    public override string ToString() => $"Diário {Number}";
}

/// <summary>Imagem de cartão de 128 KiB. A edição ocorre em uma cópia e a exportação mantém os outros diários
/// e arquivos.</summary>
public sealed class DiaryCard
{
    /// <summary>Tamanho em bytes da imagem bruta aceita, sem cabeçalho de outro formato.</summary>
    public const int Size = 128 * 1024;
    private const int BlockSize = 8192;
    private const int FrameSize = 128;
    private const int PayloadStart = 5 * FrameSize;
    private const int MetadataStart = 4 * FrameSize;
    private readonly byte[] card;

    /// <summary>Diários reconhecidos no diretório, ordenados pelo número que o jogador vê. Abrir
    /// um deles valida seus dados.</summary>
    public IReadOnlyList<Diary> Diaries { get; }

    /// <summary>Valida o diretório do cartão inteiro antes de oferecer os diários compatíveis do
    /// jogo.</summary>
    public DiaryCard(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Size || !bytes[..2].SequenceEqual("MC"u8) || Xor(bytes[..FrameSize]) != 0)
            throw new InvalidDataException("O arquivo não é uma imagem válida de cartão PlayStation de 128 KiB.");
        card = bytes.ToArray();

        // Cada entrada de remapeamento deve conter o marcador de setor não utilizado.
        for (int frame = 16; frame < 36; frame++)
            if (BinaryPrimitives.ReadUInt32LittleEndian(Frame(frame)) != uint.MaxValue)
                throw new InvalidDataException("Cartões com setores remapeados não são compatíveis com este editor.");

        var diaries = new List<Diary>();
        var allocated = new HashSet<int>();
        var numbers = new HashSet<int>();
        for (int first = 1; first <= 15; first++)
        {
            var entry = Frame(first);
            if (Xor(entry) != 0)
                throw new InvalidDataException($"Checksum inválido na entrada {first} do cartão.");
            if (entry[0] != 0x51)
                continue;

            uint length = BinaryPrimitives.ReadUInt32LittleEndian(entry[4..8]);
            // Até os arquivos de outros jogos precisam ocupar blocos distintos dos diários que serão
            // editados.
            var blocks = ReadChain(first, allocated);
            if (length == 0 || length > BlockSize * blocks.Count || length <= BlockSize * (blocks.Count - 1))
                throw new InvalidDataException($"Tamanho inválido na entrada {first} do cartão.");
            if (!entry[10..27].SequenceEqual("BASLUS-01115-FARM"u8) || entry[27] is < (byte)'0' or > (byte)'2' || entry[28] != 0)
                continue;

            // O sufixo do nome de arquivo varia de 0 a 2. Cada diário ocupa quatro blocos, que podem
            // estar dispersos.
            int number = entry[27] - '0' + 1;
            if (!numbers.Add(number) || blocks.Count != 4 || length != BlockSize * 4)
                throw new InvalidDataException($"Estrutura inválida para o diário {number}.");
            diaries.Add(new(number, blocks.AsReadOnly()));
        }
        Diaries = diaries.OrderBy(x => x.Number).ToList().AsReadOnly();
    }

    /// <summary>Retorna uma vista de 128 bytes do cartão. No diretório, o número da entrada coincide
    /// com o bloco descrito.</summary>
    private ReadOnlySpan<byte> Frame(int frame) => card.AsSpan(frame * FrameSize, FrameSize);

    /// <summary>Percorre os blocos até o marcador final. O conjunto compartilhado detecta laços e blocos
    /// usados por dois arquivos.</summary>
    private List<int> ReadChain(int first, HashSet<int> allocated)
    {
        var blocks = new List<int>();
        int block = first;
        while (true)
        {
            if (block is < 1 or > 15 || !allocated.Add(block))
                throw new InvalidDataException("Cadeia de blocos inválida ou sobreposta.");
            blocks.Add(block);
            var frame = Frame(block);
            int next = BinaryPrimitives.ReadUInt16LittleEndian(frame[8..10]);
            int expected = block == first ? 0x51 : next == 0xFFFF ? 0x53 : 0x52;
            if (frame[0] != expected || Xor(frame) != 0)
                throw new InvalidDataException($"Entrada inválida na cadeia do bloco {block}.");
            if (next == 0xFFFF)
                return blocks;
            // A tabela armazena os elos a partir de zero. O bloco físico zero é reservado ao diretório.
            block = next + 1;
        }
    }

    /// <summary>Reúne os quatro blocos do diário selecionado e confere a integridade de seus
    /// setores.</summary>
    public DiaryData Open(Diary diary)
    {
        if (!Diaries.Contains(diary))
            throw new ArgumentException("O diário pertence a outro cartão.", nameof(diary));
        byte[] content = diary.Blocks.SelectMany(block => card.AsSpan(block * BlockSize, BlockSize).ToArray()).ToArray();
        ValidateDiary(content);
        return new DiaryData(content);
    }

    /// <summary>Produz uma nova imagem do cartão, substituindo somente os blocos pertencentes ao diário
    /// escolhido.</summary>
    public byte[] Export(Diary diary, DiaryData data)
    {
        if (!Diaries.Contains(diary))
            throw new ArgumentException("O diário pertence a outro cartão.", nameof(diary));
        byte[] content = data.Serialize();
        ValidateDiary(content);
        byte[] output = (byte[])card.Clone();
        for (int i = 0; i < diary.Blocks.Count; i++)
            content.AsSpan(i * BlockSize, BlockSize).CopyTo(output.AsSpan(diary.Blocks[i] * BlockSize));
        return output;
    }

    /// <summary>Confere o cabeçalho, o XOR de cada setor e o acumulado que o jogo guarda nos
    /// metadados.</summary>
    private static void ValidateDiary(ReadOnlySpan<byte> data)
    {
        if (!data[..2].SequenceEqual("SC"u8) || data[2] != 0x13 || data[3] != 4 ||
            Xor(data.Slice(MetadataStart, FrameSize)) != 0)
            throw new InvalidDataException("Cabeçalho do diário incompatível ou corrompido.");
        byte aggregate = 0;
        for (int start = PayloadStart; start < data.Length; start += FrameSize)
        {
            var frame = data.Slice(start, FrameSize);
            if (Xor(frame) != 0)
                throw new InvalidDataException($"Checksum inválido no setor {start / FrameSize} do diário.");
            aggregate ^= frame[^1];
        }
        if (data[MetadataStart + 56] != aggregate)
            throw new InvalidDataException("Checksum geral do diário inválido.");
    }

    /// <summary>Calcula o verificador do setor. Quando os dados incluem o próprio verificador, o
    /// resultado esperado é zero.</summary>
    private static byte Xor(ReadOnlySpan<byte> data)
    {
        byte result = 0;
        foreach (byte value in data)
            result ^= value;
        return result;
    }

    /// <summary>Área de trabalho de um diário. O conteúdo editável junta 127 bytes úteis de cada um dos 201
    /// primeiros setores de dados.</summary>
    public sealed class DiaryData
    {
        private readonly byte[] raw;
        private readonly byte[] payload = new byte[201 * 127];
        private readonly byte[] originalPayload;

        /// <summary>Reúne os bytes úteis de cada setor e preserva a carga original dos itens para
        /// desfazer trocas antes da exportação.</summary>
        internal DiaryData(byte[] raw)
        {
            this.raw = raw;
            for (int i = 0; i < 201; i++)
                raw.AsSpan(PayloadStart + i * FrameSize, 127).CopyTo(payload.AsSpan(i * 127));
            originalPayload = (byte[])payload.Clone();
        }

        // Na versão SLUS-01115, as rotinas 80134C48 e 80135380 transferem essas faixas entre a RAM e o diário.
        // Os deslocamentos contam apenas bytes úteis, já sem os verificadores de cada setor.
        private static readonly (int Ram, int Offset, int Length)[] Ranges =
        [
            (0x742EC, 0, 7988),
            (0x70CC0, 8992, 28),
            (0x70CDC, 9020, 20),
            (0x70CF0, 9040, 20),
            (0x70D04, 9060, 3324),
            (0x71A00, 12384, 1020),
            (0x7A5C4, 22860, 116),
            (0x7A638, 22976, 1736),
            (0x7AD00, 24712, 64)
        ];

        /// <summary>Traduz uma faixa de RAM em posição no conteúdo editável. O retorno negativo indica que a
        /// faixa não é serializada.</summary>
        internal static int Offset(int address, int width)
        {
            foreach (var (ram, offset, length) in Ranges)
                if (address >= ram && address - ram <= length - width)
                    return offset + address - ram;

            int relative = address - 0x76222;
            if (relative >= 0 && relative / 468 < 37)
            {
                int position = relative % 468;
                // O diário compacta cada morador em 14 bytes. Somente os campos explicitamente mapeados têm
                // representação.
                int packed = position switch { 0 => 4, 2 => 6, 28 => 8, 30 => 10, 32 => 12, 34 => 0, _ => -1 };
                if (packed >= 0 && width <= (packed == 0 ? 4 : 2))
                    return 7988 + relative / 468 * 14 + packed;
            }
            return -1;
        }

        /// <summary>Confere se a imagem inclui o campo e, quando necessário, o registro do animal
        /// associado.</summary>
        public static bool Supports(Field field) => Offset(field.Address, field.Width) >= 0 &&
            (field.Animal == 0 || Offset(field.Animal, 2) >= 0);

        /// <summary>Consulta a prévia editável usando os mesmos endereços do catálogo ao vivo.</summary>
        public uint Read(int address, int width)
        {
            int offset = Offset(address, width);
            if (offset < 0)
                throw new InvalidDataException("Este campo não faz parte do diário.");
            return width switch
            {
                1 => payload[offset],
                2 => BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(offset)),
                4 => BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(offset)),
                _ => throw new ArgumentOutOfRangeException(nameof(width))
            };
        }

        /// <summary>Prepara todas as alterações dependentes antes de aplicar a primeira, evitando uma edição
        /// parcial na prévia.</summary>
        public void Set(Field field, uint value)
        {
            var writes = GameFields.Prepare(field, value, Read);
            foreach (var write in writes)
                if (Offset(write.Address, write.Bytes.Length) < 0)
                    throw new InvalidDataException("Este valor depende de um campo que não faz parte do diário.");
            foreach (var (address, bytes) in writes)
            {
                int offset = Offset(address, bytes.Length);
                // Ao desfazer uma troca de item, recupere também a carga e os demais bytes do espaço
                // original.
                if (field.Category == "Inventário" && bytes.Length == 6 &&
                    bytes.AsSpan(0, 2).SequenceEqual(originalPayload.AsSpan(offset, 2)))
                    originalPayload.AsSpan(offset, 6).CopyTo(payload.AsSpan(offset, 6));
                else
                    bytes.CopyTo(payload, offset);
            }
        }

        /// <summary>Recompõe os setores, os verificadores de integridade e a data exibida na seleção do
        /// diário.</summary>
        internal byte[] Serialize()
        {
            byte[] result = (byte[])raw.Clone();
            byte aggregate = 0;
            for (int start = PayloadStart; start < result.Length; start += FrameSize)
            {
                var frame = result.AsSpan(start, FrameSize);
                int i = (start - PayloadStart) / FrameSize;
                // Preserve os dados dos setores restantes mesmo ao recalcular a integridade do conjunto
                // completo.
                if (i < 201)
                    payload.AsSpan(i * 127, 127).CopyTo(frame);
                frame[^1] = Xor(frame[..^1]);
                aggregate ^= frame[^1];
            }
            // A seleção de diário tem sua própria cópia da data. Só replique componentes que o jogador
            // editou.
            var metadata = result.AsSpan(MetadataStart, FrameSize);
            for (int address = Catalog.Year; address < Catalog.Hour; address += 2)
            {
                int offset = Offset(address, 2);
                if (!payload.AsSpan(offset, 2).SequenceEqual(originalPayload.AsSpan(offset, 2)))
                    payload.AsSpan(offset, 2).CopyTo(metadata[(address - Catalog.Year)..]);
            }
            metadata[56] = aggregate;
            metadata[^1] = Xor(metadata[..^1]);
            return result;
        }
    }
}
