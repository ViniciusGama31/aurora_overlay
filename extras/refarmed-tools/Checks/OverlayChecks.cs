using System.Buffers.Binary;
using Refarmed.Tools;

/// <summary>Verificações de localização e lavoura que alimentam cartões de aldeões e a grade
/// externa.</summary>
internal static class OverlayChecks
{
    /// <summary>Contrasta a previsão da rotina com a presença observada e testa as classificações dos
    /// canteiros.</summary>
    internal static void Run()
    {
        Require(VillagerOverlay.Search("gotz").Single().Id == 24 &&
            VillagerOverlay.Search("médico").Single().Id == 8 && VillagerOverlay.Search("Doctor").Single().Id == 8,
            "Busca por nome e apelido");
        Require(VillagerOverlay.Track(1, 2, 659, 0, 0, false) == "Igreja" &&
            VillagerOverlay.Track(1, 2, 780, 0, 0, false) is null &&
            VillagerOverlay.Track(1, 2, 825, 0, 0, false) == "Clínica" &&
            VillagerOverlay.Track(1, 3, 361, 0, 0, false) == "Supermercado", "Transições da agenda");
        Require(VillagerOverlay.Track(3, 2, 900, 0, 0, false) == "Fontes termais" &&
            VillagerOverlay.Track(3, 2, 900, 0, 1, false) == "Casa de Gotz" &&
            VillagerOverlay.Track(3, 2, 900, 0, 1, true) is null &&
            VillagerOverlay.Track(25, 2, 900, 0, 0, false) is null &&
            VillagerOverlay.Track(25, 2, 900, 1, 0, false) == "Fora da loja da praia" &&
            VillagerOverlay.Festival(2, 9) && !VillagerOverlay.Festival(2, 10), "Clima, estação e festivais");
        // A presença exige identidade e área válidas no mesmo registro. Uma rotina prevista é uma evidência
        // diferente.
        var actor = new byte[VillagerOverlay.ActorSize];
        BinaryPrimitives.WriteInt16LittleEndian(actor, 3);
        BinaryPrimitives.WriteUInt32LittleEndian(actor.AsSpan(44), 0x12345678);
        actor[31] = 1;
        Require(VillagerOverlay.Present(actor, 3, 0x12345678) &&
            !VillagerOverlay.Present(actor, 3, 0x12345677) && !VillagerOverlay.Present(actor, 1, 0x12345678),
            "Presença exige identidade, área e flag");
        actor[31] = 0x10;
        Require(!VillagerOverlay.Present(actor, 3, 0x12345678), "Ator alternativo ausente");
        actor[31] = 0x18;
        Require(VillagerOverlay.Present(actor, 3, 0x12345678), "Ator alternativo presente");
        // A loja e a residência ocupam áreas distintas no mesmo mapa. A próxima visita pública pode
        // ocorrer mais tarde.
        BinaryPrimitives.WriteUInt32LittleEndian(actor.AsSpan(44), 0x001F0013);
        Require(VillagerLocations.Assigned(actor, 3, 1, 660, 0) is { Access: VillagerAccess.Restricted, Place: "Supermercado · residência" },
            "Karen na residência privada às 11h");
        BinaryPrimitives.WriteUInt16LittleEndian(actor.AsSpan(34), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(actor.AsSpan(236), 780);
        BinaryPrimitives.WriteUInt32LittleEndian(actor.AsSpan(240), 0x001E0013);
        Require(VillagerLocations.NextPublic(actor, 3, 1, 660, 0)?.Contains("13:00") == true,
            "Horário público da próxima etapa da rotina do jogo");
        Require(VillagerLocations.Describe(30, 3, 2, 660, 0)?.Access == VillagerAccess.Closed &&
            VillagerLocations.Describe(30, 3, 1, 780, 0)?.Access == VillagerAccess.Public &&
            VillagerLocations.Describe(45, 26, 1, 780, 0)?.Access == VillagerAccess.Unreachable &&
            VillagerLocations.Describe(45, 32, 1, 780, 0)?.Access == VillagerAccess.Unreachable &&
            VillagerLocations.Describe(54, 25, 1, 780, 0)?.Access == VillagerAccess.Unreachable,
            "Loja aberta/fechada, casa do Zack e ausência de Kai");
        Require(VillagerOverlay.Track(3, 1, 660, 0, 0, false) == "Supermercado · residência" &&
            VillagerOverlay.Track(3, 1, 780, 0, 0, false) == "Supermercado · loja" &&
            VillagerOverlay.Track(3, 1, 610, 0, 1, false) == "Supermercado · residência",
            "Rotina alternativa com chuva e separação entre residência e loja");
        BinaryPrimitives.WriteUInt32LittleEndian(actor.AsSpan(44), 0x001F000B);
        Require(VillagerLocations.Assigned(actor, 3, 1, 660, 0) is null, "Par mapa/área inconsistente não é interpretado");
        // Repita a regressão de Karen com cada ID para impedir que uma exceção por nome esconda o erro
        // de área.
        foreach (var person in VillagerOverlay.People)
        {
            Array.Clear(actor);
            BinaryPrimitives.WriteInt16LittleEndian(actor, person.Id);
            BinaryPrimitives.WriteUInt32LittleEndian(actor.AsSpan(44), 0x001D0013);
            actor[31] = 1;
            Require(VillagerLocations.Assigned(actor, person.Id, 4, 490, 0) is
                { Place: "Fora do supermercado", Access: VillagerAccess.Public } &&
                VillagerOverlay.Present(actor, person.Id, 0x001D0013), $"Aldeão visível fora do supermercado: {person.Name}");
            Require(!VillagerOverlay.Present(actor, person.Id, 0x001E0013), $"Aldeão em área diferente: {person.Name}");
        }

        byte[] field = new byte[OutdoorWatering.FieldSize];
        byte[] items = new byte[FarmOverlay.ItemSize * FarmOverlay.ItemCount];
        byte[] growth = new byte[FarmOverlay.GrowthSize * FarmOverlay.GrowthCount];
        const int seed = 0x24; // O pepino rebrota e amadurece no estágio 3. O nabo amadurece no estágio 2.
        items[seed * FarmOverlay.ItemSize] = 0x40;
        growth[2] = 3;
        // Coordenadas assimétricas tornam visível uma eventual inversão de linha e coluna na leitura do
        // campo.
        const int first = 2 * FarmOverlay.Columns + 31, second = 17 * FarmOverlay.Columns + 4;
        Seed(first, seed, 0x16A, 2);
        Seed(second, seed, 0x16A, 3);
        Seed(900, 60, 0x16A, 3);
        var initial = FarmOverlay.Decode(field, items, growth, false);
        Require(initial.ToWater == 1 && initial.ToHarvest == 1 &&
            initial.Tiles[first].HasFlag(FarmTile.Dry) && initial.Tiles[second] == FarmTile.Ready &&
            initial.Tiles[900] == FarmTile.Empty, "Coordenadas assimétricas, rega, colheita e objeto");
        // A mesma grade simula o instante depois da rega e da colheita de uma cultura que volta a crescer.
        Seed(first, seed, 0x16B, 2);
        Seed(second, seed, 0x16A, 1);
        var regrowth = FarmOverlay.Decode(field, items, growth, false);
        Require(regrowth.ToWater == 1 && regrowth.ToHarvest == 0 && regrowth.Tiles[first].HasFlag(FarmTile.Watered) &&
            regrowth.Tiles[second].HasFlag(FarmTile.Growing), "Rega e novo estágio após colheita");
        Require(FarmOverlay.Decode(field, items, growth, true).ToWater == 0, "Rega externa no inverno");
        items[seed * FarmOverlay.ItemSize + 3] = 255;
        Require(FarmOverlay.Decode(field, items, growth, false).ToHarvest == 0, "Índice de crescimento inválido");
        Console.WriteLine("Overlay: busca, rotinas, presença, rega, colheita e orientação lógica verificadas.");

        // Monte uma célula diretamente no formato de origem, sem reutilizar o decodificador sob teste.
        void Seed(int index, ushort id, ushort ground, byte stage)
        {
            var tile = field.AsSpan(index * OutdoorWatering.TileSize, OutdoorWatering.TileSize);
            BinaryPrimitives.WriteUInt16LittleEndian(tile, id);
            BinaryPrimitives.WriteUInt16LittleEndian(tile[2..], ground);
            tile[4] = stage;
        }
    }

    /// <summary>Propaga o cenário que falhou, incluindo o nome do aldeão nos testes parametrizados.</summary>
    private static void Require(bool condition, string context)
    {
        if (!condition)
            throw new InvalidOperationException(context);
    }
}
