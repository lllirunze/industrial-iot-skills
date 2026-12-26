using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using Edge.Communication.Tcp.Service;
using Edge.Config;
using Edge.Machines.Scraper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Edge.Tests.Machines.Scraper;

/// <summary>Simulates disconnect recovery and host cancellation through in-memory streams.</summary>
public sealed class ScraperReconnectTests
{
    private readonly TcpConfig _config = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json")
        .Build().GetRequiredSection("Tcp").Get<TcpConfig>()!;
    private readonly TestLog _log = new();

    /// <summary>
    /// Verifies that a partial frame is discarded after a disconnect and chain-speed validity
    /// returns only after the new session receives a complete frame.
    /// </summary>
    /// <returns>A task that completes the disconnect replay, reconnect, and new-observation assertions.</returns>
    [Fact]
    public async Task Collection_DiscardsPartialFrameAndWaitsForFreshSpeed()
    {
        var machine = new ScraperMachine("D01");
        var service = new TcpConnectionService(_config, _log);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        // After reading one frame, the old connection receives only the first byte of the next frame
        // before disconnecting.
        using (var old = new MemoryStream([0x00, 0x50, 0xFF]))
        {
            await Collect(old);
            Assert.Equal(0.8m, machine.GetSnapshot().ChainSpeedMps);
            await Assert.ThrowsAsync<EndOfStreamException>(() => Collect(old));
        }
        machine.MarkDisconnected();

        int attempts = 0;
        var elapsed = Stopwatch.StartNew();
        Task<Stream> Connect(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (++attempts <= 2)
            {
                throw new SocketException((int)SocketError.ConnectionRefused);
            }
            return Task.FromResult<Stream>(new MemoryStream([0x00, 0x64]));
        }

        await using var next = await service.Reconnect(Connect, stop.Token);
        Assert.Equal(3, attempts);
        Assert.True(elapsed.Elapsed >= TimeSpan.FromSeconds(2 * _config.ReconnectIntervalSeconds - 0.1));
        Assert.Contains(_log.Messages, msg => msg.StartsWith("Waiting to recover"));
        Assert.Single(_log.Messages, msg => msg.StartsWith("TCP connection restored"));
        Assert.False(machine.GetSnapshot().HasValidSpeed);
        Assert.Equal(0.8m, machine.GetSnapshot().ChainSpeedMps);

        await Collect(next);
        Assert.True(machine.GetSnapshot().HasValidSpeed);
        Assert.Equal(1m, machine.GetSnapshot().ChainSpeedMps);
        Assert.Equal(2L, machine.GetSnapshot().Version);

        async Task Collect(Stream session)
        {
            var frame = new byte[2];
            await session.ReadExactlyAsync(frame, stop.Token);
            machine.Observe("D01", frame);
        }
    }

    /// <summary>Verifies that host shutdown stops retries and does not log connection recovery.</summary>
    /// <returns>A task that completes the cancellation, waiting, and retry-count assertions.</returns>
    [Fact]
    public async Task Shutdown_CancelsRetryDelay()
    {
        using var stop = new CancellationTokenSource();
        var service = new TcpConnectionService(_config, _log);
        int attempts = 0;
        var recovery = service.Reconnect(_ =>
        {
            attempts++;
            throw new SocketException((int)SocketError.ConnectionRefused);
        }, stop.Token);

        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => recovery);
        Assert.Equal(1, attempts);
        Assert.DoesNotContain(_log.Messages, msg => msg.StartsWith("TCP connection restored"));
    }

    /// <summary>Collects reconnect logs for offline assertions.</summary>
    private sealed class TestLog : ILogger<TcpConnectionService>
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        /// <summary>Test logging keeps no scopes and returns null.</summary>
        /// <typeparam name="TState">Type of the scope state.</typeparam>
        /// <param name="state">Scope state supplied by the caller.</param>
        /// <returns>Always null.</returns>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        /// <summary>Accepts test log entries at every level.</summary>
        /// <param name="level">Log level to check.</param>
        /// <returns>True for every level.</returns>
        public bool IsEnabled(LogLevel level) => true;
        /// <summary>Enqueues the formatted message in arrival order for test assertions.</summary>
        /// <typeparam name="TState">Type of the log state.</typeparam>
        /// <param name="level">Level of this log entry.</param>
        /// <param name="id">Event ID of this log entry.</param>
        /// <param name="state">Log state to format.</param>
        /// <param name="error">Associated exception, or null when there is none.</param>
        /// <param name="formatter">Delegate that converts the state and exception into assertion text.</param>
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error,
            Func<TState, Exception?, string> formatter) => Messages.Enqueue(formatter(state, error));
    }
}
