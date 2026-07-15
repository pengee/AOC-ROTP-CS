// Verbatim spawn acceptance gate: when NativeConnectSequencer runs in the default
// "Verbatim" mode, PlayerPawnSplicer.AssembleVerbatim must emit the captured, known-good
// PC / Pawn bunches (with the captured PlayerState forward-ref remapped to the minted
// block.PlayerState) plus a generated PlayerState ActorOpen carrying that same GUID.
// If the capture payloads are not embedded (PC/Pawn) or the PS link does not resolve, the
// real client silently drops the actor-open ("Bunch header overflowed" / Channels:3 / no HUD).

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class VerbatimSpawnTests
{
    // Captured session's PlayerState NetGUID, LSB-first 16-byte window: objLo=10341532 (0x009DCC9C),
    // srv=60, rnd=1860730596 (0x6EE87EE4).
    private static readonly byte[] CapturedPsGuid =
        [0x9C, 0xCC, 0x9D, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3C, 0x00, 0x00, 0x00, 0xE4, 0x7E, 0xE8, 0x6E];

    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    // Byte-contiguous search (valid only when the pattern is byte-aligned in the stream).
    private static int IndexOf(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle)
    {
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            if (haystack.Slice(i, needle.Length).SequenceEqual(needle))
                return i;
        }
        return -1;
    }

    // Bit-level LSB-first search: the 128-bit GUID and FString paths are written bit-by-bit
    // and are NOT byte-aligned inside the Possession / PlayerState bunches, so a raw byte
    // search misses them. This scans the bit stream LSB-first.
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
                if (db != pb) { match = false; break; }
            }
            if (match) return start;
        }
        return -1;
    }

    private static PlayerNetGuidBlock MakeBlock() =>
        new PlayerNetGuidBlock { PlayerController = 16777216, Pawn = 16777218, PlayerState = 16777220 };

    private static byte[] MintedPsGuidBytes(ulong objId, uint serverId, uint rnd)
    {
        return
        [
            (byte)(objId & 0xFF), (byte)((objId >> 8) & 0xFF), (byte)((objId >> 16) & 0xFF), (byte)((objId >> 24) & 0xFF),
            (byte)((objId >> 32) & 0xFF), (byte)((objId >> 40) & 0xFF), (byte)((objId >> 48) & 0xFF), (byte)((objId >> 56) & 0xFF),
            (byte)(serverId & 0xFF), (byte)((serverId >> 8) & 0xFF), (byte)((serverId >> 16) & 0xFF), (byte)((serverId >> 24) & 0xFF),
            (byte)(rnd & 0xFF), (byte)((rnd >> 8) & 0xFF), (byte)((rnd >> 16) & 0xFF), (byte)((rnd >> 24) & 0xFF),
        ];
    }

    private static PlayerPawnSequence AssembleVerbatim()
    {
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60, CharacterName = "StevenSharif" };
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        return PlayerPawnSplicer.AssembleVerbatim(resDir, profile, MakeBlock());
    }

    [Fact]
    public void PcSpawn_RemapsCapturedPlayerStateGuid()
    {
        byte[] fixture = LoadFixture("captured_pc_spawn_reassembled.bin"); // payload-only, 608B
        byte[] pc = AssembleVerbatim().PcSpawn;
        ulong ps = MakeBlock().PlayerState;
        byte[] minted = MintedPsGuidBytes(ps, 60, SpawnEmitters.RndFor(ps));

        // in-place substitution keeps the length (6-byte header + 608-byte payload).
        Assert.Equal(6 + fixture.Length, pc.Length);
        // captured PS GUID gone, minted PS GUID present (bit-level; payload is byte-aligned).
        Assert.Equal(-1, BitIndexOf(pc, CapturedPsGuid));
        Assert.True(BitIndexOf(pc, minted) >= 0, "minted PlayerState GUID not found in PC payload");
    }

    [Fact]
    public void PawnSpawn_EmbedsCapturedPayloadVerbatim()
    {
        byte[] fixture = LoadFixture("captured_pawn_actor_open.bin"); // payload-only, 917B
        byte[] pawn = AssembleVerbatim().PawnSpawn;

        int at = IndexOf(pawn, fixture);
        Assert.True(at >= 0, $"Pawn captured payload (917B) not found verbatim in emitted bunch ({pawn.Length}B)");
        Assert.True(pawn.Length > fixture.Length, "emitted Pawn bunch should include a bunch header before the payload");
        Assert.Equal(fixture.Length, pawn.Length - at);
    }

    [Fact]
    public void Possession_RemapsCapturedPlayerStateGuid()
    {
        byte[] possession = AssembleVerbatim().Possession;
        ulong ps = MakeBlock().PlayerState;
        byte[] minted = MintedPsGuidBytes(ps, 60, SpawnEmitters.RndFor(ps));

        // captured PS link gone, minted PS link present (bit-level; the inner is not byte-aligned).
        Assert.Equal(-1, BitIndexOf(possession, CapturedPsGuid));
        Assert.True(BitIndexOf(possession, minted) >= 0, "minted PlayerState GUID not found in Possession bunch");
    }

    [Fact]
    public void PlayerStateSpawn_IsEmittedWithMintedGuidAndArchetype()
    {
        PlayerPawnSequence seq = AssembleVerbatim();
        ulong ps = MakeBlock().PlayerState;
        byte[] minted = MintedPsGuidBytes(ps, 60, SpawnEmitters.RndFor(ps));

        Assert.True(seq.PlayerStateSpawn.Length > 6, "PlayerStateSpawn should be a real actor-open bunch");
        // the actor-open creates the minted PS GUID (bit-level)...
        Assert.True(BitIndexOf(seq.PlayerStateSpawn, minted) >= 0, "minted PlayerState GUID not found in PlayerStateSpawn");
        // ...and carries the AoCPlayerStateBP archetype path so the client can resolve the class.
        byte[] path = System.Text.Encoding.ASCII.GetBytes("/Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP");
        Assert.True(BitIndexOf(seq.PlayerStateSpawn, path) >= 0, "PlayerState archetype path not present in export section");
    }

    [Fact]
    public void VerbatimSpawnBunches_IncludesPlayerState()
    {
        PlayerPawnSequence seq = AssembleVerbatim();
        var bunches = seq.VerbatimSpawnBunches();
        Assert.Equal(4, bunches.Count);
        Assert.Same(seq.PlayerStateSpawn, bunches[2]);
    }
}
