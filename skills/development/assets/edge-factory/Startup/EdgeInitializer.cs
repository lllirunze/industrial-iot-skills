using Edge.Config;
using Edge.Factory;
using Microsoft.Extensions.Hosting;

namespace Edge.Startup;

public sealed class EdgeInitializer(
    MachineFactory factory, EdgeConfig config, SimulatedLinks links) : IHostedService
{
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

    public Task StopAsync(CancellationToken cancellationToken)
    {
        // 示例没有常驻循环和真实连接，无需额外释放。
        Console.WriteLine("离线演示已停止");
        return Task.CompletedTask;
    }
}
