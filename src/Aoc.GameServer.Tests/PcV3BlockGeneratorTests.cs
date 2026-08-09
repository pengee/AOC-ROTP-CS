using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class PcV3BlockGeneratorTests
{
    [Fact]
    public void GeneratePc_HasCorrectV3BlockStructure()
    {
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        const ulong pcObj = 16777216UL;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        var block = new PlayerNetGuidBlock
        {
            PlayerController = pcObj,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };

        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int payloadBits);
        int v3StartBit = FindV3Boundary(generated);
        int v3Bits = payloadBits - v3StartBit;
        byte[] v3 = ExtractV3Blocks(generated, v3StartBit);
        var (blocks, remaining, overflow) = WalkV3(v3, v3Bits);

        // Verified capture topology: exactly 2 content blocks (0-1), 246 bits
        // (140 destroy + 106 actor-root = 246), ending at bit 4372. The historical
        // "9 stubs + destroy + actor-root" 11-block profile was a misparse of the
        // SNA-tail region (4011..4126) that WriteSerializeNewActor now emits correctly.
        Assert.Equal(2, blocks.Count);
        Assert.False(overflow);
        Assert.Equal(0, remaining);

        // Block 0: [0][0] full 128-bit GUID + bNew=1 + classType (0xEE), 140 bits
        Assert.False(blocks[0].IsActor, "block[0] should be isActor=false");
        Assert.False(blocks[0].HasRep, "block[0] should be hasRep=false");
        Assert.Equal(169435597217UL, blocks[0].SubIdx); // full-GUID ObjectId
        Assert.Equal(1, blocks[0].BNew);
        Assert.Equal(0, blocks[0].PayloadBits);

        // Block 1: [0][1] actor-root with 88-bit payload (verified capture @4266..4372)
        Assert.True(blocks[1].IsActor, "block[1] should be isActor=true");
        Assert.False(blocks[1].HasRep, "block[1] should be hasRep=false");
        Assert.Equal(88, blocks[1].PayloadBits);
    }

    [Fact]
    public void Block10_MatchesCapturedActorRootBytes()
    {
        // Verified block 10 (capture @4266..4372, 106 bits): [0][1] header,
        // 2-byte SIP(88) = 0xB1 0x00 (byte 0 carries the continuation bit), then
        // the 88-bit actor-root payload emitted verbatim from the capture.
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] payload = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));
        var r = new Ue5BitReader(payload, payload.Length * 8);
        r.Position = 4266;

        Assert.Equal(0, r.ReadBit()); // isChannelActor=0
        Assert.Equal(1, r.ReadBit()); // hasRep=1 -> [0][1]
        Assert.Equal(0xB1, r.ReadUInt8()); // SIP(88) byte 0 (continuation set)
        Assert.Equal(0x00, r.ReadUInt8()); // SIP(88) byte 1

        var payloadBytes = new byte[11];
        for (int i = 0; i < payloadBytes.Length; i++)
            payloadBytes[i] = r.ReadUInt8();
        Assert.Equal("00-00-00-04-EE-9E-04-03-00-00-80", BitConverter.ToString(payloadBytes));
    }

    private static int FindV3Boundary(byte[] payload)
    {
        var r = new Ue5BitReader(payload, payload.Length * 8);

        // Skip export section
        r.ReadBit(); // bHasRepLayoutExport
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++)
            SkipExport(ref r);

        // Skip SNA: 3 x 128-bit GUIDs
        IntrepidNetGuid.Read(ref r);
        IntrepidNetGuid.Read(ref r);
        IntrepidNetGuid.Read(ref r);

        // Skip location (IDA sub_1D30010 MAIN codec): has(1) q(1) prefix SerializeInt(128) + comps.
        // The old SerializeInt(25) prefix misread the 7-bit prefix as 5 bits (bogus 4011 boundary).
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint prefix = r.ReadSerializeInt(128); // v7=(prefix>>6) | numBits=(prefix&0x3F)
            uint numBits = prefix & 0x3F;
            if (numBits > 0)
                r.ReadBits((int)numBits * 3);
            else
                r.ReadBits(64 * 3);
        }

        // Skip rot/scale/vel flags (3 bits)
        r.ReadBit(); // hasRot
        r.ReadBit(); // hasScale
        r.ReadBit(); // hasVel

        // Skip the 113-bit SNA-caller residual emitted after the flags (fixture 4013..4126).
        r.Position += SpawnHeaderReader.SpawnTailResidualBits;

        return r.Position;
    }

    private static byte[] ExtractV3Blocks(byte[] payload, int startBit)
    {
        int totalBits = payload.Length * 8 - startBit;
        var result = new byte[(totalBits + 7) / 8];
        for (int i = 0; i < totalBits; i++)
        {
            int srcByte = (startBit + i) >> 3;
            int srcBit = (startBit + i) & 7;
            if (((payload[srcByte] >> srcBit) & 1) != 0)
                result[i >> 3] |= (byte)(1 << (i & 7));
        }
        return result;
    }

    private static void SkipExport(ref Ue5BitReader r)
    {
        var g = IntrepidNetGuid.Read(ref r);
        if (g.ObjectId == 0) return;
        int flags = r.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }
    }

    private static (List<(bool IsActor, bool HasRep, ulong SubIdx, int Stably, int BNew, int PayloadBits)> blocks, int remainingBits, bool overflow)
        WalkV3(byte[] v3, int v3Bits)
    {
        var r = new Ue5BitReader(v3, v3Bits);
        var blocks = new List<(bool, bool, ulong, int, int, int)>();
        while (r.RemainingBits > 1 && !r.Overflowed)
        {
            int bhr = r.ReadBit();
            int bica = r.ReadBit();

            if (bhr == 0 && bica == 0)
            {
                // [0][0] dynamic sub-object: sub-path is either a small SIP subIdx
                // (byte-level, verified) or a full 128-bit GUID (block 9).
                int beforeSub = r.Position;
                ulong subIdx = r.ReadSip() ?? 0;
                if (subIdx > 65535)
                {
                    r.Position = beforeSub;
                    var g = IntrepidNetGuid.Read(ref r);
                    subIdx = g.ObjectId;
                }
                int stably = r.ReadBit();
                int bNew = 0;
                int pb = 0;
                if (stably == 0)
                {
                    bNew = r.ReadBit();
                    if (bNew == 1)
                    {
                        r.ReadSip(); // classType — verified: no hasPayload on bNew=1 path
                    }
                    else
                    {
                        int bHasPayload = r.ReadBit();
                        if (bHasPayload == 1)
                        {
                            pb = (int)(r.ReadSip() ?? 0);
                            if (pb > 0) r.ReadBits(pb);
                        }
                    }
                }
                blocks.Add((false, false, subIdx, stably, bNew, pb));
            }
            else if (bhr == 1 && bica == 0)
            {
                // [1][0] stably-named sub-object
                r.ReadSip(); // subGuid
                r.ReadBit(); // bStablyNamed
                blocks.Add((false, true, 0, 0, 0, 0));
            }
            else if (bhr == 0 && bica == 1)
            {
                // [0][1] actor-root (no RepLayout) — SIP(0) = end marker
                ulong n = r.ReadSip() ?? 0;
                if (n == 0) break;
                r.ReadBits((int)n);
                blocks.Add((true, false, 0, 0, 0, (int)n));
            }
            else
            {
                // [1][1] actor-root with RepLayout
                ulong n = r.ReadSip() ?? 0;
                int pb = (int)n;
                if (pb > 0) r.ReadBits(pb);
                blocks.Add((true, true, 0, 0, 0, pb));
            }
        }
        return (blocks, r.RemainingBits, r.Overflowed);
    }
}
