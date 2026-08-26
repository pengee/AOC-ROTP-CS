namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Semantic classification of a bunch derived from its header flags.
    ///
    /// Mirrors the client-side classifier (sc_bunch_parser.h::classify_bunch in the
    /// AOC-ROTP C++ reference, mirrored by replay_decoder.py::classify_bunch) that
    /// produced the per-channel "kind" values in Debugging/output/schema/*. The
    /// precedence order matters — see <see cref="BunchTypeClassifier.Classify"/>.
    /// </summary>
    public enum BunchType
    {
        /// <summary>Control bunch (NMT opcode), not open/close.</summary>
        Control,

        /// <summary>Opens a new channel (IsControl &amp;&amp; IsOpen).</summary>
        ActorOpen,

        /// <summary>Closes a channel (IsControl &amp;&amp; IsClose).</summary>
        ActorClose,

        /// <summary>Carries package-map export entries or must-map GUIDs.</summary>
        GUIDExport,

        /// <summary>Continuation fragment of a partial chain (IsPartial &amp;&amp; !PartialInitial).</summary>
        PartialCont,

        /// <summary>Reliable data bunch (not open/close, not a partial continuation).</summary>
        ActorReliable,

        /// <summary>Everything else — a non-reliable data bunch.</summary>
        ActorUpdate,
    }

    /// <summary>
    /// Pure flag-based bunch classifier. Grammar is the client's, taken verbatim from
    /// the AOC-ROTP C++ reference <c>sc_bunch_parser.h::classify_bunch</c> — order
    /// matters: open/close/control first, then partial continuation, then exports,
    /// then reliable, then plain update. IsOpen/IsClose are only ever set when
    /// IsControl (PacketParser reads them inside the control branch), so the
    /// ActorOpen/ActorClose branches subsume the control check.
    /// </summary>
    public static class BunchTypeClassifier
    {
        public static BunchType Classify(ParsedBunch b)
        {
            if (b.IsControl && b.IsOpen) return BunchType.ActorOpen;
            if (b.IsControl && b.IsClose) return BunchType.ActorClose;
            if (b.IsControl) return BunchType.Control;
            if (b.IsPartial && !b.PartialInitial) return BunchType.PartialCont;
            if (b.HasPackageMapExports || b.HasMustMapGuids) return BunchType.GUIDExport;
            if (b.IsReliable) return BunchType.ActorReliable;
            return BunchType.ActorUpdate;
        }
    }
}
