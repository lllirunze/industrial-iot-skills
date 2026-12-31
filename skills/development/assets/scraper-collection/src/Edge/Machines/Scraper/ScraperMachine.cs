using Edge.Machines.Scraper.Model;
using Edge.Machines.Scraper.Protocol;

namespace Edge.Machines.Scraper;

/// <summary>Maintains the offline chain-speed snapshot for a single scraper.</summary>
/// <param name="deviceId">Device ID bound to this machine, used to filter observations from other devices.</param>
public sealed class ScraperMachine(string deviceId)
{
    private ScraperState _state = new(deviceId, null, 0);

    public ScraperState? Previous { get; private set; }
    public bool RunningRose => Previous?.Running == false && _state.Running == true;

    /// <summary>
    /// Updates this machine's snapshot during single-threaded replay and ignores frames from other devices.
    /// </summary>
    /// <param name="sourceId">Device ID supplied by the collection entry point.</param>
    /// <param name="payload">Chain-speed payload decoded with the teaching protocol.</param>
    public void Observe(string sourceId, ReadOnlySpan<byte> payload)
    {
        Observe(new ScraperObservation { DeviceId = sourceId, ChainSpeedMps = ScraperV1.DecodeSpeed(payload) });
    }

    /// <summary>Copies values so callers cannot change a retained frame through a mutable observation.</summary>
    /// <param name="sample">Decoded sample from the active session.</param>
    public void Observe(ScraperObservation sample)
    {
        if (_state.DeviceId != sample.DeviceId)
        {
            return;
        }

        Previous = _state.Version == 0 || _state.IsStale ? null : _state;
        _state = new ScraperState(sample.DeviceId, sample.ChainSpeedMps, _state.Version + 1)
        {
            Running = sample.Running,
            Fault = sample.Fault
        };
    }

    /// <summary>Marks the chain speed stale while keeping the last reading and sample version.</summary>
    public void MarkDisconnected()
    {
        Previous = null;
        _state = _state with { IsStale = true };
    }

    /// <summary>Returns the current read-only snapshot; check its validity before using the chain speed.</summary>
    /// <returns>
    /// The most recent observation and validity flag for this machine; version is zero before any sample.
    /// </returns>
    public ScraperState GetSnapshot() => _state;
}
