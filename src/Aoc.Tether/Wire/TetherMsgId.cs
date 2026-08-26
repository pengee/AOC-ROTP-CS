namespace Aoc.Tether.Wire
{
    /// <summary>
    /// ARQ message identifiers (low byte of the 40-byte header magic).
    /// </summary>
    public enum TetherMsgId : byte
    {
        Data = 1,
        Ack = 2,
        AskWindow = 3,
        TellWindow = 4,
        Connect = 5,
    }
}
