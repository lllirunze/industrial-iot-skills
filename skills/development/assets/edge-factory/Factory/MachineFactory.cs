using Edge.Config;
using Edge.Machines.Interface;
using Microsoft.Extensions.DependencyInjection;

namespace Edge.Factory;

/// <summary>
/// Validates the binding against the independent device registry and selects the machine type
/// for the current instance.
/// </summary>
/// <param name="services">Service container of the current host.</param>
/// <param name="config">Instance configuration to verify against the independent device registry.</param>
public sealed class MachineFactory(IServiceProvider services, EdgeConfig config)
{
    // Independent fictional device registry. In production, the deployment system provides the trusted binding;
    // it must not be inferred from the configuration being validated.
    private static readonly EdgeConfig[] Registry =
    [
        new("E01", "D01", "Scraper", "ScraperV1", "SimulatorV1"),
        new("E02", "D02", "Discharger", "DischargerV1", "SimulatorV1"),
        new("E03", "D03", "ShipLoader", "ShipLoaderV1", "SimulatorV1")
    ];

    /// <summary>Returns the machine instance after the binding is validated against the device registry.</summary>
    /// <returns>The singleton registered for this machine type in the current host.</returns>
    /// <exception cref="InvalidOperationException">
    /// The binding does not match, the registry entry is not unique, or the machine type is not registered.
    /// </exception>
    public IMachine Create()
    {
        var expected = Registry.SingleOrDefault(row => row.EdgeId == config.EdgeId)
            ?? throw new InvalidOperationException("EdgeId is not registered");

        // Reject a mismatch first, even if the wrong machine type is registered.
        Check(nameof(config.DeviceId), config.DeviceId, expected.DeviceId);
        Check(nameof(config.MachineType), config.MachineType, expected.MachineType);
        Check(nameof(config.Protocol), config.Protocol, expected.Protocol);
        Check(nameof(config.Driver), config.Driver, expected.Driver);

        // Create only the selected machine type. Throw when no registration matches; do not fall back
        // to a default machine type.
        return services.GetRequiredKeyedService<IMachine>(config.MachineType);
    }

    private static void Check(string field, string actual, string expected)
    {
        if (actual != expected)
        {
            throw new InvalidOperationException($"Edge:{field} does not match the registry");
        }
    }
}
