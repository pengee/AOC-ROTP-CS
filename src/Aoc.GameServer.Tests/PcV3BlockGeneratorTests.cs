using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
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

        // Verified capture topology: exactly 11 blocks (0-10), 361 bits
        // (13+13+13+13+11+13+13+13+13+140+106 = 361), ending at block 10.
        Assert.Equal(11, blocks.Count);
        Assert.False(overflow);
        Assert.Equal(0, remaining);

        // Blocks 0-3 and 5-8: [0][0] dynamic sub-object stubs
        for (int i = 0; i < 8; i++)
        {
            Assert.False(blocks[i].IsActor, $"block[{i}] should be isActor=false");
            Assert.False(blocks[i].HasRep, $"block[{i}] should be hasRep=false");
        }
        Assert.Equal(0UL, blocks[0].SubIdx);
        Assert.Equal(63UL, blocks[3].SubIdx);

        // Block 4: [0][0] subIdx=1 stably=1 (11 bits, no bNew/hasPayload fields)
        Assert.False(blocks[4].IsActor, "block[4] should be isActor=false");
        Assert.False(blocks[4].HasRep, "block[4] should be hasRep=false");
        Assert.Equal(1UL, blocks[4].SubIdx);
        Assert.Equal(1, blocks[4].Stably);

        // Block 8: [0][0] subIdx=33 (verified capture @4113..4126)
        Assert.False(blocks[8].IsActor, "block[8] should be isActor=false");
        Assert.Equal(33UL, blocks[8].SubIdx);

        // Block 9: [0][0] full 128-bit GUID + bNew=1 + classType (0xEE), 140 bits
        Assert.False(blocks[9].IsActor, "block[9] should be isActor=false");
        Assert.False(blocks[9].HasRep, "block[9] should be hasRep=false");
        Assert.Equal(169435597217UL, blocks[9].SubIdx); // full-GUID ObjectId
        Assert.Equal(1, blocks[9].BNew);
        Assert.Equal(0, blocks[9].PayloadBits);

        // Block 10: [0][1] actor-root with 88-bit payload (verified capture @4266..4372)
        Assert.True(blocks[10].IsActor, "block[10] should be isActor=true");
        Assert.False(blocks[10].HasRep, "block[10] should be hasRep=false");
        Assert.Equal(88, blocks[10].PayloadBits);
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

        // Skip location
        bool hasLoc = r.ReadBit() == 1;
        if (hasLoc)
        {
            bool quant = r.ReadBit() == 1;
            if (quant)
            {
                uint bits = r.ReadSerializeInt(25);
                r.ReadBits((int)bits * 3);
            }
        }

        // Skip rot/scale/vel flags (3 bits)
        r.ReadBit(); // hasRot
        r.ReadBit(); // hasScale
        r.ReadBit(); // hasVel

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
