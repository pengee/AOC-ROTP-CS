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

        // Capture-verified (T2.5 / IDA) PC V3 topology: exactly TWO content blocks.
        // Block 0: [0][0] dynamic sub-object DESTROY (full 128-bit GUID + bDeleted=1 +
        //   CloseReason 0xEE), 140 bits @4126.
        // Block 1: [0][1] actor-root with the fixture-verified 88-bit payload (2-byte
        //   SIP(88) = 0xB1 0x00 + 88 bits), 106 bits @4266.
        // After block 1 the actor-open handler consumes the trailing 492-bit post-V3
        // RepLayout substream (4372..4864) — NOT further content blocks.
        Assert.Equal(2, blocks.Count);
        Assert.False(overflow);
        // Remaining bits after the 2 content blocks = the post-V3 RepLayout substream (492 bits).
        Assert.Equal(492, remaining);

        // Block 0: [0][0] full 128-bit GUID + bDeleted=1 + CloseReason (0xEE), 140 bits.
        // The sub-object GUID is the session-grounded emitter value pcObj + 0x200.
        Assert.False(blocks[0].IsActor, "block[0] should be isActor=false");
        Assert.False(blocks[0].HasRep, "block[0] should be hasRep=false");
        Assert.Equal(pcObj + 0x200, blocks[0].SubIdx);
        Assert.True(blocks[0].ObjectDeleted, "block[0] should be deleted");
        Assert.Equal(0, blocks[0].PayloadBits); // deleted blocks have no payload

        // Block 1: [0][1] actor-root with 88-bit payload = fixture-verified SIP command tree
        // (the capture's 88-bit payload is fixture-truth, see Block10_MatchesCapturedActorRootBytes).
        // Grammar is SIP command tree ReceiveProperties_r, not handle-based ReadPropertyChangeHeader.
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

        // The generator's content blocks start at bit 4126 (V3StartBit); the SNA residual is
        // 113 bits in both the capture and the generated stream (matching PcSpawnGroundTruthTest).
        r.Position += SpawnHeaderReader.FixtureResidualBits;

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

    private static (List<(bool IsActor, bool HasRep, ulong SubIdx, int Stably, bool ObjectDeleted, int PayloadBits)> blocks, int remainingBits, bool overflow)
        WalkV3(byte[] v3, int v3Bits)
    {
        var r = new Ue5BitReader(v3, v3Bits);
        var blocks = new List<(bool, bool, ulong, int, bool, int)>();
        while (r.RemainingBits > 1 && !r.Overflowed)
        {
            int bhr = r.ReadBit();
            int bica = r.ReadBit();

            if (bica == 1)
            {
                // [x][1] actor-root — SIP(payloadBits) + payload. The channel-actor root
                // block is the LAST V3 content block; its open handler consumes the trailing
                // post-V3 RepLayout stream. Stop the walk here (capture-verified: 2 blocks).
                ulong n = r.ReadSip() ?? 0;
                if (n == 0) break; // V3 end marker (no payload)
                r.ReadBits((int)n);
                blocks.Add((true, bhr == 1, 0, 0, false, (int)n));
                break;
            }
            else
            {
                // [x][0] sub-object. Client truth (sub_42740F0 / ContentBlockReader
                // forceUnconditionalGuid): the sub-object GUID is ALWAYS the full 128-bit
                // IntrepidNetGuid — no SIP-index prefix, no >65535/rewind heuristic
                // (that heuristic misparses session ObjectId 10341528: first wire byte
                // 0x18 SIP-parses to 12 <= 65535, so no rewind would fire).
                ulong subIdx = IntrepidNetGuid.Read(ref r).ObjectId;
                int stably = r.ReadBit();
                bool deleted = false;
                int pb = 0;
                if (stably == 0)
                {
                    // bDeleted bit (EngineNetVer >= 30, always true for shipping client)
                    deleted = r.ReadBit() == 1;
                    if (deleted)
                    {
                        r.ReadUInt8(); // CloseReason (8 bits, committed IDA grammar)
                        // Deleted: short-circuit, NO payload SIP
                    }
                    else
                    {
                        // ClassNetGUID — also the full 128-bit IntrepidNetGuid (client truth)
                        IntrepidNetGuid.Read(ref r);
                        // bOuterIsActor (EngineNetVer >= 18, always true)
                        r.ReadBit();
                        // SIP(NumPayloadBits) + payload
                        pb = (int)(r.ReadSip() ?? 0);
                        if (pb > 0) r.ReadBits(pb);
                    }
                }
                else
                {
                    // Stably-named: still reads payload SIP
                    pb = (int)(r.ReadSip() ?? 0);
                    if (pb > 0) r.ReadBits(pb);
                }
                blocks.Add((false, bhr == 1, subIdx, stably, deleted, pb));
            }
        }
        return (blocks, r.RemainingBits, r.Overflowed);
    }
}
