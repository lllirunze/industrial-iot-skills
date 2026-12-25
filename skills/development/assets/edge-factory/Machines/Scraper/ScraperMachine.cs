using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.Scraper;

public sealed class ScraperMachine(EdgeConfig config) : IMachine
{
    public string Describe() => $"{config.DeviceId} 刮板机 ({config.Protocol})";
}
