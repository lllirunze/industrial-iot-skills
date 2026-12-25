namespace Edge.Config;

public sealed class TcpConfig
{
    public int ReconnectIntervalSeconds { get; init; }
    public int WaitingLogIntervalSeconds { get; init; }
    public int ConnectTimeoutSeconds { get; init; }

    public void Validate()
    {
        // 限制在 .NET 计时器可表示的整秒范围内。
        foreach (int seconds in new[] { ReconnectIntervalSeconds, WaitingLogIntervalSeconds, ConnectTimeoutSeconds })
            if (seconds is < 1 or > 4_294_967)
                throw new InvalidOperationException("请检查 Tcp 配置，计时参数必须为 1 到 4294967 秒。");
    }
}
