using Edge.Config;
using Edge.Machines.Interface;
using Microsoft.Extensions.DependencyInjection;

namespace Edge.Factory;

/// <summary>根据独立台账校验绑定并选择当前实例的机型。</summary>
/// <param name="services">当前宿主的服务容器。</param>
/// <param name="config">待与独立台账核对的实例配置。</param>
public sealed class MachineFactory(IServiceProvider services, EdgeConfig config)
{
    // 独立的虚构台账。现场由部署系统提供可信绑定，不能从待校验的配置反推。
    private static readonly EdgeConfig[] Registry =
    [
        new("E01", "D01", "Scraper", "ScraperV1", "SimulatorV1"),
        new("E02", "D02", "Discharger", "DischargerV1", "SimulatorV1"),
        new("E03", "D03", "ShipLoader", "ShipLoaderV1", "SimulatorV1")
    ];

    /// <summary>返回通过台账校验的机型实例。</summary>
    /// <returns>当前宿主为该机型注册的单例。</returns>
    /// <exception cref="InvalidOperationException">绑定不符、台账不唯一或机型未注册。</exception>
    public IMachine Create()
    {
        var expected = Registry.SingleOrDefault(row => row.EdgeId == config.EdgeId)
            ?? throw new InvalidOperationException("EdgeId 未登记");

        // 即使错误的机型已注册，也要先拒绝错配。
        Check(nameof(config.DeviceId), config.DeviceId, expected.DeviceId);
        Check(nameof(config.MachineType), config.MachineType, expected.MachineType);
        Check(nameof(config.Protocol), config.Protocol, expected.Protocol);
        Check(nameof(config.Driver), config.Driver, expected.Driver);

        // 只创建选中的机型。没有匹配注册时抛错，不回退到默认机型。
        return services.GetRequiredKeyedService<IMachine>(config.MachineType);
    }

    private static void Check(string field, string actual, string expected)
    {
        if (actual != expected)
        {
            throw new InvalidOperationException($"Edge:{field} 与台账不符");
        }
    }
}
