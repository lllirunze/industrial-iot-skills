using Edge.Communication.Tcp.Service;
using Edge.Machines.Scraper;
using Edge.Machines.Scraper.Protocol;
using Xunit;

namespace Edge.Tests.Machines.Scraper;

/// <summary>Replays independent wire bytes through a bound, single-threaded session.</summary>
public sealed class ScraperFrameTests
{
    /// <summary>Every split must preserve both frames and leave the trailing fragment unreported.</summary>
    [Fact]
    public void SplitAndAdjacentFrames_KeepOriginalBytesAndOrder()
    {
        byte[] wire = [3, 0, 0x50, 1, 0x52, 2, 0, 0, 2, 3, 0];
        for (int split = 0; split <= wire.Length; split++)
        {
            var reader = new FrameReader();
            var frames = new List<byte[]>();
            var machine = new ScraperMachine("D01");
            void Accept(byte[] frame)
            {
                frames.Add(frame);
                machine.Observe(ReceiveParser.Parse("D01", frame.AsSpan(1, frame[0])));
            }

            reader.Feed(wire.AsSpan(0, split), Accept, Assert.Fail);
            Assert.Equal(split < 5 ? 0 : split < 9 ? 1 : 2, frames.Count);
            reader.Feed(wire.AsSpan(split), Accept, Assert.Fail);
            Assert.Equal(2, frames.Count);
            Assert.Equal(wire[..5], frames[0]);
            Assert.Equal(wire[5..9], frames[1]);
            Assert.Equal(0.8m, machine.Previous!.ChainSpeedMps);
            Assert.Equal(0m, machine.GetSnapshot().ChainSpeedMps);
            Assert.Null(machine.GetSnapshot().Fault);
        }
    }

    /// <summary>Check the entire extended body before trimming; the next frame starts at the wire boundary.</summary>
    [Fact]
    public void ExtendedBody_DoesNotShiftNextFrame()
    {
        var frames = new List<byte[]>();
        var reader = new FrameReader();
        reader.Feed([5, 0, 0x50, 1, 0, 0xFF, 0xAB, 4, 0, 0x64, 2, 0, 0x62], frames.Add, Assert.Fail);

        Assert.Equal(2, frames.Count);
        Assert.Equal(7, frames[0].Length);
        var first = ReceiveParser.Parse("D01", frames[0].AsSpan(1, frames[0][0]));
        var next = ReceiveParser.Parse("D01", frames[1].AsSpan(1, frames[1][0]));
        Assert.Equal(0.8m, first.ChainSpeedMps);
        Assert.True(first.Running);
        Assert.Equal(1m, next.ChainSpeedMps);
        Assert.True(next.Fault);
    }

    /// <summary>A bad check is recoverable at a known boundary; an impossible count ends the session.</summary>
    [Fact]
    public void CorruptCheck_DoesNotConsumeNextFrame()
    {
        var reader = new FrameReader();
        var frames = new List<byte[]>();
        var warnings = new List<string>();
        reader.Feed([2, 0, 0, 1, 2, 0, 0x50, 0x52], frames.Add, warnings.Add);
        Assert.Single(warnings);
        Assert.Equal(new byte[] { 2, 0, 0x50, 0x52 }, Assert.Single(frames));
        Assert.Throws<InvalidDataException>(() => reader.Feed([17], frames.Add, warnings.Add));
    }

    /// <summary>Padding is not evidence; a missing speed does not mask an independent fault.</summary>
    [Fact]
    public void Body_PreservesAvailabilityAndConfiguredOrder()
    {
        Assert.Null(ReceiveParser.Parse("D01", [0]).ChainSpeedMps);
        Assert.Null(ReceiveParser.Parse("D01", []).Running);
        var missing = ReceiveParser.Parse("D01", [0xFF, 0xFF, 2]);
        Assert.Null(missing.ChainSpeedMps);
        Assert.True(missing.Fault);
        var extended = ReceiveParser.Parse("D01", [0x50, 0, 1, 0, 0xFF], littleEndian: true);
        Assert.Equal(0.8m, extended.ChainSpeedMps);
        Assert.True(extended.Running);
        Assert.False(extended.Fault);
    }

    /// <summary>Disconnect and wrong-device samples cannot create a rising edge.</summary>
    [Fact]
    public void Recovery_FirstValidFrameOnlyEstablishesBaseline()
    {
        var machine = new ScraperMachine("D01");
        var stopped = ReceiveParser.Parse("D01", [0, 0, 0]);
        machine.Observe(stopped);
        machine.MarkDisconnected();
        var running = ReceiveParser.Parse("D01", [0, 0x50, 1]);
        machine.Observe(running);
        running.Running = false;
        Assert.True(machine.GetSnapshot().Running);
        Assert.Null(machine.Previous);
        Assert.False(machine.RunningRose);
        machine.Observe(stopped);
        machine.Observe(ReceiveParser.Parse("D02", [0, 0, 1]));
        Assert.False(machine.RunningRose);
        machine.Observe(ReceiveParser.Parse("D01", [0, 0x50, 1]));
        Assert.True(machine.RunningRose);
    }
}
