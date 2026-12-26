using System.Diagnostics;
using System.Net.Sockets;

using Microsoft.Extensions.Logging;

using Edge.Config;

namespace Edge.Communication.Tcp.Service;

/// <summary>Manages disconnect retries and waiting logs for a single connection.</summary>
public sealed class TcpConnectionService
{
    private readonly TcpConfig _config;
    private readonly ILogger<TcpConnectionService> _logger;

    /// <summary>Validates timer settings and initializes the reconnect service.</summary>
    /// <param name="config">Settings for connection timeout, retries, and the waiting log interval.</param>
    /// <param name="logger">Logger for connection loss, waiting progress, and recovery results.</param>
    /// <exception cref="InvalidOperationException">A timer setting is outside the allowed range.</exception>
    public TcpConnectionService(TcpConfig config, ILogger<TcpConnectionService> logger)
    {
        config.Validate();
        _config = config;
        _logger = logger;
    }

    /// <summary>
    /// Called by the single receive loop after an old session ends to keep retrying recoverable
    /// connection failures.
    /// </summary>
    /// <param name="connectVerified">
    /// Connect delegate that honors cancellation, disposes failed connections, and verifies session identity.
    /// </param>
    /// <param name="stopping">Cancels retries and waiting when the host shuts down.</param>
    /// <returns>A new session stream that the caller is responsible for disposing.</returns>
    /// <exception cref="SocketException">The connect delegate threw a socket error outside the retry set.</exception>
    /// <exception cref="OperationCanceledException">The host requested shutdown.</exception>
    public async Task<Stream> Reconnect(
        Func<CancellationToken, Task<Stream>> connectVerified,
        CancellationToken stopping)
    {
        stopping.ThrowIfCancellationRequested();
        _logger.LogWarning("TCP connection lost; waiting to recover");
        (Stream session, int attempts) = await WaitForSession(connectVerified, stopping);
        if (stopping.IsCancellationRequested)
        {
            await session.DisposeAsync();
            stopping.ThrowIfCancellationRequested();
        }

        _logger.LogInformation("TCP connection restored after {Attempts} attempts", attempts);
        return session;
    }

    private async Task<(Stream Session, int Attempts)> WaitForSession(
        Func<CancellationToken, Task<Stream>> connectVerified,
        CancellationToken stopping)
    {
        stopping.ThrowIfCancellationRequested();
        Stopwatch elapsed = Stopwatch.StartNew();
        int attempts = 0;
        string reason = "connection lost";

        // Even when one connection attempt takes a long time, the waiting log keeps its own cadence.
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_config.WaitingLogIntervalSeconds));
        async Task Report()
        {
            while (await timer.WaitForNextTickAsync())
            {
                _logger.LogInformation(
                    "Waiting to recover: {Seconds} seconds elapsed, {Attempts} attempts, latest reason {Reason}",
                    (long)elapsed.Elapsed.TotalSeconds, Volatile.Read(ref attempts), Volatile.Read(ref reason));
            }
        }

        Task reporting = Report();
        try
        {
            while (true)
            {
                stopping.ThrowIfCancellationRequested();
                Interlocked.Increment(ref attempts);
                (Stream? session, string failure) = await TryConnect(connectVerified, stopping);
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

    private async Task<(Stream? Session, string Failure)> TryConnect(
        Func<CancellationToken, Task<Stream>> connectVerified,
        CancellationToken stopping)
    {
        using CancellationTokenSource attempt = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        attempt.CancelAfter(TimeSpan.FromSeconds(_config.ConnectTimeoutSeconds));
        try
        {
            return (await connectVerified(attempt.Token), string.Empty);
        }
        catch (OperationCanceledException) when (!stopping.IsCancellationRequested && attempt.IsCancellationRequested)
        {
            return (null, "connection timeout");
        }
        catch (SocketException exception) when (exception.SocketErrorCode is SocketError.ConnectionRefused
            or SocketError.TimedOut or SocketError.ConnectionReset or SocketError.NetworkDown
            or SocketError.NetworkUnreachable or SocketError.HostUnreachable)
        {
            return (null, exception.SocketErrorCode.ToString());
        }
    }
}
