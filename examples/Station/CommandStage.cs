namespace Station;

public enum CommandStage
{
    Queued,
    WrittenLocally,
    AcceptedByPlc,
    MotionConfirmed
}
