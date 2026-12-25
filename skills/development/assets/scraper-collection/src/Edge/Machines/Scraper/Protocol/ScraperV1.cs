using System.Buffers.Binary;

namespace Edge.Machines.Scraper.Protocol;

public static class ScraperV1
{
    // 教学载荷仅含两个字节。缺测不能解释为链速为零。
    public static decimal? DecodeSpeed(ReadOnlySpan<byte> payload) =>
        payload.Length == 2
            ? BinaryPrimitives.ReadUInt16BigEndian(payload) / 100m
            : null;
}
