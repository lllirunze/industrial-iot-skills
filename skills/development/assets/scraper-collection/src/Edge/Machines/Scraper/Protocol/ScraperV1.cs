using System.Buffers.Binary;

namespace Edge.Machines.Scraper.Protocol;

/// <summary>按刮板机教学协议解码链速。</summary>
public static class ScraperV1
{
    /// <summary>将大端无符号计数换算为链速。</summary>
    /// <param name="payload">两个字节，每计数代表 0.01 米/秒。</param>
    /// <returns>以米/秒为单位的链速。长度异常时返回 null，零值有效。</returns>
    public static decimal? DecodeSpeed(ReadOnlySpan<byte> payload) =>
        payload.Length == 2
            ? BinaryPrimitives.ReadUInt16BigEndian(payload) / 100m
            : null;
}
