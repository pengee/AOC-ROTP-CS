// Verbatim spawn acceptance gate: when NativeConnectSequencer runs in the default
// "Verbatim" mode, PlayerPawnSplicer.AssembleVerbatim must emit the captured, known-good
// PC / Pawn / Possession bunches byte-for-byte. This proves the spawn packets we deliver to
// the client are structurally identical to the genuine server's capture (the only thing the
// real client has been observed to accept). If any of these assertions fail, the client will
// silently drop the actor-open bunch ("Bunch header overflowed" / Channels:3).

using Aoc.GameServer.Protocol.Emit;
using Xunit;

namespace Aoc.GameServer.Tests;

public class VerbatimSpawnTests
{
    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    private static int IndexOf(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle)
    {
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            if (haystack.Slice(i, needle.Length).SequenceEqual(needle))
                return i;
        }
        return -1;
    }

    private static PlayerPawnSequence AssembleVerbatim()
    {
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60, CharacterName = "MyHero" };
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        return PlayerPawnSplicer.AssembleVerbatim(resDir, profile);
    }

    [Fact]
    public void PcSpawn_EmbedsCapturedPayloadVerbatim()
    {
        byte[] fixture = LoadFixture("captured_pc_spawn_reassembled.bin"); // payload-only, 608B
        byte[] pc = AssembleVerbatim().PcSpawn;

        int at = IndexOf(pc, fixture);
        Assert.True(at >= 0, $"PC captured payload (608B) not found verbatim in emitted bunch ({pc.Length}B)");
        // the captured payload is the entire bunch payload: header precedes it, nothing after.
        Assert.Equal(6 + fixture.Length, pc.Length);
    }

    [Fact]
    public void PawnSpawn_EmbedsCapturedPayloadVerbatim()
    {
        byte[] fixture = LoadFixture("captured_pawn_actor_open.bin"); // payload-only, 917B
        byte[] pawn = AssembleVerbatim().PawnSpawn;

        int at = IndexOf(pawn, fixture);
        Assert.True(at >= 0, $"Pawn captured payload (917B) not found verbatim in emitted bunch ({pawn.Length}B)");
        // header precedes the payload; the fixture is the full payload tail.
        Assert.True(pawn.Length > fixture.Length, "emitted Pawn bunch should include a bunch header before the payload");
        Assert.Equal(fixture.Length, pawn.Length - at);
    }

    [Fact]
    public void Possession_EmbedsCapturedInnerVerbatim()
    {
        byte[] inner = LoadFixture("captured_pc_tail_bytes.bin"); // V3 inner (ClientRestart block), 106B
        byte[] possession = AssembleVerbatim().Possession;

        int at = IndexOf(possession, inner);
        Assert.True(at >= 0, $"Possession captured inner (106B) not found verbatim in emitted bunch ({possession.Length}B)");
    }
}
