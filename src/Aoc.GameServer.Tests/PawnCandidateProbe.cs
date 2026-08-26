using Aoc.Protocol.Wire;
using Aoc.GameServer.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Cheap probe: decode the export section + SNA of the two existing "pawn" candidate
    /// fixtures to see whether either is actually the player pawn (expected: stably-named
    /// "Character Appearance" sub-object chain / pawn archetype), or just an NPC distractor.
    /// </summary>
    public sealed class PawnCandidateProbe
    {
        private readonly ITestOutputHelper _output;
        public PawnCandidateProbe(ITestOutputHelper output) => _output = output;

        [Fact]
        public void DecodeCandidates()
        {
            foreach (string name in new[] { "captured_pawn_actor_open.bin", "captured_pawn_open_frag0.bin" })
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Resources", name);
                if (!File.Exists(path)) { _output.WriteLine($"{name}: MISSING"); continue; }
                byte[] fx = File.ReadAllBytes(path);
                int snaEnd;
                var dec = PawnFixtureDecoder.Decode(fx, out snaEnd);
                _output.WriteLine($"=== {name} ({fx.Length}B) ===");
                _output.WriteLine($"  exports={dec.Exports.Count} snaEndBits={snaEnd}");
                foreach (var e in dec.Exports)
                {
                    int flags = (e.HasPath ? 1 : 0) | (e.NoLoad ? 2 : 0) | (e.HasChecksum ? 4 : 0);
                    _output.WriteLine($"    export Obj={e.Guid.ObjectId} Srv={e.Guid.ServerId} Rnd=0x{e.Guid.Randomizer:X8} flags=0x{flags:X2} path={(e.Path ?? "<none>")}");
                }
                _output.WriteLine($"  SNA actor Obj={dec.Actor.ObjectId} arch Obj={dec.Archetype.ObjectId} lvl Obj={dec.Level.ObjectId}");
                _output.WriteLine($"  hasLoc={dec.HasLocation} qLoc={dec.QuantizeLocation} loc=({dec.LocX},{dec.LocY},{dec.LocZ})");
            }
        }
    }
}
