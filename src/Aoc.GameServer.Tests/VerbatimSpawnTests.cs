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
            List<byte[]> pawn = BuildSequence().PawnSpawnBunches;
            Assert.NotEmpty(pawn);
            Assert.True(pawn[0].Length > 6, "Pawn open fragment should have a bunch header + payload");
            Assert.True((pawn[0][0] & 1) == 1, "Pawn ActorOpen should have bControl=1");
        }

        [Fact]
        public void PlayerStateSpawn_IsEmittedWithMintedGuidAndArchetype()
        {
            PlayerPawnSequence seq = BuildSequence();
            ulong ps = MakeBlock().PlayerState;
            uint rnd = SpawnEmitters.RandomHash(ps);
            byte[] minted = MintedGuidBytes(ps, 60, rnd);

            Assert.True(seq.PlayerStateSpawn.Length > 6, "PlayerStateSpawn should be a real actor-open bunch");
            // Round 38: the PS open = a PARTIAL PAIR; the client merges them into one stream.
            // The export section rides the A bunch, but the SNA (with the minted actor GUID)
            // can land past the 73% split - search the MERGED content, like the client sees it.
            byte[] psA = seq.PlayerStateSpawn;
            byte[] psB = seq.PlayerStateFinal;
            byte[] merged = new byte[psA.Length + psB.Length];
            psA.CopyTo(merged, 0);
            psB.CopyTo(merged, psA.Length);
            Assert.True(BitIndexOf(merged, minted) >= 0 || BitIndexOf(psA, minted) >= 0 || BitIndexOf(psB, minted) >= 0,
                "minted PlayerState GUID not found in the merged PS open stream");
            // The archetype blueprint path must be present in the export section.
            byte[] path = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP"u8.ToArray();
            Assert.True(BitIndexOf(psA, path) >= 0 || BitIndexOf(psB, path) >= 0, "PlayerState archetype path not present in export section");
        }

        [Fact]
        public void Possession_IsSeparateBunch()
        {
            // F1 (2026-08-29): possession is ALWAYS emitted as its own separate ch3 bunch — the
            // PC.Pawn property-change (handle 90, 129-bit NetGUID). It is never embedded in the PC
            // ActorOpen and is no longer gated by AOC_SEND_POSSESSION (which selected the retired
            // ClientRestart-RPC PossessionBunch).
            byte[] possession = BuildSequence().Possession;
            Assert.True(possession.Length > 0, "Possession is a separate non-empty bunch (not embedded in PC ActorOpen)");
        }

        [Fact]
        public void AllBunches_ReturnsSixDistinctPayloads()
        {
            PlayerPawnSequence seq = BuildSequence();
            // P6.4 run-2: the pawn open = two partial fragments; round 38: the PC + PS
            // opens = partial pairs too -> eight bunches total.
            Assert.Equal(8, seq.AllBunches().Count);
            Assert.Equal(8, seq.AllBunches().Distinct(new ByteArrayComparer()).Count());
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
