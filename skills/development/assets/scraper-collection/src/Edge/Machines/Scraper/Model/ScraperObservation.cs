namespace Edge.Machines.Scraper.Model;

/// <summary>One decoded sample; absent fields remain unknown rather than padded readings.</summary>
public sealed class ScraperObservation
{
    public required string DeviceId { get; set; }
    public decimal? ChainSpeedMps { get; set; }
    public bool? Running { get; set; }
    public bool? Fault { get; set; }
}
