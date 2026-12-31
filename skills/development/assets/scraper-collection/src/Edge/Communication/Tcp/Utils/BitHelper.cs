namespace Edge.Communication.Tcp.Utils;

/// <summary>Operates on masks supplied by the machine protocol.</summary>
public static class BitHelper
{
    /// <summary>Tests selected bits without changing the original byte.</summary>
    /// <param name="value">Source byte.</param>
    /// <param name="mask">Bits to inspect.</param>
    /// <returns>True if any selected bit is set.</returns>
    public static bool IsSet(byte value, byte mask) => (value & mask) != 0;

    /// <summary>Sets or clears selected bits and preserves unrelated bits.</summary>
    /// <param name="value">Original byte.</param>
    /// <param name="mask">Bits to update.</param>
    /// <param name="enabled">True to set; false to clear.</param>
    /// <returns>Updated byte.</returns>
    public static byte Set(byte value, byte mask, bool enabled) =>
        (byte)(enabled ? value | mask : value & ~mask);
}
