namespace Station;

/// <summary>离线教学模型：只解释一条命令的证据，不负责发送、占用或结算。</summary>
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

    /// <summary>示例协议约定：当前会话的有效匹配回显只表示接受，不表示执行完成。</summary>
    public void ObserveAcceptance(string sourceDevice, string sourceCommand, int echoedAction)
    {
        if (Stage != CommandStage.WrittenLocally || sourceDevice != deviceId ||
            sourceCommand != commandId || echoedAction != actionNumber)
        {
            return;
        }

        Stage = CommandStage.AcceptedByPlc;
    }

    // 仅供已完成身份、时序和质量校验的模拟器调用；不从回显位推导运动结果。
    public void RecordVerifiedMotion()
    {
        if (Stage == CommandStage.AcceptedByPlc)
        {
            Stage = CommandStage.MotionConfirmed;
        }
    }
}
