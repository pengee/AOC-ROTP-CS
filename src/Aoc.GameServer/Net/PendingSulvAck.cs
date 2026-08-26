namespace Aoc.GameServer.Net
{
    /// <summary>
    /// Queue entry for a pending SULV (ServerUpdateLevelVisibility) ACK.
    /// SULV ACKs are deferred until world bootstrap completes to avoid
    /// sending them before the client is ready.
    /// </summary>
    public sealed class PendingSulvAck
    {
        // The package name extracted from the SULV bunch payload.
        public string PackageName { get; }

        // The channel index on which the SULV was detected.
        public uint TriggeringChIndex { get; }

        /// <summary>Create a pending SULV ACK entry.</summary>
        /// <param name="packageName">The package name from the SULV bunch.</param>
        /// <param name="triggeringChIndex">The channel index where the SULV appeared.</param>
        public PendingSulvAck(string packageName, uint triggeringChIndex)
        {
            PackageName = packageName;
            TriggeringChIndex = triggeringChIndex;
        }
    }
}
