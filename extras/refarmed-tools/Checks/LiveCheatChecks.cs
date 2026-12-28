using System.Buffers.Binary;
using Refarmed.Tools;
using Refarmed.Tools.Cheats;

/// <summary>Testa a preparação e aplicação de comandos em memória sintética, incluindo a recusa nas cenas
/// erradas.</summary>
internal static class LiveCheatChecks
{
    /// <summary>Agrupa os percursos por contexto para que cada cenário controle todos os seus
    /// pré-requisitos.</summary>
    internal static void Run()
    {
        CheckFarm();
        CheckOutdoorWatering();
        CheckMine();
        CheckMineMap();
        CheckFestivals();
        Console.WriteLine("Verificações dos cheats da fazenda, mineração e festivais concluídas.");
    }

    /// <summary>Garante que a rega não transforme ocupantes do terreno nem altere as posições já
    /// atendidas.</summary>
    private static void CheckOutdoorWatering()
    {
        var field = new byte[OutdoorWatering.FieldSize];
        // Use as duas extremidades da grade para detectar erros de início, fim ou tamanho do registro.
        SetTile(0, 0x22, 0x16A, stage: 1);
        SetTile(1, 0x23, 0x16B);
        SetTile(2, 0x168, 0x168);
        SetTile(3, 0x16A, 0x16A); // Canteiro vazio após a colheita.
        SetTile(4, 0x40, 0x16A);
        SetTile(913, 0x22, 0x16A, stage: 2); // Nabo maduro do cenário de aceitação da versão 1.22.
        SetTile(OutdoorWatering.TileCount - 1, 0x179, 0x16A);
        byte[] original = field.ToArray();
        var writes = OutdoorWatering.Plan(field);
        Require(writes.Count == 2 && writes[0].Address == OutdoorWatering.FieldAddress + 2 &&
            writes[1].Address == OutdoorWatering.FieldAddress + field.Length - 6, "Regar somente canteiros plantados e secos");
        foreach (var write in writes)
            write.Bytes.CopyTo(field, write.Address - OutdoorWatering.FieldAddress);
        Require(OutdoorWatering.Plan(field).Count == 0 && field.Zip(original).Count(pair => pair.First != pair.Second) == 2,
            "A rega pode ser repetida sem alterar item, crescimento ou canteiros vizinhos");
        var ram = new Ram();
        ram.Set(0xA0466, 2, 6);
        Require(!OutdoorWatering.InOutdoorFarm(ram.Read), "Estufa excluída");
        ram.Set(0xA0466, 2, 1);
        Require(OutdoorWatering.InOutdoorFarm(ram.Read), "Área externa da fazenda");

        void SetTile(int tile, ushort item, ushort ground, byte stage = 2)
        {
            int start = tile * OutdoorWatering.TileSize;
            BinaryPrimitives.WriteUInt16LittleEndian(field.AsSpan(start), item);
            BinaryPrimitives.WriteUInt16LittleEndian(field.AsSpan(start + 2), ground);
            field[start + 4] = stage;
            // O byte extra ajuda a detectar uma escrita que extrapole a palavra do solo.
            field[start + 6] = 0x10;
        }
    }

    /// <summary>Confere efeitos de inventário, construções e calendário sobre registros adjacentes e campos
    /// vinculados.</summary>
    private static void CheckFarm()
    {
        var ram = new Ram();
        Field water = Find(LiveRule.Water);
        Field seeds = Find(LiveRule.Seeds);
        // A carga do regador e a quantidade de sementes dividem o mesmo campo. O ID determina sua
        // interpretação.
        ram.Set(0x71A84, 2, 0x19);
        ram.Apply(water, 100);
        Require(ram.Read(0x71A88, 2) == 100 && !GameFields.Available(seeds, ram.Read), "Regador");
        ram.Set(0x71A84, 2, 0x22);
        ram.Apply(seeds, 99);
        Require(ram.Read(0x71A88, 2) == 99 && !GameFields.Available(water, ram.Read), "Sementes");
        Field lastWater = Catalog.LiveFields.Last(f => f.Rule == LiveRule.Water);
        ram.Set(lastWater.Address - 4, 2, 0x15);
        Require(!GameFields.Available(lastWater, ram.Read), "Espaço fora da mochila");
        ram.Set(Catalog.Bag, 2, 2);
        Require(GameFields.Available(lastWater, ram.Read), "Mochila de oito espaços");

        // Uma nova ferramenta exige metadados iniciais. Selecionar a mesma ferramenta deve preservar a
        // carga existente.
        Field toolbox = Find(LiveRule.Toolbox);
        ram.Apply(toolbox, 0x16);
        Require(toolbox.Address == 0x70EC2 && ram.Read(0x70EC6, 2) == 100, "Regador na caixa");
        ram.Set(0x70EC4, 2, 42);
        ram.Apply(toolbox, 0x16);
        Require(ram.Read(0x70EC4, 2) == 42, "Seleção do mesmo item preserva metadados");
        ram.Apply(toolbox, 0);
        Require(ram.Read(0x70EC2, 4) == 0 && ram.Read(0x70EC6, 2) == 0, "Limpar caixa");
        ram.Apply(Find(LiveRule.Cabinet), 0x60);
        Require(ram.Read(0x71042, 2) == 0x60 && ram.Read(0x71046, 2) == 1, "Armário");

        // A cozinha libera os utensílios e a geladeira. Uma obra em curso deve impedir outra alteração
        // de construção.
        Require(!GameFields.Available(Find(LiveRule.Icebox), ram.Read) &&
            !GameFields.Available(Find(LiveRule.Utensils), ram.Read), "Cozinha necessária");
        ram.Set(0x6C874, 4, 0x01000004);
        Require(!GameFields.Available(Find(LiveRule.House), ram.Read), "Obra em andamento");
        ram.Set(0x6C874, 4, 4);
        ram.Apply(Find(LiveRule.House), 2);
        ram.Apply(Find(LiveRule.Barn), 1);
        ram.Apply(Find(LiveRule.Coop), 1);
        ram.Apply(Find(LiveRule.Greenhouse), 1);
        Require(ram.Read(0x6C874, 4) == 0x7E000004 && ram.Read(0x70D30, 4) == 0x2000, "Flags de obras");
        Require(ram.Read(0x70D06, 2) == 2 && ram.Read(0x70D08, 2) == 1 &&
            ram.Read(0x70D0A, 2) == 1 && ram.Read(0x70D0C, 2) == 1, "Níveis de construções");
        ram.Apply(Find(LiveRule.Utensils), 255);
        ram.Apply(Find(LiveRule.Icebox), 0x41);
        Require(ram.Read(0x70D04, 1) == 255 && ram.Read(0x70D42, 2) == 0x41 &&
            ram.Read(0x70D46, 2) == 1, "Utensílios e geladeira");

        var bag = Catalog.LiveFields.Single(f => f.Name == "Item na mochila 1");
        var foods = Find(LiveRule.Icebox);
        var objects = Find(LiveRule.Cabinet);
        var ids = bag.Choices!.ToDictionary(c => c.Value, c => c.Label);
        Require(ids[0xD8] == "Pizza" && ids[0xC4] == "Ovos mexidos" && ids[0xE1] == "Bolo" &&
            ids[0xF8] == "Colar" && ids[0xE8] == "Ovo de ouro", "IDs dos novos itens");
        // Cruze os IDs da mochila com o destino de armazenamento e confirme também a gravação pelo catálogo.
        foreach (uint id in ids.Keys.Where(i => i is >= 0x87 and <= 0x8A or 0x98 or >= 0xAD and <= 0xE1 or
            >= 0xE3 and <= 0xE8 or 0xF4 or 0xF5 or >= 0xF7 and <= 0xF9 or 0xFB or 0xFC))
        {
            bool cabinet = id is 0xE6 or 0xE7 or >= 0xF7 and <= 0xF9;
            Require(objects.Choices!.Any(c => c.Value == id) == cabinet && foods.Choices!.Any(c => c.Value == id) != cabinet,
                $"Armazenamento de {ids[id]}");
            var slot = cabinet ? objects : foods;
            ram.Apply(slot, id);
            Require(ram.Read(slot.Address, 2) == id, $"Inserção de {ids[id]}");
        }

        // Parta de uma máscara que já contém outros bits para detectar alterações alheias à Mystic Berry.
        ram.Set(0x71A6C, 4, 0x1024);
        Field berry = Find(LiveRule.MysticBerry);
        ram.Apply(berry, 1);
        Require(LiveCheats.ReadValue(berry, ram.Read) == 1 && ram.Read(0x71A6C, 4) == 0x1224, "Mystic Berry");
        ram.Set(0x711FC, 4, 102);
        ram.Apply(Find(LiveRule.Expenses), 9_999_999);
        Require(ram.Read(0x71200, 4) == 9_999_999 && ram.Read(0x711FC, 4) == 102, "Gastos sem alterar receita");
        // Confira os minutos totais e os dois relógios, civil e relativo ao início do dia agrícola às 6h.
        Field clock = Find(LiveRule.Clock);
        ram.Apply(clock, 17 * 60 + 42);
        Require(ram.Read(Catalog.Time, 2) == 1062 && ram.Read(Catalog.Hour, 2) == 17 &&
            ram.Read(Catalog.Hour + 2, 2) == 42 && ram.Read(Catalog.Hour + 4, 2) == 11 &&
            ram.Read(Catalog.Hour + 6, 2) == 42, "Horário exato");
        ram.Apply(clock, 5);
        Require(ram.Read(Catalog.Hour, 2) == 0 && ram.Read(Catalog.Hour + 4, 2) == 18, "Virada de meia-noite");
        Require(Catalog.Fields.All(f => f.Rule == LiveRule.None), "Catálogo do editor de saves");
    }

    /// <summary>Testa a distribuição de minérios de inverno, combinações de andares e rejeição de tabelas
    /// desconhecidas.</summary>
    private static void CheckMine()
    {
        // A sequência de referência contém oito pesos por andar. Restaurar exige igualdade de todas as
        // entradas.
        ushort[] original =
        [
            40, 30, 20, 10, 0, 0, 0, 0, 40, 20, 20, 10, 5, 5, 0, 0,
            35, 20, 20, 15, 5, 5, 0, 0, 25, 20, 20, 15, 10, 10, 0, 0,
            25, 15, 20, 15, 10, 10, 5, 0, 20, 10, 20, 15, 15, 15, 5, 0,
            15, 10, 20, 20, 15, 15, 5, 0, 10, 5, 15, 25, 20, 20, 5, 0,
            0, 0, 0, 0, 25, 25, 0, 50, 100, 0, 10, 30, 25, 20, 10, 5
        ];
        var ram = new Ram();
        var mine = Find(LiveRule.Mine);
        for (int i = 0; i < original.Length; i++)
            ram.Set(0x128088 + i * 2, 2, original[i]);
        // A presença da tabela não basta para habilitar o comando. Verifique cena, transição e andar.
        ram.Set(0xB7E20, 4, 6);
        Require(!GameFields.Available(mine, ram.Read), "Outra mina");
        Require(SceneCheats.CurrentMineFloor(ram.Read) is null, "HUD oculto fora das minas");
        ram.Set(0xA0464, 2, 0x37);
        ram.Set(0x12D510, 4, 0x2000);
        Require(!GameFields.Available(mine, ram.Read), "Transição da mina");
        Require(SceneCheats.CurrentMineFloor(ram.Read) is null, "HUD oculto durante transições");
        ram.Set(0x12D510, 4, 0);
        Require(SceneCheats.CurrentMineFloor(ram.Read) == 1, "Primeiro andar para o HUD");
        ram.Set(0x12D110, 2, 9);
        Require(SceneCheats.CurrentMineFloor(ram.Read) == 10, "Último andar para o HUD");
        ram.Set(0x12D110, 2, 10);
        Require(SceneCheats.CurrentMineFloor(ram.Read) is null, "Andar fora do intervalo rejeitado");
        ram.Set(0x12D110, 2, 0);
        ram.Apply(mine, 1);
        Require(LiveCheats.ReadValue(mine, ram.Read) == 1, "Estado da distribuição");
        for (int layer = 0; layer < 10; layer++)
        {
            var values = Enumerable.Range(0, 8).Select(i => (int)ram.Read(0x128088 + (layer * 8 + i) * 2, 2)).ToArray();
            Require(values.Sum() == 100 && values.Skip(3).Take(3).All(v => v > 0), "Três minérios por andar");
            Require(values[6] == (layer == 9 ? 0 : original[layer * 8 + 6]) &&
                values[7] == (layer == 9 ? 0 : original[layer * 8 + 7]), "Preservar achados únicos");
        }
        ram.Apply(mine, 0);
        Require(original.Select((value, i) => ram.Read(0x128088 + i * 2, 2) == value).All(x => x), "Restaurar a distribuição");
        // A faixa de andares é inclusiva. Fora dela, até os pesos dos itens comuns devem permanecer
        // idênticos.
        var selection = new MineSettings(MineOre.Orichalcum | MineOre.Adamantite, 2, 5);
        var modified = SceneCheats.MineWrite(selection);
        Require(SceneCheats.RecognizedMineTable(modified.Bytes) && SceneCheats.MatchesMineTable(modified.Bytes, selection),
            "Reconhecer uma tabela configurada");
        for (int floor = 1; floor <= 10; floor++)
        {
            int row = (floor - 1) * 8;
            var chosen = Enumerable.Range(row, 8)
                .Select(i => BinaryPrimitives.ReadUInt16LittleEndian(modified.Bytes.AsSpan(i * 2, 2))).ToArray();
            if (floor is >= 2 and <= 5)
                Require(chosen.Take(4).All(n => n == 0) && chosen[4] > 0 && chosen[5] > 0 &&
                    chosen[6] == original[row + 6] && chosen[7] == original[row + 7] && chosen.Sum(n => (int)n) == 100,
                    "Preservar itens únicos e incluir somente os minérios escolhidos");
            else
                Require(chosen.SequenceEqual(original.Skip(row).Take(8)), "Preservar pisos fora da faixa");
        }
        modified.Bytes[15] ^= 1;
        Require(!SceneCheats.RecognizedMineTable(modified.Bytes), "Tabela parcialmente alterada");
        Require(!new MineSettings(0, 2, 8).Valid && !new MineSettings(MineOre.All, 8, 2).Valid,
            "Validar minérios e andares");
        ram.Set(0x128088, 2, 41);
        Require(!GameFields.Available(mine, ram.Read), "Tabela desconhecida");
    }

    /// <summary>Distingue as duas minas e as posições escaváveis sem impor resultados ao mapa
    /// informativo.</summary>
    private static void CheckMineMap()
    {
        var state = new byte[MineMap.StateSize];
        var geometry = new byte[MineMap.GeometrySize];
        int row = 4, column = 7;
        // O passo da geometria é de 45 ponteiros. A grade lógica usa outro tamanho e a ordem dos eixos
        // importa.
        BinaryPrimitives.WriteUInt32LittleEndian(geometry.AsSpan((row * 45 + column) * 4), 0x8017A000);
        Require(MineMap.QuadPointer(geometry, row * MineMap.Size + column) == 0x8017A000, "Geometria em linhas de 45 ponteiros");
        bool?[] diggable = Enumerable.Repeat<bool?>(true, MineMap.CellCount).ToArray();
        diggable[25] = false;
        diggable[36] = null;
        state[22 + 2 * 10 + 3] = 1;
        state[22 + 7 * 10 + 4] = 2;
        var first = MineMap.Decode(1, state, diggable, -1000, 600)!;
        Require(first.PlayerCell == 32 && first.Tiles[32] == MineTile.Dug && first.Tiles[23] == MineTile.TryDigging &&
            first.Tiles[47] == MineTile.Downstairs && first.Tiles[25] == MineTile.Barren && first.Tiles[36] == MineTile.Unknown &&
            first.Tiles[95] == MineTile.Barren, "Bordas, geometria, escada, posição e orientação da primeira grade");
        // Depois da descida, a antiga escada muda de função e cria uma faixa onde não há sorteio.
        state[0] = 1;
        state[4] = 7;
        state[6] = 4;
        var second = MineMap.Decode(2, state, diggable, 1100, 300)!;
        Require(second.Tiles[47] == MineTile.Upstairs && second.Tiles[25] == MineTile.Barren &&
            second.Tiles[65] == MineTile.Barren && second.Tiles[64] == MineTile.TryDigging && second.Tiles[32] == MineTile.TryDigging,
            "Faixa sem sorteio ao redor da escada anterior e nova grade na descida");
        state[0x401] = 0x20;
        Require(MineMap.Decode(2, state, diggable, 0, 0) is null && MineMap.Decode(1, state, diggable, 0, 0) is null,
            "Descartar transições e leitura divergente do andar");
        state[0x401] = 0;
        state[22 + 7 * 10 + 4] = 0;
        Require(MineMap.Decode(2, state, diggable, 0, 0) is null, "Não adivinhar a escada de chegada");

        var ram = new Ram();
        ram.Set(0xB7E20, 4, 6);
        ram.Set(0xA0464, 2, 0x43);
        Require(SceneCheats.InWaterfallMine(ram.Read) && !SceneCheats.InWinterMine(ram.Read) &&
            !GameFields.Available(Find(LiveRule.Mine), ram.Read), "Distinguir a mina da cachoeira do cheat de inverno");
        ram.Set(0xA0466, 2, 0x42);
        Require(SceneCheats.CurrentMineFloor(ram.Read) is null, "Subárea sem grade de escavação");
    }

    /// <summary>Reproduz mudanças de fase dos minijogos e verifica quando cada comando deixa de ser
    /// elegível.</summary>
    private static void CheckFestivals()
    {
        var ram = new Ram();
        Field swim = Find(LiveRule.Swim);
        Field sumo = Find(LiveRule.Sumo);
        // Uma assinatura parcial ainda não identifica o minijogo, mesmo com o número de cena correto.
        ram.Set(0xB7E20, 4, 11);
        ram.Set(0xB7E24, 4, 0x800B7F7C);
        ram.Set(0xB7EB4, 4, 0x27BDFFE0);
        Require(!SceneCheats.IsFestival(ram.Read), "Assinatura incompleta");
        ram.Set(0xB7EB8, 4, 0xAFBF0018);
        ram.Set(0xBFE46, 2, 2);
        Require(!GameFields.Available(swim, ram.Read), "Natação antes da largada");
        ram.Set(0xBFE34, 2, 2);
        Require(GameFields.Available(swim, ram.Read) && !GameFields.Available(sumo, ram.Read), "Somente natação");
        ram.Apply(swim, 4000);
        Require(ram.Read(0xBFE64, 2) == 4000 && !GameFields.Available(swim, ram.Read), "Linha de chegada");

        ram.Set(0xB7E20, 4, 8);
        ram.Set(0xB7E24, 4, 0x800B7F74);
        ram.Set(0xB7ED8, 4, 0x27BDFFE8);
        ram.Set(0xB7EDC, 4, 0xAFBF0014);
        ram.Set(0xBF4C4, 2, 5);
        ram.Set(0xBF4CC, 2, 0xFFFF);
        ram.Set(0xBF518, 2, 1);
        ram.Set(0xBF52A, 2, unchecked((ushort)-100));
        Require(!GameFields.Available(sumo, ram.Read), "Queda em andamento");
        ram.Set(0xBD070, 2, 0xFFFF);
        Require(GameFields.Available(sumo, ram.Read) && !GameFields.Available(swim, ram.Read), "Somente sumô");
        ram.Apply(sumo, 0);
        Require(ram.Read(0xBF52A, 2) == 0 && !GameFields.Available(sumo, ram.Read), "Queda da adversária");
    }

    /// <summary>Escolhe o primeiro campo da regra para os casos independentes de posição na mochila ou
    /// na caixa.</summary>
    private static Field Find(LiveRule rule) => Catalog.LiveFields.First(f => f.Rule == rule);

    /// <summary>Registra o cenário de comando que falhou durante a simulação de memória.</summary>
    private static void Require(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException($"Falha na verificação de cheats: {label}.");
    }

    /// <summary>Substituto local da leitura de RAM para isolar os efeitos de cada operação durante o
    /// teste.</summary>
    private sealed class Ram
    {
        private readonly byte[] bytes = new byte[PortProfile.RamSize];

        /// <summary>Reproduz a leitura em little-endian para as três larguras aceitas nas fichas.</summary>
        internal uint Read(int address, int width) => width switch
        {
            1 => bytes[address],
            2 => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(address, 2)),
            4 => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(address, 4)),
            _ => throw new ArgumentOutOfRangeException(nameof(width))
        };

        /// <summary>Prepara a situação inicial copiando apenas os bytes menos significativos
        /// solicitados.</summary>
        internal void Set(int address, int width, uint value)
        {
            Span<byte> raw = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(raw, value);
            raw[..width].CopyTo(bytes.AsSpan(address, width));
        }

        /// <summary>Executa no vetor de teste todas as escritas preparadas pelo catálogo, inclusive as
        /// dependentes.</summary>
        internal void Apply(Field field, uint value)
        {
            foreach (var write in GameFields.Prepare(field, value, Read))
                write.Bytes.CopyTo(bytes, write.Address);
        }
    }
}
