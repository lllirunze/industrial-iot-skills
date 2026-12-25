using Edge.Config;
using Edge.Factory;
using Edge.Startup;
using Microsoft.Extensions.Hosting;
using Edge.Machines.Discharger;
using Edge.Machines.Interface;
using Edge.Machines.Scraper;
using Edge.Machines.ShipLoader;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

// 独立控制台示例。只读一次配置，不连接任何外部服务。
try
{
    var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    using var json = JsonDocument.Parse(File.ReadAllText(path));
    var config = json.RootElement.GetProperty("Edge").Deserialize<EdgeConfig>()
        ?? throw new InvalidOperationException("缺少 Edge 配置");

    // 演示开关只改变离线替身的就绪状态。
    var links = new SimulatedLinks(
        TcpReady: !args.Contains("--tcp-offline"),
        MqttReady: !args.Contains("--mqtt-offline"));

    // 使用宿主唯一的容器。显式加载的 JSON 不会在运行中重载。
    using var host = new HostBuilder()
        .UseDefaultServiceProvider((_, options) =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        })
        .ConfigureServices((_, services) =>
        {
            services.AddSingleton(config);
            services.AddSingleton(links);
            services.AddKeyedSingleton<IMachine, ScraperMachine>("Scraper");
            services.AddKeyedSingleton<IMachine, DischargerMachine>("Discharger");
            services.AddKeyedSingleton<IMachine, ShipLoaderMachine>("ShipLoader");
            services.AddSingleton<MachineFactory>();
            services.AddHostedService<EdgeInitializer>();
        })
        .Build();

    // 离线验收只运行一轮，正常结束时让宿主调用 StopAsync。
    await host.StartAsync();
    await host.StopAsync();
    return 0;
}
catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
{
    Console.Error.WriteLine($"装配失败：{ex.Message}");
    return 1;
}
