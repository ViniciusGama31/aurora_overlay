using System.Buffers.Binary;
using Refarmed.Tools;

// Os modos de diagnóstico têm argumentos próprios e encerram a execução antes da suíte sintética.
if (JourneyRouteChecks.TryExport(args))
    return;

if (CompatibilityChecks.TryRun(args))
    return;

// O cartão sintético usa blocos de 8 KiB. O diretório referencia cada bloco em um quadro de 128 bytes.
const int block = 8192;
const int frame = 128;

Field Find(int address) => Catalog.Fields.Single(field => field.Address == address);

// Com um argumento, o utilitário só inspeciona o cartão. O segundo é o destino de uma cópia modificada.
if (args.Length > 0)
{
    var card = new DiaryCard(File.ReadAllBytes(args[0]));
    foreach (var diary in card.Diaries)
    {
        var data = card.Open(diary);
        Console.WriteLine($"{diary}: dinheiro {data.Read(Catalog.Money, 4)}, dia {data.Read(Catalog.Day, 2) + 1}");
    }
    Require(card.Diaries.Count > 0);
    // Use um caminho de saída descartável. Esta verificação não passa pelas confirmações do editor gráfico.
    if (args.Length > 1)
    {
        var diary = card.Diaries[0];
        var data = card.Open(diary);
        data.Set(Find(Catalog.Money), 43210);
        File.WriteAllBytes(args[1], card.Export(diary, data));
    }
    return;
}

// Caminho sem argumentos usado na validação automatizada. Todos os dados de cartão são montados em memória.
FarmSurveyChecks.Run();
AgricultureChecks.Run();
DisplayChecks.Run();
DashboardContextChecks.Run();
JourneyRouteChecks.Run();
JourneyReadingChecks.Run();
JourneyBookChecks.Run();
JourneyChecks.Run();
JourneyRescheduleChecks.Run();
JourneyRoutineChecks.Run();
FaithfulCatalogChecks.Run();
FaithfulJourneyChecks.Run();
VisualProfileChecks.Run();
BoardChecks.Run();
InterfaceProfileChecks.Run();
QuickChecks.Run();
AuroraStyleChecks.Run();
// As cadeias intercaladas e o diário ausente entre 1 e 3 expõem implementações que presumem blocos contíguos.
byte[] original = EmptyCard();
AddDiary(original, 0, [1, 5, 2, 7]);
AddDiary(original, 2, [3, 6, 4, 8]);
var parsed = new DiaryCard(original);
Require(parsed.Diaries.Select(d => d.Number).SequenceEqual([1, 3]));
var chosen = parsed.Diaries[0];
var opened = parsed.Open(chosen);
// Um ciclo de leitura e exportação sem edições deve preservar até os bytes que o editor desconhece.
Require(parsed.Export(chosen, opened).SequenceEqual(original));
Require(Catalog.Fields.All(DiaryCard.DiaryData.Supports));
Require(Catalog.Fields.Select(field => (field.Address, field.Width)).Distinct().Count() == Catalog.Fields.Count);
// Teste os limites concretos das cores para detectar erros de comparação nos pontos de transição.
uint[] heartThresholds = [0, 5000, 20000, 30000, 40000, 50000, 60000];
var heartFields = Catalog.Fields.Where(field => field.Name.EndsWith("cor do coração", StringComparison.Ordinal)).ToArray();
Require(heartFields.Length == 5);
foreach (var field in heartFields)
{
    Require(field.Choices!.Select(choice => choice.Value).SequenceEqual(heartThresholds));
    for (int level = 1; level < heartThresholds.Length; level++)
    {
        uint value = heartThresholds[level];
        Require(Catalog.HeartColor(field, value)?.Value == value);
        Require(Catalog.HeartColor(field, value - 1)?.Value == heartThresholds[level - 1]);
        Require(BinaryPrimitives.ReadUInt16LittleEndian(GameFields.Prepare(field, value, (_, _) => 0).Single().Bytes) == value);
    }
    Require(Catalog.HeartColor(field, 0)?.Value == 0 && Catalog.HeartColor(field, 65535)?.Value == 60000);
}
// Confira a extensão de cada escrita. A tarefa do duende divide uma palavra com outros dados,
// enquanto o valor da galinha deve substituir a palavra inteira, inclusive o byte alto.
var spriteJob = Find(0x7A638 + 184);
Require(BinaryPrimitives.ReadUInt16LittleEndian(GameFields.Prepare(spriteJob, 2, (_, _) => 0xA048).Single().Bytes) == 0xA04A);
var chicken = Find(0x74302);
Require(GameFields.Prepare(chicken, 100, (address, _) => address == chicken.Animal ? 263u : 0xFF00u)
    .Single().Bytes.SequenceEqual(new byte[] { 100, 0 }));
Require(Find(0x70CF6).Choices![1].Label == "Segunda" && Find(0x76222 + 26 * 468).Name.StartsWith("Zack", StringComparison.Ordinal));

opened.Set(Find(Catalog.Money), 1234567);
opened.Set(Find(Catalog.Day), 9);
// Reduzir o teto de energia também ajusta a energia atual e limita a próxima edição.
opened.Set(Find(Catalog.StaminaMax), 100);
opened.Set(Find(Catalog.Stamina), 90);
opened.Set(Find(Catalog.StaminaMax), 50);
Require(opened.Read(Catalog.Stamina, 2) == 50);
Reject(() => opened.Set(Find(Catalog.Stamina), 51));
Reject(() => opened.Set(Find(Catalog.Season), 4));
Reject(() => opened.Set(Find(0x71A9C), 1));
Reject(() => opened.Set(Find(0x74302), 255));
// Amplie a mochila, ocupe um espaço extra e tente reduzi-la. Só liberar o espaço permite encolher.
opened.Set(Find(Catalog.Bag), 2);
opened.Set(Find(0x71A9C), 1);
Require(opened.Read(0x71AA0, 2) == 1);
Reject(() => opened.Set(Find(Catalog.Bag), 0));
opened.Set(Find(0x71A9C), 0);
opened.Set(Find(Catalog.Bag), 0);
opened.Set(Find(0x767A0), 0xEA60);
opened.Set(Find(0x7A64E), 255);

// Reabra a imagem exportada e compare todos os blocos que pertencem a outros arquivos.
byte[] edited = parsed.Export(chosen, opened);
Require(edited[block + 0x204] == 9);
var reloaded = new DiaryCard(edited);
var diaryData = reloaded.Open(reloaded.Diaries[0]);
Require(diaryData.Read(Catalog.Money, 4) == 1234567);
Require(diaryData.Read(0x767A0, 2) == 0xEA60);
Require(diaryData.Read(0x7A64E, 1) == 255);
for (int i = 0; i < 16; i++)
    if (!chosen.Blocks.Contains(i))
        Require(edited.AsSpan(i * block, block).SequenceEqual(original.AsSpan(i * block, block)));
// Uma alteração sem atualizar a integridade deve impedir a abertura daquele diário.
edited[block + 640] ^= 1;
var corrupted = new DiaryCard(edited);
Reject(() => corrupted.Open(corrupted.Diaries[0]));

// A entrada adulterada tem XOR válido. O leitor deve rejeitar a sobreposição das cadeias por outro critério.
byte[] overlap = (byte[])original.Clone();
overlap[128 + 8] = 2;
Checksum(overlap.AsSpan(frame, frame));
Reject(() => new DiaryCard(overlap));
Console.WriteLine("Verificações do catálogo e do cartão concluídas.");
LiveCheatChecks.Run();
MineExactLayoutChecks.Run();
PanelChecks.Run();

// Asserções do percurso sem interface interrompem o executável na primeira divergência.
static void Require(bool condition)
{
    if (!condition)
        throw new InvalidOperationException("Uma condição da verificação falhou.");
}

// Confirma a rejeição esperada de uma operação que violaria as regras do cartão.
static void Reject(Action action)
{
    try { action(); }
    catch (InvalidDataException) { return; }
    throw new InvalidOperationException("Era esperado rejeitar a operação.");
}

// Cada entrada reserva o último byte para o XOR dos 127 anteriores.
static void Checksum(Span<byte> sector)
{
    byte check = 0;
    foreach (byte value in sector[..127])
        check ^= value;
    sector[127] = check;
}

// Monta o diretório de um cartão vazio sem depender de saves ou arquivos do jogo.
static byte[] EmptyCard()
{
    var card = new byte[DiaryCard.Size];
    "MC"u8.CopyTo(card);
    Checksum(card.AsSpan(0, frame));
    for (int i = 1; i < 36; i++)
    {
        var sector = card.AsSpan(i * frame, frame);
        if (i < 16)
            sector[0] = 0xA0;
        else
            BinaryPrimitives.WriteUInt32LittleEndian(sector, uint.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(sector[8..], ushort.MaxValue);
        Checksum(sector);
    }
    return card;
}

// Grava os elos do diretório e os metadados do diário sintético na ordem de blocos fornecida.
static void AddDiary(byte[] card, int number, int[] blocks)
{
    for (int i = 0; i < blocks.Length; i++)
    {
        var sector = card.AsSpan(blocks[i] * frame, frame);
        bool first = i == 0, last = i == blocks.Length - 1;
        sector[0] = first ? (byte)0x51 : last ? (byte)0x53 : (byte)0x52;
        // O primeiro bloco de dados é o bloco físico 1, codificado como elo zero. 0xFFFF encerra a cadeia.
        BinaryPrimitives.WriteUInt16LittleEndian(sector[8..], last ? ushort.MaxValue : (ushort)(blocks[i + 1] - 1));
        if (first)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(sector[4..], 4 * block);
            "BASLUS-01115-FARM"u8.CopyTo(sector[10..]);
            sector[27] = (byte)('0' + number);
        }
        Checksum(sector);
    }
    var header = card.AsSpan(blocks[0] * block);
    "SC"u8.CopyTo(header);
    header[2] = 0x13;
    header[3] = 4;
}
