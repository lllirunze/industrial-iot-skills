namespace Backend;

public enum CommandStage
{
    Queued,
    WrittenLocally,
    AcceptedByPlc,
    MotionConfirmed
}
