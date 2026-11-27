using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// r107: the PS-open [1][1] root block writing PlayerNamePrivate (the 3D pawn nametag).
    ///
    /// LAW (docs/RUNBOOK-trace-r107-ps.md + the r107 v81d fixture-replay decode): the GENUINE PS
    /// open (replay_data.bin ch129 = the byte-identical client ch193 delivery, NetGUID
    /// 10341528/60/1860730596) is read as exports + SerializeNewActor and NOTHING else — zero
    /// ReadContentBlockHeader/PAY events, zero property narration, no error (Goblin ch169's root
    /// block on the same trace shows the events our PS stream never produced). The name therefore
    /// never rides the genuine PS wire; this block is an INTRODUCED write (PlayerNamePrivate is
    /// CPF_Net per the client dump, so the r43 invalid-field gate is satisfied). The walk payload
    /// reuses the proven wB chain grammar: [flag0][SIP visit-ordinal][FString][SIP0] — no per-entry
    /// length fields; the client's RepLayout walk sizes the FString. The visit ordinal itself is
    /// live-arbitrated (23/24 candidates) — these tests pin the FORM, not the number.
    /// </summary>
    public class PlayerStateNameChainTests
    {
        private const ulong PsObj = 10341528UL;
        private const uint Srv = 60;
        private const uint Rnd = 1860730596;

        private static byte[] Build(bool gate, uint ordinal, string name, out int payloadBits)
        {
            SpawnProfile profile = new()
            {
                CharacterName = name,
                PsNameWrite = gate,
                PsNameVisitOrdinal = ordinal,
            };
            return PlayerStateV3BlockGenerator.Build(PsObj, Srv, Rnd, profile, default(PlayerNetGuidBlock), out payloadBits);
        }

        /// <summary>Mirrors Ue5BitWriter.WriteSip's 7-bit LSB-continuation packing.</summary>
        private static int SipBits(ulong value)
        {
            int bits = 0;
            do { value >>= 7; bits += 8; } while (value > 0);
            return bits;
        }

        [Fact]
        public void GateOff_PayloadIsExportsPlusSna_NothingMore()
        {
            byte[] off = Build(gate: false, 23, "boonthug", out int offBits);

            // exports (arch+level+ps per SpawnEmitters) + SNA (3 raw 128-bit GUIDs + 4 has-bits).
            var exportsOnly = new Ue5BitWriter(128);
            FIntrepidNetworkGUID psGuid = new() { ObjectId = PsObj, ServerId = Srv, Randomizer = Rnd };
            List<ExportEntry> exports = SpawnEmitters.BuildPlayerStateExportEntries(psGuid, Array.Empty<FIntrepidNetworkGUID>());
            PackageMapExporter.WriteExportSection(exportsOnly, exports.ToArray());
            Assert.Equal(exportsOnly.BitPosition + 388, offBits);

            // The SNA triple decodes at the export boundary.
            var r = new Ue5BitReader(off, offBits);
            r.Position = exportsOnly.BitPosition;
            Assert.Equal(PsObj, IntrepidNetGuid.Read(ref r).ObjectId);
            Assert.Equal(SpawnEmitters.PsArchetypeObj, IntrepidNetGuid.Read(ref r).ObjectId);
            Assert.Equal(SpawnEmitters.PcLevelObj, IntrepidNetGuid.Read(ref r).ObjectId);
            Assert.Equal(0, r.ReadBit()); // hasLoc
            Assert.Equal(0, r.ReadBit()); // hasRot
            Assert.Equal(0, r.ReadBit()); // hasScale
            Assert.Equal(0, r.ReadBit()); // hasVel
            Assert.Equal(offBits, r.Position); // the payload ends at the SNA
        }

        [Fact]
        public void GateOn_AppendsExactlyOneRootBlock_PrefixUntouched()
        {
            byte[] off = Build(gate: false, 23, "boonthug", out int offBits);
            byte[] on = Build(gate: true, 23, "boonthug", out int onBits);

            // Prefix law: the gate only APPENDS — exports + SNA stay bit-identical.
            var rOff = new Ue5BitReader(off, offBits);
            var rOn = new Ue5BitReader(on, offBits);
            for (int i = 0; i < offBits; i++)
                Assert.Equal(rOff.ReadBit(), rOn.ReadBit());

            // Exact appended size: [1][1] + SIP(chainBits) + chain.
            var chain = new Ue5BitWriter(256);
            PcRootChainEmitter.WritePsNameChain(chain, 23, "boonthug");
            Assert.Equal(offBits + 2 + SipBits((ulong)chain.BitPosition) + chain.BitPosition, onBits);
        }

        [Theory]
        [InlineData(23)]
        [InlineData(24)]
        [InlineData(130)] // >127 forces a two-byte SIP continuation — the ordinal must not be width-baked
        public void GateOn_Chain_RoundTrips_OrdinalNameTerminator(uint ordinal)
        {
            const string name = "boonthug";
            byte[] on = Build(gate: true, ordinal, name, out int onBits);
            byte[] off = Build(gate: false, ordinal, name, out int offBits);

            var r = new Ue5BitReader(on, onBits);
            r.Position = offBits;
            Assert.Equal(1, r.ReadBit());                       // bHasRepLayout
            Assert.Equal(1, r.ReadBit());                       // bIsChannelActor
            ulong declared = r.ReadSip()!.Value;                // payload bit length

            Assert.Equal(0, r.ReadBit());                       // chain magic 0
            Assert.Equal(ordinal, r.ReadSip());                 // walk visit ordinal
            string? read = r.ReadFString();                     // [i32 len incl NUL][ascii][NUL]
            Assert.Equal(name, read);
            Assert.Equal(0UL, r.ReadSip());                     // walk terminator
            Assert.Equal(declared, (ulong)(r.Position - offBits - 2 - SipBits(declared))); // payload == chain
            Assert.Equal(onBits, r.Position);                   // exact consumption, no residue
        }

        [Fact]
        public void GateOn_LongName_RidesFullAnsiLength()
        {
            string name = new string('x', 40); // > 32-char short-string classes: the i32 length must carry it
            byte[] on = Build(gate: true, 23, name, out int onBits);
            byte[] off = Build(gate: false, 23, name, out int offBits);
            var r = new Ue5BitReader(on, onBits);
            r.Position = offBits + 2;
            r.ReadSip();                    // declared bits
            r.ReadBit();                    // magic
            r.ReadSip();                    // ordinal
            Assert.Equal(name, r.ReadFString());
            Assert.Equal(0UL, r.ReadSip());
            Assert.Equal(onBits, r.Position);
        }

        [Fact]
        public void Probe_TwoEntries_RoundTripAscending_BothCarryName()
        {
            SpawnProfile profile = new()
            {
                CharacterName = "boonthug",
                PsNameWrite = true,
                PsNameVisitOrdinal = 28,
                PsNameVisitOrdinal2 = 29,
            };
            byte[] on = PlayerStateV3BlockGenerator.Build(PsObj, Srv, Rnd, profile, default(PlayerNetGuidBlock), out int onBits);
            byte[] off = Build(gate: false, 28, "boonthug", out int offBits);

            var r = new Ue5BitReader(on, onBits);
            r.Position = offBits;
            Assert.Equal(1, r.ReadBit());
            Assert.Equal(1, r.ReadBit());
            r.ReadSip();                        // declared payload bits
            Assert.Equal(0, r.ReadBit());
            Assert.Equal(28UL, r.ReadSip());    // first entry
            Assert.Equal("boonthug", r.ReadFString());
            Assert.Equal(29UL, r.ReadSip());    // probe entry (strictly ascending)
            Assert.Equal("boonthug", r.ReadFString());
            Assert.Equal(0UL, r.ReadSip());     // terminator
            Assert.Equal(onBits, r.Position);
        }

        [Fact]
        public void Probe_SecondOrdinalNotAboveFirst_IsIgnored()
        {
            SpawnProfile p1 = new() { CharacterName = "boonthug", PsNameWrite = true, PsNameVisitOrdinal = 28 };
            SpawnProfile p2 = new() { CharacterName = "boonthug", PsNameWrite = true, PsNameVisitOrdinal = 28, PsNameVisitOrdinal2 = 27 };
            byte[] a = PlayerStateV3BlockGenerator.Build(PsObj, Srv, Rnd, p1, default(PlayerNetGuidBlock), out int ab);
            byte[] b = PlayerStateV3BlockGenerator.Build(PsObj, Srv, Rnd, p2, default(PlayerNetGuidBlock), out int bb);
            Assert.Equal(ab, bb); // descending probe ordinals are dropped, never emitted out of order
        }

        [Fact]
        public void GateOn_EmptyNameFallsBackToNoBlock()
        {
            byte[] on = Build(gate: true, 23, "", out int onBits);
            byte[] off = Build(gate: false, 23, "", out int offBits);
            Assert.Equal(offBits, onBits); // a nameless profile emits no write (defensive guard)
        }
    }
}
