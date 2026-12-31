using System.Buffers.Binary;

namespace Edge.Communication.Tcp.Utils;

/// <summary>Converts a native 16-bit word to the selected wire order or back.</summary>
public static class ByteConverter
{
    /// <summary>Swaps only when host and wire order differ.</summary>
    /// <param name="word">Unscaled native or wire-order word.</param>
    /// <param name="littleEndian">True for a little-endian point table.</param>
    /// <returns>The same bits in the opposite representation.</returns>
    public static ushort ConvertOrder(ushort word, bool littleEndian) =>
        littleEndian == BitConverter.IsLittleEndian ? word : BinaryPrimitives.ReverseEndianness(word);
}
