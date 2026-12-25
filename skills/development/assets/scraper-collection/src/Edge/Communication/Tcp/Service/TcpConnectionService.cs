using System.Diagnostics;
using System.Net.Sockets;
using Edge.Config;
using Microsoft.Extensions.Logging;

namespace Edge.Communication.Tcp.Service;

// 每个连接由一个接收循环调用。旧会话结束后再进入此方法。
public sealed class TcpConnectionService
{
    private readonly TcpConfig _config;
    private readonly ILogger<TcpConnectionService> _logger;

    public TcpConnectionService(TcpConfig config, ILogger<TcpConnectionService> logger)
    {
        config.Validate();
        _config = config;
        _logger = logger;
    }

    // 建连委托须响应取消、清理失败的连接，仅返回已校验身份的会话。
    public async Task<Stream> ReconnectAsync(
        Func<CancellationToken, Task<Stream>> connectVerifiedAsync,
        CancellationToken stopping)
    {
        stopping.ThrowIfCancellationRequested();
        _logger.LogWarning("TCP 连接中断，开始等待恢复");
        var elapsed = Stopwatch.StartNew();
        int attempts = 0;
        string reason = "连接中断";

        // 即使一次连接耗时很长，等待日志也按自己的周期输出。
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_config.WaitingLogIntervalSeconds));
        async Task ReportAsync()
        {
            while (await timer.WaitForNextTickAsync())
                _logger.LogInformation("等待恢复，已等待 {Seconds} 秒，已尝试 {Attempts} 次，最近原因 {Reason}",
                    (long)elapsed.Elapsed.TotalSeconds, Volatile.Read(ref attempts), Volatile.Read(ref reason));
        }

        var reporting = ReportAsync();
        Stream session;
        try
        {
            while (true)
            {
                stopping.ThrowIfCancellationRequested();
                using (var attempt = CancellationTokenSource.CreateLinkedTokenSource(stopping))
                {
                    attempt.CancelAfter(TimeSpan.FromSeconds(_config.ConnectTimeoutSeconds));
                    Interlocked.Increment(ref attempts);
                    try
                    {
                        session = await connectVerifiedAsync(attempt.Token);
                        break;
                    }
                    catch (OperationCanceledException) when (!stopping.IsCancellationRequested && attempt.IsCancellationRequested)
                    {
                        Volatile.Write(ref reason, "连接超时");
                    }
                    catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionRefused
                        or SocketError.TimedOut or SocketError.ConnectionReset or SocketError.NetworkDown
                        or SocketError.NetworkUnreachable or SocketError.HostUnreachable)
                    {
                        Volatile.Write(ref reason, ex.SocketErrorCode.ToString());
                    }
                }

                await Task.Delay(TimeSpan.FromSeconds(_config.ReconnectIntervalSeconds), stopping);
            }
        }
        finally
        {
            timer.Dispose();
            await reporting;
        }

        if (stopping.IsCancellationRequested)
        {
            await session.DisposeAsync();
            stopping.ThrowIfCancellationRequested();
        }
        _logger.LogInformation("TCP 连接已恢复，共尝试 {Attempts} 次", attempts);
        return session;
    }
}
