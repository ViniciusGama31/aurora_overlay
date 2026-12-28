using Refarmed.Tools;

/// <summary>Valida os invariantes do sorteio por célula nas duas minas, incluindo os achados
/// únicos.</summary>
internal static class MineExactLayoutChecks
{
    /// <summary>Repete a mesma semente em ordens de escavação opostas e testa a rejeição de grades
    /// inconsistentes.</summary>
    internal static void Run()
    {
        // Pesos e semente fixos tornam a comparação entre sequências de escavação reproduzível.
        ushort[] nativeWeights = [30, 20, 20, 15, 10, 5, 0, 0];
        var floor = CreateFloor(4);
        var eligible = Enumerable.Range(0, floor.Tiles.Length)
            .Where(index => floor.Tiles[index] == MineTile.TryDigging).ToArray();
        var ascending = ReadInOrder(Generate(floor, nativeWeights, 54321), eligible);
        var descending = ReadInOrder(Generate(floor, nativeWeights, 54321), eligible.Reverse());
        Require(ascending.SequenceEqual(descending), "Resultado idêntico por célula em duas ordens");
        Require(ascending.Count(cell => cell == MineExactCell.Downstairs) == 1, "Uma escada em célula elegível");
        Require(ascending[22] == MineExactCell.Unchanged && ascending[23] == MineExactCell.Unchanged &&
            ascending[0] == MineExactCell.Unchanged, "Preservar retorno, faixa excluída e bordas");

        // Teste a fronteira entre a grade binária confirmada e o mapa exibido. Corrompa um campo por vez.
        var generated = Generate(floor, nativeWeights, 54321).Tiles.ToArray();
        var received = Array.ConvertAll(generated, value => (byte)value);
        Require(MineExactLayout.ReadCommitted(4, received)?.Tiles.SequenceEqual(generated) == true,
            "Exibir apenas uma cópia válida da grade confirmada pelo jogo");
        received[0] = (byte)MineExactCell.Downstairs;
        Require(MineExactLayout.ReadCommitted(4, received) is null, "Descartar grade recebida com escada na borda");
        received[0] = (byte)MineExactCell.Unchanged;
        received[88] = 99;
        Require(MineExactLayout.ReadCommitted(4, received) is null, "Descartar grade recebida com achado desconhecido");

        // Force o mesmo achado em todas as posições para exercitar a regra de unicidade sem depender de
        // sorte.
        ushort[] berries = [0, 0, 0, 0, 0, 0, 0, 100];
        var available = Generate(floor, berries, 23).Tiles.ToArray();
        var collected = Generate(floor, berries, 23, alreadyRolled: true).Tiles.ToArray();
        Require(available.Count(cell => cell == MineExactCell.PowerBerry) == 1, "Uma Power Berry por mapa");
        Require(!collected.Contains(MineExactCell.PowerBerry) &&
            collected.Count(cell => cell == MineExactCell.Empty) == eligible.Length - 1,
            "Sorteios repetidos da Power Berry resultam em vazio");

        // No último andar a ausência de escada permite isolar cada posição da tabela de achados comuns.
        for (int slot = 0; slot < MineExactLayout.LootSlotCount - 1; slot++)
        {
            var weights = new ushort[MineExactLayout.LootSlotCount];
            weights[slot] = 100;
            var last = Generate(CreateFloor(10), weights, 54321);
            Require(last.Floor == 10 && last.Tiles[88] == (MineExactCell)slot &&
                !last.Tiles.ToArray().Contains(MineExactCell.Downstairs), "Preservar posição nativa do item e impedir descida no décimo andar");
        }
        Require((byte)MineExactCell.PowerBerry == 7, "Power Berry mantém posição nativa");

        // Na mina de Inverno os índices 6 e 7 têm controles de unicidade separados.
        ushort[] winterSpecials = [0, 0, 0, 0, 0, 0, 50, 50];
        var winter = MineExactLayout.Generate(floor, winterSpecials, 23, false, winter: true)!;
        var winterTiles = winter.Tiles.ToArray();
        Require(winter.Winter && winterTiles.Count(cell => (byte)cell == 6) == 1 &&
            winterTiles.Count(cell => (byte)cell == 7) == 1, "Inverno sorteia seus dois achados únicos independentemente");
        var winterWire = Array.ConvertAll(winterTiles, value => (byte)value);
        Require(MineExactLayout.ReadCommitted(4, winterWire, winter: true)?.Winter == true,
            "A grade confirmada mantém a identidade da Mina de Inverno");
        var winterCollected = MineExactLayout.Generate(floor, winterSpecials, 23, true, winter: true, specialAlreadyRolled: true)!;
        Require(winterCollected.Tiles.ToArray().All(cell => (byte)cell is not (6 or 7)), "Inverno não duplica achados únicos");

        Require(MineExactLayout.Generate(CreateFloor(0), nativeWeights, 0, false) is null &&
            MineExactLayout.Generate(new(4, null, []), nativeWeights, 0, false) is null &&
            MineExactLayout.Generate(floor, [100], 0, false) is null &&
            MineExactLayout.Generate(floor, [100, 1, 0, 0, 0, 0, 0, 0], 0, false) is null,
            "Descartar andar ou tabela inválidos");
        // Uma única posição escavada ou desconhecida já impede gerar um mapa para o andar inteiro.
        foreach (MineTile tile in new[] { MineTile.Dug, MineTile.Downstairs, MineTile.Unknown })
        {
            floor.Tiles[88] = tile;
            Require(MineExactLayout.Generate(floor, nativeWeights, 0, false) is null, "Exigir andar intacto e confirmado");
        }
        Console.WriteLine("Verificações do gerador de resultados fixos da mina concluídas.");
    }

    /// <summary>Constrói um andar intacto com as bordas e a zona de entrada necessárias para aceitar o
    /// sorteio.</summary>
    private static MineMapSnapshot CreateFloor(int floor)
    {
        var tiles = new MineTile[MineMap.CellCount];
        Array.Fill(tiles, MineTile.Barren);
        for (int row = 1; row < MineMap.Size - 1; row++)
        for (int column = 1; column < MineMap.Size - 1; column++)
            if (floor == 1 || row > 4 || column > 4)
                tiles[row * MineMap.Size + column] = MineTile.TryDigging;
        if (floor > 1)
            tiles[22] = MineTile.Upstairs;
        return new(floor, null, tiles);
    }

    /// <summary>Exige geração bem-sucedida na mina da Cachoeira. Os casos de recusa chamam o gerador
    /// diretamente.</summary>
    private static MineExactLayout Generate(MineMapSnapshot floor, ushort[] weights, uint seed, bool alreadyRolled = false) =>
        MineExactLayout.Generate(floor, weights, seed, alreadyRolled) ??
        throw new InvalidOperationException("Era esperado um mapa fixo válido.");

    /// <summary>Lê pelas posições solicitadas e permite comparar os resultados pela célula de
    /// origem.</summary>
    private static MineExactCell[] ReadInOrder(MineExactLayout layout, IEnumerable<int> order)
    {
        var result = new MineExactCell[MineMap.CellCount];
        Array.Fill(result, MineExactCell.Unchanged);
        foreach (int cell in order)
            result[cell] = layout.Tiles[cell];
        return result;
    }

    /// <summary>Mantém a identificação da regra do mapa exato na mensagem da suíte.</summary>
    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("Falha no mapa exato: " + message);
    }
}
