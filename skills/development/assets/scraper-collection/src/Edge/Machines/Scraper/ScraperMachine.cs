using Edge.Machines.Scraper.Model;
using Edge.Machines.Scraper.Protocol;

namespace Edge.Machines.Scraper;

/// <summary>维护单台刮板机的离线链速快照。</summary>
/// <param name="deviceId">本机绑定的设备编号，用于过滤其他设备的观测。</param>
public sealed class ScraperMachine(string deviceId)
{
    private ScraperState _state = new(deviceId, null, 0);

    /// <summary>在单线程回放中更新本机快照，忽略其他设备的报文。</summary>
    /// <param name="sourceId">由采集入口提供的设备编号。</param>
    /// <param name="payload">按教学协议解码的链速载荷。</param>
    public void Observe(string sourceId, ReadOnlySpan<byte> payload)
    {
        if (_state.DeviceId != sourceId)
        {
            return;
        }

        _state = new ScraperState(sourceId, ScraperV1.DecodeSpeed(payload), _state.Version + 1);
    }

    /// <summary>将链速标为失效，保留上次读数和采样版本。</summary>
    public void MarkDisconnected() => _state = _state with { IsStale = true };

    /// <summary>返回当前只读快照，使用链速前应检查其有效性。</summary>
    /// <returns>本机最近一次观测和有效性标记，未采样时版本为零。</returns>
    public ScraperState GetSnapshot() => _state;
}
