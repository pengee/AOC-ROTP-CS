// P4 SWEEP 2 (r75) - THE storage windows' payload battery against the SDK signatures:
//   RPC form = WriteRpcBlock mirror: [0][1][SIP blockBits][SerializeIntFull(handle<<1, 2048)]
//   [SIP valueBits][value]. Value = ClientReceiveStoragePayload params (SDK 27566/3626):
//   [TargetStorage 128-bit guid][FItemStorageData struct]. Struct member order per SDK
//   structs.hpp:14322; FItemStorageNode:8981; FItemInstance:8943 (the 0x10 pad = the two
//   hidden int64s - FDesignDataObjectId form, printed as hex); FPersistedStats = TArray of
//   {i64 StatId, i32 StatModValue}. VALIDATION anchors: processed starts 513/521/545, the
//   component triples at @558/582/606, MaximumItems in {140,166,200,48}. Scratch - prints;
//   asserts only on the structural anchors once a parse closes.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpStoragePayloadDecode(ITestOutputHelper output)
{
    private const uint HandleMax = 2048;

    private static readonly (string Name, byte[] C, int Bits, int PInit, int TripleAt)[] Windows =
    [
        ("W1 Backpack", PcPostInitWindowProbe.Window1Content, 13854, 513, 558),
        ("W2 Equipment", PcPostInitWindowProbe.Window2Content, 30427, 521, 582),
        ("W3 QuestStorage", PcPostInitWindowProbe.Window3Content, 19242, 545, 606),
    ];

    [Fact]
    public void T1_RpcHeadAt_ProcessedStart()
    {
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            output.WriteLine($"==== {name} total={bits} processedStart={pInit} knownTriple@{tripleAt}");
            TryRpcHead(c, bits, pInit, out int valueStart, out uint handle);
            // raw hex from handle end to triple+160, to pin the exact field gap
            var sb = new System.Text.StringBuilder("  raw bits: ");
            for (int i = valueStart - 16; i < tripleAt + 160 && i < bits; i += 8)
                sb.Append($"{c[i >> 3]:X2} ");
            output.WriteLine(sb.ToString());
            output.WriteLine($"  tripleAt mod 8 = {tripleAt % 8}, handleEnd(valueStart)={valueStart}, gap={tripleAt - valueStart} bits");
        }
    }

    [Fact]
    public void T2_FullValueParse_AllWindows()
    {
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            output.WriteLine($"==== {name} full value parse");
            if (!TryRpcHead(c, bits, pInit, out int valueStart, out uint handle)) continue;
            var r = new Ue5BitReader(c, bits);
            r.SetBunchEnd(bits);
            r.Position = valueStart;
            try
            {
                ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
                ulong obj = oLo | (oHi << 32);
                string which = obj == 10341546 ? "(Backpack)" : obj == 10341548 ? "(Equipment)" : obj == 10341550 ? "(QuestStorage)" : "(?!)";
                output.WriteLine($"  TargetStorage = {obj}|{srv}|{rnd} {which} @cursor {r.Position}");
                ParseItemStorageData(ref r, bits, name, output);
                output.WriteLine($"  cursor={r.Position} of {bits} (residual {bits - r.Position})");
            }
            catch (Exception e)
            {
                output.WriteLine($"  parse aborted at {r.Position}: {e.GetType().Name}: {e.Message}");
            }
        }
    }

    [Fact]
    public void T3_PlainsAndWrapped_RpcHeadScan()
    {
        // each plain's own start
        int off = 0;
        for (int i = 0; i < PcPostInitWindowProbe.PlainBits.Length; i++)
        {
            int len = PcPostInitWindowProbe.PlainBits[i];
            bool any = false;
            for (int shift = 0; shift <= 3; shift++)
            {
                if (TryRpcHead(PcPostInitWindowProbe.PlainContent, 68535, off + shift, out int vs, out uint h, quiet: true))
                {
                    output.WriteLine($"plain#{i} @{off}+{shift}: handle={h} value@{vs} (span {len})");
                    any = true; break;
                }
            }
            if (!any) output.WriteLine($"plain#{i} @{off}: no RPC head in shifts 0..3");
            off += len;
        }
        foreach ((string n, byte[] c, int b) in new[]
        {
            ("WRAP1", PcPostInitWindowProbe.Wrapped1Content, 19013),
            ("WRAP2", PcPostInitWindowProbe.Wrapped2Content, 17597),
        })
            for (int shift = 0; shift <= 3; shift++)
                if (TryRpcHead(c, b, shift, out int vs, out uint h, quiet: true))
                { output.WriteLine($"{n} @{shift}: handle={h} value@{vs}"); break; }
    }

    [Fact]
    public void T5_BruteForceAlign_ToMaximumItemsPin()
    {
        // try every value start in a window around the triple; lock = a sane ContainerName string
        // AND MaximumItems in {140,166,200,48} reached with zero parse failures.
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            int best = -1;
            for (int v = pInit; v <= tripleAt + 8 && v + 600 < bits; v++)
            {
                try
                {
                    var r = new Ue5BitReader(c, bits) { Position = v };
                    r.SetBunchEnd(bits);
                    // optional 128-bit target guid
                    int probe = v;
                    ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
                    ulong obj = oLo | (oHi << 32);
                    bool hasGuid = obj is >= 10341546 and <= 10341556 && srv == 60;
                    if (!hasGuid) { r.Position = v; }
                    int cnt = (int)r.ReadUInt32();
                    if (cnt is not (> 0 and < 64)) continue;
                    var tmp = new byte[cnt];
                    for (int k = 0; k < cnt; k++) tmp[k] = (byte)r.ReadBits(8);
                    string s = System.Text.Encoding.ASCII.GetString(tmp);
                    bool saneName = cnt >= 2 && s.All(ch => ch is >= (char)0x20 and <= (char)0x7E or '\0');
                    if (!saneName) continue;
                    r.ReadUInt32(); // MaximumWeight
                    int maxItems = (int)r.ReadUInt32();
                    if (maxItems is not (140 or 166 or 200 or 48)) continue;
                    best = v;
                    output.WriteLine($"{name}: ALIGNED value@{v} (guid={(hasGuid ? obj.ToString() : "none")}) ContainerName='{s}' MaximumItems={maxItems}");
                    break;
                }
                catch { }
            }
            if (best < 0) output.WriteLine($"{name}: brute force found NO alignment in [{pInit}..{tripleAt + 8}]");
        }
    }

    [Fact]
    public void T6_985_GroundTruth()
    {
        // 985 = the KNOWN ClientReceiveStoragePayload(TargetStorage=ResourceStorage 10341556,
        // FItemStorageData) plain bunch (r31/r32 client-log-proven). Offset 67 = 984's 67 bits.
        byte[] c = PawnPostInitDeltaProbe.Content;
        const int bits = 6725, start = 67;
        output.WriteLine($"==== 985 @67 len5150 (ground truth RPC)");
        TryRpcHead(c, bits, start, out int valueStart, out uint handle);
        var sb = new System.Text.StringBuilder("  raw: ");
        for (int i = start; i < Math.Min(start + 160, bits); i += 8) sb.Append($"{c[i >> 3]:X2} ");
        output.WriteLine(sb.ToString());
        // full value parse from valueStart AND brute-window around it
        for (int v = start + 2; v <= valueStart + 24 && v + 300 < bits; v++)
        {
            try
            {
                var r = new Ue5BitReader(c, bits) { Position = v };
                r.SetBunchEnd(bits);
                ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
                ulong obj = oLo | (oHi << 32);
                if (obj != 10341556UL) continue;
                output.WriteLine($"  *** TargetStorage guid @bit {v} = 10341556|{srv}|{rnd}; struct@{r.Position}");
                ParseItemStorageData(ref r, bits, "985", output);
                output.WriteLine($"  985 cursor={r.Position} (985 ends at {start + 5150})");
                break;
            }
            catch (Exception e)
            {
                output.WriteLine($"  v={v}: {e.GetType().Name}: {e.Message}");
            }
        }
    }

    [Fact]
    public void T12_CorrectWidths_Parse()
    {
        // v2 widths (docs/wire/ReplicationGrammar.md §2.7, IDA-pinned): i32=32 raw, f32=64 raw(!),
        // i64=64 raw, bool=1, FVector=3xf64, FGuid net=32b, ARRAY COUNTS = slot-51 SIP varint.
        // Value anchored at (tripleAt - 1) = the [1] object-ref flag bit.
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            output.WriteLine($"==== {name} v2 parse; flag@{tripleAt - 1} should be 1");
            var r = new Ue5BitReader(c, bits) { Position = tripleAt - 1 };
            r.SetBunchEnd(bits);
            try
            {
                int flag = r.ReadBit();
                ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
                output.WriteLine($"  flag={flag} TargetStorage={oLo | (oHi << 32)}|{srv}|{rnd} struct@{r.Position}");
                ParseItemStorageDataV2(ref r, bits, output);
                output.WriteLine($"  cursor={r.Position} of {bits} (residual {bits - r.Position})");
            }
            catch (Exception e) { output.WriteLine($"  abort @{r.Position}: {e.GetType().Name}: {e.Message}"); }
        }
        // 985 too
        output.WriteLine("==== 985 v2 parse");
        {
            var r = new Ue5BitReader(PawnPostInitDeltaProbe.Content, 6725) { Position = 108 };
            r.SetBunchEnd(6725);
            try
            {
                int flag = r.ReadBit();
                ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
                output.WriteLine($"  flag={flag} TargetStorage={oLo | (oHi << 32)}|{srv}|{rnd} struct@{r.Position}");
                ParseItemStorageDataV2(ref r, 5217, output);
                output.WriteLine($"  cursor={r.Position} (985 end 5217)");
            }
            catch (Exception e) { output.WriteLine($"  abort @{r.Position}: {e.GetType().Name}: {e.Message}"); }
        }
    }

    private void ParseItemStorageDataV2(ref Ue5BitReader r, int end, ITestOutputHelper o)
    {
        int cnt = (int)r.ReadUInt32();
        string cname = cnt is > 0 and < 256 ? ReadAnsi(ref r, cnt) : $"<bad {cnt}>";
        double maxW = BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64()));
        int maxItems = (int)r.ReadUInt32();
        int loot = r.ReadBit();
        double dropP = BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64()));
        double toDropP = BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64()));
        double mnx = D(ref r), mny = D(ref r), mnz = D(ref r);
        double mxx = D(ref r), mxy = D(ref r), mxz = D(ref r);
        int randA = r.ReadBit();
        o.WriteLine($"  ContainerName='{cname}' MaxWeight={maxW} MaximumItems={maxItems} loot={loot} dropP={dropP}/{toDropP}");
        o.WriteLine($"  impulseMin=({mnx},{mny},{mnz}) max=({mxx},{mxy},{mxz}) randA={randA} nodesCount-SIP@{r.Position}");
        ulong nNodes = r.ReadSip() ?? throw new Exception("nodes SIP null");
        o.WriteLine($"  Storage num={nNodes} @{r.Position}");
        if (nNodes > 512) throw new Exception($"nodes {nNodes} absurd");
        for (int i = 0; i < (int)nNodes && i < 40; i++)
        {
            int nodeStart = r.Position;
            long h0 = (long)r.ReadUInt64(), h1 = (long)r.ReadUInt64();
            int qty = (int)r.ReadUInt32();
            uint guid = r.ReadUInt32();
            long creation = (long)r.ReadUInt64();
            long recId = (long)r.ReadUInt64(), varId = (long)r.ReadUInt64();
            int q = (int)r.ReadUInt32(), ench = (int)r.ReadUInt32();
            double dur = D(ref r);
            int stolen = r.ReadBit();
            uint crate = r.ReadUInt32();
            long lockExp = (long)r.ReadUInt64();
            ulong nStats = r.ReadSip() ?? throw new Exception("stats SIP null");
            for (int s = 0; s < (int)nStats && s < 64; s++) { r.ReadUInt64(); r.ReadUInt32(); }
            double syncTs = D(ref r);
            int slot = (int)r.ReadUInt32();
            uint txn = r.ReadUInt32();
            int check = r.ReadBit();
            ulong nPerm = r.ReadSip() ?? throw new Exception("perm SIP null");
            for (int p = 0; p < (int)nPerm && p < 64; p++) r.ReadUInt32();
            o.WriteLine($"  node[{i}] @{nodeStart}..{r.Position} ({r.Position - nodeStart}b): h0=0x{h0:X16} h1=0x{h1:X16} qty={qty} guid=0x{guid:X8} " +
                        $"rec=0x{recId:X16} var=0x{varId:X16} q={q} ench={ench} dur={dur} crate=0x{crate:X8} stats={nStats} slot={slot} txn=0x{txn:X8} perms={nPerm}");
            if (r.Position > end) throw new Exception("node overran end");
        }
        int bcr = r.ReadBit();
        double dimX = D(ref r), dimY = D(ref r);
        ulong nCols = r.ReadSip() ?? 0;
        o.WriteLine($"  bClientRetrieve={bcr} Dim=({dimX},{dimY}) OverrideMatrix num={nCols} @{r.Position}");
        for (int i = 0; i < (int)nCols && i < 64; i++)
        {
            ulong m = r.ReadSip() ?? throw new Exception("col SIP null");
            if (m > 512) throw new Exception($"col {i} num {m} absurd @{r.Position}");
            for (int k = 0; k < (int)m; k++) r.ReadUInt32();
        }
        o.WriteLine($"  struct consumed to @{r.Position}");
    }

    private static double D(ref Ue5BitReader r) => BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64()));

    [Fact]
    public void T13_Production_Changelist_Decode()
    {
        // The client-verified changelist reader (docs/wire/ReplicationGrammar.md SS2.8 / SS5):
        // [SerializeInt(handle, maxHandle)][SIP payloadBits][payload]. The storage components hang
        // off the PAWN's flattened command space (component +1 law; r53-D gap [98..1025); the 971
        // precedent decoded ClientReceiveStoragePayload at h108).
        var schema = Aoc.GameServer.Protocol.Schema.PlayerPawnSchema.Build();
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            byte[] proc = ExtractBits(c, pInit, bits - pInit);
            output.WriteLine($"==== {name} changelist decode (processed {bits - pInit}b)");
            foreach (int? max in new int?[] { null, 1032, 2048, 4096, 8192, 32768, 65536 })
            {
                try
                {
                    var props = Aoc.GameServer.Replay.ActorPropertyReader.Decode(3, 0, 0, proc, schema, max);
                    output.WriteLine($"  maxHandle={max.GetValueOrDefault()} {(max is null ? "(schema)" : "")} -> {props.Count} props: " +
                        string.Join(" ", props.Take(8).Select(p => $"[h{p.Handle} {p.Name} {p.PayloadBits}b {p.Value}]")));
                    if (props.Count > 8) output.WriteLine($"      ... +{props.Count - 8} more");
                }
                catch (Exception e) { output.WriteLine($"  maxHandle={max}: THREW {e.GetType().Name}"); }
            }
        }
        // sanity: 985 as a changelist on the pawn schema (its RPC was h108-decoded at 971)
        byte[] c985 = ExtractBits(PawnPostInitDeltaProbe.Content, 67, 5150);
        foreach (int? max in new int?[] { 1032, 2048, 4096 })
        {
            var props = Aoc.GameServer.Replay.ActorPropertyReader.Decode(19, 0, 0, c985, schema, max);
            output.WriteLine($"985 maxHandle={max}: {props.Count} props: " + string.Join(" ", props.Take(4).Select(p => $"[h{p.Handle} {p.Name} {p.PayloadBits}b]")));
        }
    }

    private static byte[] ExtractBits(byte[] src, int startBit, int lenBits)
    {
        var dst = new byte[(lenBits + 7) / 8];
        var r = new Ue5BitReader(src, src.Length * 8) { Position = startBit };
        for (int i = 0; i < lenBits; i++)
            if (r.ReadBit() != 0) dst[i >> 3] |= (byte)(1 << (i & 7));
        return dst;
    }

    [Fact]
    public void T14_Struct_Body_PinScan()
    {
        // Envelope (971 precedent, docs/wire + tail_structural_decode.txt): [0][1][SIP payload]
        // [SerializeInt h][SIP len][1][guid128][FItemStorageData]. Body = 4-byte-aligned fields:
        // [i32 len][NUL][pad][u32 MaximumItems=PIN][...]. Anchor the pin u32 in the first 400b,
        // then print the aligned u32 grid from there for manual mapping.
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            int body = tripleAt + 128;
            output.WriteLine($"==== {name} body@{body}");
            var pins = new List<string>();
            for (int i = body; i + 32 <= body + 600 && i + 32 <= bits; i++)
            {
                var fr = new Ue5BitReader(c, bits) { Position = i };
                uint v = fr.ReadUInt32();
                if (v is 140 or 166 or 200 or 48) pins.Add($"{v}@{i}(+{i - body})");
            }
            output.WriteLine($"  pin u32 hits: {(pins.Count == 0 ? "none" : string.Join(" ", pins))}");
            // aligned grid at body+64 (971's MaximumItems sat at +64) and nearby, step 32
            foreach (int start in new[] { body + 32, body + 64 })
            {
                var g = new System.Text.StringBuilder($"  grid@+{start - body}: ");
                for (int i = start; i + 32 <= start + 480 && i + 32 <= bits; i += 32)
                {
                    var fr = new Ue5BitReader(c, bits) { Position = i };
                    g.Append($"{fr.ReadUInt32()} ");
                }
                output.WriteLine(g.ToString());
            }
        }
    }

    [Fact]
    public void T15_971Parser_On_Windows_And_Diff()
    {
        // The EXACT Phase-E entry parser (TmpTailStructuralDecode.DecodeNoRepRoot):
        // handle = UE bounded SerializeInt (mask+val >= max break) max 173; len = 8-bit chunked
        // (bit0 cont, 7 data bits, LSB chunks). Run over each window's block payload
        // (after [0][1]+SIP blockBits) and print entries + value field boundaries.
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            var r0 = new Ue5BitReader(c, bits) { Position = pInit };
            r0.ReadBit(); r0.ReadBit();
            ulong? bb = r0.ReadSip();
            int payloadStart = r0.Position;
            int payloadBits = (int)bb!;
            output.WriteLine($"==== {name} block payload [{payloadStart}..{payloadStart + payloadBits}) (window end {bits})");
            int[] b = BitMap(c, bits);
            int pos = payloadStart, idx = 0;
            while (pos < payloadStart + payloadBits && idx < 16)
            {
                (uint h, int hb, bool ovf) = ReadBounded(b, pos, payloadStart + payloadBits, 173);
                if (ovf) { output.WriteLine($"  entry[{idx}] handle-overflow @{pos}"); break; }
                pos += hb;
                (uint len, int lb, bool lov) = ReadChunked(b, pos, payloadStart + payloadBits);
                if (lov) { output.WriteLine($"  entry[{idx}] h={h} len-overflow @{pos}"); break; }
                pos += lb;
                output.WriteLine($"  entry[{idx}] h={h} len={len} value@{pos}..{pos + (int)len} {(len > (uint)(payloadStart + payloadBits - pos) ? "OVERRUN" : "")}");
                if (pos < tripleAt + 4)
                {
                    int flag = b[pos];
                    output.WriteLine($"    value flag={flag} (expected 1 at {pos}; triple@{tripleAt})");
                }
                if (len > (uint)(payloadStart + payloadBits - pos)) break;
                pos += (int)len;
                idx++;
            }
            output.WriteLine($"  stream ended @{pos} (payloadEnd {payloadStart + payloadBits}, delta {payloadStart + payloadBits - pos})");
        }

        // DIFF the two EMPTY containers (W1 vs W3) over [pInit..+4000): the differing bits =
        // the exact field grid a fresh-character emission must own.
        {
            byte[] a = PcPostInitWindowProbe.Window1Content, bq = PcPostInitWindowProbe.Window3Content;
            int nbits = 4000;
            var runs = new List<string>();
            int runStart = -1;
            for (int i = 0; i < nbits; i++)
            {
                int ba = (a[(513 + i) >> 3] >> ((513 + i) & 7)) & 1;
                int bb2 = (bq[(545 + i) >> 3] >> ((545 + i) & 7)) & 1;
                bool diff = ba != bb2;
                if (diff && runStart < 0) runStart = i;
                if (!diff && runStart >= 0) { runs.Add($"[{runStart}..{i})"); runStart = -1; }
            }
            if (runStart >= 0) runs.Add($"[{runStart}..{nbits})");
            output.WriteLine($"W1^W3 diff runs (rel to processed starts): {runs.Count}: {string.Join(" ", runs.Take(40))}");
        }
        // nonzero-bit runs of W1 body (the empty-container VALUE inventory)
        foreach ((string nm, byte[] cc, int st) in new (string, byte[], int)[]
        {
            ("W1", PcPostInitWindowProbe.Window1Content, 513),
            ("W3", PcPostInitWindowProbe.Window3Content, 545),
        })
        {
            int bitsTot = nm == "W1" ? 13854 : 19242;
            var runs = new List<string>();
            int rs = -1;
            for (int i = st; i < bitsTot; i++)
            {
                int v = (cc[i >> 3] >> (i & 7)) & 1;
                if (v == 1 && rs < 0) rs = i;
                if (v == 0 && rs >= 0) { if (i - rs < 200) runs.Add($"[{rs}..{i})"); rs = -1; }
            }
            output.WriteLine($"{nm} nonzero runs (<200b): {runs.Count}: {string.Join(" ", runs.Take(60))}");
        }
    }

    [Fact]
    public void T16_Header_Split_Matrix()
    {
        // Empirical law: the value flag sits at tripleAt-1 in every stream. Solve the entry
        // header [h][len] = bits [payloadStart .. tripleAt-1) : h = bounded(max) for max over
        // the candidate flattened-space sizes, len = chunked; require len ~= blockEnd-(tripleAt-1)
        // (the whole value = flag+guid+struct+tail-to-block-end).
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            var r0 = new Ue5BitReader(c, bits) { Position = pInit };
            r0.ReadBit(); r0.ReadBit();
            ulong? bb = r0.ReadSip();
            int payloadStart = r0.Position;
            int valueAt = tripleAt - 1;
            long wantLen = payloadStart + (long)bb! - valueAt;
            int headerBits = valueAt - payloadStart;
            output.WriteLine($"==== {name} payload@{payloadStart} blockEnd={payloadStart + (long)bb!} header={headerBits}b wantLen={wantLen}");
            for (uint max = 2; max <= 70000; max = max <= 64 ? max + 1 : max * 2)
            {
                int[] bm = BitMap(c, bits);
                (uint h, int hb, bool ovf) = ReadBounded(bm, payloadStart, payloadStart + headerBits + 40, max);
                if (ovf || payloadStart + hb > valueAt) continue;
                (uint len, int lb, bool lov) = ReadChunked(bm, payloadStart + hb, payloadStart + headerBits + 40);
                if (payloadStart + hb + lb != valueAt) continue;
                output.WriteLine($"  max={max}: h={h} ({hb}b) len={len} ({lb}b) {(Math.Abs(len - (uint)wantLen) < 8 ? "<== LEN MATCHES block-to-end" : (len + 129 == (uint)wantLen ? "<== len = value-minus-flag-guid?" : $"(delta to want {len - wantLen})"))}");
            }
        }
    }

    private static int[] BitMap(byte[] c, int bits)
    {
        var b = new int[bits];
        for (int i = 0; i < bits; i++) b[i] = (c[i >> 3] >> (i & 7)) & 1;
        return b;
    }

    private static (uint, int, bool) ReadBounded(int[] bits, int pos, int end, uint max)
    {
        uint mask = 1, val = 0;
        int p = pos;
        while (mask != 0)
        {
            if (p >= end) return (val, p - pos, true);
            if (bits[p] == 1) val |= mask;
            mask <<= 1;
            p++;
            if (mask + val >= max) break;
        }
        return (val, p - pos, false);
    }

    private static (uint, int, bool) ReadChunked(int[] bits, int pos, int end)
    {
        uint val = 0;
        int shift = 0, p = pos, chunks = 0;
        while (chunks < 5)
        {
            if (p + 8 > end) return (val, p - pos, true);
            uint b = 0;
            for (int i = 0; i < 8; i++) b |= (uint)bits[p + i] << i;
            p += 8;
            val |= (b >> 1) << shift;
            shift += 7;
            chunks++;
            if ((b & 1) == 0) return (val, p - pos, false);
        }
        return (val, p - pos, true);
    }

    // ============================ struct parsers ============================

    private static void ParseItemStorageData(ref Ue5BitReader r, int bits, string win, ITestOutputHelper o)
    {
        int cnt = (int)r.ReadUInt32();
        string name = cnt is > 0 and < 256 ? ReadAnsi(ref r, cnt) : $"<bad FString saveNum {cnt}>";
        if (cnt is > 0 and < 256) o.WriteLine($"  ContainerName='{name}' (saveNum={cnt})");
        float maxWeight = F(ref r);
        int maxItems = (int)r.ReadUInt32();
        int lootFountain = r.ReadBit();
        float dropPct = F(ref r), toDropPct = F(ref r);
        (float, float, float) minImp = (F(ref r), F(ref r), F(ref r));
        (float, float, float) maxImp = (F(ref r), F(ref r), F(ref r));
        int randAng = r.ReadBit();
        string pin = maxItems is 140 or 166 or 200 or 48 ? "PINNED-VALUE SET" : "NOT in 140/166/200/48";
        o.WriteLine($"  MaximumWeight={maxWeight} MaximumItems={maxItems} bLootFountain={lootFountain} " +
                    $"drop%={dropPct}/{toDropPct} impulse {minImp}/{maxImp} randAng={randAng} @(in {pin})");
        int nNodes = (int)r.ReadUInt32();
        o.WriteLine($"  Storage array num={nNodes} @{r.Position}");
        if (nNodes is < 0 or > 256) throw new Exception($"Storage num {nNodes} out of range");
        for (int i = 0; i < nNodes; i++)
        {
            int nodeStart = r.Position;
            long g1 = (long)r.ReadUInt64(), g2 = (long)r.ReadUInt64();
            int quantity = (int)r.ReadUInt32();
            ulong f1 = r.ReadUInt32(), f2 = r.ReadUInt32(), f3 = r.ReadUInt32(), f4 = r.ReadUInt32();
            long creation = (long)r.ReadUInt64();
            long recId = (long)r.ReadUInt64(), varId = (long)r.ReadUInt64();
            int quality = (int)r.ReadUInt32(), ench = (int)r.ReadUInt32();
            float durab = F(ref r);
            int stolen = r.ReadBit();
            ulong c1 = r.ReadUInt32(), c2 = r.ReadUInt32(), c3 = r.ReadUInt32(), c4 = r.ReadUInt32();
            long lockExp = (long)r.ReadUInt64();
            int nStats = (int)r.ReadUInt32();
            if (nStats is < 0 or > 64) throw new Exception($"node#{i} StatsInt32 num {nStats} @{r.Position}");
            for (int s = 0; s < nStats; s++) { r.ReadUInt64(); r.ReadUInt32(); }
            double syncTs = System.BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64()));
            int slot = (int)r.ReadUInt32();
            ulong t1 = r.ReadUInt32(), t2 = r.ReadUInt32(), t3 = r.ReadUInt32(), t4 = r.ReadUInt32();
            int checkPerm = r.ReadBit();
            int nPerm = (int)r.ReadUInt32();
            if (nPerm is < 0 or > 64) throw new Exception($"node#{i} lootPerm num {nPerm} @{r.Position}");
            for (int p = 0; p < nPerm; p++) r.ReadBits(128);
            o.WriteLine($"  node[{i}] @{nodeStart}: g1=0x{g1:X16} g2=0x{g2:X16} qty={quantity} guid={f1:X8}{f2:X8}{f3:X8}{f4:X8} " +
                        $"rec=0x{recId:X16} var=0x{varId:X16} q={quality} ench={ench} dur={durab} slot={slot} stats={nPerm} bits={r.Position - nodeStart}");
        }
        int clientRetrieve = r.ReadBit();
        float dimX = F(ref r), dimY = F(ref r);
        int nCols = (int)r.ReadUInt32();
        o.WriteLine($"  bClientRetrieve={clientRetrieve} Dim=({dimX},{dimY}) OverrideMatrix num={nCols} @{r.Position}");
        if (nCols is < 0 or > 64) throw new Exception($"OverrideMatrix num {nCols}");
        for (int i = 0; i < nCols; i++)
        {
            int m = (int)r.ReadUInt32();
            if (m is < 0 or > 64) throw new Exception($"col#{i} num {m} @{r.Position}");
            for (int k = 0; k < m; k++) r.ReadUInt32();
        }
    }

    private static string ReadAnsi(ref Ue5BitReader r, int n)
    {
        var tmp = new byte[n];
        for (int k = 0; k < n; k++) tmp[k] = (byte)r.ReadBits(8);
        return System.Text.Encoding.ASCII.GetString(tmp).TrimEnd('\0');
    }

    private static float F(ref Ue5BitReader r)
    {
        uint raw = r.ReadUInt32();
        return System.BitConverter.ToSingle(System.BitConverter.GetBytes(raw), 0);
    }

    private bool TryRpcHead(byte[] c, int total, int start, out int valueStart, out uint handle, bool quiet = false)
    {
        valueStart = 0; handle = 0;
        try
        {
            var r = new Ue5BitReader(c, total) { Position = start };
            r.SetBunchEnd(total);
            int b0 = r.ReadBit(), b1 = r.ReadBit();
            if (b0 != 0 || b1 != 1) return false;
            ulong? blockBits = r.ReadSip();
            if (blockBits is null || blockBits > (ulong)(total - start)) return false;
            // THE r29g-PROVEN FORM: SerializeInt(4096) of handle<<1 (NOT the Full variant),
            // then a plain SIP of the param bits (the r30 BackwardsCompatible record grammar).
            uint hx = r.ReadSerializeInt(4096);
            ulong? valueBits = r.ReadSip();
            if (valueBits is null) return false;
            handle = hx >> 1;
            valueStart = r.Position;
            if (!quiet)
                output.WriteLine($"  [0][1] blockBits={blockBits} (start+2+header..) handle<<1={hx} handle={handle} " +
                                 $"paramBits={valueBits} params@{valueStart} => params end {valueStart + (long)valueBits} " +
                                 $"/ total {total} (tail {total - valueStart - (long)valueBits})");
            return true;
        }
        catch
        {
            return false;
        }
    }

    [Fact]
    public void T8_RecordStream_Map_And_FieldAnchors()
    {
        foreach ((string name, byte[] c, int bits, int pInit, int tripleAt) in Windows)
        {
            output.WriteLine($"==== {name}: BackwardsCompatible record map from block payload");
            // envelope: [0][1][SIP blockBits] - payload starts right after the outer SIP
            var env = new Ue5BitReader(c, bits) { Position = pInit };
            env.SetBunchEnd(pInit + 2 + 64);
            env.ReadBit(); env.ReadBit();
            ulong? bb = env.ReadSip();
            int payloadStart = env.Position;
            int payloadEnd = (int)(pInit + (long)bb!);
            output.WriteLine($"  blockBits={bb} payload=[{payloadStart}..{payloadEnd}) (window total {bits}, outer tail {bits - payloadEnd})");

            var r = new Ue5BitReader(c, bits) { Position = payloadStart };
            r.SetBunchEnd(payloadEnd);
            int recIdx = 0;
            while (r.RemainingBunchBits > 16 && recIdx < 40)
            {
                int at = r.Position;
                uint hx = r.ReadSerializeInt(4096);
                ulong? len = r.ReadSip();
                if (len is null) { output.WriteLine($"  rec[{recIdx}] @{at}: h={hx} no len (remaining {r.RemainingBunchBits})"); break; }
                output.WriteLine($"  rec[{recIdx}] @{at}: handle<<1={hx} (h={hx >> 1}, shared={hx & 1}) len={len} hdrEnd={r.Position}{(at == payloadStart ? " <== RPC params region starts here" : "")}");
                r.Position += (int)len.Value;
                recIdx++;
            }
            output.WriteLine($"  ended @{r.Position} (payloadEnd {payloadEnd}, residual {payloadEnd - r.Position})");

            // field anchors: raw u32 == MaximumItems pin set, and 0x5429E4-family / design 64-bit ids
            var anchors = new List<string>();
            for (int i = payloadStart; i + 32 <= payloadEnd; i++)
            {
                var fr = new Ue5BitReader(c, bits) { Position = i };
                uint v = fr.ReadUInt32();
                if (v is 140 or 166 or 200 or 48) anchors.Add($"u32={v}@{i}");
            }
            output.WriteLine($"  MaximumItems-pin u32 hits: {(anchors.Count == 0 ? "none" : string.Join(" ", anchors.Take(30)))}");
            var ids = new List<string>();
            for (int i = payloadStart; i + 64 <= payloadEnd && ids.Count < 24; i++)
            {
                var fr = new Ue5BitReader(c, bits) { Position = i };
                ulong v = fr.ReadUInt64();
                if ((v >> 40) == 0x5429E4UL || (v >> 41) == 0x2A14F2UL) ids.Add($"0x{v:X16}@{i}");
            }
            output.WriteLine($"  design-family u64 hits: {(ids.Count == 0 ? "none" : string.Join(" ", ids))}");
        }
    }

    [Fact]
    public void T10_BitAnnotated_Header_Region()
    {
        foreach ((string name, byte[] c, int bits, int from, int to) in new (string, byte[], int, int, int)[]
        {
            ("W1", PcPostInitWindowProbe.Window1Content, 13854, 513, 849),
            ("W2", PcPostInitWindowProbe.Window2Content, 30427, 521, 849),
            ("985", PawnPostInitDeltaProbe.Content, 6725, 67, 403),
        })
        {
            var sb = new System.Text.StringBuilder($"{name} [{from}..{to}): ").AppendLine();
            for (int i = from; i < to; i++)
            {
                sb.Append((c[i >> 3] >> (i & 7)) & 1);
                if ((i - from + 1) % 32 == 0) sb.Append($" |{i + 1}| ");
            }
            output.WriteLine(sb.ToString());
        }
    }
}
