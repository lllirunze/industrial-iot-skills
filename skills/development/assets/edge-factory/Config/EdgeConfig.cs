namespace Edge.Config;

public sealed record EdgeConfig(string EdgeId, string DeviceId, string MachineType,
    string Protocol, string Driver);
