using Edge.Config;
using Edge.Factory;
using Microsoft.Extensions.Hosting;

namespace Edge.Startup;

/// <summary>协调离线装配、模拟采集和上报。</summary>
/// <param name="factory">校验设备绑定并选择机型的工厂。</param>
/// <param name="config">当前边缘实例配置。</param>
/// <param name="links">用于控制采集和上报分支的模拟连接状态。</param>
public sealed class EdgeInitializer(
    MachineFactory factory, EdgeConfig config, SimulatedLinks links) : IHostedService
{
    /// <summary>核对机型单例，按模拟连接状态执行一轮只读采集和上报。</summary>
    /// <param name="cancellationToken">启动前检查的宿主取消令牌。</param>
    /// <returns>本轮离线演示结束时完成的任务。</returns>
    /// <exception cref="OperationCanceledException">宿主已请求取消启动。</exception>
    /// <exception cref="InvalidOperationException">设备绑定、机型注册或单例复用校验失败。</exception>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var machine = factory.Create();
        if (!ReferenceEquals(machine, factory.Create()))
        {
            throw new InvalidOperationException("同一机型未复用单例");
        }

        Console.WriteLine($"{config.EdgeId} → {machine.Describe()}");
        Console.WriteLine($"模拟连接 TCP={links.TcpReady} MQTT={links.MqttReady}");

        // 仅演示一轮只读观测，不涉及控制或断线补发。
        if (!links.TcpReady)
        {
            Console.WriteLine("TCP 未就绪，保留诊断，跳过采集和上报");
            return Task.CompletedTask;
        }

        Console.WriteLine("模拟采集完成");
        Console.WriteLine(links.MqttReady
            ? "模拟上报完成"
            : "MQTT 未就绪，保留本地观测，跳过上报");
        return Task.CompletedTask;
    }

    /// <summary>输出离线演示结束信息。</summary>
    /// <param name="cancellationToken">宿主停止令牌，离线示例无需等待资源释放。</param>
    /// <returns>输出停止信息后已完成的任务。</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        // 示例没有常驻循环和真实连接，无需额外释放。
        Console.WriteLine("离线演示已停止");
        return Task.CompletedTask;
    }
}
