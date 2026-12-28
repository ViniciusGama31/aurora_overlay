using System.IO;

namespace Refarmed.Tools.Cheats;

/// <summary>Comparação de um trecho da RAM. Uma substituição nula impõe apenas a condição de leitura.</summary>
internal sealed record LiveEntry(int Address, byte[] Expected, byte[]? Replacement = null);

/// <summary>
/// Conjunto de condições e alterações vinculado ao estado, à área e ao módulo observados durante a
/// preparação.
/// </summary>
internal sealed record LiveBatch(uint Serial, uint Area, uint Overlay, IReadOnlyList<LiveEntry> Entries)
{
    /// <summary>
    /// Serializa as entradas no formato do executor nativo após validar os limites e o tamanho de cada
    /// substituição.
    /// </summary>
    internal byte[] Encode()
    {
        using var stream = new MemoryStream();
        // O leitor nativo percorre as entradas em sequência. O cabeçalho usa três inteiros de
        // 32 bits em ordem little-endian, sem alinhamento entre os blocos de tamanho variável.
        using var writer = new BinaryWriter(stream);
        foreach (var entry in Entries)
        {
            if (entry.Expected.Length == 0 || entry.Address < 0 ||
                entry.Address > PortProfile.RamSize - entry.Expected.Length ||
                entry.Replacement is { } value && value.Length != entry.Expected.Length)
                throw new InvalidDataException("Campo inválido no comando ao vivo.");
            writer.Write((uint)entry.Address);
            // O tamanho descreve um único bloco. A presença da substituição indica se o leitor
            // deve consumir um segundo bloco de mesmo tamanho.
            writer.Write((uint)entry.Expected.Length);
            writer.Write(entry.Replacement is not null ? 1u : 0u);
            writer.Write(entry.Expected);
            if (entry.Replacement is { } replacement)
                writer.Write(replacement);
        }
        return stream.ToArray();
    }
}
