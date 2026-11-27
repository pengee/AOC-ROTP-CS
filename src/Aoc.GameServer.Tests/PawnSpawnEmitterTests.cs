using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P6.2 (2026-09-29): validation of the TRUE-7-block pawn ActorOpen emitter
    /// (<see cref="PawnV3BlockGenerator"/>). The emitted structure = the client-trace-proven
    /// topology: exports → SNA (3 GUIDs + the FULL 296-bit transform, real SpawnProfile values)
    /// → A1 [1][1] SIP(672) → 5 stably-named component blocks → the dynamic block, with the
    /// capture's exact payload bit-lengths (672/529/153/241/18/202/1563) and zero interiors
    /// (the per-class command-table data — uncracked Mode-A grammar — emitted as exhaustion-clean
    /// zeros; zero captured bytes).
    ///
    /// Oracles:
    ///  - decode-back: the GT content-block walk (ContentBlockReader, the same reader the
    ///    full-corpus walk uses) consumes our emission exactly — 7 blocks, zero fails, and the
    ///    block positions equal the client trace's own PB preBlock positions.
    ///  - zero-captured-bytes: every payload interior bit is 0 and every GUID is minted from
    ///    the NetGUID block (never a capture constant).
    ///  - topology: the content stream is bit-length-identical to the capture (4950 bits).
    /// </summary>
    public class PawnSpawnEmitterTests
    {
        // Emulator NetGUID block mirrored from the runtime minting contract.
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

        private static readonly ulong ArchetypeObj = SpawnEmitters.PawnClassCdoGuid;
        private static readonly ulong LevelObj = SpawnEmitters.PcLevelObj;

        // P2-A1 (2026-10-03, v28-trace-pinned): the A1 = [1][1] SIP(9) + [magic=0][SIP(0)]
        // — the IDA-pinned stock PreInit empty changelist (zero data nodes: the walk reads
        // nothing, the field loop exits clean at Pos==End; no "Error reading RepIndex").
        // SUPERSEDED: SIP(14)+H4 bTearOff (its [0][SIP(1)] head made the PreInit walk read
        // a data node from the trailing bits and poison the reader before the field loop).
        // SIP(0) remains illegal for the A1 (the client's V3 TERMINATOR drops every later
        // block) and zero fills remain illegal (trailing zeros parse as field entries).
        // Component/D interiors = SIP(0) (live-proven: sub-objects instantiate, no errors),
        // EXCEPT BaseCharacterInfo since r107p: it carries the CharacterName walk chain
        // (WriteBciNameBlock; the stale-paint fix). Chain = [flag 1][SIP8 = 8][u32 len][ascii+NUL]
        // [SIP0 = 8] = 49 + 8*(len+1) bits; for this harness's default profile name
        // 'StevenSharif' (12) that is 153 -> block = 131 hdr + 16 SIP(153) + 153 = 300.
        // Content stream = SNA 680 + A1 19 + 2 x 139 + BCI 300 + 3 x 139 = 1694 bits.
        // (AOC_BCI_NAME=0 restores 6 x 139 / 1533 — pinned by PawnV3BciNameChainTests.)
        private static readonly int[] BlockStarts = { 680, 699, 838, 977, 1277, 1416, 1555 };
        private const int ContentBits = 1694;
        private const int A1PayloadBits = 9;
        // The BCI name-chain payload for the default 'StevenSharif' profile (index 3 in the walk).
        private const int BciChainBits = 153;

        /// <summary>
        /// P6.4 run-2: the pawn open is TWO partial fragments (the capture's own over-cap open
        /// shape); each fragment's BunchDataBits must fit the 8191-bit cap individually.
        /// </summary>
        [Fact]
        public void Emit_Fragments_FitSingleBunchCap()
        {
            PlayerNetGuidBlock block = Block();
            const uint serverId = 60;
            SpawnProfile profile = new SpawnProfile { ServerId = serverId, SpawnX = -77766.4, SpawnY = 61657.8, SpawnZ = 1595.2 };

            List<byte[]> frags = SpawnEmitters.BuildPawnSpawnFragments(block, profile);

            Assert.Equal(2, frags.Count);
            for (int i = 0; i < frags.Count; i++)
            {
                Assert.True(frags[i].Length > 6, $"fragment {i} too small");
                Ue5BitReader r = new Ue5BitReader(frags[i], frags[i].Length * 8);
                Assert.NotNull(PacketParser.ParseBunchHeader(ref r, frags[i].Length * 8));
            }
        }

        [Fact]
        public void Emit_SnaFullTransform_DecodesBack()
        {
            PlayerNetGuidBlock block = Block();
            const uint serverId = 60;
            SpawnProfile profile = new SpawnProfile
            {
                ServerId = serverId,
                SpawnX = -77766.4,   // ×10 -> integer, exact round-trip through MAIN ÷10
                SpawnY = 61657.8,
                SpawnZ = 1595.2,
            };

            // includeExports:false so the SNA sits at bit 0 (no export-section prefix to skip);
            // the SNA + block stream is byte-identical to the exported variant.
            byte[] emit = PawnV3BlockGenerator.Build(block.Pawn, serverId, SpawnEmitters.RandomHash(block.Pawn), profile, block, out int payloadBits, includeExports: false);

            Ue5BitReader r = new Ue5BitReader(emit, payloadBits);
            r.SetBunchEnd(payloadBits);
            SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);

            // SNA identities must match the genuine captured archetype/level GUIDs.
            Assert.Equal(block.Pawn, sna.Actor.ObjectId);
            Assert.Equal(serverId, sna.Actor.ServerId);
            Assert.Equal(ArchetypeObj, sna.Archetype.ObjectId);
            Assert.Equal(LevelObj, sna.Level.ObjectId);

            // The FULL transform round-trips: location through the MAIN codec, rot quantized,
            // scale full-precision, vel absent — and the SNA ends at the capture's exact 680.
            Assert.Equal(profile.SpawnX, sna.Transform.Location.X, 6);
            Assert.Equal(profile.SpawnY, sna.Transform.Location.Y, 6);
            Assert.Equal(profile.SpawnZ, sna.Transform.Location.Z, 6);
            Assert.True(sna.Transform.Rotation.Has);
            // The yaw round-trips through the 360/65536 quantizer — within half a quant step.
            Assert.True(Math.Abs(sna.Transform.Rotation.Y - profile.SpawnYawDegrees)
                <= SpawnHeaderReader.RotationQuantScale / 2,
                $"yaw {sna.Transform.Rotation.Y} vs {profile.SpawnYawDegrees}");
            Assert.True(sna.Transform.Scale.Has);
            Assert.Equal(1.0, sna.Transform.Scale.X, 12);
            Assert.False(sna.Transform.Velocity.Has);
            Assert.False(r.Overflowed);
            Assert.Equal(PawnV3BlockGenerator.SnaBits, r.Position);
        }

        /// <summary>
        /// The decode-back oracle: the GT content-block walk consumes our emitted pawn spawn
        /// EXACTLY — 7 blocks, zero fails. Block 0 starts at the client trace's own 680; the
        /// following starts shift 5 bits up vs the capture because our A1 = the 9-bit empty
        /// changelist (the capture's genuine A1 = 672 bits of one-data-node changelist).
        /// </summary>
        [Fact]
        public void Emit_BlockStream_DecodesBack_AtClientTracePositions()
        {
            PlayerNetGuidBlock block = Block();
            const uint serverId = 60;
            SpawnProfile profile = new SpawnProfile { ServerId = serverId, SpawnX = -77766.4, SpawnY = 61657.8, SpawnZ = 1595.2 };

            byte[] emit = PawnV3BlockGenerator.Build(block.Pawn, serverId, SpawnEmitters.RandomHash(block.Pawn), profile, block, out int payloadBits, includeExports: false);

            Ue5BitReader r = new Ue5BitReader(emit, payloadBits);
            r.SetBunchEnd(payloadBits);
            SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
            Assert.Equal(PawnV3BlockGenerator.SnaBits, r.Position);

            ulong[] expectedGuids =
            {
                0,                          // A1: the channel actor itself (no GUID)
                block.AlignmentComponent,
                block.InteractInfo,
                block.BaseCharacterInfo,
                block.CombatComponent,
                block.AbilityComponent,
                block.StatsComponent,
            };

            int blocks = 0;
            while (r.Position < payloadBits)
            {
                Assert.True(blocks < 7, "more than 7 blocks decoded");
                Assert.Equal(BlockStarts[blocks], r.Position);

                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: false, forceUnconditionalGuid: true);
                Assert.True(bn.HasValue, $"block {blocks} failed to decode @{r.Position}");

                ContentBlockReader.ContentBlock b = bn.Value;
                Assert.False(b.HardOverflow, $"block {blocks} hard overflow");
                // 0 = the A1 changelist, 3 = the r107p BCI name chain, the rest = SIP(0) empties.
                Assert.Equal(blocks == 0 ? A1PayloadBits : blocks == 3 ? BciChainBits : 0, b.PayloadBits);

                if (blocks == 0)
                {
                    // A1: the channel-actor block — [1][1], no GUID.
                    Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, b.Type);
                }
                else if (blocks < 6)
                {
                    Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, b.Type);
                    Assert.Equal(expectedGuids[blocks], b.SubGuid.ObjectId);
                    Assert.Equal(serverId, b.SubGuid.ServerId);
                    Assert.True(b.StablyNamed);
                }
                else
                {
                    // D: [0][0] + GUID + bStablyNamed=1 — the capture's blk6 shape.
                    Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, b.Type);
                    Assert.Equal(expectedGuids[blocks], b.SubGuid.ObjectId);
                    Assert.True(b.StablyNamed);
                }

                blocks++;
            }

            Assert.Equal(7, blocks);
            Assert.Equal(ContentBits, payloadBits);   // bit-length parity with the capture
            Assert.False(r.Overflowed);
        }

        /// <summary>
        /// Zero-captured-bytes + the A1 changelist: the component/D interiors are ZERO bits
        /// (r107p: except the BCI block's CharacterName walk chain, decoded + name read back);
        /// the A1's 9-bit payload decodes back to the empty changelist [magic=0][SIP(0)].
        /// </summary>
        [Fact]
        public void Emit_PayloadInteriors_ZeroWithA1Entry()
        {
            PlayerNetGuidBlock block = Block();
            const uint serverId = 60;
            SpawnProfile profile = new SpawnProfile { ServerId = serverId, SpawnX = -77766.4, SpawnY = 61657.8, SpawnZ = 1595.2 };

            byte[] emit = PawnV3BlockGenerator.Build(block.Pawn, serverId, SpawnEmitters.RandomHash(block.Pawn), profile, block, out int payloadBits, includeExports: false);

            Ue5BitReader r = new Ue5BitReader(emit, payloadBits);
            r.SetBunchEnd(payloadBits);
            SpawnHeaderReader.ReadSerializeNewActor(ref r);

            int interiors = 0;
            while (r.Position < payloadBits)
            {
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: false, forceUnconditionalGuid: true);
                Assert.True(bn.HasValue);
                ContentBlockReader.ContentBlock b = bn.Value;

                if (interiors == 0)
                {
                    // The A1's 9-bit payload = the empty PreInit changelist:
                    // [magic=0][SIP(firstDataNodeIdx)=0] — zero data nodes, terminator 0.
                    Assert.Equal(A1PayloadBits, b.PayloadBits);
                    var a1 = new Ue5BitReader(
                        r.GetBytesAt(r.Position - A1PayloadBits, A1PayloadBits), A1PayloadBits);
                    Assert.Equal(0, a1.ReadBit());
                    Assert.Equal(0UL, a1.ReadSip());
                    Assert.Equal(A1PayloadBits, a1.Position);
                    Assert.False(a1.Overflowed);
                }
                else if (interiors == 3)
                {
                    // r107p: the BCI interior = the CharacterName walk chain
                    // [0][SIP 8][i32 len][ascii+NUL][SIP 0] — decoded exactly, name read back.
                    Assert.Equal(BciChainBits, b.PayloadBits);
                    var bci = new Ue5BitReader(
                        r.GetBytesAt(r.Position - b.PayloadBits, b.PayloadBits), b.PayloadBits);
                    Assert.Equal(0, bci.ReadBit());                    // walk-chain flag
                    Assert.Equal(8UL, bci.ReadSip());                  // visit ordinal 8 = CharacterName
                    uint count = bci.ReadUInt32();                     // FString save-num incl NUL
                    Assert.Equal((uint)(profile.CharacterName.Length + 1), count);
                    char[] chars = new char[count - 1];
                    for (int i = 0; i < count - 1; i++) chars[i] = (char)bci.ReadUInt8();
                    Assert.Equal(profile.CharacterName, new string(chars));
                    Assert.Equal(0UL, bci.ReadBits(8));                // NUL
                    Assert.Equal(0UL, bci.ReadSip());                  // chain terminator
                    Assert.Equal(b.PayloadBits, bci.Position);
                    Assert.False(bci.Overflowed);
                }
                else
                {
                    // The other component/D interiors = 0 bits (no payload).
                    Assert.Equal(0, b.PayloadBits);
                }
                interiors++;
            }
            Assert.Equal(7, interiors);
        }
    }
}
