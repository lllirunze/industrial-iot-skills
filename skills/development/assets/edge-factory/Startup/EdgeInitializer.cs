using Edge.Config;
using Edge.Factory;
using Microsoft.Extensions.Hosting;

namespace Edge.Startup;

/// <summary>Coordinates offline assembly, simulated collection, and reporting.</summary>
/// <param name="factory">Factory that validates the device binding and selects the machine type.</param>
/// <param name="config">Configuration of the current edge instance.</param>
/// <param name="links">Simulated link state used to choose the collection and reporting branches.</param>
public sealed class EdgeInitializer(
    MachineFactory factory, EdgeConfig config, SimulatedLinks links) : IHostedService
{
    /// <summary>
    /// Checks machine-type singleton reuse and runs one read-only collection and reporting round
    /// based on simulated link state.
    /// </summary>
    /// <param name="cancellationToken">Host cancellation token checked before startup.</param>
    /// <returns>A task that completes when this offline demo round ends.</returns>
    /// <exception cref="OperationCanceledException">The host requested cancellation of startup.</exception>
    /// <exception cref="InvalidOperationException">
    /// Device binding, machine-type registration, or singleton reuse validation failed.
    /// </exception>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var machine = factory.Create();
        if (!ReferenceEquals(machine, factory.Create()))
        {
            throw new InvalidOperationException("The same machine type did not reuse its singleton");
        }

        Console.WriteLine($"{config.EdgeId} → {machine.Describe()}");
        Console.WriteLine($"Simulated links TCP={links.TcpReady} MQTT={links.MqttReady}");

        // Only one read-only observation round is demonstrated; no control or retransmission after disconnection.
        if (!links.TcpReady)
        {
            Console.WriteLine("TCP not ready; keep diagnostics, skip collection and reporting");
            return Task.CompletedTask;
        }

        Console.WriteLine("Simulated collection complete");
        Console.WriteLine(links.MqttReady
            ? "Simulated reporting complete"
            : "MQTT not ready; keep local observations, skip reporting");
        return Task.CompletedTask;
    }

    /// <summary>Writes the offline demo completion message.</summary>
    /// <param name="cancellationToken">Host stop token; this offline example has no resources to release.</param>
    /// <returns>A completed task after the stop message is written.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        // The example has no long-running loop or real connection, so no extra cleanup is needed.
        Console.WriteLine("Offline demo stopped");
        return Task.CompletedTask;
    }
}
