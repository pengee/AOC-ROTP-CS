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
        /// LEGACY (r135b): that FName law is the client's INBOUND (S→C) dispatch - the C→S bunches
        /// the client WRITES open with a bounded-SerializeInt function handle instead, so production
        /// decode uses <see cref="ReadCsRpcHandle"/> (banked law:
        /// docs/wire/ReplicationGrammar.md §2.9 "The C→S RPC-record head"). Kept for S→C-shaped
        /// artifacts (e.g. re-reading the capture's own RPC blocks).
        /// </summary>
        public static string? ReadRpcFName(ref Ue5BitReader reader) =>
            FNameResolver.ReadFName(ref reader);

        /// <summary>
        /// THE C→S RPC-record head law (r135b, offline calibration 2026-12-18): every reliable C→S
        /// actor-channel bunch the client writes opens with a bounded <c>SerializeInt</c> function
        /// head - the v45 function-index space (<c>Debugging/output/v45_field_space_map.txt</c>,
        /// the <c>h=… FN &lt;name&gt;</c> tables), <b>not</b> an FName. Evidence (the client's own
        /// <c>Sent RPC</c> log joined to <c>Debugging/output/live_rpc_hunt_20261218_165820.log</c> by
        /// channel + exact bunch bit count, counts agreeing 1:1, every ServerMovePacked size variant
        /// included): ch19/171 = <c>ServerRequestStorageData</c> 21.4B heads <c>CE 08</c> (raw 2254)
        /// - its low 7 bits carry the v45 <b>h177 = ServerRequestStorageData</b> slot (a suggestive
        /// annotation; the TRIGGER is the banked raw head, established by identity: the session's
        /// FIRST reliable bunch on the client-opened pawn channel, bit-exact 171 bits = the client
        /// log's 21.4B call, once per session); ch19/437 = <c>ServerTriggerAbility</c> 54.6B heads
        /// raw <b>24</b> (banked name-pair; the ability guid rides at content bit 96 = byte 12 with
        /// ClientInstanceId at byte 20, the r112/r113 offsets re-confirmed, behind 12 head+pad
        /// bytes); ch19/25 = <c>ServerClientIsReadyToPhaseIn</c>
        /// 3.1B raw <b>2292</b>; ch3/173 = <c>ServerAcknowledgePossession</c> 21.6B raw <b>2270</b>;
        /// ch3/28 = <c>ServerRequestClientLoad</c> 3.5B raw <b>2340</b>. The raw 12-bit heads are
        /// <b>session-stable</b> (identical in the 2026-09-28 and 2026-12-18 hunts), so the matcher
        /// keys on the RAW head; the v45 correspondence is the name annotation for h177. Pinned by
        /// <c>StorageReplyBunchTests</c>.
        /// </summary>
        public const uint CsHandleSpaceMax = 4096;

        /// <summary>Banked raw 12-bit bunch head → (v45 handle where established, RPC name) from the
        /// 2026-12-18 hunt calibration (§ <see cref="CsHandleSpaceMax"/>). The r135b trigger matches
        /// <c>ServerRequestStorageData</c>; the rest annotate the console/hunt log so the remaining
        /// slots stay legible while they accumulate.</summary>
        private static readonly Dictionary<uint, (uint? Handle, string Name)> BankedCsHeads = new()
        {
            { 2254, (177,  "ServerRequestStorageData"     ) },  // ch19 171b - THE r135b reply trigger
            { 24,   (null, "ServerTriggerAbility"         ) },  // ch19 437b (AoCAbilityComponent)
            { 2292, (null, "ServerClientIsReadyToPhaseIn" ) },  // ch19 25b
            { 2270, (null, "ServerAcknowledgePossession"  ) },  // ch3 173b
            { 2340, (null, "ServerRequestClientLoad"      ) },  // ch3 28b
        };

        /// <summary>Banked v45 function-index handle → RPC name (r135b). The table is deliberately
        /// tiny: production only NEEDS the storage trigger; every unmatched head still prints as
        /// <c>h&lt;n&gt;</c> so the remaining handle space accumulates calibration for free in the
        /// hunt logs. NOTE the client numbers its actor channels dynamically (pawn RPCs rode ch19
        /// on 2026-12-18, ch78 in the fixture) - match by head/handle, never by channel number.</summary>
        private static readonly Dictionary<uint, string> KnownCsRpcHandles = new()
        {
            { 177, "ServerRequestStorageData" },      // v45 h=177 - THE r135 reply trigger
        };

        /// <summary>
        /// READ: decode the RPC-function head at bit 0 of a reliable C→S bunch's CONTENT (the
        /// reader must sit exactly at content bit 0 - the bytes the hunt log prints). A banked head
        /// returns its banked handle (v45 where established) and name; otherwise the bounded-SI
        /// value is the handle and the name resolves through <see cref="KnownCsRpcHandles"/> or a
        /// diagnostic <c>h&lt;n&gt;</c> token. Never throws; <c>(null, null)</c> on malformed input.
        /// </summary>
        public static (uint? Handle, string? Name) ReadCsRpcHandle(ref Ue5BitReader reader)
        {
            if (reader.RemainingBits < 8) { return (null, null); }

            uint raw = reader.ReadSerializeInt(CsHandleSpaceMax);
            if (reader.Overflowed) { return (null, null); }

            if (BankedCsHeads.TryGetValue(raw, out (uint? Handle, string Name) banked))
            {
                return (banked.Handle ?? raw, banked.Name);
            }

            string name = KnownCsRpcHandles.TryGetValue(raw, out string? resolved) ? resolved : $"h{raw}";
            return (raw, name);
        }
    }
}
