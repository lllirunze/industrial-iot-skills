using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.ShipLoader;

public sealed class ShipLoaderMachine(EdgeConfig config) : IMachine
{
    public string Describe() => $"{config.DeviceId} 装船机 ({config.Protocol})";
}
