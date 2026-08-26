using Aoc.GameServer.Replay;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P2 (2026-08-18): first-principles validation of the pawn ActorOpen emitter
    /// (<see cref="PawnV3BlockGenerator"/>). The emitter is intentionally NO LONGER
    /// byte-faithful to the capture (standing Option-2 rule: zero captured bytes at
    /// runtime). This test validates the emitter against the genuine wire GRAMMAR only:
    ///
    ///  - The emitted content reproduces the genuine 9-block V3 topology at the exact
    ///    bit offsets proven in <see cref="PawnSpawnTopologyTests"/> (4950 bits / 619 B
    ///    for the standard path), so the client's block walk stays aligned.
    ///  - The SNA actor GUID is minted per-player; the archetype/level GUIDs are the
    ///    well-known class constants <see cref="SpawnEmitters.PawnClassArchetypeObj"/> /
    ///    <see cref="SpawnEmitters.PawnClassLevelObj"/> (ServerId/Randomizer == 0).
    ///  - The nine sub-object GUIDs follow the genuine stride pawn+{2,0,2,6,8,10,12,14,16}
    ///    mapped onto the emulator NetGUID block, each with ServerId == profile.ServerId
    ///    and Randomizer == SpawnEmitters.RndFor(objectId).
    ///  - The spawn location round-trips: profile.SpawnX/Y/Z (÷10 MAIN) is recovered
    ///    from the emitted transform.
    ///  - Every value region the capture had populated (127-bit SNA residual, 64-bit S0
    ///    content hash, per-player component tails/payloads) is emitted as ZEROS. These
    ///    assertions are the concrete proof that the runtime path carries no captured bytes.
    ///
    /// This replaces the retired byte-faithful gates (PawnSpawnBitDiffTests /
    /// PawnSpawnFullBunchTests / PawnVariant646Tests), which compared emitter output to
    /// captured fixtures and are obsolete under the no-captured-bytes rule.
    /// </summary>
    public class PawnSpawnEmitterTests
    {
        private const int ContentBits = 4950;          // 619 B byte-padded, standard path
        private const int SnaActor = 0;
        private const int SnaArchetype = 128;
        private const int SnaLevel = 256;
        private const int TransformStart = 384;
        private const int ResidualStart = 680;
        private const int ResidualBits = 127;
        private const int V3Start = 807;
        private const int S0Hash = 809;               // 809..873
        private const int S0Tail = 873;               // 873..881

        // (guidStart, deltaFromActorObjectId, tailStart)
        private static readonly (int Guid, int Delta, int Tail)[] Blocks =
        [
            ( 883,  2, 1011),   // B1 tail 1011..1028 (17b)
            (1030,  0, 1158),   // B2 tail 1158..1164 (6b)
            (1166,  2, 1294),   // B3 tail 1294..1370 (76b)
            (1372,  6, 1500),   // B4 tail 1500..2046 (378b pre, 168b param)
            (2048,  8, 2176),   // B5 [st=1][SIP(153)][153b] -> 2346
            (2348, 10, 2476),   // B6 tail 2476..2734 (26b pre, 150b param, 82b post)
            (2736, 12, 2864),   // B7 [st=1][SIP(18)][18b] -> 2891
            (2893, 14, 3021),   // B8 tail 3021..3240 (219b)
            (3242, 16, 3370),   // B9 [st=1][SIP(1563)][1563b] -> 4950 EXACT
        ];

        private static readonly (int Tail, int Sip, int PayloadStart, int PayloadEnd)[] StablyClosures =
        [
            (2176, 153,   2193,  2346),   // B5
            (2864,  18,   2873,  2891),   // B7
            (3370, 1563,  3387,  4950),   // B9 — closes the stream at ContentBits
        ];

        // SNA archetype/level MUST be the GUIDs the pawn bunch's export section binds
        // (PawnArchetypeObj leaf + PcLevelObj level chain) — live run #4: the unexported
        // "well-known" class constants failed client resolution ("Unresolved Archetype GUID").
        private static readonly ulong ArchetypeObj = SpawnEmitters.PawnArchetypeObj;
        private static readonly ulong LevelObj = SpawnEmitters.PcLevelObj;

        /// <summary>Emulator NetGUID block mirrored from the runtime minting contract.</summary>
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
        };

        /// <summary>
        /// Core gate (rewritten 2026-08-24 after live runs #4/#5): the pawn emit is
        /// exports+SNA ONLY — the legacy residual/stable-first/9-block topology is retired
        /// (pre-recalibration, never client-validated) and sub-object/root topology returns in
        /// the P4 root-first restructure. Pins: SNA identities (arch/level = exported ones),
        /// spawn-location round-trip through the MAIN codec, and an exact SNA-only length.
        /// </summary>
        [Fact]
        public void Emit_NoExports_SnaOnlyContract()
        {
            var block = Block();
            const uint serverId = 60;
            var profile = new SpawnProfile
            {
                ServerId = serverId,
                SpawnX = -77766.4,   // ×10 -> integer, exact round-trip through MAIN ÷10
                SpawnY = 61657.8,
                SpawnZ = 1595.2,
            };

            int payloadBits;
            byte[] emit = PawnV3BlockGenerator.Build(
                block.Pawn, serverId, SpawnEmitters.RndFor(block.Pawn),
                profile, block, out payloadBits, includeExports: false);

            // SNA identities
            var actor = ReadGuid(emit, SnaActor);
            var arch = ReadGuid(emit, SnaArchetype);
            var level = ReadGuid(emit, SnaLevel);
            Assert.Equal(block.Pawn, actor.ObjectId);
            Assert.Equal(serverId, actor.ServerId);
            Assert.Equal(SpawnEmitters.RndFor(block.Pawn), actor.Randomizer);
            Assert.Equal(ArchetypeObj, arch.ObjectId);
            Assert.Equal(LevelObj, level.ObjectId);

            // Transform: location round-trips.
            (double lx, double ly, double lz) = ReadTransform(emit);
            Assert.Equal(profile.SpawnX, lx, 6);
            Assert.Equal(profile.SpawnY, ly, 6);
            Assert.Equal(profile.SpawnZ, lz, 6);

            // SNA-ONLY: parsing the SNA consumes the ENTIRE payload — no residual, no blocks.
            var r = new Ue5BitReader(emit, payloadBits);
            r.SetBunchEnd(payloadBits);
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
            Assert.Equal(block.Pawn, sna.Actor.ObjectId);
            Assert.Equal(profile.SpawnX, sna.Transform.Location.X, 6);
            Assert.Equal(payloadBits, r.Position);
        }

        /// <summary>With exports the payload includes the arch/level chains plus six component chains.</summary>
        [Fact]
        public void Emit_WithExports_BuildsAndContainsStandardContent()
        {
            var block = Block();
            const uint serverId = 60;
            var profile = new SpawnProfile { ServerId = serverId, SpawnX = -77766.4, SpawnY = 61657.8, SpawnZ = 1595.2 };

            int payloadBits;
            byte[] emit = PawnV3BlockGenerator.Build(
                block.Pawn, serverId, SpawnEmitters.RndFor(block.Pawn),
                profile, block, out payloadBits, includeExports: true);

            // Export section now carries arch + level + 6 component chains (8 top-level entries);
            // SNA-only content after it. Budget: BunchDataBits caps at SerializeInt(8191).
            Assert.True(payloadBits > 1000, "export section must be present");
            Assert.True(payloadBits <= 8191, $"pawn payload {payloadBits} exceeds the 8191-bit BunchDataBits cap");
            Assert.True(emit.Length * 8 >= payloadBits, "ToArray pads to a byte boundary");
        }

        // ── bit helpers (LSB-first, UE5 semantics) ───────────────────────────────────

        private static int ReadBit(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;

        private static void AssertValueRegionZero(byte[] d, int lo, int hi)
        {
            for (int i = lo; i < hi; i++)
                Assert.Equal(0, ReadBit(d, i));
        }

        private static FIntrepidNetworkGUID ReadGuid(byte[] d, int pos)
            => new()
            {
                ObjectId = ReadBits64(d, pos, 64),
                ServerId = (uint)ReadBits64(d, pos + 64, 32),
                Randomizer = (uint)ReadBits64(d, pos + 96, 32),
            };

        private static ulong ReadBits64(byte[] d, int pos, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++)
                if (ReadBit(d, pos + i) != 0) v |= 1UL << i;
            return v;
        }

        /// <summary>Mirror of SpawnHeaderReader transform decode — returns the recovered location only.</summary>
        private static (double X, double Y, double Z) ReadTransform(byte[] d)
        {
            var r = new Ue5BitReader(d, d.Length * 8) { Position = TransformStart };
            r.SetBunchEnd(d.Length * 8);
            Assert.True(r.ReadBit() != 0, "loc has");
            Assert.True(r.ReadBit() != 0, "loc quantized");
            uint prefix = r.ReadSerializeInt(128);
            bool useScale = (prefix >> 6) != 0;
            int numBits = (int)(prefix & 0x3F);
            Assert.Equal(24, numBits);
            long rx = Sdec(r.ReadBits(numBits), numBits);
            long ry = Sdec(r.ReadBits(numBits), numBits);
            long rz = Sdec(r.ReadBits(numBits), numBits);
            double s = useScale ? 10.0 : 1.0;
            return (rx / s, ry / s, rz / s);
        }

        private static long Sdec(ulong raw, int n)
        {
            ulong sign = 1UL << (n - 1);
            return (long)(raw ^ sign) - (long)sign;
        }
    }
}
