using Edge.Machines.Scraper.Model;
using Edge.Machines.Scraper.Protocol;

namespace Edge.Machines.Scraper;

/// <summary>Maintains the offline chain-speed snapshot for a single scraper.</summary>
/// <param name="deviceId">Device ID bound to this machine, used to filter observations from other devices.</param>
public sealed class ScraperMachine(string deviceId)
{
    private ScraperState _state = new(deviceId, null, 0);

    /// <summary>
    /// Updates this machine's snapshot during single-threaded replay and ignores frames from other devices.
    /// </summary>
    /// <param name="sourceId">Device ID supplied by the collection entry point.</param>
    /// <param name="payload">Chain-speed payload decoded with the teaching protocol.</param>
    public void Observe(string sourceId, ReadOnlySpan<byte> payload)
    {
        if (_state.DeviceId != sourceId)
        {
            return;
        }

        _state = new ScraperState(sourceId, ScraperV1.DecodeSpeed(payload), _state.Version + 1);
    }

    /// <summary>Marks the chain speed stale while keeping the last reading and sample version.</summary>
    public void MarkDisconnected() => _state = _state with { IsStale = true };

    /// <summary>Returns the current read-only snapshot; check its validity before using the chain speed.</summary>
    /// <returns>
    /// The most recent observation and validity flag for this machine; version is zero before any sample.
    /// </returns>
    public ScraperState GetSnapshot() => _state;
}
