using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.Discharger;

public sealed class DischargerMachine(EdgeConfig config) : IMachine
{
    public string Describe() => $"{config.DeviceId} 抛料机 ({config.Protocol})";
}
