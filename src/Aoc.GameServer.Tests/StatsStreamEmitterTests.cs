// r90 (P6-c increment 1) oracles: the generative StatsComponent block inside the ch19 972-983
// component window. Grammar = the r90 crack (STATUS round 90 — IDA sub_33BF980/sub_33CD100 +
// the r89 live client trace 'Read NumChanged: 7' / 'New. ID: N. New Element!'):
//   block  = [bHasRepLayout=0][bIsActor=0][FGuid 128][bStablyNamed=1][SIP(payloadBits)]
//   payload= [SerializeInt(handle, 24)][SIP(windowBits)][window] x {h3,h5,h6,h10}, NO terminator
//   window = [u32 A][u32 0][u32 0][u32 D][1b 0]            (129-bit header)
//            + ops x [u32 NetId][u64 Record][f32 Value]   (128-bit ops; h10 = 112-bit special)
// Tests: the generated block decodes exactly (framing, per-member window sizes {43265,12417,
// 1537,241}, known ops, flush, no terminator); the full generated block is BIT-IDENTICAL to the
// remapped captured block (the op tables re-encode the capture's payload exactly — verified
// offline; the only per-session field is the block header guid, which the remap rewrites the same
// way); the chain-level swap keeps the pInit head + other blocks + capture roles + seqs; and the
// gate-OFF path stays byte-identical to the shipped replay.
using System.Linq;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class StatsStreamEmitterTests
{
    private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("stats-swap-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "StatsSwapTest" };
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

    // Ue5BitReader is a STRUCT — helpers must take it by ref or the read never advances the caller.
    private static uint ReadFloatBits(ref Ue5BitReader r) => r.ReadUInt32();

    // ---- the emitter alone ----------------------------------------------------

    [Fact]
    public void RenderStatWindow_FollowsTheTrueFastArrayGrammar()
    {
        byte[] window = StatsStreamEmitter.RenderStatWindow(
            BaseCharacterStatOps.H6, StatsStreamEmitter.H6HeaderA, StatsStreamEmitter.H6HeaderD, out int bits);
        Assert.Equal(129 + 11 * 128, bits);   // header + 11 ops

        var r = new Ue5BitReader(window, bits);
        r.SetBunchEnd(bits);
        Assert.Equal(StatsStreamEmitter.H6HeaderA, r.ReadUInt32());   // A = 43 (capture)
        Assert.Equal(0u, r.ReadUInt32());                             // B
        Assert.Equal(0u, r.ReadUInt32());                             // C (rep-id table)
        Assert.Equal(StatsStreamEmitter.H6HeaderD, r.ReadUInt32());   // D = 22 (capture)
        Assert.Equal(0, r.ReadBit());                                 // delta-kind bit
        foreach ((uint id, ulong record, uint valueBits) in BaseCharacterStatOps.H6)
        {
            Assert.Equal(id, r.ReadUInt32());
            Assert.Equal(record, r.ReadUInt64());
            Assert.Equal(valueBits, ReadFloatBits(ref r));
        }
        Assert.Equal(bits, r.Position);           // decodes flush
    }

    [Fact]
    public void WriteStatsBlock_DecodesAllFourMembers_ToTheExactEnd()
    {
        (PlayerNetGuidBlock block, _) = MakeSpawn();
        var w = new Ue5BitWriter(65536);
        StatsStreamEmitter.WriteStatsBlock(w, block.StatsComponent, 60,
            SpawnEmitters.RandomHash(block.StatsComponent));
        int total = w.BitPosition;
        Assert.Equal(57_706, total);            // 155b header + 57,551b payload — the capture's size

        var r = new Ue5BitReader(w.RawBytes, total);
        r.SetBunchEnd(total);
        Assert.Equal(0, r.ReadBit());           // bHasRepLayout = 0 -> pure property stream
        Assert.Equal(0, r.ReadBit());           // bIsActor = 0
        ulong obj = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
        Assert.Equal(block.StatsComponent, obj);  // the MINTED id, never the captured 10341566
        Assert.Equal(60u, r.ReadUInt32());
        Assert.Equal(SpawnEmitters.RandomHash(block.StatsComponent), r.ReadUInt32());
        Assert.Equal(1, r.ReadBit());           // bStablyNamed
        long payloadBits = (long)r.ReadSip()!.Value;
        int payloadStart = r.Position;
        Assert.Equal(57_551, payloadBits);
        Assert.Equal(total, payloadStart + payloadBits);

        uint[] wantHandles = [3, 5, 6, 10];
        long[] wantWin = [43_265, 12_417, 1_537, 241];
        for (int m = 0; m < 4; m++)
        {
            Assert.Equal(wantHandles[m], r.ReadSerializeInt(BaseCharacterStatOps.OrdinalBound));
            long wb = (long)r.ReadSip()!.Value;
            Assert.Equal(wantWin[m], wb);
            Assert.Equal(StatsWindowMemberA(m)!.Value, r.ReadUInt32()); // A
            Assert.Equal(0u, r.ReadUInt32());
            Assert.Equal(0u, r.ReadUInt32());
            Assert.Equal(StatsWindowMemberD(m), r.ReadUInt32());                    // D
            Assert.Equal(0, r.ReadBit());
            int opsEnd = r.Position + (int)wb - 129;
            if (m < 3)
            {
                (uint Id, ulong Record, uint ValueBits)[] ops = m == 0
                    ? BaseCharacterStatOps.H3 : m == 1 ? BaseCharacterStatOps.H5 : BaseCharacterStatOps.H6;
                foreach ((uint id, ulong record, uint valueBits) in ops)
                {
                    Assert.Equal(id, r.ReadUInt32());
                    Assert.Equal(record, r.ReadUInt64());
                    Assert.Equal(valueBits, ReadFloatBits(ref r));
                }
            }
            else
            {
                var h10 = BaseCharacterStatOps.H10;
                Assert.Equal(h10.Id, r.ReadUInt32());
                Assert.Equal(h10.Record, r.ReadUInt64());
                Assert.Equal((uint)h10.Tail16, r.ReadUInt16());
            }
            Assert.Equal(opsEnd, r.Position);
        }
        Assert.Equal(total, r.Position);        // NO terminator — streams end at exhaustion
    }

    private static uint? StatsWindowMemberA(int m) => m switch
    {
        0 => StatsStreamEmitter.H3HeaderA,
        1 => StatsStreamEmitter.H5HeaderA,
        2 => StatsStreamEmitter.H6HeaderA,
        _ => BaseCharacterStatOps.H10.A,
    };

    private static uint StatsWindowMemberD(int m) => m switch
    {
        0 => StatsStreamEmitter.H3HeaderD,
        1 => StatsStreamEmitter.H5HeaderD,
        2 => StatsStreamEmitter.H6HeaderD,
        _ => BaseCharacterStatOps.H10.D,
    };

    [Fact]
    public void StatsTables_CarryTheCalibrationAnchors()
    {
        // The six primary stats at the r60 calibration values, at the head of h3 (op order:
        // [NetId][Record][Value]; the r89 live client trace logged these exact ids/records).
        (uint, ulong, float)[] primaries =
        [
            (2u, 0x0000634D499C567CUL, 30.0f),
            (4u, 0x0000634D499C567AUL, 24.0f),
            (6u, 0x0000634D499C567BUL, 24.0f),
            (8u, 0x0000634D499C567FUL, 30.0f),
            (10u, 0x0000634D499C567DUL, 60.0f),
            (12u, 0x0000634D499C567EUL, 36.0f),
        ];
        Assert.True(BaseCharacterStatOps.H3.Length >= primaries.Length);
        for (int i = 0; i < primaries.Length; i++)
        {
            Assert.Equal(primaries[i].Item1, BaseCharacterStatOps.H3[i].Id);
            Assert.Equal(primaries[i].Item2, BaseCharacterStatOps.H3[i].Record);
            Assert.Equal(primaries[i].Item3,
                BitConverter.Int32BitsToSingle((int)BaseCharacterStatOps.H3[i].ValueBits));
        }
        // h3 head count from the capture; the sentinel op carries NetId = D = 670.
        Assert.Equal(337, BaseCharacterStatOps.H3.Length);
        Assert.Equal(670u, BaseCharacterStatOps.H3[^1].Id);
        // h5/h6 sizes + the 90.0 base-resource head of h6.
        Assert.Equal(96, BaseCharacterStatOps.H5.Length);
        Assert.Equal(11, BaseCharacterStatOps.H6.Length);
        Assert.Equal(90.0f, BitConverter.Int32BitsToSingle((int)BaseCharacterStatOps.H6[0].ValueBits));
    }

    [Fact]
    public void GeneratedBlock_CarriesNo_CapturedSessionIds()
    {
        (PlayerNetGuidBlock block, _) = MakeSpawn();
        var w = new Ue5BitWriter(65536);
        StatsStreamEmitter.WriteStatsBlock(w, block.StatsComponent, 60,
            SpawnEmitters.RandomHash(block.StatsComponent));
        int total = w.BitPosition;
        for (int b = 0; b + 128 <= total; b++)
        {
            var r = new Ue5BitReader(w.RawBytes, total) { Position = b };
            ulong lo = r.ReadUInt32(), hi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
            Assert.False(lo is >= 10341538 and <= 10341566 && srv == 60,
                $"captured-family guid {lo} at bit {b}");
        }
    }

    // ---- the chain-level swap --------------------------------------------------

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

    [Fact]
    public void BuildChain_GateOff_IsByteIdentical()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openDefault, List<byte[]> tailDefault) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: false, dropCh19Components: false, generativeCh19Stats: false);
        Assert.Equal(openDefault.Count, openOff.Count);
        Assert.Equal(tailDefault.Count, tailOff.Count);
        for (int i = 0; i < tailDefault.Count; i++)
        {
            Assert.Equal(Convert.ToBase64String(tailDefault[i]), Convert.ToBase64String(tailOff[i]));
        }
    }

    [Fact]
    public void BuildChain_StatsSwap_ReplacesExactlyTheStatsBlock()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        const int StatsStart = 4_209 + 18_829;
        const int StatsEnd = 4_209 + 76_535;

        // The generative path ships on top of the r84 default storage route; compare against the
        // same storage setting so ONLY the 972 window differs.
        (List<byte[]> _, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true);
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, dropCh19Components: false, generativeCh19Stats: true);

        // The r90 block is the capture's payload re-encoded from the op tables, and the remap
        // rewrites the same header guid the same way — so the swapped window must be BIT-IDENTICAL
        // to the remapped verbatim window (the r89 sparse block differed; r90 is exact).
        byte[] refWin = MergeTail(tailOff, 12, tailOff.Count - 12, out int refTotal);
        byte[] swapWin = MergeTail(tailOn, 12, tailOn.Count - 12, out int swapTotal);
        Assert.Equal(82_444, refTotal);
        Assert.Equal(82_444, swapTotal);
        Assert.Equal(Convert.ToBase64String(refWin), Convert.ToBase64String(swapWin));

        // Cross-check the swapped region against an independently built block.
        var gen = new Ue5BitWriter(65536);
        StatsStreamEmitter.WriteStatsBlock(gen, block.StatsComponent, 60,
            SpawnEmitters.RandomHash(block.StatsComponent));
        Assert.Equal(57_706, gen.BitPosition);
        Assert.Equal(Convert.ToBase64String(CopyBits(gen.ToArray(), 0, 57_706)),
                     Convert.ToBase64String(CopyBits(swapWin, StatsStart, 57_706)));
        // Head + tail regions untouched: identical by the assert above (whole-window equality).
        _ = StatsEnd;
    }

    [Fact]
    public void BuildChain_StatsSwap_KeepsCaptureRoles_AndContiguousSeqs()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> _, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853,
            generativeCh19Storage: true, generativeCh19Stats: true);

        ushort? prev = null;
        foreach ((byte[] bunch, int idx) in tailOn.Select((b, i) => (b, i)))
        {
            (ParsedBunch h, _, _) = Extract(bunch);
            ushort seq = (ushort)h.CheckSequence;
            Assert.Equal(prev is null ? seq : (ushort)(prev + 1), seq);   // contiguous, baked-seq law
            prev = seq;
            if (idx < 12) { continue; }   // window starts at the 13th tail bunch (959/962/967/971 before)

            Assert.True(h.IsReliable);
            Assert.True(h.IsPartial);
        }
        // The swapped window keeps the capture's 12-bunch shape (the r90 block is the same size
        // as the captured one): head = pInit + pme, final = pFinal, cont in between.
        int winIdx = tailOn.Count - 12;
        (ParsedBunch head, _, int headBits) = Extract(tailOn[winIdx]);
        Assert.Equal(4209, headBits);
        Assert.True(head.PartialInitial);
        Assert.True(head.HasPackageMapExports);            // the captured pInit export section stays
        Assert.False(head.PartialFinal);
        for (int i = winIdx + 1; i < tailOn.Count - 1; i++)
        {
            (ParsedBunch mid, _, _) = Extract(tailOn[i]);
            Assert.False(mid.PartialInitial);
            Assert.False(mid.PartialFinal);
        }
        (ParsedBunch last, _, _) = Extract(tailOn[^1]);
        Assert.True(last.PartialFinal);
        Assert.False(last.PartialInitial);
    }
}
