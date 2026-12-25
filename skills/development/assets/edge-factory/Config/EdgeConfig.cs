namespace Edge.Config;

/// <summary>保存离线实例声明的设备、机型、协议和驱动绑定。</summary>
/// <param name="EdgeId">边缘实例编号。</param>
/// <param name="DeviceId">绑定的设备编号。</param>
/// <param name="MachineType">用于选择机型的注册键。</param>
/// <param name="Protocol">点表协议版本。</param>
/// <param name="Driver">通信驱动注册键。</param>
public sealed record EdgeConfig(string EdgeId, string DeviceId, string MachineType,
    string Protocol, string Driver);
