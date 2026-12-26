using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.Scraper;

/// <summary>Describes the scraper instance assembled offline.</summary>
/// <param name="config">Instance configuration whose device binding has been validated.</param>
public sealed class ScraperMachine(EdgeConfig config) : IMachine
{
    /// <inheritdoc/>
    public string Describe() => $"{config.DeviceId} scraper ({config.Protocol})";
}
