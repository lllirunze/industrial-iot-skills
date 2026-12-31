namespace Edge.Machines.Scraper.Protocol;

/// <summary>Teaching point table: zero means neither status bit is asserted.</summary>
[Flags]
public enum ScraperStatus : byte
{
    None = 0,
    Running = 1 << 0,
    Fault = 1 << 1
}
