namespace Edge.Machines.Scraper.Model;

public sealed record ScraperState(string DeviceId, decimal? ChainSpeedMps, long Version)
{
    public bool IsStale { get; init; }
    public bool HasValidSpeed => !IsStale && ChainSpeedMps.HasValue;
}
