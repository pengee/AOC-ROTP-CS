// r82 (P6-a) walk oracle: the three ch19 PAWN-channel storage windows (tail chSeq 959/962/967)
// generative. Grammar = the P4a envelope in PAWN space: ActorRootNoRepLayout [0][1] + SIP(blockBits)
// + SerializeInt(108, 128) + SIP(valueBits) + [1][minted TargetStorage triple][FItemStorageData grid]
// with the value lenses/pins IDENTICAL to ch3. The handle read tiles 7 bits (vs the PC h237's 10) -
// the sole source of the captured 3-bit-per-window deltas (13,338/29,903/18,694 vs 13,341/29,906/
// 18,697). Tests: the grammar re-parses and tiles EVERY bit; the stream walks ONE ActorRootNoRepLayout
// block through ContentBlockReader to the exact window end; the BuildChain generative tail keeps the
// probe topology (same 25 bunches, same splits), swaps EXACTLY the window bunches (12), leaves 971+
// byte-identical, suppresses the heads' pme (registration rides Ch19StorageExports), and the whole
// chain carries zero captured session ids in the window range.
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class Ch19StorageWindowsTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("ch19-storage-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "Ch19StorageTest" };
        return (block, profile);
    }

    private static byte[] TailBits(byte[] src, int startBit, int lenBits)
    {
        var dst = new byte[(lenBits + 7) / 8];
        var r = new Ue5BitReader(src, src.Length * 8) { Position = startBit };
        for (int i = 0; i < lenBits; i++)
        {
            if (r.ReadBit() != 0) { dst[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return dst;
    }

    // ---- the pawn-space SerializeInt law: 7 bits for h108 at any bound in [127,254],
    // vs 10 for the PC h237 at 1040 - the whole 3-bit ch3-vs-ch19 window delta.
    [Theory]
    [InlineData(108u, 109u, 7)]
    [InlineData(108u, 128u, 7)]
    [InlineData(108u, 236u, 7)]
    [InlineData(108u, 237u, 8)]
    [InlineData(237u, 1040u, 10)]
    public void SerializeInt_Widths_Match_The_Captured_Tiling(uint handle, uint max, int bits)
        => Assert.Equal(bits, Ue5BitWriter.SerializeIntBitCount(handle, max));

    [Theory]
    [InlineData(0, 140u, 140u, 13338)]     // 959 Backpack:    513 + 7616 + 5722
    [InlineData(1, 41u, 166u, 29903)]      // 962 Equipment:   521 + 7616*3 + 7055
    [InlineData(2, 200u, 200u, 18694)]     // 967 QuestStorage:545 + 7616*2 + 3462
    public void Ch19_Window_Grammar_TilesEveryBit(int windowIdx, uint f1, uint f2, int processedBits)
    {
        PlayerNetGuidBlock block = MakeSpawn().Block;
        byte[] buffer = StoragePayloadEmitter.BuildCh19Window(block, windowIdx, out int bits);
        int[] split = StoragePayloadEmitter.Ch19WindowSplit(windowIdx);
        Assert.Equal(split.Sum(), bits);
        // the sacrificial pInit head is zero (r28b); the grammar lives in the processed tail
        for (int i = 0; i < split[0]; i++) { Assert.Equal(0, (buffer[i >> 3] >> (i & 7)) & 1); }
        byte[] stream = TailBits(buffer, split[0], processedBits);

        var r = new Ue5BitReader(stream, processedBits);
        r.SetBunchEnd(processedBits);
        Assert.Equal(0, r.ReadBit());                       // bHasRepLayout
        Assert.Equal(1, r.ReadBit());                       // bIsActor (ActorRootNoRepLayout)
        ulong blockBits = r.ReadSip()!.Value;
        Assert.Equal(processedBits, r.Position + (long)blockBits);   // tiles to the last bit

        uint handle = r.ReadSerializeInt(StoragePayloadEmitter.Ch19HandleSpaceMax);
        Assert.Equal(StoragePayloadEmitter.Ch19StoragePayloadHandle, handle);   // h108, 7 bits
        ulong valueBits = r.ReadSip()!.Value;
        Assert.Equal(windowIdx == 0 ? 13297u : windowIdx == 1 ? 29846u : 18637u, valueBits);

        Assert.Equal(1, r.ReadBit());                       // TargetStorage flag
        ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = objLo | (objHi << 32);
        ulong expected = windowIdx == 0 ? block.BackpackComponent
                       : windowIdx == 1 ? block.EquipmentComponent
                       : block.QuestStorageComponent;
        Assert.Equal(expected, obj);                        // the MINTED trio, never captured ids
        Assert.Equal(60u, srv);
        Assert.Equal(SpawnEmitters.RandomHash(expected), rnd);

        int body = r.Position;
        Assert.Equal(1u, r.ReadUInt32());                   // ContainerName len ("" incl NUL)
        Assert.Equal(0u, r.ReadUInt8());
        r.Position = body + StoragePayloadEmitter.F1Offset;
        Assert.Equal(f1, r.ReadUInt32());
        r.Position = body + StoragePayloadEmitter.F2Offset;
        Assert.Equal(f2, r.ReadUInt32());

        Assert.Equal(body - 129 + (long)valueBits, (long)processedBits);
        for (int i = body + 40; i < processedBits; i++)     // the fresh-character zero grid
        {
            bool isPin = (i >= body + StoragePayloadEmitter.F1Offset && i < body + StoragePayloadEmitter.F1Offset + 32)
                      || (i >= body + StoragePayloadEmitter.F2Offset && i < body + StoragePayloadEmitter.F2Offset + 32);
            if (isPin) { continue; }
            Assert.Equal(0, (stream[i >> 3] >> (i & 7)) & 1);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Ch19_Window_Walks_ContentBlockReader_ToTheExactEnd(int windowIdx)
    {
        PlayerNetGuidBlock block = MakeSpawn().Block;
        byte[] buffer = StoragePayloadEmitter.BuildCh19Window(block, windowIdx, out int bits);
        int[] split = StoragePayloadEmitter.Ch19WindowSplit(windowIdx);
        var w = new Ue5BitReader(buffer, bits);
        w.SetBunchEnd(bits);
        w.Position = split[0];                              // skip the sacrificial head
        ContentBlockReader.ContentBlock? blk =
            ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
        Assert.NotNull(blk);
        Assert.Equal("ActorRootNoRepLayout", blk!.Value.Type.ToString());
        Assert.False(blk.Value.HardOverflow);
        Assert.Equal(bits, w.Position);                     // ONE block, consumed to the last bit
        // and nothing remains
        Assert.Null(ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true));
    }

    [Fact]
    public void Ch19_Windows_CarryNo_CapturedSessionIds()
    {
        PlayerNetGuidBlock block = MakeSpawn().Block;
        for (int i = 0; i < 3; i++)
        {
            byte[] buffer = StoragePayloadEmitter.BuildCh19Window(block, i, out int bits);
            for (int b = 0; b + 128 <= bits; b++)
            {
                var r = new Ue5BitReader(buffer, bits) { Position = b };
                ulong lo = r.ReadUInt32(), hi = r.ReadUInt32();
                ulong obj = lo | (hi << 32);
                Assert.False(obj is >= 10341538 and <= 10341556, $"captured-family guid {obj} at bit {b}");
            }
        }
    }

    // ================= the chain-level swap =================

    private static (ParsedBunch Header, byte[] Content, int Bits) Extract(byte[] bunch)
    {
        var r = new Ue5BitReader(bunch, bunch.Length * 8);
        ParsedBunch? p = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(p);
        int bits = (int)p!.BunchDataBits;
        var c = new byte[(bits + 7) / 8];
        for (int i = 0; i < bits; i++)
        {
            if (r.ReadBit() != 0) { c[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return (p, c, bits);
    }

    [Fact]
    public void BuildChain_GenerativeTail_SwapsExactlyTheWindows()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853, false);
        (List<byte[]> openOn, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853, true);

        // Topology identical: same open, same 25 tail bunches, same per-bunch declared sizes.
        Assert.Equal(openOff.Count, openOn.Count);
        Assert.Equal(25, tailOff.Count);
        Assert.Equal(25, tailOn.Count);

        // r83 scope: W2 (Equipment, indices 3..7) CANNOT be zero-filled (its value length is
        // content-shaped - the client read comes up short -> Mismatch read -> pawn RPC field-cache
        // poison; live A/B 2026-11-12). It rides verbatim with 971+, byte-identical to the replay.
        for (int i = 3; i < 8; i++)
        {
            string offB64 = Convert.ToBase64String(tailOff[i]), onB64 = Convert.ToBase64String(tailOn[i]);
            Assert.Equal(offB64, onB64);   // tail[3..7] = W2 verbatim
        }
        for (int i = 12; i < 25; i++)
        {
            string offB64 = Convert.ToBase64String(tailOff[i]), onB64 = Convert.ToBase64String(tailOn[i]);
            Assert.Equal(offB64, onB64);   // tail[i] must not change for i >= 12 (971+)
        }

        // The generative windows (W1 = bunches 0..2, W3 = bunches 8..11) concatenate back to the
        // emitter's window buffers bit-exactly, with the heads' pme suppressed (the captured heads
        // carry export sections the open bunch's Ch19StorageExports already provide).
        foreach ((int win, int start) in new[] { (0, 0), (2, 8) })
        {
            byte[] window = StoragePayloadEmitter.BuildCh19Window(block, win, out int wBits);
            int[] split = StoragePayloadEmitter.Ch19WindowSplit(win);
            var merged = new byte[(wBits + 7) / 8];
            int offset = 0;
            for (int s = 0; s < split.Length; s++)
            {
                (ParsedBunch h, byte[] content, int bits) = Extract(tailOn[start + s]);
                Assert.Equal(split[s], bits);
                Assert.True(h.IsPartial);
                Assert.Equal(s == 0, h.PartialInitial);
                Assert.False(h.HasPackageMapExports);       // generative heads carry NO export section
                for (int b = 0; b < bits; b++)
                {
                    if (((content[b >> 3] >> (b & 7)) & 1) != 0) { merged[(offset + b) >> 3] |= (byte)(1 << ((offset + b) & 7)); }
                }
                offset += bits;
            }
            Assert.Equal(wBits, offset);
            string winB64 = Convert.ToBase64String(window, 0, (wBits + 7) / 8);
            string mergedB64 = Convert.ToBase64String(merged);
            Assert.Equal(winB64, mergedB64);
        }

        // The gate-OFF heads DO carry exports (unchanged replay) - the discriminator.
        (ParsedBunch h0, _, _) = Extract(tailOff[0]);
        Assert.True(h0.HasPackageMapExports);
        (ParsedBunch h972On, _, _) = Extract(tailOn[13]);   // the 972 bundle keeps its export section
        Assert.True(h972On.HasPackageMapExports);
        (ParsedBunch hW2On, _, _) = Extract(tailOn[3]);     // W2 verbatim keeps its export-carrying head
        Assert.True(hW2On.HasPackageMapExports);
        Assert.Equal(-1, StoragePayloadEmitter.Ch19WindowIndex(962));   // r83: Equipment not generative
    }
}
