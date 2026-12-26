using Edge.Config;
using Edge.Machines.Interface;

namespace Edge.Machines.Discharger;

/// <summary>Describes the discharger instance assembled offline.</summary>
/// <param name="config">Instance configuration whose device binding has been validated.</param>
public sealed class DischargerMachine(EdgeConfig config) : IMachine
{
    /// <inheritdoc/>
    public string Describe() => $"{config.DeviceId} discharger ({config.Protocol})";
}
