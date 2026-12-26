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

// Standalone console example. Reads configuration once and connects to no external services.
try
{
    var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    using var json = JsonDocument.Parse(File.ReadAllText(path));
    var config = json.RootElement.GetProperty("Edge").Deserialize<EdgeConfig>()
        ?? throw new InvalidOperationException("Missing Edge configuration");

    // Demo switches only change the readiness of the offline stand-ins.
    var links = new SimulatedLinks(
        TcpReady: !args.Contains("--tcp-offline"),
        MqttReady: !args.Contains("--mqtt-offline"));

    // Use the host's single container. Explicitly loaded JSON is not reloaded while running.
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

    // Offline acceptance runs one round; on normal completion, let the host call StopAsync.
    await host.StartAsync();
    await host.StopAsync();
    return 0;
}
catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
{
    Console.Error.WriteLine($"Edge composition failed: {ex.Message}");
    return 1;
}
