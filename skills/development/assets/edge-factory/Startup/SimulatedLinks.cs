namespace Edge.Startup;

/// <summary>Simulates TCP and MQTT readiness without opening network connections.</summary>
/// <param name="TcpReady">Whether simulated collection is allowed.</param>
/// <param name="MqttReady">Whether simulated reporting is allowed.</param>
public sealed record SimulatedLinks(bool TcpReady, bool MqttReady);
