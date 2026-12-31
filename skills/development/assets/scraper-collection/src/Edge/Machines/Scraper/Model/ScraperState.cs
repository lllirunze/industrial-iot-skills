namespace Edge.Machines.Scraper.Model;

/// <summary>Stores the value, sample version, and validity of one scraper chain-speed observation.</summary>
/// <param name="DeviceId">Device ID that owns the observation.</param>
/// <param name="ChainSpeedMps">Chain speed in meters per second; null when the measurement is missing.</param>
/// <param name="Version">Sample version for this machine, initially zero.</param>
public sealed record ScraperState(string DeviceId, decimal? ChainSpeedMps, long Version)
{
    public bool IsStale { get; init; }
    public bool? Running { get; init; }
    public bool? Fault { get; init; }
    public bool HasValidSpeed => !IsStale && ChainSpeedMps.HasValue;
}
