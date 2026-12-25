namespace Edge.Machines.Scraper.Model;

/// <summary>保存一次刮板机链速观测的值、采样版本和有效性。</summary>
/// <param name="DeviceId">观测所属设备编号。</param>
/// <param name="ChainSpeedMps">链速，单位为米/秒，缺测时为 null。</param>
/// <param name="Version">本机采样版本，初始为零。</param>
public sealed record ScraperState(string DeviceId, decimal? ChainSpeedMps, long Version)
{
    public bool IsStale { get; init; }
    public bool HasValidSpeed => !IsStale && ChainSpeedMps.HasValue;
}
