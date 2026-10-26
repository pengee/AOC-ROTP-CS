// ROUND 36c (2026-10-23f): the ability-family label tests - pinned against the REAL
// helper (GameServer.DescribeAbility). The r36 mask bug: the C# compared the MASKED
// guid (10 hex digits) against a FULL 16-digit literal - always false, so every END
// trigger printed "unknown family member" even on a fresh host (the earlier
// "stale host" theory was wrong; the mask literal was the bug).
using Aoc.GameServer.World;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class AbilityLabelTests
    {
        [Theory]
        [InlineData(0x10E36381F10F73BCUL, " (SprintEnd)")] // the first observed END
        [InlineData(0x06E36381F10F73BCUL, " (SprintEnd)")] // the second observed END
        [InlineData(0x05E36381F10F73BCUL, " (SprintEnd)")] // the third observed END
        [InlineData(0x0EF0111DF10F73BCUL, " (SprintStart)")]
        [InlineData(0x2EF0121DF10F73BCUL, " (Dodge)")]
        [InlineData(0x3EF01A9DF10F73BCUL, " (QuickWit)")] // the r48 live capture
        [InlineData(0x1EF0199DF10F73BCUL, " (QuickWit - the client-predicted first press)")] // the r58 live capture (the user's catch)
        [InlineData(0x1EF0999DF10F73BCUL, " (an unrecognized ability instance - likely a first-press prediction)")] // a family member with no confirmed match
        [InlineData(0x9999999999999999UL, " (Unknown Ability ID)")]
        public void The_Labels_Are_Exclusive(ulong guid, string expected)
        {
            Assert.Equal(expected, Abilities.GetAbilityName(guid));
        }
    }
}
