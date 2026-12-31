using System.Runtime.InteropServices;

namespace Edge.Machines.Scraper.Protocol;

/// <summary>Fictional read-only request body, independent of the observation layout.</summary>
[StructLayout(LayoutKind.Explicit, Size = 3)]
public struct SendPacket
{
    /// <summary>Byte 0: operation 03 requests a reading.</summary>
    [FieldOffset(0)] public byte Operation;

    /// <summary>Bytes 1–2: requested sample window in milliseconds.</summary>
    [FieldOffset(1)] public ushort Window;
}
