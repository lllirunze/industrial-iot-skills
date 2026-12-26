namespace Backend;

/// <summary>
/// Offline teaching model: explains the evidence for one command only; it does not send,
/// acquire occupancy, or settle a task.
/// </summary>
public sealed class CommandProgress(string deviceId, string commandId, int actionNumber)
{
    public CommandStage Stage { get; private set; } = CommandStage.Queued;

    public void RecordLocalWrite()
    {
        if (Stage == CommandStage.Queued)
        {
            Stage = CommandStage.WrittenLocally;
        }
    }

    /// <summary>
    /// Example protocol rule: a valid matching echo in the current session confirms only
    /// acceptance, not completed execution.
    /// </summary>
    public void ObserveAcceptance(string sourceDevice, string sourceCommand, int echoedAction)
    {
        if (Stage != CommandStage.WrittenLocally || sourceDevice != deviceId ||
            sourceCommand != commandId || echoedAction != actionNumber)
        {
            return;
        }

        Stage = CommandStage.AcceptedByPlc;
    }

    // Call only from a simulator that has already validated identity, sequence, and quality;
    // do not derive motion from echoed bits.
    public void RecordVerifiedMotion()
    {
        if (Stage == CommandStage.AcceptedByPlc)
        {
            Stage = CommandStage.MotionConfirmed;
        }
    }
}
