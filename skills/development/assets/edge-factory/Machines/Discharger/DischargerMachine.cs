using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.Discharger;

/// <summary>描述离线装配的抛料机实例。</summary>
/// <param name="config">已核对设备绑定的实例配置。</param>
public sealed class DischargerMachine(EdgeConfig config) : IMachine
{
    /// <inheritdoc/>
    public string Describe() => $"{config.DeviceId} 抛料机 ({config.Protocol})";
}
