namespace Edge.Config;

/// <summary>Holds the device, machine type, protocol, and driver bindings declared by the offline instance.</summary>
/// <param name="EdgeId">Identifier of the edge instance.</param>
/// <param name="DeviceId">Identifier of the bound device.</param>
/// <param name="MachineType">Registry key used to select the machine type.</param>
/// <param name="Protocol">Version of the point-table protocol.</param>
/// <param name="Driver">Registry key of the communication driver.</param>
public sealed record EdgeConfig(string EdgeId, string DeviceId, string MachineType,
    string Protocol, string Driver);
