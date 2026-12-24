using Station;
using Xunit;

namespace Skills.Tests;

public class CommandProgressTests
{
    [Fact]
    public void MatchingEchoConfirmsAcceptanceOnly()
    {
        var command = new CommandProgress("D1", "C42", 17);
        Assert.Equal(CommandStage.Queued, command.Stage);
        command.RecordLocalWrite();
        Assert.Equal(CommandStage.WrittenLocally, command.Stage);
        command.ObserveAcceptance("D1", "C42", 17);
        Assert.Equal(CommandStage.AcceptedByPlc, command.Stage);
        command.RecordVerifiedMotion();
        Assert.Equal(CommandStage.MotionConfirmed, command.Stage);
    }

    [Theory]
    [InlineData("D1", "C42", 16)]
    [InlineData("D2", "C42", 17)]
    [InlineData("D1", "C41", 17)]
    public void UnrelatedEvidenceCannotAdvanceCommand(string device, string id, int action)
    {
        var command = new CommandProgress("D1", "C42", 17);
        command.RecordLocalWrite();
        command.ObserveAcceptance(device, id, action);
        command.RecordVerifiedMotion();
        Assert.Equal(CommandStage.WrittenLocally, command.Stage);
    }

    [Fact]
    public void DuplicateRecordsDoNotRegressConfirmedMotion()
    {
        var command = new CommandProgress("D1", "C42", 17);
        command.RecordLocalWrite();
        command.ObserveAcceptance("D1", "C42", 17);
        command.RecordVerifiedMotion();
        command.RecordLocalWrite();
        command.ObserveAcceptance("D1", "C42", 17);
        Assert.Equal(CommandStage.MotionConfirmed, command.Stage);
    }
}
