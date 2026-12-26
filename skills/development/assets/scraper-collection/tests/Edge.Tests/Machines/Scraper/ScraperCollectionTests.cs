using Edge.Machines.Scraper;
using Xunit;

namespace Edge.Tests.Machines.Scraper;

/// <summary>Verifies the collection path from scraper teaching frames to the state snapshot.</summary>
public sealed class ScraperCollectionTests
{
    /// <summary>
    /// Verifies that a big-endian count is converted with the point-table factor and written to
    /// this machine's snapshot.
    /// </summary>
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

    /// <summary>Verifies that a missing measurement can be distinguished from a valid zero chain speed.</summary>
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

    /// <summary>Verifies that frames from other devices do not change this machine's snapshot or version.</summary>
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
