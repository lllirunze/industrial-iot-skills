using System.Runtime.InteropServices;
using Edge.Communication.Tcp.Utils;

namespace Edge.Machines.Scraper.Protocol;

/// <summary>Builds only a simulated read request, without sending it.</summary>
public static class SendBuilder
{
    /// <summary>Encodes an independent snapshot using the outgoing point table.</summary>
    /// <param name="windowMs">Sample window in milliseconds.</param>
    /// <param name="littleEndian">True when the point table specifies little-endian words.</param>
    /// <returns>Request body without a TCP envelope.</returns>
    public static byte[] BuildReadRequest(ushort windowMs, bool littleEndian = false)
    {
        var packet = new SendPacket
        {
            Operation = 0x03,
            Window = ByteConverter.ConvertOrder(windowMs, littleEndian)
        };
        var body = new byte[Marshal.SizeOf<SendPacket>()];
        MemoryMarshal.Write(body, in packet);
        return body;
    }
}
