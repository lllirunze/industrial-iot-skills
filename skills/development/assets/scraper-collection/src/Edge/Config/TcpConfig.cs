namespace Edge.Config;

/// <summary>定义主动 TCP 重连、等待日志和单次连接的计时参数，单位为秒。</summary>
public sealed class TcpConfig
{
    public int ReconnectIntervalSeconds { get; init; }
    public int WaitingLogIntervalSeconds { get; init; }
    public int ConnectTimeoutSeconds { get; init; }

    /// <summary>检查计时参数是否在计时器支持的正整秒范围内。</summary>
    /// <exception cref="InvalidOperationException">至少一项计时参数超出允许范围。</exception>
    public void Validate()
    {
        // 限制在 .NET 计时器可表示的整秒范围内。
        foreach (int seconds in new[] { ReconnectIntervalSeconds, WaitingLogIntervalSeconds, ConnectTimeoutSeconds })
        {
            if (seconds is < 1 or > 4_294_967)
            {
                throw new InvalidOperationException("请检查 Tcp 配置，计时参数必须为 1 到 4294967 秒。");
            }
        }
    }
}
