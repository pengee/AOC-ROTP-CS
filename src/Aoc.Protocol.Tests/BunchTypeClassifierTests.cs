// BunchTypeClassifier: pure flag-based classification matching the client's
// grammar (sc_bunch_parser.h::classify_bunch). Direct-construction combos below
// prove the precedence order; the packet round-trip proves the wire path
// (PacketParser → ParsedBunch.Kind) agrees with the flags on the wire.

using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Tests
{
    public class BunchTypeClassifierTests
    {
        public static TheoryData<ParsedBunch, BunchType> Combos() => new()
        {
            // Control branches (IsOpen/IsClose only meaningful when IsControl).
            { new ParsedBunch { IsControl = true, IsOpen = true }, BunchType.ActorOpen },
            { new ParsedBunch { IsControl = true, IsOpen = true, IsClose = true }, BunchType.ActorOpen }, // open wins over close
            { new ParsedBunch { IsControl = true, IsClose = true }, BunchType.ActorClose },
            { new ParsedBunch { IsControl = true }, BunchType.Control },
            // ActorOpen subsumes other flags (spawn bunches are control+open).
            { new ParsedBunch { IsControl = true, IsOpen = true, IsPartial = true, PartialInitial = true }, BunchType.ActorOpen },
            { new ParsedBunch { IsControl = true, IsOpen = true, IsReliable = true, HasPackageMapExports = true }, BunchType.ActorOpen },
            // Partial continuation (IsPartial && !PartialInitial) beats reliable and exports.
            { new ParsedBunch { IsPartial = true, PartialInitial = false }, BunchType.PartialCont },
            { new ParsedBunch { IsPartial = true, PartialInitial = false, IsReliable = true }, BunchType.PartialCont },
            { new ParsedBunch { IsPartial = true, PartialInitial = false, HasPackageMapExports = true }, BunchType.PartialCont },
            // Partial-initial fragments are NOT continuation — fall through to exports/reliable.
            { new ParsedBunch { IsPartial = true, PartialInitial = true, IsReliable = true }, BunchType.ActorReliable },
            { new ParsedBunch { IsPartial = true, PartialInitial = true, HasPackageMapExports = true }, BunchType.GUIDExport },
            // Exports / must-map GUIDs (either flag) beat reliable.
            { new ParsedBunch { HasPackageMapExports = true }, BunchType.GUIDExport },
            { new ParsedBunch { HasMustMapGuids = true }, BunchType.GUIDExport },
            { new ParsedBunch { HasPackageMapExports = true, IsReliable = true }, BunchType.GUIDExport },
            { new ParsedBunch { HasPackageMapExports = true, HasMustMapGuids = true, IsReliable = true }, BunchType.GUIDExport },
            // Reliable data bunch.
            { new ParsedBunch { IsReliable = true }, BunchType.ActorReliable },
            // A complete partial (initial+final) is a self-contained reliable bunch.
            { new ParsedBunch { IsReliable = true, IsPartial = true, PartialInitial = true, PartialFinal = true }, BunchType.ActorReliable },
            // Everything else.
            { new ParsedBunch(), BunchType.ActorUpdate },
            { new ParsedBunch { IsPaused = true }, BunchType.ActorUpdate },
        };

        [Theory]
        [MemberData(nameof(Combos))]
        public void Classify_FlagCombos(ParsedBunch bunch, BunchType expected)
        {
            Assert.Equal(expected, BunchTypeClassifier.Classify(bunch));
            Assert.Equal(expected, bunch.Kind); // property delegates to the classifier
        }

        // ─── Wire round-trip: PacketParser must populate the same flags ─────────

        /// <summary>Build a full S→C packet containing a single bunch with the given flags.</summary>
        private static ParsedBunch ParseSingleBunchBunch(
            bool control, bool open, bool close, bool reliable, bool exports, bool mustMap, bool partial, bool initial)
        {
            var w = new Ue5BitWriter();

            // Outer header (38 bits) — padding, not read by the parser.
            w.WriteBits(0u, PacketParser.OuterHdrBits);
            // Packed header (32 bits): hist=(0)+1, ack=0, seq=0.
            w.WriteUInt32(0u);
            // History words: hist_word_count derived from low nibble (0 => 1 word).
            w.WriteUInt32(0xDEADBEEF);
            // AoC custom field (48 bits).
            w.WriteBits(0u, PacketParser.CustomFieldBits);
            // PacketInfo: absent (hpi=0). Per the 2026-09-13 hsf-gate fix the ServerFrame
            // bit exists ONLY when PacketInfo is present, so no second bit is written here.
            w.WriteBit(0);

            // Bunch header (mirror of ActorBuilder.WriteBunchHeader / ParseBunchHeader).
            w.WriteBit(control ? 1 : 0);
            if (control)
            {
                w.WriteBit(open ? 1 : 0);
                w.WriteBit(close ? 1 : 0);
                if (close) w.WriteSerializeInt(0, 15);
            }
            w.WriteBit(0);                            // is_paused
            w.WriteBit(reliable ? 1 : 0);
            w.WriteSip(3);                            // ch_idx
            w.WriteBit(exports ? 1 : 0);              // has_package_map_exports
            w.WriteBit(mustMap ? 1 : 0);              // has_must_map_guids
            w.WriteBit(partial ? 1 : 0);
            if (reliable) w.WriteSerializeInt(1, PacketParser.MaxChSeq);
            if (partial)
            {
                w.WriteBit(initial ? 1 : 0);          // partial_initial
                w.WriteBit(0);                        // partial_has_comp_export
                w.WriteBit(0);                        // partial_final
            }
            if (reliable || open)
            {
                w.WriteBit(1);                        // static_name: hardcoded
                w.WriteSip(102);                      // EName index
            }
            w.WriteSerializeInt(0u, PacketParser.MaxPktBits); // bunch_data_bits = 0

            w.AddTermination();
            ParsedPacket? p = PacketParser.ParsePacket(w.ToArray(), PacketDirection.ServerToClient);
            Assert.NotNull(p);
            Assert.Single(p!.Bunches);
            return p.Bunches[0];
        }

        [Fact]
        public void ParsePacket_ControlOpenReliable_ClassifiesActorOpen()
        {
            ParsedBunch b = ParseSingleBunchBunch(control: true, open: true, close: false,
                reliable: true, exports: false, mustMap: false, partial: false, initial: false);
            Assert.True(b.IsControl && b.IsOpen && b.IsReliable);
            Assert.Equal(BunchType.ActorOpen, b.Kind);
        }

        [Fact]
        public void ParsePacket_ReliableData_ClassifiesActorReliable()
        {
            ParsedBunch b = ParseSingleBunchBunch(control: false, open: false, close: false,
                reliable: true, exports: false, mustMap: false, partial: false, initial: false);
            Assert.Equal(BunchType.ActorReliable, b.Kind);
        }

        [Fact]
        public void ParsePacket_UnreliableData_ClassifiesActorUpdate()
        {
            ParsedBunch b = ParseSingleBunchBunch(control: false, open: false, close: false,
                reliable: false, exports: false, mustMap: false, partial: false, initial: false);
            Assert.Equal(BunchType.ActorUpdate, b.Kind);
        }

        [Fact]
        public void ParsePacket_PartialContinuation_ClassifiesPartialCont()
        {
            ParsedBunch b = ParseSingleBunchBunch(control: false, open: false, close: false,
                reliable: true, exports: true, mustMap: false, partial: true, initial: false);
            Assert.Equal(BunchType.PartialCont, b.Kind);
        }

        [Fact]
        public void ParsePacket_PartialInitialWithExports_ClassifiesGUIDExport()
        {
            ParsedBunch b = ParseSingleBunchBunch(control: false, open: false, close: false,
                reliable: true, exports: true, mustMap: false, partial: true, initial: true);
            Assert.Equal(BunchType.GUIDExport, b.Kind);
        }
    }
}
