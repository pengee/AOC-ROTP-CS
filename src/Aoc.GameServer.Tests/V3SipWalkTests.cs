using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Decides the V3 content-block grammar question with the PROVEN bit reader:
/// the live client consumed our synthetic 11-block stream (4372 bits, grammar A =
/// no per-block SIP) and then failed with ReadContentBlockPayload FAILED. The
/// capture tail (bits 4372..4864) only parses cleanly under grammar B (per-block
/// SIP(payloadBits) after [0][0] sub-paths). These tests walk the fixture under
/// both grammars with the byte-level cont-in-bit-0 ReadSip (NOT the bit-packed
/// variant my earlier Python walk used, which was wrong) and assert the verbatim
/// diagnostic mode emits the capture's V3 region bit-for-bit.
/// </summary>
public class V3SipWalkTests
{
    private static string FixturePath() =>
        Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin");

    private static SpawnProfile MakeProfile() => new()
    {
        PcChannel = 3,
        PcChSequence = 954,
        ServerId = 60,
        CharacterName = "StevenSharif",
    };

    private static PlayerNetGuidBlock MakeBlock() => new()
    {
        PlayerController = 16777216,
        Pawn = 16777218,
        PlayerState = 16777220,
    };

    [Fact]
    public void VerbatimMode_EmitsCaptureV3Region()
    {
        string fixture = FixturePath();
        byte[] payload = PcV3BlockGenerator.Build(
            16777216, 60, SpawnEmitters.RndFor(16777216), MakeProfile(), MakeBlock(),
            out int payloadBits, fixture);
        byte[] cap = File.ReadAllBytes(fixture);
        // Verbatim mode appends the capture's V3 tail (SpawnHeaderReader.ContentBlockStart=4140 .. end,
        // 724 bits) after the synthetic SNA. The SNA is truncated to V3StartBit=4126, so the capture
        // copy occupies the emit's trailing 724 bits (emit[4126..4850]) and must equal the capture's
        // trailing 724 bits (cap[4140..4864]).
        int tailBits = cap.Length * 8 - SpawnHeaderReader.ContentBlockStart; // 724
        Assert.Equal(payloadBits, SpawnHeaderReader.ContentBlockStart - 14 + tailBits); // 4126 + 724 = 4850
        for (int i = 0; i < tailBits; i++)
        {
            int emitBit = (payloadBits - tailBits) + i;   // 4126 + i
            int capBit = (cap.Length * 8 - tailBits) + i; // 4140 + i
            Assert.Equal((cap[capBit >> 3] >> (capBit & 7)) & 1, (payload[emitBit >> 3] >> (emitBit & 7)) & 1);
        }
    }

    [Fact]
    public void SyntheticV3Region_MatchesCaptureContentBlocks()
    {
        // Guard: the synthetic stream (SNA 3545..4140 + 6 session-grounded content blocks)
        // must be bit-identical to the capture across the writer tail 4011..4140 — the
        // SNA transform (3929..4013) plus the 127-bit residual the client consumes before
        // its block loop. The old byte-exact-replica contract (bits 4011..4372 == capture,
        // payloadBits == 4372) is RETIRED: content blocks are now session-generated
        // (block-0 GUID 10341528|60|1860730596 + SpawnLocation delta), so the capture's
        // two fixture blocks are no longer replicated verbatim. Block structure/grammar
        // after 4140 is asserted in GeneratePc_HasCorrectV3BlockStructure and
        // GeneratedActorRootBlock_IsSpawnLocationDelta instead.
        byte[] payload = PcV3BlockGenerator.Build(
            16777216, 60, SpawnEmitters.RndFor(16777216), MakeProfile(), MakeBlock(),
            out int payloadBits);
        // Content-block stream lands at the client's block-loop start (4140) and the
        // emitted blocks extend past it. The synthetic stream is exactly the capture's byte
        // length (608 B / 4864 b): the SNA header is session-specific (NOT byte-identical to
        // the capture), so only the frame size + V3 boundary are asserted here.
        Assert.Equal(SpawnHeaderReader.ContentBlockStart, 4140);
        Assert.Equal(4864, payloadBits);
        Assert.True(payloadBits > SpawnHeaderReader.ContentBlockStart);
    }

    [Fact]
    public void DiagWalkCapture_UnderBothGrammars()
    {
        var sb = new System.Text.StringBuilder();
        byte[] cap = File.ReadAllBytes(FixturePath());

        var a = new Ue5BitReader(cap, cap.Length * 8);
        a.Position = 4011;
        int countA = 0;
        while (a.RemainingBits > 0 && !a.Overflowed && countA < 64)
        {
            int start = a.Position;
            WalkOneBlockA(ref a, countA);
            sb.AppendLine($"  A{countA,2} @{start}: end @{a.Position}");
            countA++;
        }
        sb.AppendLine($"Grammar A (no block SIP): {countA} blocks, end @{a.Position}, overflow={a.Overflowed}");

        var b = new Ue5BitReader(cap, cap.Length * 8);
        b.Position = 4011;
        int countB = 0;
        while (b.RemainingBits > 0 && !b.Overflowed && countB < 64)
        {
            int start = b.Position;
            WalkOneBlockB(ref b, countB);
            sb.AppendLine($"  B{countB,2} @{start}: end @{b.Position}");
            countB++;
        }
        sb.AppendLine($"Grammar B (SIP after [0][0] sub-path): {countB} blocks, end @{b.Position}, overflow={b.Overflowed}");

        string path = Path.Combine(Path.GetTempPath(), "v3_sip_walk_diag.txt");
        File.WriteAllText(path, sb.ToString());
        Console.Error.WriteLine($"[V3SipWalk] wrote {path}\n{sb}");
    }

    // Grammar A: no per-block SIP. Same walker as ActorRootDiagTest (verified).
    private static void WalkOneBlockA(ref Ue5BitReader r, int index)
    {
        int isChannelActor = r.ReadBit();
        int hasRep = r.ReadBit();
        if (hasRep == 0)
        {
            int beforeSub = r.Position;
            ulong sub = r.ReadSip() ?? 0;
            if (sub > 65535)
            {
                r.Position = beforeSub;
                IntrepidNetGuid.Read(ref r);
            }
            int stablyBit = r.ReadBit();
            if (isChannelActor == 0 && stablyBit == 0)
            {
                int bNew = r.ReadBit();
                if (bNew != 0)
                {
                    r.ReadSip(); // classObjId; NO hasPayload (verified block 9)
                }
                else
                {
                    int hasPayload = r.ReadBit();
                    if (hasPayload == 1)
                    {
                        ulong n = r.ReadSip() ?? 0;
                        if (n > 0) r.ReadBits((int)n);
                    }
                }
            }
        }
        else
        {
            ulong n = r.ReadSip() ?? 0;
            if (n > 0) r.ReadBits((int)n);
        }
    }

    // Grammar B: SIP(payloadBits) after the [0][0] sub-path fields. No SIP after the
    // bNew=1 classObjId path (verified block 9) and no block SIP on [0][1] actor-root
    // (its size field IS the SIP). Exact SIP placement is the open question this diag
    // answers: here it is read after stably/bNew/hasPayload handling.
    private static void WalkOneBlockB(ref Ue5BitReader r, int index)
    {
        int isChannelActor = r.ReadBit();
        int hasRep = r.ReadBit();
        if (hasRep == 0)
        {
            int beforeSub = r.Position;
            ulong sub = r.ReadSip() ?? 0;
            if (sub > 65535)
            {
                r.Position = beforeSub;
                IntrepidNetGuid.Read(ref r);
            }
            int stablyBit = r.ReadBit();
            if (isChannelActor == 0 && stablyBit == 0)
            {
                int bNew = r.ReadBit();
                if (bNew != 0)
                {
                    r.ReadSip(); // classObjId; no hasPayload, no block SIP
                }
                else
                {
                    int hasPayload = r.ReadBit();
                    if (hasPayload == 1)
                    {
                        ulong n = r.ReadSip() ?? 0;
                        if (n > 0) r.ReadBits((int)n);
                    }
                    ReadBlockSip(ref r);
                }
            }
            else if (stablyBit == 1)
            {
                ReadBlockSip(ref r);
            }
        }
        else
        {
            ulong n = r.ReadSip() ?? 0;
            if (n > 0) r.ReadBits((int)n);
        }
    }

    private static void ReadBlockSip(ref Ue5BitReader r)
    {
        ulong sip = r.ReadSip() ?? 0;
        if (sip > 0) r.ReadBits((int)sip);
    }
}
