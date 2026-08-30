using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Decoder helpers for the ch3 (PlayerController) command/RPC FNames the client reads, grounded
    /// in <c>docs/ida/TRACE - ch3 Command Dispatch.md</c>.
    ///
    /// The ch3 bunch carries TWO distinct command categories (TRACE §8.1):
    ///   - Property-replication commands (<c>sub_34E4620</c>): a command table of 24-byte (0x18)
    ///     stride entries; the FName ComparisonIndex sits at <c>entry+0x00</c> (TRACE §2.1).
    ///   - RPC (incl. <c>ClientRestart</c> / Possession): dispatched by <c>sub_3F33E80</c>
    ///     (<c>UActorChannel::ReceivedRPC</c>); the RPC is an on-wire FName read via sub_1637EE0,
    ///     NOT a numeric remap id (TRACE §8).
    ///
    /// Both resolve to human-readable names through <see cref="FNameResolver"/>.
    /// </summary>
    public static class Ch3FNameDecoder
    {
        /// <summary>
        /// Property-replication command FNames from the corrected capture (TRACE §6). Maps
        /// ComparisonIndex → resolved name. The remaining 3 of 7 maps were never captured and
        /// resolve through the live dictionary when observed. Names below are taken from the
        /// extracted FNamePool dictionary (docs/reference/fname_dictionary.json); they supersede
        /// the TRACE doc's preliminary labels (e.g. the doc's "ClientAckUpdateLevelVisibility" for
        /// 0xBE97 is "ClientCapBandwidth" in the actual pool dump).
        /// </summary>
        private static readonly Dictionary<int, string> KnownCommandFNames = new()
        {
            { 0x93E2F1, "IndexedStates" },
            { 0x969A40, "StatRepInt32EveryoneProxy" },
            { 0x969A07, "StatRepFloatArrayEveryoneProxy" },
            { 0x9699FF, "CurrentEffects" },
        };

        /// <summary>
        /// READ: resolve a property-replication command FName ComparisonIndex to its name.
        /// Known indices return the captured name; any other index resolves through the live
        /// dictionary (or a legacy <c>FName[n]</c> fallback when the dictionary is unavailable).
        /// </summary>
        public static string ResolveCommandFName(int comparisonIndex) =>
            KnownCommandFNames.TryGetValue(comparisonIndex, out string? name)
                ? name
                : FNameResolver.Resolve(comparisonIndex);

        /// <summary>
        /// READ: read an RPC FName from a ch3 bunch payload reader and resolve it to a name. The
        /// reader must be positioned at the start of the RPC bunch data (the first field
        /// <c>UActorChannel::ReceivedRPC</c> reads is the function FName, TRACE §8). Inverse of
        /// <see cref="FNameResolver.Write"/>; returns null on malformed input.
        /// </summary>
        public static string? ReadRpcFName(ref Ue5BitReader reader) =>
            FNameResolver.ReadFName(ref reader);
    }
}
