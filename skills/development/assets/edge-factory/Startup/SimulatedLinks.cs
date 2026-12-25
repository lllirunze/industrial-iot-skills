namespace Edge.Startup;

/// <summary>模拟 TCP 和 MQTT 的就绪状态，不建立网络连接。</summary>
/// <param name="TcpReady">是否允许模拟采集。</param>
/// <param name="MqttReady">是否允许模拟上报。</param>
public sealed record SimulatedLinks(bool TcpReady, bool MqttReady);
