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

public sealed class ScraperReconnectTests
{
    private readonly TcpConfig _config = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json")
        .Build().GetRequiredSection("Tcp").Get<TcpConfig>()!;
    private readonly TestLog _log = new();

    [Fact]
    public async Task Collection_DiscardsPartialFrameAndWaitsForFreshSpeed()
    {
        var machine = new ScraperMachine("D01");
        var service = new TcpConnectionService(_config, _log);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        // 旧连接读完一帧后，只收到下一帧的第一个字节就断开。
        using (var old = new MemoryStream([0x00, 0x50, 0xFF]))
        {
            await CollectAsync(old);
            Assert.Equal(0.8m, machine.GetSnapshot().ChainSpeedMps);
            await Assert.ThrowsAsync<EndOfStreamException>(() => CollectAsync(old));
        }
        machine.MarkDisconnected();

        int attempts = 0;
        var elapsed = Stopwatch.StartNew();
        Task<Stream> ConnectAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (++attempts <= 2)
                throw new SocketException((int)SocketError.ConnectionRefused);
            return Task.FromResult<Stream>(new MemoryStream([0x00, 0x64]));
        }

        await using var next = await service.ReconnectAsync(ConnectAsync, stop.Token);
        Assert.Equal(3, attempts);
        Assert.True(elapsed.Elapsed >= TimeSpan.FromSeconds(2 * _config.ReconnectIntervalSeconds - 0.1));
        Assert.Contains(_log.Messages, msg => msg.StartsWith("等待恢复"));
        Assert.Single(_log.Messages.Where(msg => msg.StartsWith("TCP 连接已恢复")));
        Assert.False(machine.GetSnapshot().HasValidSpeed);
        Assert.Equal(0.8m, machine.GetSnapshot().ChainSpeedMps);

        await CollectAsync(next);
        Assert.True(machine.GetSnapshot().HasValidSpeed);
        Assert.Equal(1m, machine.GetSnapshot().ChainSpeedMps);
        Assert.Equal(2L, machine.GetSnapshot().Version);

        async Task CollectAsync(Stream session)
        {
            var frame = new byte[2];
            await session.ReadExactlyAsync(frame, stop.Token);
            machine.Observe("D01", frame);
        }
    }

    [Fact]
    public async Task Shutdown_CancelsRetryDelay()
    {
        using var stop = new CancellationTokenSource();
        var service = new TcpConnectionService(_config, _log);
        int attempts = 0;
        var recovery = service.ReconnectAsync(_ =>
        {
            attempts++;
            throw new SocketException((int)SocketError.ConnectionRefused);
        }, stop.Token);

        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => recovery);
        Assert.Equal(1, attempts);
        Assert.DoesNotContain(_log.Messages, msg => msg.StartsWith("TCP 连接已恢复"));
    }

    private sealed class TestLog : ILogger<TcpConnectionService>
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error,
            Func<TState, Exception?, string> formatter) => Messages.Enqueue(formatter(state, error));
    }
}
