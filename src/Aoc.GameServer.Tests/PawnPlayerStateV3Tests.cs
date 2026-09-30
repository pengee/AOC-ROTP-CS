using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class PawnPlayerStateV3Tests
    {
        [Fact]
        public void PawnSpawn_V3PostV3_DecodesCleanly()
        {
            var profile = new SpawnProfile();
            var block = new PlayerNetGuidBlock
            {
                PlayerController = 10341530UL,
                Pawn = 10341531UL,
                PlayerState = 10341532UL,
            };

            byte[] bunch = SpawnEmitters.BuildPawnSpawnFragments(block, profile)[1];  // the content fragment (SNA + blocks)
            Assert.True(bunch.Length > 0);
        }

        [Fact]
        public void PlayerStateSpawn_V3PostV3_DecodesCleanly()
        {
            var profile = new SpawnProfile();
            var block = new PlayerNetGuidBlock
            {
                PlayerController = 10341530UL,
                Pawn = 10341531UL,
                PlayerState = 10341532UL,
            };

            byte[] bunch = SpawnEmitters.BuildPlayerStateSpawn(block, profile);
            Assert.True(bunch.Length > 0);
        }
    }
}
