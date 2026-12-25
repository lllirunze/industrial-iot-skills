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

/// <summary>通过内存流模拟断线恢复和宿主取消。</summary>
public sealed class ScraperReconnectTests
{
    private readonly TcpConfig _config = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json")
        .Build().GetRequiredSection("Tcp").Get<TcpConfig>()!;
    private readonly TestLog _log = new();

    /// <summary>验证断线后丢弃残帧，直到新会话收到完整报文才恢复链速有效性。</summary>
    /// <returns>完成断线回放、重连及新观测断言的任务。</returns>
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
            {
                throw new SocketException((int)SocketError.ConnectionRefused);
            }
            return Task.FromResult<Stream>(new MemoryStream([0x00, 0x64]));
        }

        await using var next = await service.ReconnectAsync(ConnectAsync, stop.Token);
        Assert.Equal(3, attempts);
        Assert.True(elapsed.Elapsed >= TimeSpan.FromSeconds(2 * _config.ReconnectIntervalSeconds - 0.1));
        Assert.Contains(_log.Messages, msg => msg.StartsWith("等待恢复"));
        Assert.Single(_log.Messages, msg => msg.StartsWith("TCP 连接已恢复"));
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

    /// <summary>验证宿主关闭时停止重试且不记录连接恢复。</summary>
    /// <returns>完成取消等待和重试次数断言的任务。</returns>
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

    /// <summary>收集重连日志，供离线断言检查。</summary>
    private sealed class TestLog : ILogger<TcpConnectionService>
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        /// <summary>测试日志不维护作用域，返回 null。</summary>
        /// <typeparam name="TState">作用域状态类型。</typeparam>
        /// <param name="state">调用者提供的作用域状态。</param>
        /// <returns>始终为 null。</returns>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        /// <summary>接收所有级别的测试日志。</summary>
        /// <param name="level">待检查的日志级别。</param>
        /// <returns>所有级别均返回 true。</returns>
        public bool IsEnabled(LogLevel level) => true;
        /// <summary>将格式化后的消息按到达顺序放入测试队列。</summary>
        /// <typeparam name="TState">日志状态类型。</typeparam>
        /// <param name="level">本条日志的级别。</param>
        /// <param name="id">本条日志的事件标识。</param>
        /// <param name="state">待格式化的日志状态。</param>
        /// <param name="error">关联异常，无异常时为 null。</param>
        /// <param name="formatter">将状态和异常转换为断言文本的委托。</param>
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error,
            Func<TState, Exception?, string> formatter) => Messages.Enqueue(formatter(state, error));
    }
}
