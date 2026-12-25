using System.Diagnostics;
using System.Net.Sockets;

using Microsoft.Extensions.Logging;

using Edge.Config;

namespace Edge.Communication.Tcp.Service;

/// <summary>为单个连接管理断线重试和等待日志。</summary>
public sealed class TcpConnectionService
{
    private readonly TcpConfig _config;
    private readonly ILogger<TcpConnectionService> _logger;

    /// <summary>校验计时配置并初始化重连服务。</summary>
    /// <param name="config">连接超时、重试和日志间隔配置。</param>
    /// <param name="logger">记录连接中断、等待进度和恢复结果的日志组件。</param>
    /// <exception cref="InvalidOperationException">计时配置不在允许范围内。</exception>
    public TcpConnectionService(TcpConfig config, ILogger<TcpConnectionService> logger)
    {
        config.Validate();
        _config = config;
        _logger = logger;
    }

    /// <summary>旧会话结束后，由唯一接收循环调用，持续重试可恢复的连接故障。</summary>
    /// <param name="connectVerifiedAsync">响应取消、清理失败连接并校验会话身份的建连委托。</param>
    /// <param name="stopping">宿主关闭时取消重试和等待。</param>
    /// <returns>由调用方负责释放的新会话流。</returns>
    /// <exception cref="SocketException">建连委托抛出重试范围以外的套接字错误。</exception>
    /// <exception cref="OperationCanceledException">宿主请求停止。</exception>
    public async Task<Stream> ReconnectAsync(
        Func<CancellationToken, Task<Stream>> connectVerifiedAsync,
        CancellationToken stopping)
    {
        stopping.ThrowIfCancellationRequested();
        _logger.LogWarning("TCP 连接中断，开始等待恢复");
        (Stream session, int attempts) = await WaitForSessionAsync(connectVerifiedAsync, stopping);
        if (stopping.IsCancellationRequested)
        {
            await session.DisposeAsync();
            stopping.ThrowIfCancellationRequested();
        }

        _logger.LogInformation("TCP 连接已恢复，共尝试 {Attempts} 次", attempts);
        return session;
    }

    private async Task<(Stream Session, int Attempts)> WaitForSessionAsync(
        Func<CancellationToken, Task<Stream>> connectVerifiedAsync,
        CancellationToken stopping)
    {
        stopping.ThrowIfCancellationRequested();
        Stopwatch elapsed = Stopwatch.StartNew();
        int attempts = 0;
        string reason = "连接中断";

        // 即使一次连接耗时很长，等待日志也按自己的周期输出。
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_config.WaitingLogIntervalSeconds));
        async Task ReportAsync()
        {
            while (await timer.WaitForNextTickAsync())
            {
                _logger.LogInformation("等待恢复，已等待 {Seconds} 秒，已尝试 {Attempts} 次，最近原因 {Reason}",
                    (long)elapsed.Elapsed.TotalSeconds, Volatile.Read(ref attempts), Volatile.Read(ref reason));
            }
        }

        Task reporting = ReportAsync();
        try
        {
            while (true)
            {
                stopping.ThrowIfCancellationRequested();
                Interlocked.Increment(ref attempts);
                (Stream? session, string failure) = await TryConnectAsync(connectVerifiedAsync, stopping);
                if (session is not null)
                {
                    return (session, attempts);
                }

                Volatile.Write(ref reason, failure);
                await Task.Delay(TimeSpan.FromSeconds(_config.ReconnectIntervalSeconds), stopping);
            }
        }
        finally
        {
            timer.Dispose();
            await reporting;
        }
    }

    private async Task<(Stream? Session, string Failure)> TryConnectAsync(
        Func<CancellationToken, Task<Stream>> connectVerifiedAsync,
        CancellationToken stopping)
    {
        using CancellationTokenSource attempt = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        attempt.CancelAfter(TimeSpan.FromSeconds(_config.ConnectTimeoutSeconds));
        try
        {
            return (await connectVerifiedAsync(attempt.Token), string.Empty);
        }
        catch (OperationCanceledException) when (!stopping.IsCancellationRequested && attempt.IsCancellationRequested)
        {
            return (null, "连接超时");
        }
        catch (SocketException exception) when (exception.SocketErrorCode is SocketError.ConnectionRefused
            or SocketError.TimedOut or SocketError.ConnectionReset or SocketError.NetworkDown
            or SocketError.NetworkUnreachable or SocketError.HostUnreachable)
        {
            return (null, exception.SocketErrorCode.ToString());
        }
    }
}
