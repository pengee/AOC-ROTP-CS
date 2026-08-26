// M2 — validation of the SDK-derived APlayerPawn (player pawn) replication handle map.
// The handle map is first-principles from the Dumper-7 SDK headers (Engine_classes.hpp,
// GameSystemsPlugin_classes.hpp, PlayerPawn_classes.hpp). This test pins its structural
// invariants; the byte-exact BitDiff oracle (captured pawn post-V3 stream) remains BLOCKED
// on pawn V3→post-V3 topology verification + a reassembled pawn fixture (see STATUS.md).

using Aoc.GameServer.Protocol.Schemas;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class APlayerPawnSchemaTests
    {
        private static IReadOnlyList<ReplicationProperty> Props => APlayerPawnSchema.Properties;

        [Fact]
        public void HandleMap_IsNonEmpty()
        {
            Assert.Equal(31, Props.Count);
        }

        [Fact]
        public void Handles_AreZeroBasedSequentialAndUnique()
        {
            var seen = new HashSet<int>();
            for (int i = 0; i < Props.Count; i++)
            {
                Assert.Equal(i, Props[i].Handle);
                Assert.True(seen.Add(Props[i].Handle), $"duplicate handle {Props[i].Handle}");
            }
        }

        [Fact]
        public void Handles_AreBaseFirst()
        {
            // AActor (0-13) → APawn (14-16) → ACharacter (17-27) → ABaseCharacter (28-30)
            Assert.Equal("bIsPromotingReplicated", Props[0].Name);   // AActor first
            Assert.Equal("ReplicatedMovement", Props[7].Name);        // AActor FRepMovement
            Assert.Equal("PlayerState", Props[15].Name);              // APawn
            Assert.Equal("RepRootMotion", Props[27].Name);           // ACharacter last
            Assert.Equal("CurrentMovementInput", Props[28].Name);     // ABaseCharacter first
            Assert.Equal("bWantsToWalk", Props[30].Name);            // ABaseCharacter last
        }

        [Fact]
        public void EveryProperty_HasNameTypeOffsetSizeAndNetFlag()
        {
            foreach (var p in Props)
            {
                Assert.False(string.IsNullOrWhiteSpace(p.Name));
                Assert.False(string.IsNullOrWhiteSpace(p.Type));
                Assert.True(p.Offset >= 0);
                Assert.True(p.Size >= 0);
                Assert.Contains("Net", p.Flags, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void BitfieldProperties_ShareContainerOffset()
        {
            // bHidden/bTearOff share 0x00E0; bIsCrouched/bProxyIsJumpForceApplied share 0x052C.
            var byOffset = Props.GroupBy(p => p.Offset).ToDictionary(g => g.Key, g => g.ToList());
            Assert.Equal(2, byOffset[0x00E0].Count);
            Assert.Equal(2, byOffset[0x052C].Count);
        }

        [Fact]
        public void APlayerCharacter_And_APlayerPawn_C_AddNoNetProperties()
        {
            // Verified: the APlayerCharacter and APlayerPawn_C class blocks contain 0 (Net) members.
            Assert.DoesNotContain(Props, p => p.Name.Contains("PlayerPawn") || p.Name.Contains("PlayerCharacter"));
        }
    }
}
