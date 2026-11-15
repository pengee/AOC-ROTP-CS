// r95 (P6-c increment 3a) oracles: the generative pInit export head of the ch19 972-983
// component window - window bits [0..4,209), the LAST capture-derived region of the head
// bunch. The r95 full decode (Debugging walk reusing the IDA-confirmed sub_42740F0 grammar
// from s2_decode_export_full.py): [bit0=0][NumGUIDs=8 u32][8 recursive entries] consuming
// EXACTLY 4,209 bits - entries 0-6 = the pawn's path-registered components (minted triples
// sid 60 + RandomHash, outer = the pawn triple, flags 0x07/0x06, ANSI path, checksum),
// OwnerInfo on its STATIC triple (10341544|60|1860730596 - deliberately un-remapped), and
// entry 7 = the two-level class registration ResourceStorageComponent ->
// /Script/GameSystemsPlugin under the client's deterministic path-mint guids. Bit-exact
// same-size swap: the full window must be bit-identical to the remapped replay.
using System;
using System.Linq;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class PInitHeadSwapTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("pinit-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "PInitSwapTest" };
        return (block, profile);
    }

    private static byte[] CopyBits(byte[] src, int startBit, int lenBits)
    {
        byte[] dst = new byte[(lenBits + 7) / 8];
        var r = new Ue5BitReader(src, src.Length * 8) { Position = startBit };
        for (int i = 0; i < lenBits; i++)
        {
            if (r.ReadBit() != 0) { dst[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return dst;
    }

    private static (ParsedBunch Header, byte[] Content, int Bits) Extract(byte[] bunch)
    {
        var r = new Ue5BitReader(bunch, bunch.Length * 8);
        ParsedBunch? p = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(p);
        int bits = (int)p!.BunchDataBits;
        byte[] c = new byte[(bits + 7) / 8];
        for (int i = 0; i < bits; i++)
        {
            if (r.ReadBit() != 0) { c[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        return (p, c, bits);
    }

    private static byte[] MergeTail(List<byte[]> tail, int start, int count, out int totalBits)
    {
        int[] bits = new int[count];
        totalBits = 0;
        for (int i = 0; i < count; i++)
        {
            (_, _, bits[i]) = Extract(tail[start + i]);
            totalBits += bits[i];
        }
        byte[] merged = new byte[(totalBits + 7) / 8];
        int pos = 0;
        for (int i = 0; i < count; i++)
        {
            (_, byte[] content, int n) = Extract(tail[start + i]);
            for (int b = 0; b < n; b++)
            {
                if (((content[b >> 3] >> (b & 7)) & 1) != 0) { merged[(pos + b) >> 3] |= (byte)(1 << ((pos + b) & 7)); }
            }
            pos += n;
        }
        return merged;
    }

    // The recursive export-entry reader (mirror of s2_decode_export_full.py Dec.entry).
    // Ue5BitReader is a STRUCT - ref or the caller's position freezes (the r93 trap).
    private sealed record EntryRec(ulong Obj, uint Sid, uint Rnd, byte Flags, string? Path, uint? Ck, EntryRec? Outer);

    private static EntryRec ReadEntry(ref Ue5BitReader r)
    {
        ulong obj = r.ReadUInt64();
        uint sid = r.ReadUInt32();
        uint rnd = r.ReadUInt32();
        if (obj == 0) { return new EntryRec(0, sid, rnd, 0, null, null, null); }
        byte flags = (byte)r.ReadUInt8();
        EntryRec? outer = null;
        string? path = null;
        uint? ck = null;
        if ((flags & 1) != 0)
        {
            outer = ReadEntry(ref r);
            uint len = r.ReadUInt32();
            Assert.InRange(len, 1u, 4096u);
            char[] cs = new char[len];
            for (int i = 0; i < len; i++) { cs[i] = (char)r.ReadUInt8(); }
            path = new string(cs, 0, (int)len - 1);   // strip NUL
            if ((flags & 4) != 0) { ck = r.ReadUInt32(); }
        }
        return new EntryRec(obj, sid, rnd, flags, path, ck, outer);
    }

    [Fact]
    public void WritePInitExportHead_DecodesToExact4209End_WithExpectedEntries()
    {
        (PlayerNetGuidBlock block, SpawnProfile _) = MakeSpawn();
        var w = new Ue5BitWriter(1024);
        ComponentChainEmitter.WritePInitExportHead(w, block);
        Assert.Equal(ComponentChainEmitter.PInitHeadBits, w.BitPosition);
        Assert.Equal(4_209, w.BitPosition);

        var r = new Ue5BitReader(w.ToArray(), w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        Assert.Equal(0, r.ReadBit());   // bHasRepLayoutExport = 0
        Assert.Equal(8u, r.ReadUInt32()); // NumGUIDs

        (ulong obj, string path, uint ck)[] expect =
        {
            (block.AlignmentComponent, "AlignmentComponent", 0x3FBD829C),
            (block.BaseCharacterInfo, "BaseCharacterInfo", 0xAFF9746F),
            (block.CombatComponent, "CombatInfo", 0xB9F1A7BC),
            (block.AbilityComponent, "AbilityComponent", 0x9E63AE5C),
            (block.StatsComponent, "StatsComponent", 0xF04938D2),
            (ComponentChainEmitter.OwnerInfoStaticObj, "OwnerInfo", 0xF05C630D),
            (block.Appearance, "Character Appearance", 0x864DDE37),
        };
        for (int i = 0; i < 7; i++)
        {
            EntryRec e = ReadEntry(ref r);
            Assert.Equal(expect[i].obj, e.Obj);
            Assert.Equal(60u, e.Sid);
            uint rnd = i == 5 ? ComponentChainEmitter.Ch19StaticRandomizer
                              : SpawnEmitters.RandomHash(expect[i].obj);
            Assert.Equal(rnd, e.Rnd);
            Assert.Equal((byte)0x07, e.Flags);
            Assert.Equal(expect[i].path, e.Path);
            Assert.Equal(expect[i].ck, e.Ck);
            // Outer = the pawn triple, flags 0x06, no path.
            Assert.NotNull(e.Outer);
            Assert.Equal(block.Pawn, e.Outer!.Obj);
            Assert.Equal(60u, e.Outer.Sid);
            Assert.Equal(SpawnEmitters.RandomHash(block.Pawn), e.Outer.Rnd);
            Assert.Equal((byte)0x06, e.Outer.Flags);
            Assert.Null(e.Outer.Path);
        }

        // Entry 7: the two-level class registration (sid/rnd 0, loadable, flags 0x05).
        EntryRec c = ReadEntry(ref r);
        Assert.Equal(ResourceStorageBind.ClassGuid().ObjectId, c.Obj);
        Assert.Equal(0u, c.Sid);
        Assert.Equal(0u, c.Rnd);
        Assert.Equal((byte)0x05, c.Flags);
        Assert.Equal("ResourceStorageComponent", c.Path);
        Assert.Equal(0xF3927CCDu, c.Ck);
        Assert.NotNull(c.Outer);
        Assert.Equal(ComponentChainEmitter.GameSystemsPluginObj, c.Outer!.Obj);
        Assert.Equal(0u, c.Outer.Sid);
        Assert.Equal(0u, c.Outer.Rnd);
        Assert.Equal((byte)0x05, c.Outer.Flags);
        Assert.Equal("/Script/GameSystemsPlugin", c.Outer.Path);
        Assert.Equal(0u, c.Outer.Ck);
        Assert.NotNull(c.Outer.Outer);
        Assert.Equal(0UL, c.Outer.Outer!.Obj); // NULL-outer terminator (128 zero bits)

        Assert.Equal(w.BitPosition, r.Position); // flush - no trailing bits
    }

    [Fact]
    public void BuildChain_PInitSwap_WindowBitIdenticalToReplay()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19PInit: true);

        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        // The head region of the swapped window IS the emitter output (region cross-check).
        var gen = new Ue5BitWriter(1024);
        ComponentChainEmitter.WritePInitExportHead(gen, block);
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 4_209)),
                     Convert.ToBase64String(CopyBits(swapWin, AppearanceChainEmitter.PInitHeadStart, 4_209)));
    }

    [Fact]
    public void BuildChain_AllSixSwaps_WindowBitIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailRef) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailAll) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true, generativeCh19Combat: true,
            generativeCh19Resource: true, generativeCh19Root: true, generativeCh19Alignment: true,
            generativeCh19PInit: true);

        byte[] refWin = MergeTail(tailRef, 12, tailRef.Count - 12, out _);
        byte[] allWin = MergeTail(tailAll, 12, tailAll.Count - 12, out _);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(allWin));
    }

    [Fact]
    public void BuildChain_PInitGateOff_IsByteIdenticalToDefault()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false,
            generativeCh19Combat: false, generativeCh19Resource: false, generativeCh19Root: false,
            generativeCh19Alignment: false, generativeCh19PInit: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }
}
