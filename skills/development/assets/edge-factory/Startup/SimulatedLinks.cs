namespace Edge.Startup;

// 仅模拟连接状态，不打开套接字，也不持有真实客户端。
public sealed record SimulatedLinks(bool TcpReady, bool MqttReady);
