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
        using var writer = new BinaryWriter(stream);
        foreach (var entry in Entries)
        {
            if (entry.Expected.Length == 0 || entry.Address < 0 ||
                entry.Address > PortProfile.RamSize - entry.Expected.Length ||
                entry.Replacement is { } value && value.Length != entry.Expected.Length)
                throw new InvalidDataException("Campo inválido no comando ao vivo.");
            writer.Write((uint)entry.Address);
            writer.Write((uint)entry.Expected.Length);
            writer.Write(entry.Replacement is not null ? 1u : 0u);
            writer.Write(entry.Expected);
            if (entry.Replacement is { } replacement)
                writer.Write(replacement);
        }
        return stream.ToArray();
    }
}
