using System.Buffers.Binary;

namespace Edge.Machines.Scraper.Protocol;

/// <summary>Decodes chain speed using the teaching protocol for a scraper.</summary>
public static class ScraperV1
{
    /// <summary>Converts an unsigned big-endian count to chain speed.</summary>
    /// <param name="payload">Two bytes; each count represents 0.01 meters per second.</param>
    /// <returns>Chain speed in meters per second. Returns null for an invalid length; zero is valid.</returns>
    public static decimal? DecodeSpeed(ReadOnlySpan<byte> payload) =>
        payload.Length == 2
            ? BinaryPrimitives.ReadUInt16BigEndian(payload) / 100m
            : null;
}
