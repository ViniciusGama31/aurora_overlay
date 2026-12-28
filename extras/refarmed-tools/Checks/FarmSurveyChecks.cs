using System.Buffers.Binary;
using System.Diagnostics;
using Refarmed.Tools;
using static Refarmed.Tools.FarmSurveyReader;

/// <summary>Verificações da grade externa, identificação dos animais e validade temporal das posições
/// históricas.</summary>
internal static class FarmSurveyChecks
{
    /// <summary>Monta os campos de 16 bits dos registros sintéticos na ordem de bytes da partida.</summary>
    private static void Word(byte[] bytes, int offset, int value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), (ushort)value);
    /// <summary>Grava coordenadas com sinal e máscaras de estado de 32 bits nos registros de teste.</summary>
    private static void Number(byte[] bytes, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), value);

    /// <summary>Cria o registro binário mínimo para variar espécie, ambiente e estado de um animal de
    /// teste.</summary>
    private static byte[] Animal(int kind, int area = 1, int flags = 0)
    {
        // Os grupos de animais têm tamanhos diferentes. Um registro maior que o real poderia ocultar
        // uma leitura indevida.
        var actor = new byte[kind is 0x109 or 0x10A ? 180 : kind >= 0x160 ? 184 : 240];
        Word(actor, 0, kind);
        // O nome usa índices de caracteres de 16 bits e termina com 0xFFFF.
        Word(actor, 4, 1); // B
        Word(actor, 6, 32 + 8); // i
        Word(actor, 8, 32 + 0); // a
        Word(actor, 10, ushort.MaxValue);
        Word(actor, 22, 75);
        Word(actor, 48, area);
        Number(actor, 52, flags);
        Number(actor, 56, -2000);
        Number(actor, 64, -400);
        return actor;
    }

    /// <summary>Exercita a leitura de terreno e animais antes de medir ciclos sintéticos de atualização do
    /// mapa.</summary>
    internal static void Run()
    {
        int checks = 0;
        void Check(bool valid, string text)
        {
            if (!valid) throw new InvalidOperationException("Mapa da fazenda · " + text);
            checks++;
        }

        // Terreno 45×25 e tabelas sintéticas de itens e estágios.
        byte[] field = new byte[OutdoorWatering.FieldSize], items = new byte[FarmOverlay.ItemCount * FarmOverlay.ItemSize],
            growth = new byte[FarmOverlay.GrowthCount * FarmOverlay.GrowthSize];
        void Tile(int index, int item, int soil, byte stage = 0)
        {
            int start = index * OutdoorWatering.TileSize;
            Word(field, start, item);
            Word(field, start + 2, soil);
            field[start + 4] = stage;
        }
        for (int i = 0; i < OutdoorWatering.TileCount; i++) Tile(i, 0x167, 0x167);
        for (int id = 0x22; id <= 0x36; id++)
        {
            int offset = id * FarmOverlay.ItemSize, index = id - 0x22;
            items[offset] = 0x40;
            items[offset + 3] = (byte)index;
            Word(growth, index * FarmOverlay.GrowthSize + 2, 3);
        }
        // Varie solo e ocupante separadamente. O mesmo solo arado pode representar terreno livre ou
        // planta madura.
        Tile(1, 0x168, 0x168);
        Tile(2, 0x169, 0x169);
        Tile(3, 0x22, 0x16A);
        Tile(4, 0x23, 0x16B);
        Tile(5, 0x24, 0x168, 3); // A mudança de estágio devolve o chão ao estado arado.
        Tile(6, 0x36, 0x168, 3);
        Tile(7, 0x36, 0x168, 2);
        Tile(8, 0x167, 0xFFFF);
        Tile(OutdoorWatering.TileCount - 1, 0x179, 0x16A);
        SurveyField Decode(bool winter = false) => SurveyField.Decode(field, items, growth, winter, 370);
        var map = Decode();
        Check(map.Tiles.Length == 1125 && map.Minute == 370 && map.Tiles.Take(3).All(t => t.Cover == GroundCover.Free),
            "dimensões, horário e três tipos de solo livre");
        Check(map.Tiles[3].Cover == GroundCover.Dry && map.Tiles[4].Cover == GroundCover.Wet &&
            map.Tiles[5].Cover == GroundCover.Ripe && map.Tiles[5].Description.Contains("Pepino"), "estágios e cultivo");
        Check(map.Tiles[6].Cover == GroundCover.Pasture && map.Tiles[7].Cover == GroundCover.Grass, "pasto pronto ou crescendo");
        Check(map.Tiles[8].Cover == GroundCover.Unknown && map.Tiles[^1].Cover == GroundCover.Dry, "solo incerto e canto final");
        Check(map.Counts.ToWater == 2 && map.Counts.ToHarvest == 1 && Decode(true).Counts.ToWater == 0, "rega no inverno");
        Tile(9, 0x24, 0x168, 1);
        Tile(10, 0x24, 0x169, 1);
        Tile(11, 0x24, 0x168, 3);
        var sprouted = Decode();
        Check(sprouted.Tiles[9].Cover == GroundCover.Dry && sprouted.Tiles[10].Cover == GroundCover.Wet &&
            sprouted.Tiles[11].Cover == GroundCover.Ripe && sprouted.Counts.ToWater == 3, "rega após germinação");
        // Cruze o mapa com o plano de rega. Após aplicar as mudanças, as duas rotinas devem indicar
        // zero canteiros secos.
        var changes = OutdoorWatering.Plan(field);
        Check(changes.Count == 3 && changes.Any(w => w.Address == OutdoorWatering.FieldAddress + 9 * 8 + 2 &&
            BinaryPrimitives.ReadUInt16LittleEndian(w.Bytes) == 0x169), "regar apenas estágio intermediário em solo arado");
        var original = field.ToArray();
        foreach (var change in changes)
            change.Bytes.CopyTo(field, change.Address - OutdoorWatering.FieldAddress);
        Check(Decode().Counts.ToWater == 0 && OutdoorWatering.Plan(field).Count == 0 &&
            field.Zip(original).Count(p => p.First != p.Second) == 3, "rega repetível e sem alteração de estágios");
        foreach (var c in AgriculturePlanner.Crops)
            Check(new SurveyTile(c.Seed, 1, GroundCover.Growing).Description.Contains(c.Name), "ID do cultivo " + c.Name);
        foreach (var (item, kind) in new (int Item, GroundCover Kind)[]
        {
            (0x3a, GroundCover.Stone), (0x3b, GroundCover.Rock), (0x3c, GroundCover.Rock), (0x3d, GroundCover.Stump),
            (0x3e, GroundCover.Branch), (0x3f, GroundCover.Fence), (0x40, GroundCover.Weed), (0x175, GroundCover.WornFence),
            (0xFFFF, GroundCover.Unknown)
        })
            Check(SurveyTile.Classify(item, 0x167, FarmTile.Empty, 0, 3) == kind, $"obstáculo {item:X}");
        // Cada parte de um obstáculo grande ocupa sua própria célula, inclusive longe da origem do objeto.
        for (int id = 0x16C; id <= 0x174; id++)
            Check(SurveyTile.Classify(id, 0x168, FarmTile.Empty, 0, 3) == (id < 0x172 ? GroundCover.Rock : GroundCover.Stump),
                "partes de rocha ou toco " + id);
        // Um passo à direita e um para baixo variam os eixos do mundo em sentidos opostos.
        Check(FarmPoint.FromWorld(-4400, 1600) == new FarmPoint(0, 0) &&
            FarmPoint.FromWorld(-4000, 1200) == new FarmPoint(1, 1) && !FarmPoint.FromWorld(999999, 0).Plausible,
            "orientação e escala do campo");
        bool invalid = false;
        try { SurveyField.Decode(field[..^1], items, growth, false, 370); }
        catch (ArgumentException) { invalid = true; }
        Check(invalid, "rejeitar grade truncada");

        FarmResident? Read(byte[] actor, int area = 1, bool riding = false, bool box = false, bool reserve = false) =>
            ReadAnimal(actor, 0, area, 370, riding, box, reserve);
        var dog = Animal(0x106);
        Word(dog, 172, 81);
        var first = Read(dog)!;
        Check(first is { Species: FarmSpecies.Dog, Name: "Bia", Affection: 75, Point: not null, ObservedAt: 370 } &&
            first.Details.Contains("81/255") && first.Pending!.Contains("treinar"), "posição, nome e treino do cachorro");
        // Animais carregados, montados ou em eventos não podem manter marcadores livres no terreno.
        Check(Read(Animal(0x106, flags: 0x20000)) is { Point: null, Location: "No colo" } &&
            Read(Animal(0x106, flags: 0x400)) is { Point: null, Location: "Em evento" }, "colo e evento sem marcador");
        Check(Read(Animal(0x15F, 3)) is { Species: FarmSpecies.Horse, Point: null, Location: "Estábulo" } &&
            Read(Animal(0x15F), riding:true)?.Point == null, "estábulo e cavalo montado");
        Check(Read(Animal(0x109, 4), box:true) is { Species: FarmSpecies.Hen, Point: null, Pending: null } &&
            Read(Animal(0x109, 1))!.Pending!.Contains("alimento"), "galinha e comedouro");
        // Compare o mesmo registro antes e depois de adoecer ou iniciar uma gestação. A tarefa de
        // ordenha muda com a condição.
        var cow = Animal(0x162, 5, 16);
        Check(Read(cow) is { Species: FarmSpecies.Cow, Pending: { } pending } && pending.Contains("ordenhar"), "vaca apta");
        Check(!Read(Animal(0x162, flags: 8))!.Details.Contains("Ordenhada"), "tentativa sem alimento anterior não prova ordenha");
        Word(cow, 174, 1);
        Check(Read(cow)!.Pending!.Contains("doença") && !Read(cow)!.Pending!.Contains("ordenhar"), "vaca doente");
        Word(cow, 174, 0);
        Word(cow, 178, 11);
        Check(Read(cow)!.Details.Contains("Gestação") && !Read(cow)!.Pending!.Contains("ordenhar"), "vaca gestante");
        var sheep = Animal(0x165);
        Word(sheep, 180, 7);
        Check(Read(sheep) is { Species: FarmSpecies.Sheep, Pending: { } todo } && todo.Contains("tosquiar") &&
            !Read(sheep, reserve:true)!.Pending!.Contains("tosquiar"), "reserva da lã no festival");
        Check(Read([]) == null && Read(sheep[..180]) == null && Read(Animal(0)) == null &&
            Read(Animal(0x163)) == null && Read(Animal(0x166)) == null, "registros truncados, vazios e visitantes");
        foreach (int flag in new[] { 0x100, 0x200, 0x2000000 })
            Check(Read(Animal(0x106, flags: flag)) == null, "registro inativo " + flag);
        var suspect = Animal(0x109);
        Word(suspect, 22, 256);
        Check(Read(suspect) == null, "afeição inválida");
        Number(dog, 56, int.MaxValue);
        Check(Read(dog)?.Point == null, "coordenada inválida");

        // Simule a saída da fazenda sem nova coordenada. O histórico deve preservar a hora da
        // observação original.
        var trail = new FarmTrail();
        var live = new FarmSurvey("fazenda-A", 7, 370, 1, new(4, 5), map, [first], "", new(1, 2), 0);
        var away = live with { Area = 2, Minute = 380, Player = null, Field = null, BasketPoint = null,
            Animals = [first with { Point = null, ObservedAt = null, Pending = null }] };
        Check(trail.Publish(live).Outside == 1, "leitura presente");
        var past = trail.Publish(away);
        Check(past is { Outside: 0, LastSeen: 1, Player: null, BasketPoint: null } && past.Field == map &&
            past.Animals.Single() is { Historical: true, ObservedAt: 370, Pending: null }, "histórico sem inventar cuidados ou posição");
        // Recomece com uma observação válida antes de testar cada causa independente de invalidação do
        // histórico.
        Check(trail.Publish(away with { Animals = [first with { Point = null, Key = "substituto" }] }).LastSeen == 0,
            "troca de animal no mesmo espaço");
        trail.Publish(live);
        Check(trail.Publish(away with { Animals = [Read(Animal(0x106, 2))!] }).LastSeen == 0, "animal mudou para casa");
        trail.Publish(live);
        Check(trail.Publish(away with { Minute = 360 }) is { Field: null, LastSeen: 0 }, "recuo de horário");
        trail.Publish(live);
        Check(trail.Publish(away with { Date = 8 }) is { Field: null, LastSeen: 0 }, "troca de dia");
        trail.Publish(live);
        Check(trail.Publish(away with { Identity = "fazenda-B" }) is { Field: null, LastSeen: 0 }, "troca de fazenda");
        // A virada de meia-noite ainda integra o mesmo dia agrícola e não significa volta a um estado
        // anterior.
        trail.Publish(live with { Minute = 1435 });
        Check(trail.Publish(away with { Minute = 10 }).LastSeen == 1, "meia-noite antes do amanhecer");
        trail.Reset();
        Check(trail.Current == null && trail.Publish(away) is { Field: null, LastSeen: 0 }, "troca de sessão ou estado");

        // Apenas leitura e processamento. Sem processo de jogo, WPF ou temporizador de renderização.
        const int cycles = 7200;
        var timings = new double[cycles];
        var actors = Enumerable.Range(0, 32).Select(i =>
            Animal(i switch { 0 => 0x106, 1 => 0x15F, < 12 => 0x109, < 22 => 0x162, _ => 0x165 })).ToArray();
        long start = Stopwatch.GetTimestamp(), bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < cycles; i++)
        {
            long tick = Stopwatch.GetTimestamp();
            var all = new FarmResident[actors.Length];
            for (int j = 0; j < all.Length; j++)
                all[j] = ReadAnimal(actors[j], j, 1, 370, false, false, false)!;
            // Amostre o terreno a cada seis ciclos e os animais em todos eles, mantendo separadas as
            // duas frequências.
            if (i % 6 == 0) map = Decode();
            var next = trail.Publish(live with { Animals = all, Field = map });
            if (next.Outside != 32 || next.Field!.Tiles.Length != 1125) throw new InvalidOperationException("Leitura inconsistente.");
            timings[i] = Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
        }
        double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long allocation = GC.GetAllocatedBytesForCurrentThread() - bytes;
        // Ordene a duração dos ciclos para obter o percentil 95. As alocações medidas são da thread
        // desta suíte.
        Array.Sort(timings);
        Console.WriteLine($"Mapa da fazenda · {checks} verificações · {cycles} atualizações sintéticas de 32 animais e {cycles / 6} grades " +
            $"em {elapsed:F1} ms · P95 {timings[cycles * 95 / 100 - 1]:F3} ms · {allocation / cycles:N0} bytes/atualização (sem WPF).");
    }
}
