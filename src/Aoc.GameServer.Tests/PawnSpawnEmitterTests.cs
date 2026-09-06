using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// F3 (2026-08-30): validation of the capture-aligned pawn ActorOpen emitter
    /// (<see cref="PawnV3BlockGenerator"/>). The emitter mirrors the genuine pawn open decoded in
    /// <c>PawnSpawnTopologyTests</c>: export section (archetype + PersistentLevel + 6 component
    /// GUID→path entries) → SNA → 127-bit residual → S0 block → B1..B9 sub-object blocks →
    /// appearance stably block. No ClassObj references and no class-export chains (the genuine pawn
    /// format resolves each sub-object's class from the export section), so the open fits the single
    /// bunch 8191-bit BunchDataBits cap. The stably-named payloads (genuine 153/18/1563 bits) are
    /// emitted as SIP(0) — CDO defaults, no captured bytes.
    ///
    /// These tests validate the genuine WIRE STRUCTURE the real client parses; they do not compare
    /// against captured fixtures (standing Option-2 no-captured-bytes rule).
    /// </summary>
    public class PawnSpawnEmitterTests
    {
        // Genuine SNA residual width (PawnSpawnTopologyTests: ResidualStart=680, V3Start=807).
        private const int ResidualBits = 127;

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

        private static readonly ulong ArchetypeObj = SpawnEmitters.PawnClassArchetypeObj;
        private static readonly ulong LevelObj = SpawnEmitters.PcLevelObj;

        [Fact]
        public void Emit_WithExports_FitsSingleBunchCap()
        {
            PlayerNetGuidBlock block = Block();
            const uint serverId = 60;
            SpawnProfile profile = new SpawnProfile { ServerId = serverId, SpawnX = -77766.4, SpawnY = 61657.8, SpawnZ = 1595.2 };

            byte[] emit = PawnV3BlockGenerator.Build(block.Pawn, serverId, SpawnEmitters.RandomHash(block.Pawn), profile, block, out int payloadBits, includeExports: true);

            // Single-bunch cap: the genuine pawn open is ~9700 bits on the real server (split across
            // 5 packets); our zeroed-payload emit must fit in one 8191-bit bunch.
            Assert.True(payloadBits > 7000, $"payload {payloadBits} too small — block stream missing");
            Assert.True(payloadBits <= 8191, $"pawn payload {payloadBits} exceeds the 8191-bit BunchDataBits cap");
            Assert.True(emit.Length * 8 >= payloadBits, "ToArray pads to a byte boundary");
        }

        [Fact]
        public void Emit_SnaIdentitiesAndLocation()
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

            // Transform: location round-trips through the MAIN codec.
            Assert.Equal(profile.SpawnX, sna.Transform.Location.X, 6);
            Assert.Equal(profile.SpawnY, sna.Transform.Location.Y, 6);
            Assert.Equal(profile.SpawnZ, sna.Transform.Location.Z, 6);

            // SNA does NOT consume the whole payload — residual + block stream follow.
            Assert.True(r.Position < payloadBits, "SNA unexpectedly consumed the entire payload");
        }

        [Fact]
        public void Emit_BlockStreamWalk()
        {
            PlayerNetGuidBlock block = Block();
            const uint serverId = 60;
            SpawnProfile profile = new SpawnProfile { ServerId = serverId, SpawnX = -77766.4, SpawnY = 61657.8, SpawnZ = 1595.2 };

            // includeExports:false so the SNA sits at bit 0; the block stream is byte-identical to
            // the exported variant (exports are a prefix, not interleaved with the SNA/blocks).
            byte[] emit = PawnV3BlockGenerator.Build(block.Pawn, serverId, SpawnEmitters.RandomHash(block.Pawn), profile, block, out int payloadBits, includeExports: false);

            Ue5BitReader r = new Ue5BitReader(emit, payloadBits);
            r.SetBunchEnd(payloadBits);
            SpawnHeaderReader.ReadSerializeNewActor(ref r);   // consume SNA
            r.Position += ResidualBits;                       // skip SNA-caller residual

            // S0 block: [bHasRepLayout=1][bIsActor=0] + 64-bit content hash + 8-bit tail (no GUID).
            Assert.Equal(1, r.ReadBit());
            Assert.Equal(0, r.ReadBit());
            r.Position += 64 + 8;
            int afterS0 = r.Position;

            // 9 sub-object blocks, in capture order. Per-block table: isStably + tail length.
            // Stably-named (B5/B7/B9) carry [bStablyNamed=1][SIP(N)] + N zero bits; the SIP
            // must match the capture-const length (153/18/1563) or the walker desyncs.
            ulong[] expected = {
                block.PlayerState, block.Pawn, block.PlayerState, block.AlignmentComponent,
                block.InteractInfo, block.BaseCharacterInfo, block.CombatComponent,
                block.AbilityComponent, block.StatsComponent,
            };
            int[] tails = { 17, 6, 76, 378 + 168, 0, 26 + 150 + 82, 0, 219, 0 };
            bool[] isStably = { false, false, false, false, true, false, true, false, true };
            ulong[] stablyLength = { 0, 0, 0, 0, 153, 0, 18, 0, 1563 };
            (int Rep, int Actor)[] headers =
            [
                (0, 0), (0, 0), (0, 0), (1, 0), (1, 0), (1, 0), (1, 0), (1, 0), (0, 0)
            ];

            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(headers[i].Rep, r.ReadBit());
                Assert.Equal(headers[i].Actor, r.ReadBit());
                FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
                Assert.Equal(expected[i], g.ObjectId);
                Assert.Equal(serverId, g.ServerId);

                if (isStably[i])
                {
                    Assert.Equal(1, r.ReadBit());
                    ulong? sip = r.ReadSip();
                    Assert.True(sip.HasValue);
                    Assert.Equal(stablyLength[i], sip.Value);
                    r.Position += (int)sip.Value;
                }
                else
                {
                    r.Position += tails[i];
                }
            }

            // Block stream closes at the payload end. No appearance block (capture-validated).
            Assert.Equal(payloadBits, r.Position);
        }
    }
}
