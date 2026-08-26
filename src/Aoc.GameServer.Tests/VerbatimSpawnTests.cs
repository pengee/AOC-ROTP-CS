// Schema-driven spawn acceptance gate: verifies the generated PC / Pawn / PlayerState /
// Possession bunches are non-empty, open their channels correctly, and carry the minted
// PlayerState GUID (bit-level) so the ClientRestart PC.PlayerState link resolves.
// No captured tails or verbatim payload replay — everything is schema-generated.

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class SchemaSpawnTests
    {
        private static PlayerNetGuidBlock MakeBlock() => new PlayerNetGuidBlock { PlayerController = 16777216, Pawn = 16777218, PlayerState = 16777220 };

        private static PlayerPawnSequence BuildSequence()
        {
            SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60, CharacterName = "StevenSharif" };
            return PlayerPawnSplicer.Assemble(MakeBlock(), profile);
        }

        [Fact]
        public void PcSpawn_IsNonEmptyAndOpensChannel()
        {
            byte[] pc = BuildSequence().PcSpawn;
            Assert.True(pc.Length > 6, "PC spawn should have a bunch header + payload");
            Assert.True((pc[0] & 1) == 1, "PC ActorOpen should have bControl=1 (low bit set)");
        }

        [Fact]
        public void PawnSpawn_IsNonEmptyAndOpensChannel()
        {
            byte[] pawn = BuildSequence().PawnSpawn;
            Assert.True(pawn.Length > 6, "Pawn spawn should have a bunch header + payload");
            Assert.True((pawn[0] & 1) == 1, "Pawn ActorOpen should have bControl=1");
        }

        [Fact]
        public void PlayerStateSpawn_IsEmittedWithMintedGuidAndArchetype()
        {
            PlayerPawnSequence seq = BuildSequence();
            ulong ps = MakeBlock().PlayerState;
            uint rnd = SpawnEmitters.RndFor(ps);
            byte[] minted = MintedGuidBytes(ps, 60, rnd);

            Assert.True(seq.PlayerStateSpawn.Length > 6, "PlayerStateSpawn should be a real actor-open bunch");
            // Bit-level search for the minted PS GUID inside the actor-open.
            Assert.True(BitIndexOf(seq.PlayerStateSpawn, minted) >= 0, "minted PlayerState GUID not found in PlayerStateSpawn");
            // The archetype blueprint path must be present in the export section.
            byte[] path = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP"u8.ToArray();
            Assert.True(BitIndexOf(seq.PlayerStateSpawn, path) >= 0, "PlayerState archetype path not present in export section");
        }

        [Fact]
        public void Possession_IsSeparateBunch()
        {
            // Possession is gated OFF by default (live run #3: a raw RPC payload on the PC channel
            // is parsed as V3 content blocks by the delta-mode channel and fails the bunch).
            // With AOC_SEND_POSSESSION=1 it must still be its own separate bunch.
            byte[] possession = BuildSequence().Possession;
            if (Environment.GetEnvironmentVariable("AOC_SEND_POSSESSION") != "1")
            {
                Assert.Empty(possession);
                return;
            }
            Assert.True(possession.Length > 0, "Possession is a separate bunch (not embedded in PC ActorOpen)");
        }

        [Fact]
        public void AllBunches_ReturnsFiveDistinctPayloads()
        {
            PlayerPawnSequence seq = BuildSequence();
            Assert.Equal(5, seq.AllBunches().Count);
            Assert.Equal(5, seq.AllBunches().Distinct(new ByteArrayComparer()).Count());
        }

        // ── helpers ──

        private static byte[] MintedGuidBytes(ulong objId, uint serverId, uint rnd)
        {
            return
            [
                (byte)(objId & 0xFF), (byte)((objId >> 8) & 0xFF), (byte)((objId >> 16) & 0xFF), (byte)( (objId >> 24) & 0xFF),
                (byte)((objId >> 32) & 0xFF), (byte)((objId >> 40) & 0xFF), (byte)((objId >> 48) & 0xFF), (byte)((objId >> 56) & 0xFF),
                (byte)(serverId & 0xFF), (byte)((serverId >> 8) & 0xFF), (byte)((serverId >> 16) & 0xFF), (byte)((serverId >> 24) & 0xFF),
                (byte)(rnd & 0xFF), (byte)((rnd >> 8) & 0xFF), (byte)((rnd >> 16) & 0xFF), (byte)((rnd >> 24) & 0xFF),
            ];
        }

        private static int BitIndexOf(ReadOnlySpan<byte> data, ReadOnlySpan<byte> pattern)
        {
            int totalBits = data.Length * 8;
            int patBits = pattern.Length * 8;
            for (int start = 0; start + patBits <= totalBits; start++)
            {
                bool match = true;
                for (int k = 0; k < patBits; k++)
                {
                    int db = (data[(start + k) >> 3] >> ((start + k) & 7)) & 1;
                    int pb = (pattern[k >> 3] >> (k & 7)) & 1;
                    if (db != pb)
                    {
                        match = false;
                        break;
                    }
                }
                if (match) return start;
            }
            return -1;
        }

        private sealed class ByteArrayComparer : System.Collections.Generic.IEqualityComparer<byte[]>
        {
            public bool Equals(byte[]? x, byte[]? y) => x is not null && y is not null && x.AsSpan().SequenceEqual(y);
            public int GetHashCode(byte[] obj) => obj.Length;
        }
    }
}
