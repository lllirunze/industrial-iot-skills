using System.Runtime.InteropServices;
using Edge.Communication.Tcp.Utils;
using Edge.Machines.Scraper.Model;

namespace Edge.Machines.Scraper.Protocol;

/// <summary>Decodes only the checked body of a fictional scraper report.</summary>
public static class ReceiveParser
{
    /// <summary>Applies fixed-body compatibility without inventing values for missing bytes.</summary>
    /// <param name="deviceId">Device from the validated session binding.</param>
    /// <param name="body">Complete transmitted body, excluding header and check.</param>
    /// <param name="littleEndian">Byte order selected at startup; big-endian by default.</param>
    /// <returns>Unscaled status flags and chain speed in meters per second.</returns>
    public static ScraperObservation Parse(string deviceId, ReadOnlySpan<byte> body, bool littleEndian = false)
    {
        var layout = new byte[Marshal.SizeOf<ReceivePacket>()];
        body[..Math.Min(body.Length, layout.Length)].CopyTo(layout);
        var packet = MemoryMarshal.Read<ReceivePacket>(layout);
        ushort speed = ByteConverter.ConvertOrder(packet.SpeedRaw, littleEndian);

        // Padding aligns the layout only. A missing status must not look like a cleared fault.
        return new ScraperObservation
        {
            DeviceId = deviceId,
            ChainSpeedMps = body.Length >= 2 && speed != ushort.MaxValue ? speed / 100m : null,
            Running = body.Length >= 3 ? BitHelper.IsSet(packet.Status, (byte)ScraperStatus.Running) : null,
            Fault = body.Length >= 3 ? BitHelper.IsSet(packet.Status, (byte)ScraperStatus.Fault) : null
        };
    }
}
