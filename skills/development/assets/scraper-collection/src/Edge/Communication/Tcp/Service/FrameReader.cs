namespace Edge.Communication.Tcp.Service;

/// <summary>One fictional session: body byte count, up to 16 bytes, then XOR of count and body.</summary>
public sealed class FrameReader
{
    private const int MaxBody = 16;
    private readonly byte[] _frame = new byte[MaxBody + 2];
    private int _filled;

    /// <summary>Consumes arbitrary stream fragments. Discard this reader at EOF or on session loss.</summary>
    /// <param name="bytes">Bytes received on this session, possibly containing several frames.</param>
    /// <param name="accept">Receives an owned copy of each checked wire frame before normalization.</param>
    /// <param name="warn">Handles bad checks at known boundaries, normally with rate limiting.</param>
    /// <exception cref="InvalidDataException">Impossible count: close the session, since alignment is unknown.</exception>
    public void Feed(ReadOnlySpan<byte> bytes, Action<byte[]> accept, Action<string> warn)
    {
        foreach (byte value in bytes)
        {
            if (_filled == 0 && value > MaxBody)
            {
                throw new InvalidDataException("Body exceeds the teaching protocol limit.");
            }

            _frame[_filled++] = value;
            if (_filled != _frame[0] + 2) continue;

            byte[] frame = _frame[.._filled];
            _filled = 0;
            byte check = 0;
            foreach (byte part in frame) check ^= part;
            if (check == 0) accept(frame);
            else warn("Frame XOR mismatch.");
        }
    }
}
