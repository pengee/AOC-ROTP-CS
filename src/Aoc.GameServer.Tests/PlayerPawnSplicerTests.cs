using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Smoke test for the live spawn-assembly path (<see cref="PlayerPawnSplicer.Assemble"/>),
    /// which <c>NativeConnectSequencer</c> calls as the sole spawn source. This guards against a
    /// runtime throw in any of the per-actor emitters (PC / Pawn / PlayerState / Possession /
    /// NameUpdate) that would otherwise only surface against the live client.
    /// </summary>
    public class PlayerPawnSplicerTests
    {
        [Fact]
        public void Assemble_ProducesAllBunches_WithoutThrowing()
        {
            PlayerNetGuidBlock block = new PlayerNetGuidBlock
            {
                Base = 0x01000000UL,
                PlayerController = 0x01000000UL,
                Pawn = 0x01000002UL,
                PlayerState = 0x01000004UL,
                AlignmentComponent = 0x01000006UL,
                CombatComponent = 0x01000008UL,
                AbilityComponent = 0x0100000AUL,
                StatsComponent = 0x0100000CUL,
                BaseCharacterInfo = 0x0100000EUL,
                InteractInfo = 0x01000010UL,
            };
            SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };

            PlayerPawnSequence seq = PlayerPawnSplicer.Assemble(block, profile);

            Assert.NotNull(seq);
            Assert.NotNull(seq.PcSpawn);
            Assert.NotEmpty(seq.PawnSpawnBunches);
            Assert.NotNull(seq.PlayerStateSpawn);
            Assert.NotNull(seq.Possession);
            Assert.NotNull(seq.NameUpdate);

            // The default emit (AOC_SPAWN_MINIMAL unset) drops NameUpdate; ensure the core
            // bunches are non-empty so they frame into real packets. Possession (F1, 2026-08-29)
            // is ALWAYS emitted: the ch3 PC.Pawn property-change that makes the client possess
            // the pawn — it replaced the retired ClientRestart-RPC PossessionBunch.
            Assert.True(seq.PcSpawn.Length > 0, "PC spawn bunch must be non-empty");
            Assert.All(seq.PawnSpawnBunches, b => Assert.True(b.Length > 0, "pawn fragment must be non-empty"));
            Assert.True(seq.PlayerStateSpawn.Length > 0, "PlayerState spawn bunch must be non-empty");
            Assert.True(seq.Possession.Length > 0, "PC.Pawn possession bunch must be non-empty (F1)");
        }
    }
}
