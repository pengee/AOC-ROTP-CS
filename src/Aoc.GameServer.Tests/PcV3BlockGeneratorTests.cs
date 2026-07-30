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

        Assert.Equal(17, blocks.Count);
        Assert.False(overflow);
        // Post-V3 trailing section is not used in the PC ActorOpen bunch (real server does not emit it).
        // After the V3 end marker [0][1] SIP(0), remaining bits should be 0.
        Assert.Equal(0, remaining);

        // Blocks 0-7: [0][0] dynamic sub-object stubs
        for (int i = 0; i < 8; i++)
        {
            Assert.False(blocks[i].IsActor, $"block[{i}] should be isActor=false");
            Assert.False(blocks[i].HasRep, $"block[{i}] should be hasRep=false");
        }

        // Block 8: [0][1] actor-root with payload
        Assert.True(blocks[8].IsActor, "block[8] should be isActor=true");
        Assert.False(blocks[8].HasRep, "block[8] should be hasRep=false");
        Assert.True(blocks[8].PayloadBits > 0, "block[8] should have payload");

        // Block 9: [1][0] stably-named sub-object
        Assert.False(blocks[9].IsActor, "block[9] should be isActor=false");
        Assert.True(blocks[9].HasRep, "block[9] should be hasRep=true");

        // Block 10: [1][1] RepLayout with properties
        Assert.True(blocks[10].IsActor, "block[10] should be isActor=true");
        Assert.True(blocks[10].HasRep, "block[10] should be hasRep=true");

        // Block 11: [1][1] single-bit boolean init
        Assert.True(blocks[11].IsActor, "block[11] should be isActor=true");
        Assert.True(blocks[11].HasRep, "block[11] should be hasRep=true");
        Assert.Equal(1, blocks[11].PayloadBits);

        // Blocks 12-13: [0][0] stubs
        for (int i = 12; i <= 13; i++)
        {
            Assert.False(blocks[i].IsActor, $"block[{i}] should be isActor=false");
            Assert.False(blocks[i].HasRep, $"block[{i}] should be hasRep=false");
        }

        // Block 14: [0][1] actor-root with 96-bit payload
        Assert.True(blocks[14].IsActor, "block[14] should be isActor=true");
        Assert.False(blocks[14].HasRep, "block[14] should be hasRep=false");
        Assert.Equal(96, blocks[14].PayloadBits);

        // Block 15: [0][0] stub
        Assert.False(blocks[15].IsActor, "block[15] should be isActor=false");
        Assert.False(blocks[15].HasRep, "block[15] should be hasRep=false");

        // Block 16: [0][0] dynamic sub-object — GlobalGMCommands (subIdx=48, classObjId=12928)
        Assert.False(blocks[16].IsActor, "block[16] should be isActor=false");
        Assert.False(blocks[16].HasRep, "block[16] should be hasRep=false");
        Assert.Equal(0, blocks[16].PayloadBits);

        // Terminator [0][1] SIP(0) is consumed by WalkV3 but not added to block list.
        // Remaining bits after WalkV3 should be 0 — Post-V3 is not used in PC ActorOpen bunch.
        Assert.Equal(0, remaining);
    }

    [Fact]
    public void DecodeCapturedBlock10Properties()
    {
        // 14 hex bytes from tail_v3_decode.txt: "09 00 00 00 00 C0 03 00 00 40 EE 87 EE C6"
        // First 110 bits are the block[10] payload; last 2 bits belong to block[11].
        byte[] hex = [0x09, 0x00, 0x00, 0x00, 0x00, 0xC0, 0x03, 0x00, 0x00, 0x40, 0xEE, 0x87, 0xEE, 0xC6];
        const int payloadBits = 110;

        var r = new Ue5BitReader(hex, payloadBits);
        var props = V3PayloadDecoder.DecodeRepLayoutStream(ref r, payloadBits);

        System.Console.WriteLine($"--- decoded {props.Count} properties ---");
        foreach (var (handle, type, sv) in props)
        {
            string val = type switch
            {
                PropType.NetGUID => $"NetGUID={sv.NetGuid}",
                PropType.Bool => $"Bool={sv.Bool}",
                PropType.FVector => $"FVector({sv.Vector.X}, {sv.Vector.Y}, {sv.Vector.Z})",
                PropType.Float => $"Float={sv.Float}",
                _ => $"({type})"
            };
            System.Console.WriteLine($"  handle={handle} type={type} {val}");
        }
        System.Console.WriteLine($"remaining bits: {r.RemainingBits}");
        System.Console.WriteLine($"overflow: {r.Overflowed}");

        // Block 10's payload contains handle 9 (AttachmentReplication, empty ByteArray) only.
        // Remaining bits are padding; the decoder stops at handle=0 (terminator).
        Assert.Single(props);
        Assert.Equal(9u, props[0].handle);
        Assert.Equal(PropType.ByteArray, props[0].type);
        Assert.Empty(props[0].value.Bytes);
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

    private static (List<(bool IsActor, bool HasRep, int PayloadBits)> blocks, int remainingBits, bool overflow)
        WalkV3(byte[] v3, int v3Bits)
    {
        var r = new Ue5BitReader(v3, v3Bits);
        var blocks = new List<(bool, bool, int)>();
        while (r.RemainingBits > 1 && !r.Overflowed)
        {
            int bhr = r.ReadBit();
            int bica = r.ReadBit();

            if (bhr == 0 && bica == 0)
            {
                // [0][0] dynamic sub-object (subGuid=0 is NOT a terminator in AoC's V3 variant)
                ulong? subGuid = r.ReadSip();
                if (subGuid == null)
                {
                    if (r.Overflowed) r.ClearOverflow();
                    break;
                }
                r.ReadBit(); // bStablyNamed (always present)
                int bNew = r.ReadBit();
                if (bNew == 1) r.ReadSip(); // classObjId
                int bHasPayload = r.ReadBit();
                int pb = 0;
                if (bHasPayload == 1)
                {
                    pb = (int)(r.ReadSip() ?? 0);
                    if (pb > 0) r.ReadBits(pb);
                }
                blocks.Add((false, false, pb));
            }
            else if (bhr == 1 && bica == 0)
            {
                // [1][0] stably-named sub-object
                r.ReadSip(); // subGuid
                r.ReadBit(); // bStablyNamed
                blocks.Add((false, true, 0));
            }
            else if (bhr == 0 && bica == 1)
            {
                // [0][1] actor-root (no RepLayout) — SIP(0) = end marker
                ulong n = r.ReadSip() ?? 0;
                if (n == 0) break;
                r.ReadBits((int)n);
                blocks.Add((true, false, (int)n));
            }
            else
            {
                // [1][1] actor-root with RepLayout
                ulong n = r.ReadSip() ?? 0;
                int pb = (int)n;
                if (pb > 0) r.ReadBits(pb);
                blocks.Add((true, true, pb));
            }
        }
        return (blocks, r.RemainingBits, r.Overflowed);
    }
}
