using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// r107p (2026-11-27): the CharacterName walk chain in the ch3 spawn-route
    /// BaseCharacterInfo block — THE self-nametag fix. The r107o x64dbg trace proved the tag
    /// is a STALE PAINT: the nameplate binds from the replicated BaseCharacterInfo record at
    /// actor-creation moments inside ch3 consumption and never repaints; the ch19 wrapper's
    /// name write lands 0.39 s after the final paint. The fix rides the name in the ch3 block
    /// (sparse visit-8-only form of the r105b live-proven Ch19WrapperEmitter block-1 law):
    ///   [1][0][BCI GUID][stably=1][SIP(chain)][chain]
    ///   chain = [0 flag][SIP 8][i32(len+1)][ascii][NUL][SIP 0]  = 49 + 8*(len+1) bits.
    ///
    /// Oracles:
    ///  - exact chain decode + name read-back for name-length variations (incl. the live
    ///    'boonthug'), full-stream exact consumption by the GT reader afterwards;
    ///  - kill-switch parity: BciNameOnRoute=false re-emits the old SIP(0) empty block
    ///    (content stream back to the pre-r107p 1533 bits, all interiors zero);
    ///  - the live fragment path (SpawnEmitters.BuildPawnSpawnFragments) stays within the
    ///    7616-bit fragment cap with the enlarged block.
    /// </summary>
    public class PawnV3BciNameChainTests
    {
        private static PlayerNetGuidBlock Block() => new()
        {
            Base = 0x01000000UL,
            PlayerController = 0x01000000UL,
            Pawn = 0x01000002UL,
            PlayerState = 0x01000004UL,
            AbilityComponent = 0x01000006UL,
            StatsComponent = 0x01000008UL,
            AlignmentComponent = 0x0100000AUL,
            CombatComponent = 0x0100000CUL,
            BaseCharacterInfo = 0x0100000EUL,
            InteractInfo = 0x01000010UL,
            Appearance = 0x01000012UL,
        };

        private static SpawnProfile Profile(string name, bool bciNameOnRoute = true) => new()
        {
            CharacterName = name,
            ServerId = 60,
            SpawnX = -77766.4,
            SpawnY = 61657.8,
            SpawnZ = 1595.2,
            BciNameOnRoute = bciNameOnRoute,
        };

        /// <summary>Chain law: flag 1 + SIP(8) 8 + u32 len 32 + (len+1) bytes + SIP(0) 8.</summary>
        private static int ChainBits(int nameLength) => 49 + 8 * (nameLength + 1);

        /// <summary>Read the SNA + the first four blocks (A1, Alignment, InteractInfo, BCI),
        /// leaving the reader positioned at the end of the BCI block.</summary>
        private static ContentBlockReader.ContentBlock WalkToBci(ref Ue5BitReader r)
        {
            SpawnHeaderReader.ReadSerializeNewActor(ref r);
            ContentBlockReader.ContentBlock? b = null;
            for (int i = 0; i < 4; i++)
            {
                b = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);
                Assert.True(b.HasValue, $"block {i} failed to decode @{r.Position}");
                Assert.False(b.Value.HardOverflow, $"block {i} hard overflow");
            }
            Assert.Equal(Block().BaseCharacterInfo, b!.Value.SubGuid.ObjectId);
            Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, b.Value.Type);
            return b.Value;
        }

        [Theory]
        [InlineData("boonthug")]                                     // the live character
        [InlineData("Z")]                                             // shortest name: chain 65, SIP 1 byte
        [InlineData("Boonthegreat")]                                 // crosses the 128-bit chain SIP
        [InlineData("a_very_long_character_name_12345")]
        public void NameChain_DecodesBack_Exact_And_StreamConsumesCleanly(string name)
        {
            PlayerNetGuidBlock block = Block();
            SpawnProfile profile = Profile(name);

            byte[] emit = PawnV3BlockGenerator.Build(block.Pawn, profile.ServerId,
                SpawnEmitters.RandomHash(block.Pawn), profile, block, out int payloadBits,
                includeExports: false);

            Ue5BitReader r = new(emit, payloadBits);
            r.SetBunchEnd(payloadBits);
            ContentBlockReader.ContentBlock bci = WalkToBci(ref r);
            int total = payloadBits;
            Assert.Equal(ChainBits(name.Length), bci.PayloadBits);

            // Exact chain decode from the payload window (same bit-extract style as the A1 pin
            // in PawnSpawnEmitterTests).
            int chainBits = bci.PayloadBits;
            Ue5BitReader p = new(r.GetBytesAt(r.Position - chainBits, chainBits), chainBits);
            Assert.Equal(0, p.ReadBit());                       // walk-chain flag
            Assert.Equal(8UL, p.ReadSip());                     // visit ordinal 8 = CharacterName
            uint count = p.ReadUInt32();                        // FString save-num incl NUL
            Assert.Equal((uint)(name.Length + 1), count);
            char[] chars = new char[count - 1];
            for (int i = 0; i < count - 1; i++) chars[i] = (char)p.ReadUInt8();
            Assert.Equal(name, new string(chars));
            Assert.Equal(0UL, p.ReadBits(8));                   // NUL
            Assert.Equal(0UL, p.ReadSip());                     // chain terminator
            Assert.Equal(chainBits, p.Position);
            Assert.False(p.Overflowed);

            // The rest of the stream (Combat, Ability, D) still consumes exactly.
            int blocks = 4;
            while (r.Position < total)
            {
                Assert.True(blocks < 7, "more than 7 blocks decoded");
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: false, forceUnconditionalGuid: true);
                Assert.True(bn.HasValue, $"block {blocks} failed to decode @{r.Position}");
                Assert.Equal(0, bn.Value.PayloadBits);          // the empties are untouched
                blocks++;
            }
            Assert.Equal(7, blocks);
            Assert.Equal(total, r.Position);
            Assert.False(r.Overflowed);
        }

        /// <summary>
        /// Kill-switch parity: with BciNameOnRoute=false the emission is the PRE-r107p stream —
        /// content bits back to 1533, BCI interior 0 bits (the old SIP(0) empty).
        /// </summary>
        [Fact]
        public void GateOff_Restores_Legacy_ZeroInterior_Stream()
        {
            PlayerNetGuidBlock block = Block();
            SpawnProfile profile = Profile("boonthug", bciNameOnRoute: false);

            byte[] emit = PawnV3BlockGenerator.Build(block.Pawn, profile.ServerId,
                SpawnEmitters.RandomHash(block.Pawn), profile, block, out int payloadBits,
                includeExports: false);

            Assert.Equal(1533, payloadBits);   // SNA 680 + A1 19 + 6 x 139

            Ue5BitReader r = new(emit, payloadBits);
            r.SetBunchEnd(payloadBits);
            SpawnHeaderReader.ReadSerializeNewActor(ref r);
            int blocks = 0;
            while (r.Position < payloadBits)
            {
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: false, forceUnconditionalGuid: true);
                Assert.True(bn.HasValue);
                Assert.Equal(blocks == 0 ? 9 : 0, bn.Value.PayloadBits);
                blocks++;
            }
            Assert.Equal(7, blocks);
            Assert.Equal(payloadBits, r.Position);
        }

        /// <summary>
        /// Gate ON vs OFF differ ONLY in the BCI block: the first 3 block headers and the last
        /// 3 blocks are identical; gate-ON = gate-OFF bits + (chain + its SIP growth).
        /// </summary>
        [Fact]
        public void GateOn_OnlyGrows_TheBciBlock()
        {
            PlayerNetGuidBlock block = Block();
            SpawnProfile on = Profile("boonthug", bciNameOnRoute: true);
            SpawnProfile off = Profile("boonthug", bciNameOnRoute: false);

            byte[] eOn = PawnV3BlockGenerator.Build(block.Pawn, 60, SpawnEmitters.RandomHash(block.Pawn),
                on, block, out int bitsOn, includeExports: false);
            byte[] eOff = PawnV3BlockGenerator.Build(block.Pawn, 60, SpawnEmitters.RandomHash(block.Pawn),
                off, block, out int bitsOff, includeExports: false);

            // BCI block growth: old 139 (SIP(0) empty) -> 131 hdr + 8 SIP(121: one group) +
            // 121 chain bits = 260 for 'boonthug'.
            int chainBits = ChainBits("boonthug".Length);
            Assert.Equal(121, chainBits);
            int bciBlockBits = 131 + 8 + chainBits;
            Assert.Equal(bitsOff - 139 + bciBlockBits, bitsOn);

            // The SNA + A1 + Alignment + InteractInfo prefix (through the BCI start at 977) is
            // identical (block starts: A1 680, Alignment 699, Interact 838, BCI 977).
            for (int i = 0; i < 977; i++)
            {
                int a = (eOn[i >> 3] >> (i & 7)) & 1;
                int b = (eOff[i >> 3] >> (i & 7)) & 1;
                Assert.Equal(a, b);
            }
            // Tail: the Combat/Ability/D blocks (1116..end in the gate-OFF stream) identical.
            int oldTailStart = 1116;
            int newTailStart = 977 + bciBlockBits;    // = 1237
            for (int i = 0; i < bitsOff - oldTailStart; i++)
            {
                int oi = oldTailStart + i, ni = newTailStart + i;
                int a = (eOn[ni >> 3] >> (ni & 7)) & 1;
                int b = (eOff[oi >> 3] >> (oi & 7)) & 1;
                Assert.Equal(a, b);
            }
        }

        /// <summary>
        /// The live emission path: the full fragment build with the enlarged BCI block still
        /// respects the 7616-bit fragment cap and every bunch header parses.
        /// </summary>
        [Fact]
        public void LiveFragments_WithNamChain_StayUnderCap()
        {
            PlayerNetGuidBlock block = Block();
            SpawnProfile profile = Profile("boonthug");

            List<byte[]> frags = SpawnEmitters.BuildPawnSpawnFragments(block, profile);

            Assert.True(frags.Count >= 2);
            foreach (byte[] f in frags)
            {
                Ue5BitReader r = new(f, f.Length * 8);
                var hdr = PacketParser.ParseBunchHeader(ref r, f.Length * 8);
                Assert.NotNull(hdr);
                Assert.True(hdr.BunchDataBits <= 7616,
                    $"fragment BDB {hdr.BunchDataBits} exceeds the MTU-safe cap");
            }
        }
    }
}
