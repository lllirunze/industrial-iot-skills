namespace Edge.Config;

/// <summary>
/// Defines timeout and waiting-log settings for active TCP reconnects and individual connection
/// attempts. All values are in seconds.
/// </summary>
public sealed class TcpConfig
{
    public int ReconnectIntervalSeconds { get; init; }
    public int WaitingLogIntervalSeconds { get; init; }
    public int ConnectTimeoutSeconds { get; init; }

    /// <summary>Checks that timer settings are positive whole seconds supported by the timer.</summary>
    /// <exception cref="InvalidOperationException">At least one timer setting is outside the allowed range.</exception>
    public void Validate()
    {
        // Keep values within the whole-second range supported by .NET timers.
        foreach (int seconds in new[] { ReconnectIntervalSeconds, WaitingLogIntervalSeconds, ConnectTimeoutSeconds })
        {
            if (seconds is < 1 or > 4_294_967)
            {
                throw new InvalidOperationException("Tcp timer settings must be between 1 and 4294967 seconds.");
            }
        }
    }
}
