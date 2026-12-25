using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.ShipLoader;

/// <summary>描述离线装配的装船机实例。</summary>
/// <param name="config">已核对设备绑定的实例配置。</param>
public sealed class ShipLoaderMachine(EdgeConfig config) : IMachine
{
    /// <inheritdoc/>
    public string Describe() => $"{config.DeviceId} 装船机 ({config.Protocol})";
}
