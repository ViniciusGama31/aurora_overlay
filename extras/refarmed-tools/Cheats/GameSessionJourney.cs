using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;

namespace Refarmed.Tools.Cheats;

// Adaptador da Jornada para uma sessão real. A análise dos bytes permanece separada da interação com o
// processo.
internal sealed partial class GameSession
{
    private readonly Guid journeySession = Guid.NewGuid();
    /// <summary>Geração local da linha do tempo. Permite detectar o retorno a uma data já visitada.</summary>
    internal long JourneyRestores { get; private set; }
    /// <summary>Identifica o título ou a demonstração para suspender a associação com a Jornada.</summary>
    internal bool JourneyAtTitle => Alive && (Read(0xB7E20, 4) == 12 || Demo);

    /// <summary>
    /// Identifica a amostra para evitar reaproveitar prévias em outra área, sessão ou restauração.
    /// </summary>
    private string JourneyKey((uint Serial, uint Area, uint Overlay) identity) =>
        $"{journeySession:N}/{JourneyRestores}/{identity.Serial}/{identity.Area}/{identity.Overlay}";

    /// <summary>Obtém apenas os dados da Jornada, sem o custo adicional da busca de personagens.</summary>
    internal JourneySnapshot? ReadJourney() => ReadJourneyWithLocations(false,out _);

    /// <summary>
    /// Agrupa dados da fazenda e localizações opcionais sob uma única verificação de quadro e contexto de
    /// partida.
    /// </summary>
    internal JourneySnapshot? ReadJourneyWithLocations(bool includeLocations,
        out IReadOnlyDictionary<short,VillagerReading>? locations)
    {
        locations=null;
        if (!profile.CanUseJourney || !OverlayPlayable() || LocalCoop)
            return null;
        // Registre a geração do estado antes de aceitar evidências do checklist, mesmo quando
        // a partida foi iniciada a partir de um estado e ainda não recebeu comandos.
        ObserveTimeline(Frame);

        for (int retry = 0; retry < 2; retry++)
        {
            ulong frame = Frame;
            var identity = LiveIdentity();
            var farm = SupportsFarmOverlay ? ReadFarmOverlay() : null;
            var sample = JourneyReading.Decode((address, size) => ReadBytes(ram + address, size),
                JourneyKey(identity), farm, Options);
            var people=includeLocations && sample!=null ? ReadVillagers(VillagerOverlay.People) : null;
            // Nunca combine locais de um quadro com horários de outro. A segunda tentativa refaz
            // a amostra por inteiro e, se falhar, o chamador recebe ausência de dados.
            if (OverlayPlayable() && !LocalCoop && LiveIdentity() == identity && frame == Frame)
            {
                locations=people;
                return sample;
            }
        }
        return null;
    }

    /// <summary>
    /// Prepara a inclusão de presentes em modo solo e rejeita alterações do contexto desde a prévia.
    /// </summary>
    internal LiveBatch PrepareJourneyGifts(JourneySnapshot preview, IReadOnlyList<int> ids)
    {
        if (ReadOnly || !OverlayPlayable() || LocalCoop || Recording || F7Open || !profile.CanGiveJourneyGifts)
            throw new InvalidOperationException("Carregue uma partida solo compatível, fora de pausas e gravações.");
        ObserveTimeline(Frame);
        var identity = LiveIdentity();
        var entries = new List<LiveEntry>();
        AddPlayableGuards((address, size) =>
        {
            byte[] data = ReadBytes(ram + address, size);
            entries.Add(new(address, data));
            return size == 1 ? data[0] : BinaryPrimitives.ReadUInt32LittleEndian(data);
        });
        var writes = JourneyReading.PrepareGifts(preview, ids, (address, size) => ReadBytes(ram + address, size),
            JourneyKey(identity), entries);
        if (LocalCoop || !OverlayPlayable())
            throw new InvalidOperationException("A partida mudou. Refaça a prévia dos presentes.");
        return CompleteLive(identity, entries, writes);
    }
}

/// <summary>Layout de fazenda do ReFarmed. As leituras são injetadas para permitir testes
/// sintéticos sem processo aberto. A preparação dos presentes nunca executa a escrita.</summary>
internal static class JourneyReading
{
    private const int Hand = 0x71A8A, Slots = 0x71AC0, Fridge = 0x70D42, Cabinet = 0x71042;
    private const int SlotSize = 6, StorageSize = 64 * SlotSize;
    private static readonly string[] Tools = ["sickle", "hoe", "axe", "hammer", "watering-can"];
    private static readonly int[] Candidates = [3, 7, 9, 14, 20];
    private static readonly Field[] GiftSlots = Enumerable.Range(0, 8)
        .Select(index => Catalog.LiveFields.Single(field => field.Address == Slots + SlotSize * index &&
            field.Category == "Inventário")).ToArray();

    /// <summary>Lê contadores e identificadores de 16 bits sem sinal em ordem little-endian.</summary>
    private static int U16(byte[] data, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset));
    /// <summary>Preserva valores negativos nos campos de 16 bits com sinal.</summary>
    private static int I16(byte[] data, int offset) => BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset));
    /// <summary>Lê valores de 32 bits, incluindo saldos e conjuntos de indicadores da fazenda.</summary>
    private static uint U32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset));

    // A data, a capacidade e os registros completos participam tanto da prévia quanto
    // das comparações do executor. O relógio pode avançar sem invalidar uma seleção.
    /// <summary>
    /// Representação da mochila e do estoque, com as posições vazias e uma chave para validar a confirmação.
    /// </summary>
    private sealed record Inventory(int Level, int Held, byte[] SlotsData, int[] Empty, string Token, bool Complete,
        Dictionary<int, int> Bag, Dictionary<int, int> Storage)
    {
        /// <summary>O nível da mochila dobra a capacidade a cada melhoria, a partir de duas posições.</summary>
        internal int Capacity => 2 << Level;
    }

    /// <summary>
    /// Calcula o estoque utilizável segundo a capacidade e a disponibilidade de cada móvel. Entradas
    /// inválidas sinalizam leitura parcial.
    /// </summary>
    private static Inventory? ReadInventory(Func<int, int, byte[]> read, string session,
        bool bigFridge, List<LiveEntry>? guards = null)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] Capture(int address, int size)
        {
            var bytes = read(address, size);
            guards?.Add(new(address, bytes));
            hash.AppendData(bytes);
            return bytes;
        }

        Capture(Catalog.Year, 6);
        int level = U16(Capture(Catalog.Bag, 2), 0);
        if (level > 2)
            return null;
        int capacity = 2 << level;
        var hand = Capture(Hand, SlotSize);
        var slots = Capture(Slots, SlotSize * capacity);
        var fridge = Capture(Fridge, StorageSize);
        var cabinet = Capture(Cabinet, StorageSize);
        // runtime/fridge.c: a segunda página só está acessível com entrega e opção ativa.
        bool delivered = (U16(Capture(0x9C180, 2), 0) & 0x8000) != 0;
        bool complete = !delivered || bigFridge;
        List<int> empty = [];
        Dictionary<int, int> bag = [], storage = [];
        void Count(byte[] data, Dictionary<int, int> totals)
        {
            for (int p = 0; p < data.Length; p += SlotSize)
            {
                int id = I16(data, p);
                if (id == 0)
                {
                    if (data == slots)
                        empty.Add(p / SlotSize);
                    continue;
                }
                int amount = data == hand ? 1 : I16(data, p + 4);
                if (id is < 0 or >= FarmOverlay.ItemCount || amount is < 1 or > 99)
                {
                    complete = false;
                    continue;
                }
                totals[id] = totals.GetValueOrDefault(id) + amount;
            }
        }
        Count(hand, bag);
        Count(slots, bag);
        Count(fridge, storage);
        Count(cabinet, storage);
        if (delivered && bigFridge) Count(Capture(0x9C000, 64 * SlotSize), storage);
        return new(level, U16(hand, 0), slots, empty.ToArray(), $"{session}/{Convert.ToHexString(hash.GetHashAndReset())}",
            complete, bag, storage);
    }

    /// <summary>
    /// Confere produtos, espaço e identidade do inventário antes de propor uma alteração por presente.
    /// </summary>
    internal static IReadOnlyList<GameWrite> PrepareGifts(JourneySnapshot preview, IReadOnlyList<int> ids,
        Func<int, int, byte[]> read, string session, List<LiveEntry> guards)
    {
        if (ids.Count is < 1 or > 8)
            throw new InvalidOperationException("Selecione de um a oito presentes.");
        var current = ReadInventory(read, session, preview.Options.BigFridge, guards);
        if (current is null || current.Token != preview.BagToken || current.Capacity != preview.Capacity ||
            current.Empty.Length != preview.FreeSlots)
            throw new InvalidOperationException("A partida ou o inventário mudou. Refaça a prévia dos presentes.");
        if (current.Empty.Length < ids.Count)
            throw new InvalidOperationException("Não há espaços livres suficientes para todos os presentes.");

        // Reserve uma vaga distinta por presente, inclusive para itens repetidos. A lista local
        // só é devolvida se todos os itens passarem pelas regras do catálogo.
        var writes = new List<GameWrite>(ids.Count);
        for (int i = 0; i < ids.Count; i++)
        {
            int id = ids[i];
            var field = GiftSlots[current.Empty[i]];
            if (id is <= 0 or 0x125 || field.Choices?.Any(choice => choice.Value == id) != true)
                throw new InvalidOperationException("O presente não está no catálogo de itens permitidos.");
            // GameFields usa apenas a capacidade e o ID anterior para um slot de item.
            writes.AddRange(GameFields.Prepare(field, (uint)id, (address, width) => (address, width) switch
            {
                (Catalog.Bag, 2) => (uint)current.Level,
                (_, 2) when address == field.Address => (uint)U16(current.SlotsData, address - Slots),
                _ => throw new InvalidOperationException("Verificação inesperada do inventário.")
            }));
        }
        return writes;
    }

    /// <summary>
    /// Decodifica as evidências da Jornada e rejeita amostras com data, inventário ou indicadores básicos
    /// inconsistentes.
    /// </summary>
    internal static JourneySnapshot? Decode(Func<int, int, byte[]> read, string session, FarmOverlay? farm = null,
        PortOptions? options = null)
    {
        options ??= new();
        var clock = read(Catalog.Year, 20);
        int year = U16(clock, 0), season = U16(clock, 2), day = U16(clock, 4);
        int weekday = U16(clock, 6), minute = U16(clock, 18);
        if (year > 98 || season > 3 || day > 29 || weekday > 6 || minute >= 1440)
            return null;

        var player = read(0x71A00, 0x84);
        int stamina = U16(player, 0x12), fatigue = U16(player, 0x16);
        uint money = U32(player, 0x5C);
        var inventory = ReadInventory(read, session, options.BigFridge);
        if (inventory is null || stamina > 200 || fatigue > 100 || money > 9_999_999)
            return null;
        int birthSeason = U16(player, 0x7E), birthDay = U16(player, 0x80);
        bool birthdayValid = birthSeason <= 3 && birthDay < 30;
        var weather = read(0x7AD00, 4);
        int current = U16(weather, 0), tomorrow = U16(weather, 2);

        var estate = read(0x70D04, 0x3E);
        var flags = read(0x6C870, 12);
        bool Flag(int bit) => (flags[bit / 8] & (1 << (bit % 8))) != 0;
        uint estateFlags = U32(estate, 0x2C);
        bool basket = (estateFlags & 0x800) != 0;
        var facts = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            ["bagMedium"] = inventory.Capacity >= 4, ["bagLarge"] = inventory.Capacity == 8,
            ["riding"] = (U32(player, 0x6C) & 0x100) != 0, // runtime/marks.c, RIDING
            ["beehive"] = (estateFlags & 0x400) != 0,
            // estate_flag_take_once, limpo por OVERNIGHT_UPDATES após cada dia.
            ["honeyTaken"] = (estateFlags & 0x04000400) == 0x04000400,
            ["basket"] = basket, ["weddingToday"] = Flag(0x2C), ["building"] = Flag(0x38),
            ["pregnant"] = Flag(0x4E), ["child"] = Flag(0x4F), ["fishedBerry"] = Flag(0x53)
        };
        var values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["basket"] = basket ? 1 : 0, ["utensils"] = estate[0]
        };

        int? Building(string name, string flag, int offset, int maximum)
        {
            int level = U16(estate, offset);
            if (level > maximum)
                return null;
            values[name] = level;
            facts[flag] = level > 0;
            return Math.Min(level, name == "house" ? 2 : 1);
        }
        int? house = Building("house", "houseExpanded", 2, 2);
        if (house.HasValue)
            facts["kitchen"] = house > 0;
        int? buildings = house + Building("barn", "barnExpanded", 4, 3) +
            Building("coop", "coopExpanded", 6, 2) + Building("greenhouse", "greenhouse", 8, 1);
        string[] supplies = ["lumber", "fodder", "fish", "fishFood", "chickenFeed"];
        for (int i = 0; i < supplies.Length; i++)
        {
            int amount = U16(estate, 0x34 + 2 * i);
            if (amount <= (i == 2 ? 99 : 999))
                values[supplies[i]] = amount;
        }
        if (inventory.Held < FarmOverlay.ItemCount)
            values["inHand"] = inventory.Held;
        var place = read(0xA0464, 4);
        int area = U16(place, 2), map = U16(place, 0);
        if (area is > 0 and < 256)
        {
            values["area"] = area;
            facts["inMine"] = area != 0x42 && (map == SceneCheats.WaterfallMineArea || map == SceneCheats.WinterMineArea);
            facts["inMountain"] = map == 11 && area is >= 12 and <= 15 || map == 51 && area == 52;
        }
        if (farm is not null)
            values["watered"] = farm.Tiles.Count(tile => (tile & FarmTile.Watered) != 0);
        ReadFieldItems(read, season, values);
        ReadShipping(read, estateFlags, values, facts, options, inventory);
        ReadTools(read, inventory.Capacity, values);

        var affection = ReadAffection(read, facts, values, Flag);
        // FarmFamily (childName em 0x7AFBC, runtime/names.c) e FarmPlayer.wedding.
        // O noivado registra a noiva antes de family_set_bride no dia do casamento.
        var family = read(0x7AFA4, 24);
        int wifeIndex = I16(family, 10), wifeId = I16(family, 12);
        int bride = I16(read(0x71CCA, 2), 0);
        bool? married = null, engaged = null;
        int? wifeBonus = null;
        if (Flag(0x1B) && !Flag(0x41) && wifeIndex == -1)
        {
            married = false;
            engaged = bride == -1 ? false : Candidates.Contains(bride) ? true : null;
            wifeBonus = 0;
        }
        else if (!Flag(0x1B) && Flag(0x41) && wifeIndex is >= 0 and < 5 &&
            Candidates[wifeIndex] == wifeId && Flag(0x1C + wifeIndex))
        {
            married = true;
            engaged = false;
            var wife = VillagerOverlay.People.Single(person => person.Id == wifeId);
            if (affection.TryGetValue(wife.Name, out int points))
                wifeBonus = points / 6000;
        }
        int? childBonus = U32(family, 20) switch
        {
            0 => 0,
            1 when affection.TryGetValue("Bebê", out int friendship) => friendship / 25,
            _ => null
        };
        // runtime/fridge.c. A oferta de geladeira tem prioridade sobre a cama.
        if (options.BigFridge || options.QueenBed)
        {
            int today = year * 120 + season * 30 + day;
            var orders = read(0x9C180, 4);
            int fridge = U16(orders, 0), bed = U16(orders, 2);
            facts["fridgeOffer"] = options.BigFridge && fridge == 0 && house > 0 && weekday == 6 && today / 7 % 2 == 0;
            // Reproduzir somente a condição de bed_day em 1.22. O nome CHILD_REC em
            // fridge.c corresponde ao registro do cachorro, não prova o nascimento.
            facts["bedOffer"] = options.QueenBed && bed == 0 && !facts["fridgeOffer"] && weekday == 6 &&
                U32(family, 20) == 1 && U16(read(0x759E4, 2), 0) != 0;
            void Order(string key, int value)
            {
                facts[key+"Delivered"] = (value & 0x8000) != 0;
                if (value > 0 && value <= today + 1) values[key+"Due"] = value - 1 + 3;
            }
            if (options.BigFridge) Order("fridge", fridge);
            if (options.QueenBed) Order("bed", bed);
        }

        int? recipes = ReadRecipes(read, facts);
        int rawBerries = U16(read(0x712BC, 2), 0);
        int? berries = rawBerries <= 10 ? rawBerries : null;
        bool mystic = (U32(player, 0x6C) & 0x200) != 0;
        // menu/status_pages.c e runtime/fixes.c (farm_score_berries).
        // A aritmética anulável propaga a falta de dados de receitas ou animais. Uma pontuação
        // parcial poderia fazer o assistente recomendar tarefas que já foram concluídas.
        int? score = buildings * 2 + recipes / 8 + wifeBonus + childBonus + ReadAnimals(read, values, facts)
            + berries + (mystic ? 2 : 0);

        return new JourneySnapshot
        {
            Options = options,
            // Os nomes do jogador e da fazenda ajudam a recusar um vínculo incompatível.
            // Uma coincidência sozinha não identifica o diário de forma inequívoca.
            FarmToken = Convert.ToHexString(SHA256.HashData([..player.AsSpan(0,16),..estate.AsSpan(0x14,16)])),
            // Ano e dia começam em zero no jogo e em um na interface. A estação continua sendo índice.
            Year = year + 1, Day = day + 1, Season = season, Weekday = weekday, Minute = minute,
            PlayerBirthdayDay = birthdayValid ? birthDay + 1 : -1,
            PlayerBirthdaySeason = birthdayValid ? birthSeason : -1,
            Weather = current <= 4 ? current : -1, Tomorrow = tomorrow <= 4 ? tomorrow : -1,
            Money = (int)money, Stamina = stamina, Fatigue = fatigue,
            Capacity = inventory.Capacity, FreeSlots = inventory.Empty.Length,
            BagToken = inventory.Token, Bag = inventory.Bag, Storage = inventory.Storage,
            InventoryComplete = inventory.Complete,
            ToWater = farm?.ToWater, ToHarvest = farm?.ToHarvest, FarmScore = score is <= 100 ? score : null,
            Recipes = recipes, Berries = berries, MysticBerry = mystic, Engaged = engaged, Married = married,
            Affection = affection, Values = values, Facts = facts
        };
    }

    /// <summary>Reúne os indicadores de uso e disponibilidade de ferramentas acompanhados pela rotina.</summary>
    private static void ReadTools(Func<int, int, byte[]> read, int capacity, Dictionary<string, int> values)
    {
        void Count(byte[] data)
        {
            for (int p = 0; p < data.Length; p += SlotSize)
            {
                int id = U16(data, p);
                if (id is < 1 or > 0x39)
                    continue;
                string key = $"tool-id:{id}";
                int quantity = U16(data, p + 4);
                bool seed = id is >= 0x22 and <= 0x36;
                if (seed && quantity is < 1 or > 99) continue;
                values[key] = values.GetValueOrDefault(key) + (seed ? quantity : 1);
                if (id > 25)
                    continue;
                string tool = $"tool:{Tools[(id - 1) / 5]}";
                values[tool] = Math.Max(values.GetValueOrDefault(tool), (id - 1) % 5);
            }
        }
        Count(read(0x71A84, SlotSize));
        Count(read(0x71A90, capacity * SlotSize));
        Count(read(0x70EC2, StorageSize));
    }

    /// <summary>Extrai pontos sociais, sinais de interação diária e dados de trabalho dos duendes.</summary>
    private static Dictionary<string, int> ReadAffection(Func<int, int, byte[]> read, Dictionary<string, bool> facts,
        Dictionary<string,int> values, Func<int, bool> flag)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var actors = read(VillagerOverlay.Address, VillagerOverlay.ActorCount * VillagerOverlay.ActorSize);
        void Person(int id, string name)
        {
            int p = id * VillagerOverlay.ActorSize;
            int candidate = Array.IndexOf(Candidates, id);
            if (candidate >= 0)
                facts[$"rivalMarried:{name}"] = flag(0x21 + candidate);
            if (I16(actors, p) != id)
                return;
            int friendship = U16(actors, p + 2);
            if (candidate >= 0)
                result[name] = U16(actors, p + 4);
            else if (friendship <= 255)
                result[name] = friendship;
            // runtime/friends.c, row(): os dois ícones do ReFarmed. O nome
            // VILLAGER_FLAG_TALKED_TODAY na descompilação do PS1 diverge do port.
            if (id != 36 && friendship <= 255)
            {
                int today = U16(actors, p + 30);
                facts[$"talked:{name}"] = (today & 0x400) != 0;
                facts[$"gifted:{name}"] = (today & 0x200) != 0;
            }
        }
        foreach (var person in VillagerOverlay.People)
            Person(person.Id, person.Name);
        Person(36, "Bebê");

        var helpers = read(Catalog.SpriteAddress, Catalog.SpriteNames.Count * Catalog.SpriteSize);
        for (int i = 0; i < Catalog.SpriteNames.Count; i++)
        {
            int p = i * Catalog.SpriteSize;
            int points = U16(helpers, p + 22);
            // Os sete registros mantêm a amizade mesmo quando o duende não
            // está materializado na fazenda (kind 0 em vez de 0x176).
            if (U16(helpers, p) is not (0 or 0x176) || points > 255) continue;
            string name = Catalog.SpriteNames[i];
            result[name] = points;
            int harvest = U16(helpers, p+174), water = U16(helpers, p+176), animals = U16(helpers, p+178);
            if (harvest <= 255 && water <= 255 && animals <= 255)
            {
                values["harvestSkill:"+name] = harvest;
                values["waterSkill:"+name] = water;
                values["animalSkill:"+name] = animals;
            }
            int days = I16(helpers, p+180), jobs = U16(helpers, p+184) & 7;
            if (days > 0 && jobs != 0)
            {
                values["contractDays:"+name] = days;
                values["job:"+name] = jobs;
            }
        }
        return result;
    }

    /// <summary>Converte os indicadores de receitas conhecidas em progresso culinário.</summary>
    private static int? ReadRecipes(Func<int, int, byte[]> read, Dictionary<string, bool> facts)
    {
        const int size = 22;
        var records = read(0x71318, 80 * size);
        int count = 0;
        for (int p = 0; p < records.Length; p += size)
        {
            int id = U16(records, p);
            if (id == 0)
                continue;
            if (id > 0x125 || !facts.TryAdd($"recipe:{id}", true))
                return null;
            count++;
        }
        return count;
    }

    // FarmRuns vem logo após os moradores. Confira os ponteiros, tamanhos e marcas
    // dos grupos antes de interpretar qualquer objeto. Em estate_field_pickup o jogo
    // limpa o bit 0 e estate_record_table_enable repõe os objetos diários (0x20).
    /// <summary>
    /// Identifica objetos disponíveis no campo e nas áreas de coleta para distinguir coleta de simples posse.
    /// </summary>
    private static void ReadFieldItems(Func<int, int, byte[]> read, int season, Dictionary<string, int> values)
    {
        const int runCount = 19, recordSize = 24;
        const int header = VillagerOverlay.Address + VillagerOverlay.ActorCount * VillagerOverlay.ActorSize;
        byte[] runs = read(header, runCount * 6);
        uint first = U32(runs, 0);
        if (first < 0x80010000 || first > 0x80000000u + PortProfile.RamSize - 197 * recordSize || (first & 3) != 0)
            return;
        int table = (int)(first - 0x80000000u);
        bool Valid(int group, int index, int count) =>
            U32(runs, group * 4) == first + index * recordSize && U16(runs, runCount * 4 + group * 2) == count;
        if (Valid(16, 175, 10))
        {
            var eggs = read(table + 175 * recordSize, 10 * recordSize);
            int remaining = 0;
            for (int p = 0; p < eggs.Length; p += recordSize)
            {
                if ((U16(eggs, p + 4) & 1) == 0)
                    continue;
                if (U16(eggs, p + 2) is not (0xE8 or >= 0x122 and <= 0x124) || U16(eggs, p) is not (1 or 4))
                {
                    remaining = -1;
                    break;
                }
                remaining++;
            }
            if (remaining >= 0)
                values["eggsLeft"] = remaining;
        }

        if (!Valid(0, 0, 4) || !Valid(11, 125, 13) || !Valid(12, 138, 11) || !Valid(13, 149, 9))
            return;
        // farm_tables.c: 1..3 na fazenda, 134..157 no bosque e na montanha.
        // Só contam os itens coletáveis (0x80) habilitados nesta estação.
        const int low = 0x57, high = 0x5F;
        var apples = read(table + recordSize, 3 * recordSize);
        var wild = read(table + 134 * recordSize, 24 * recordSize);
        if (U16(apples, 2) != 0x57 || U16(wild, 12 * recordSize + 2) != 0x58 ||
            U16(wild, 23 * recordSize + 2) != 0x5C)
            return;
        Span<int> available = stackalloc int[high - low + 1];
        Span<int> picked = stackalloc int[high - low + 1];
        available.Clear();
        picked.Clear();
        for (int i = 0; i < 27; i++)
        {
            var data = i < 3 ? apples : wild;
            int p = (i < 3 ? i : i - 3) * recordSize;
            int id = U16(data, p + 2), flags = U16(data, p + 4);
            if (id is < low or > high || (flags & (2 << season)) == 0)
                continue;
            if ((flags & 0xE0) != 0xA0 || U16(data, p) is not (1 or 12 or 13 or 52))
                return;
            available[id - low]++;
            if ((flags & 1) == 0)
                picked[id - low]++;
        }
        for (int id = low; id <= high; id++)
        {
            values[$"spawn:{id}"] = available[id - low];
            values[$"picked:{id}"] = picked[id - low];
        }
    }

    // runtime/shipbin.c mantém uma lista opcional, possivelmente parcial ou antiga.
    // Só a exponha se o preço de todas as pilhas reproduzir o saldo real da caixa.
    /// <summary>
    /// Reconcilia o conteúdo do caixote com o saldo a receber antes de atribuir depósitos a produtos
    /// específicos.
    /// </summary>
    private static void ReadShipping(Func<int, int, byte[]> read, uint estateFlags,
        Dictionary<string, int> values, Dictionary<string, bool> facts, PortOptions options, Inventory inventory)
    {
        var totals = read(0x711F8, 12);
        uint gold = U32(totals, 0), income = U32(totals, 4), cost = U32(totals, 8);
        if (income <= 9_999_999) values["income"] = (int)income;
        if (cost <= 9_999_999) values["expenses"] = (int)cost;
        if (facts["basket"])
        {
            var basket = read(0x712C0, 56);
            int count = U16(basket, 0);
            uint price = U32(basket, 52);
            if (count <= 30 && price <= count * 65535 && (count == 0 || price > 0))
            {
                values["basketItems"] = count;
                values["basketGold"] = (int)price;
            }
        }
        if (gold > int.MaxValue)
            return;
        values["shippingGold"] = (int)gold;
        facts["binKnown"] = gold == 0;
        if (!options.PriceKnown || gold == 0 && inventory.Bag.Count + inventory.Storage.Count == 0)
            return;
        uint items = U32(read(0x6C858, 4), 0);
        const int length = FarmOverlay.ItemCount * FarmOverlay.ItemSize;
        if (items < 0x80010000 || items > 0x80000000u + PortProfile.RamSize - length)
            return;
        byte[] prices = read((int)(items - 0x80000000u), length);
        int Price(int id)
        {
            int price = I16(prices, id * FarmOverlay.ItemSize + 18);
            if (price <= 0) return 0;
            if (id == 0x97 && (estateFlags & (1u << 22)) != 0) price += 10;
            return options.Sell(price);
        }
        foreach (var id in inventory.Bag.Keys.Union(inventory.Storage.Keys))
            if (Price(id) > 0) values[$"sale:{id}"] = Price(id);
        if (gold == 0) return;
        var bin = read(0x9C828, 8 + 24 * SlotSize);
        if (U32(bin, 0) != gold)
            return;
        long sum = 0;
        for (int p = 8; p < bin.Length; p += SlotSize)
        {
            int id = U16(bin, p);
            if (id == 0)
                continue;
            if (id >= FarmOverlay.ItemCount || U16(bin, p + 4) is < 1 or > 99)
                return;
            int price = Price(id);
            if (price == 0)
                return;
            sum += price * U16(bin, p + 4);
        }
        if (sum != gold)
            return;
        facts["binKnown"] = true;
        for (int p = 8; p < bin.Length; p += SlotSize)
        {
            int id = U16(bin, p);
            if (id == 0)
                continue;
            string key = $"bin:{id}";
            values[key] = values.GetValueOrDefault(key) + U16(bin, p + 4);
        }
    }

    // Os animais usam o mesmo cabeçalho de FarmActor. Flags de +52 conforme
    // runtime/marks.c e GF_FARM/animals. Um grupo ausente nunca conclui a tarefa.
    private const uint Fed = 1, Responded = 2, Brushed = 4, Milked = 8, FedYesterday = 16,
        Trained = 32, Claimed = 1u << 25, Inactive = 0x700 | Claimed;

    /// <summary>
    /// Consolida a situação dos animais para decidir quais cuidados diários se aplicam à fazenda.
    /// </summary>
    private static int? ReadAnimals(Func<int, int, byte[]> read, Dictionary<string, int> values,
        Dictionary<string, bool> facts)
    {
        int? Pet(string name, int address, int firstKind)
        {
            var actor = read(address, 174);
            int kind = U16(actor, 0);
            if (kind != 0 && kind != firstKind && kind != firstKind + 1)
                return null;
            values[name] = kind == 0 ? 0 : 1;
            if (kind == 0)
                return 0;
            int points = U16(actor, 22);
            if (points > 255)
                return null;
            values[$"{name}Affection"] = points;
            int ability = U16(actor, 172);
            if (ability<=255) values[name=="dog" ? "dogTraining" : "horseStamina"] = ability;
            uint flags = U32(actor, 52);
            if ((flags & Inactive) == 0)
            {
                // O chamado registra a resposta do animal, não a tecla de assobio.
                // dog_set_bit2_cue é executado ao colocar o cão no chão.
                if (name == "dog")
                {
                    facts["dogGrown"] = kind == 0x106;
                    facts["dogHeld"] = (flags & Brushed) != 0;
                    facts["dogCalled"] = (flags & Responded) != 0;
                    facts["dogInteracted"] = (flags & (Responded | Brushed)) != 0;
                    facts["dogTrained"] = (flags & Trained) != 0;
                }
                else
                {
                    facts["horseGrown"] = kind == 0x15F;
                    facts["horseCalled"] = (flags & Responded) != 0;
                    facts["horseBrushed"] = (flags & Brushed) != 0;
                }
            }
            return points / 25;
        }

        byte[] feeders = read(0x712F8, 22 + 10);
        int? chickens = ReadChickens(read(0x742EC, 10 * 180), feeders, values, facts);
        int? livestock = ReadLivestock(read(0x749F4, 20 * 184), feeders, values, facts);
        ReadPond(read(0x75854, 99 * 4 + 2), values, facts);
        return chickens + livestock + Pet("dog", 0x759E4, 0x106) + Pet("horse", 0x75AD4, 0x15E);
    }

    // Em casa, o animal consome uma vaga preenchida na virada. Fora, precisa
    // já ter comido. Não contar comedouros para um animal que está no pasto.
    /// <summary>
    /// Confere se os comedouros válidos cobrem a quantidade de animais que precisam de alimento.
    /// </summary>
    private static bool EnoughFeed(ReadOnlySpan<byte> feeders, int hungry)
    {
        int filled = 0;
        foreach (byte bin in feeders)
        {
            if (bin > 1)
                return false;
            filled += bin;
        }
        return filled >= hungry;
    }

    /// <summary>Interpreta os registros das aves respeitando as condições de produção e alimentação.</summary>
    private static int? ReadChickens(byte[] coop, byte[] feeders, Dictionary<string, int> values,
        Dictionary<string, bool> facts)
    {
        int chickens = 0, hens = 0, hungry = 0;
        bool outdoorsFed = true;
        for (int p = 0; p < coop.Length; p += 180)
        {
            int kind = U16(coop, p);
            uint flags = U32(coop, p + 52);
            if (kind == 0 || (flags & Claimed) != 0)
                continue;
            if (kind is not (0x109 or 0x10A))
                return null;
            chickens++;
            if (kind != 0x109 || (flags & Inactive) != 0)
                continue;
            hens++;
            if ((flags & Fed) != 0)
                continue;
            if (U16(coop, p + 48) == 4)
                hungry++;
            else
                outdoorsFed = false;
        }
        values["chickens"] = chickens;
        values["hens"] = hens;
        if (hens > 0)
            facts["hensFed"] = outdoorsFed && EnoughFeed(feeders.AsSpan(22), hungry);
        return chickens;
    }

    /// <summary>
    /// Agrega os cuidados aplicáveis aos animais do celeiro a partir dos registros individuais.
    /// </summary>
    private static int? ReadLivestock(byte[] barn, byte[] feeders, Dictionary<string, int> values,
        Dictionary<string, bool> facts)
    {
        int cows = 0, sheep = 0, animals = 0, milkCows = 0, woolSheep = 0, hungry = 0;
        bool outdoorsFed = true, talked = true, brushed = true, milked = true;
        for (int p = 0; p < barn.Length; p += 184)
        {
            int kind = U16(barn, p);
            if (kind == 0)
                continue;
            if (kind is >= 0x160 and <= 0x163)
                cows++;
            else if (kind is >= 0x164 and <= 0x166)
                sheep++;
            else
                return null;
            uint flags = U32(barn, p + 52);
            if ((flags & Inactive) != 0 || kind is 0x163 or 0x166)
                continue;
            animals++;
            if ((flags & Fed) == 0)
            {
                if (U16(barn, p + 48) == 5)
                    hungry++;
                else
                    outdoorsFed = false;
            }
            talked &= (flags & Responded) != 0;
            brushed &= (flags & Brushed) != 0;
            if (U16(barn, p + 174) != 0 || U16(barn, p + 178) != 0)
                continue;
            // livestock_cow_cue também marca 0x8 quando a tentativa falha
            // por falta de alimento no dia anterior. Não conte essa tentativa.
            if (kind == 0x162 && (flags & FedYesterday) != 0 && U16(barn, p + 22) is > 1 and <= 255)
            {
                milkCows++;
                milked &= (flags & Milked) != 0;
            }
            if (kind == 0x165 && U16(barn, p + 180) == 7)
                woolSheep++;
        }
        values["cows"] = cows;
        values["sheep"] = sheep;
        values["barnAnimals"] = animals;
        values["milkCows"] = milkCows;
        values["woolSheep"] = woolSheep;
        if (animals > 0)
        {
            facts["barnFed"] = outdoorsFed && EnoughFeed(feeders.AsSpan(0, 22), hungry);
            facts["barnTalked"] = talked;
            facts["barnBrushed"] = brushed;
        }
        if (milkCows > 0)
            facts["cowsMilked"] = milked;
        return cows + sheep;
    }

    /// <summary>Interpreta a situação do tanque para a rotina de peixes.</summary>
    private static void ReadPond(byte[] pond, Dictionary<string, int> values, Dictionary<string, bool> facts)
    {
        // FarmPond vem logo após o rebanho. O contador antigo pode ficar
        // desatualizado ao retirar um peixe ou após a reprodução.
        int count = 0;
        for (int p = 0; p < 99 * 4; p += 4)
        {
            int id = U16(pond, p);
            if (id == 0)
                continue;
            if (id is < 0xA1 or > 0xA3)
                return;
            count++;
        }
        values["fish"] = count;
        if (count > 0 && U16(pond, 99 * 4) <= 1)
            facts["fishFed"] = U16(pond, 99 * 4) != 0;
    }
}
