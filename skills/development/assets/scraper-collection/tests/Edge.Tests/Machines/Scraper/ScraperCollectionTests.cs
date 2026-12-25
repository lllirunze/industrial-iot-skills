using Edge.Machines.Scraper;
using Xunit;

namespace Edge.Tests.Machines.Scraper;

/// <summary>验证刮板机教学报文到状态快照的采集链路。</summary>
public sealed class ScraperCollectionTests
{
    /// <summary>验证大端计数按点表倍率换算并写入本机快照。</summary>
    [Fact]
    public void Collection_ConvertsBigEndianPayloadToSnapshot()
    {
        var machine = new ScraperMachine("D01");
        machine.Observe("D01", [0x00, 0x50]);

        var snapshot = machine.GetSnapshot();
        Assert.Equal("D01", snapshot.DeviceId);
        Assert.True(snapshot.HasValidSpeed);
        Assert.Equal(0.8m, snapshot.ChainSpeedMps);
        Assert.Equal(1L, snapshot.Version);
    }

    /// <summary>验证缺测与有效的零链速可以区分。</summary>
    [Fact]
    public void Collection_DistinguishesMissingSpeedFromZero()
    {
        var machine = new ScraperMachine("D01");
        machine.Observe("D01", [0x00, 0x00]);
        var stopped = machine.GetSnapshot();
        Assert.True(stopped.HasValidSpeed);
        Assert.Equal(0m, stopped.ChainSpeedMps);

        machine.Observe("D01", []);
        var missing = machine.GetSnapshot();
        Assert.False(missing.HasValidSpeed);
        Assert.Null(missing.ChainSpeedMps);
        Assert.Equal(stopped.Version + 1, missing.Version);
    }

    /// <summary>验证其他设备的报文不会改变本机快照和版本。</summary>
    [Fact]
    public void Collection_IgnoresOtherDeviceWithoutChangingSnapshot()
    {
        var machine = new ScraperMachine("D01");
        machine.Observe("D01", [0x00, 0x50]);
        var before = machine.GetSnapshot();

        machine.Observe("D02", [0x00, 0x64]);

        Assert.Equal(before, machine.GetSnapshot());
    }
}
