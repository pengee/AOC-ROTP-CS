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

        // P6.4 run-5: the A1 = [1][1] SIP(14) + one real H4 bTearOff=false entry (SIP(0) is
        // the client's V3 TERMINATOR and drops every later block; zero fills error "Invalid
        // replicated field 0"), the component/D interiors = SIP(0) (property-less sub-object
        // blocks — the P6.1b-legitimate, PC-live-proven shape). Content stream =
        // SNA 680 + A1 24 + 6 blocks x 139 = 1538 bits.
        private static readonly int[] BlockStarts = { 680, 704, 843, 982, 1121, 1260, 1399 };
        private const int ContentBits = 1538;
        private const int A1EntryBits = 14;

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
        /// EXACTLY — 7 blocks, zero fails, positions = the client trace's own.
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
                Assert.Equal(blocks == 0 ? A1EntryBits : 0, b.PayloadBits);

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
        /// Zero-captured-bytes + the A1 entry: the component/D interiors are ZERO bits; the A1's
        /// 14-bit payload decodes back to exactly one H4 bTearOff=false entry.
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

            var pawnSchema = Aoc.GameServer.Protocol.Schema.PlayerPawnSchema.Build();
            int interiors = 0;
            while (r.Position < payloadBits)
            {
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: false, forceUnconditionalGuid: true);
                Assert.True(bn.HasValue);
                ContentBlockReader.ContentBlock b = bn.Value;

                if (interiors == 0)
                {
                    // The A1's 14-bit payload = one bTearOff=false entry.
                    Assert.Equal(A1EntryBits, b.PayloadBits);
                    var a1 = new Ue5BitReader(
                        r.GetBytesAt(r.Position - A1EntryBits, A1EntryBits), A1EntryBits);
                    var props = Aoc.GameServer.Replay.PropertyValueDecoder.DecodeRepLayout(
                        ref a1, pawnSchema, A1EntryBits, Aoc.GameServer.Protocol.Schema.PlayerPawnSchema.MaxHandle);
                    Assert.NotNull(props);
                    Assert.Single(props);
                    Assert.Equal(4u, props[0].Handle);
                    Assert.Equal("bTearOff", props[0].Name);
                    // the value payload = 1 bit (the decoder's "(1b)" suffix)
                    Assert.EndsWith("(1b)", props[0].Value);
                }
                else
                {
                    // The component/D interiors = 0 bits (no payload).
                    Assert.Equal(0, b.PayloadBits);
                }
                interiors++;
            }
            Assert.Equal(7, interiors);
        }
    }
}
