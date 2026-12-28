namespace Refarmed.Tools;

/// <summary>Alteração proposta no espaço de endereços do jogo, ainda sem efeito na partida ou no
/// arquivo.</summary>
public sealed record GameWrite(int Address, byte[] Bytes);

/// <summary>Centraliza as restrições compartilhadas entre o editor de cartões e o painel ao vivo.</summary>
public static class GameFields
{
    /// <summary>Verifica capacidade da mochila, espécie ocupante e demais pré-requisitos na leitura
    /// recebida.</summary>
    public static bool Available(Field field, Func<int, int, uint> read)
    {
        // O código gravado da mochila é um expoente deslocado. A mão (índice zero) independe da
        // capacidade.
        if (field.Slot > 0 && field.Slot > 1 << (1 + (int)Math.Min(read(Catalog.Bag, 2), 2)))
            return false;
        if (field.Rule != LiveRule.None)
            return LiveCheats.Available(field, read);
        if (field.Animal == 0)
            return true;
        // Cada família de registros tem seu próprio intervalo de espécies. Posições vagas não aceitam
        // edição.
        uint kind = read(field.Animal, 2);
        return field.Animal switch
        {
            < 0x749F4 => kind is >= 263 and <= 265,
            < 0x759E4 => kind is >= 352 and <= 357,
            _ => kind is 0x106 or 0x107 or 0x108 or 0x109 or 0x10A
        };
    }

    /// <summary>Converte uma escolha em um conjunto de alterações coerentes para o chamador aplicar em
    /// conjunto.</summary>
    public static IReadOnlyList<GameWrite> Prepare(Field field, uint value, Func<int, int, uint> read)
    {
        if (!Available(field, read))
            throw new InvalidDataException(field.Rule == LiveRule.None
                ? "O espaço da mochila ou o animal ainda não está disponível."
                : "O cheat exige um item, local ou estado específico da partida.");
        if (field.Rule != LiveRule.None)
            return LiveCheats.Prepare(field, value, read);
        byte[] encoded = field.Encode(value);
        // Os bits exteriores à máscara pertencem a outros atributos no mesmo registro.
        if (field.Mask != uint.MaxValue)
        {
            uint stored = (read(field.Address, field.Width) & ~field.Mask) | (value & field.Mask);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(encoded, checked((ushort)stored));
        }
        var result = new List<GameWrite> { new(field.Address, encoded) };
        // Uma troca de item precisa reiniciar os dados auxiliares do espaço. Selecionar o mesmo item preserva
        // sua carga.
        if (field.Category == "Inventário" && value != read(field.Address, 2))
            result[0] = new(field.Address, [encoded[0], encoded[1], 0, 0, value == 0 ? (byte)0 : (byte)1, 0]);
        if (field.Address == Catalog.Stamina && value > read(Catalog.StaminaMax, 2))
            throw new InvalidDataException("A stamina atual deve ficar dentro da stamina máxima.");
        // Ao reduzir o teto, ajuste a energia atual no mesmo conjunto de alterações.
        if (field.Address == Catalog.StaminaMax && read(Catalog.Stamina, 2) > value)
            result.Add(new(Catalog.Stamina, encoded.ToArray()));
        if (field.Address == Catalog.Bag && value < read(Catalog.Bag, 2))
        {
            // A redução verifica os dois tipos de espaço, pois um item ou uma ferramenta pode ficar
            // inacessível.
            int capacity = 1 << (1 + (int)value);
            if (Catalog.Fields.Any(item => item.Slot > capacity && read(item.Address, 2) != 0))
                throw new InvalidDataException("Esvazie primeiro os espaços que ficarão fora da mochila.");
        }
        return result;
    }
}
