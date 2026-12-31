using Edge.Communication.Tcp.Utils;
using Edge.Machines.Scraper.Protocol;
using Xunit;

namespace Edge.Tests.Machines.Scraper;

/// <summary>Deterministic single-writer replay, not a network scheduler or control client.</summary>
public sealed class ScraperSendTests
{
    private readonly object _gate = new();
    private readonly Queue<ushort?> _requests = new();
    private ushort _windowMs;
    private bool _connected = true;

    /// <summary>An event freezes its value; a tick takes the latest value when dispatched.</summary>
    [Fact]
    public void EventAndTick_KeepDistinctSnapshotTimes()
    {
        Update(100);
        Trigger(periodic: false);
        Trigger(periodic: true);
        Update(120);
        Assert.Equal(new byte[] { 3, 0, 100 }, Dispatch());
        Assert.Equal(new byte[] { 3, 0, 120 }, Dispatch());
        Assert.Null(Dispatch());
        Assert.Equal(new byte[] { 3, 120, 0 }, SendBuilder.BuildReadRequest(120, littleEndian: true));
    }

    /// <summary>Old and offline triggers never reach the next session.</summary>
    [Fact]
    public void Disconnect_DropsPendingAndOfflineRequests()
    {
        Update(100);
        Trigger(periodic: false);
        SetConnected(false);
        Assert.False(Trigger(periodic: false));
        Assert.False(Trigger(periodic: true));
        SetConnected(true);
        Assert.Null(Dispatch());
        Update(120);
        Trigger(periodic: true);
        Assert.Equal(new byte[] { 3, 0, 120 }, Dispatch());
    }

    /// <summary>Changing one bit must leave the other seven intact.</summary>
    [Fact]
    public void BitUpdate_PreservesReservedBits()
    {
        Assert.Equal(0xA5, BitHelper.Set(0xA4, 1, true));
        Assert.Equal(0xA4, BitHelper.Set(0xA5, 1, false));
    }

    private void Update(ushort windowMs)
    {
        lock (_gate) _windowMs = windowMs;
    }

    private void SetConnected(bool connected)
    {
        lock (_gate)
        {
            _connected = connected;
            if (!connected) _requests.Clear();
        }
    }

    private bool Trigger(bool periodic)
    {
        lock (_gate)
        {
            if (!_connected) return false;
            _requests.Enqueue(periodic ? null : _windowMs);
            return true;
        }
    }

    private byte[]? Dispatch()
    {
        ushort snapshot;
        lock (_gate)
        {
            if (!_connected || !_requests.TryDequeue(out var frozen)) return null;
            snapshot = frozen ?? _windowMs;
        }
        return SendBuilder.BuildReadRequest(snapshot);
    }
}
