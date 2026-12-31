using System.Runtime.InteropServices;

namespace Edge.Machines.Scraper.Protocol;

/// <summary>Body only; the stream header and XOR are not machine fields.</summary>
[StructLayout(LayoutKind.Explicit, Size = 4)]
public struct ReceivePacket
{
    /// <summary>Bytes 0–1: chain speed at 0.01 m/s per count; FFFF means unavailable.</summary>
    [FieldOffset(0)] public ushort SpeedRaw;

    /// <summary>Byte 2: running and fault flags.</summary>
    [FieldOffset(2)] public byte Status;

    /// <summary>Byte 3: reserved.</summary>
    [FieldOffset(3)] public byte Reserve3;
}
