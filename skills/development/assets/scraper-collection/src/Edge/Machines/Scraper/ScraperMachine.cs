using Edge.Machines.Scraper.Model;
using Edge.Machines.Scraper.Protocol;

namespace Edge.Machines.Scraper;

public sealed class ScraperMachine(string deviceId)
{
    private ScraperState _state = new(deviceId, null, 0);

    // 单线程回放。设备编号由模拟采集入口提供，不能从载荷猜测。
    public void Observe(string sourceId, ReadOnlySpan<byte> payload)
    {
        if (_state.DeviceId != sourceId)
            return;

        _state = new ScraperState(sourceId, ScraperV1.DecodeSpeed(payload), _state.Version + 1);
    }

    // 保留最后一次链速和采样版本，直到新会话收到完整观测。
    public void MarkDisconnected() => _state = _state with { IsStale = true };

    public ScraperState GetSnapshot() => _state;
}
