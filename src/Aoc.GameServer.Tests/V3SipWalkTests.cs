using Aoc.GameServer.Protocol.Emit;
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
        Assert.Equal(4864, payloadBits);
        byte[] cap = File.ReadAllBytes(fixture);
        for (int i = 4011; i < 4864; i++)
            Assert.Equal((cap[i >> 3] >> (i & 7)) & 1, (payload[i >> 3] >> (i & 7)) & 1);
    }

    [Fact]
    public void SyntheticV3Region_MatchesCaptureContentBlocks()
    {
        // Guard: the synthetic stream (SNA 3545..4126 + content blocks 4126..4372) must be
        // bit-identical to the capture across bits 4011..4372. The SNA tail (transform +
        // residual, 4011..4126) is the fixture-ground-truth parity the writer now emits;
        // bits 4126..4372 are the capture's two content blocks (destroy + actor-root).
        byte[] payload = PcV3BlockGenerator.Build(
            16777216, 60, SpawnEmitters.RndFor(16777216), MakeProfile(), MakeBlock(),
            out int payloadBits);
        Assert.Equal(4372, payloadBits);
        byte[] cap = File.ReadAllBytes(FixturePath());
        for (int i = 4011; i < 4372; i++)
            Assert.Equal((cap[i >> 3] >> (i & 7)) & 1, (payload[i >> 3] >> (i & 7)) & 1);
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
