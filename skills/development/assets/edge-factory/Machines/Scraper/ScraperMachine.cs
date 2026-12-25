using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.Scraper;

/// <summary>描述离线装配的刮板机实例。</summary>
/// <param name="config">已核对设备绑定的实例配置。</param>
public sealed class ScraperMachine(EdgeConfig config) : IMachine
{
    /// <inheritdoc/>
    public string Describe() => $"{config.DeviceId} 刮板机 ({config.Protocol})";
}
