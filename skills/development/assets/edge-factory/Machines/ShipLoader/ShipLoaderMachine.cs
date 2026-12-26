using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.ShipLoader;

/// <summary>Describes the ship loader instance assembled offline.</summary>
/// <param name="config">Instance configuration whose device binding has been validated.</param>
public sealed class ShipLoaderMachine(EdgeConfig config) : IMachine
{
    /// <inheritdoc/>
    public string Describe() => $"{config.DeviceId} ship loader ({config.Protocol})";
}
