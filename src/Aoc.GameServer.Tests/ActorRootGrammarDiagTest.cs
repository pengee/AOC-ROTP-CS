using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using System.Text;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Diagnostic (2026-08-10 p.m.): decode the REAL capture actor-root payloads with BOTH
/// IDA-grounded grammars to pin which one the client's ReadProperties uses on channel 3.
///
/// Corrected block table ([[v3-region-start-4126]]):
///   4126 destroy 140b, 4266 actor-root 106b ([0][1] + SIP(88) + 88b payload = b10 bytes),
///   4372 StablyNamed 157b, 4529 Dynamic 157b, 4686 destroy 20b, 4706 actor-root 129b.
/// </summary>
public class ActorRootGrammarDiagTest
{
    private static string RepoRoot
    {
        get
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                        return d.FullName;
                }
            }
            return AppContext.BaseDirectory;
        }
    }

    private static string ReportPath => Path.Combine(RepoRoot, "Debugging", "output", "actor_root_grammar.txt");
    private static string Block0ReportPath => Path.Combine(RepoRoot, "Debugging", "output", "block0_raw_bits.txt");

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    [Xunit.Fact]
    public void DiagDecodeRealActorRootPayloads_BothGrammars()
    {
        var sb = new StringBuilder();
        byte[] fixture = LoadFixture();
        var r = new Ue5BitReader(fixture, fixture.Length * 8);

        // ── Block 1: actor-root @4266..4372 (106 bits) ──
        r.Position = 4266;
        sb.AppendLine($"=== Block1 @4266 ===");
        DumpBlock1(sb, ref r);

        // ── Block 5: actor-root @4706..4835 (129 bits) ──
        r.Position = 4706;
        sb.AppendLine($"\n=== Block5 @4706 ===");
        DumpBlock5(sb, ref r);

        File.WriteAllText(ReportPath, sb.ToString());
        Console.Error.WriteLine($"[ActorRootGrammarDiag] wrote {ReportPath}\n{sb}");
    }

    [Xunit.Fact]
    public void DiagReadBlocksViaContentBlockReader()
    {
        // Run the IDA-grounded ContentBlockReader (port of client ReadContentBlockHeader
        // sub_143F2C340 + sub_143F2DA40) over the fixture's whole post-SNA region and dump
        // the TRUE block boundaries + payloads. Compare against the walker table
        // (destroy 140b @4126, actor-root 106b @4266, ...) to expose the 14-bit shift.
        //
        // 2026-08-10 p.m. IDA update: SerializeObject (sub_42740F0) reads the FULL 128-bit
        // GUID unconditionally (sub_141E960 = 4x uint32 LE) — NO SIP-index prefix. The block
        // reader calls it right after the 2 header bits. Since the capture client logged
        // <10341528|60|1860730596> = window@4142, the block[0] sub-guid read MUST start at
        // 4142, i.e. block[0] starts at 4140 (4126+14). Test BOTH anchors: which one tiles
        // the fixture to exactly 4864 and yields the logged GUID?
        var sb = new StringBuilder();
        byte[] fixture = LoadFixture();
        foreach (int anchor in new[] { 4126, 4140 })
        {
            foreach (bool forceGuid in new[] { false, true })
            {
                var r = new Ue5BitReader(fixture, fixture.Length * 8);
                r.Position = anchor;
                sb.AppendLine($"=== walk from {anchor} ({anchor / 8}:{anchor % 8}) forceGuid={forceGuid} ===");
                int index = 0;
                while (r.RemainingBits >= 2 && !r.Overflowed)
                {
                    var b = ContentBlockReader.ReadBlock(ref r, capturePayload: true, engineNetVersion: int.MaxValue,
                        forceUnconditionalGuid: forceGuid);
                    if (b is null) break;
                    sb.AppendLine($"block[{index}] start={b.Value.StartBit} consumed={b.Value.ConsumedBits} type={b.Value.Type} " +
                                  $"subGuid={b.Value.SubGuid.ObjectId}|{b.Value.SubGuid.ServerId}|{b.Value.SubGuid.Randomizer} " +
                                  $"stably={b.Value.StablyNamed} deleted={b.Value.ObjectDeleted} close={b.Value.CloseReason} " +
                                  $"class={b.Value.ClassGuid.ObjectId} outer={b.Value.OuterGuid.ObjectId} payBits={b.Value.PayloadBits} " +
                                  (b.Value.PayloadBytes is { Length: > 0 } p ? $"payload=[{BitConverter.ToString(p)}]" : "payload=[]"));
                    index++;
                    if (index > 12) break;
                }
                sb.AppendLine($"END at {r.Position} (remaining {r.RemainingBits}b)\n");
            }
        }

        File.WriteAllText(ReportPath, sb.ToString());
        Console.Error.WriteLine($"[ActorRootGrammarDiag] wrote {ReportPath}\n{sb}");
    }

    /// <summary>
    /// Client-exact SerializeObject (sub_42740F0) walker starting from an arbitrary anchor.
    ///
    /// Faithful port of the wire-bit consumption:
    ///   1. v67 = read 128-bit NetGUID (4x uint32 LE via sub_141E960)
    ///   2. if v67.ObjectId == 1 || *(a1+336) flag: read 1 conditional bit v66[0]
    ///      (the flag is the walker parameter; we try both 0 and 1)
    ///   3. if (v66[0] & 1) == 0: done — consumed 128+|cond| bits, return guid
    ///   4. else (recursion): read OUTER guid via sub_42740F0 recurse(depth+1),
    ///      then FString (sub_1340770), then if (v66[0]&4) read 4-byte checksum.
    /// </summary>
    private sealed class ClientSerializeObjectWalker
    {
        /// <summary>One content block with every GUID-read start position + value (for anchor-matrix scoring).</summary>
        public sealed record WalkBlock(
            int Index, int StartBit, int Header0, int Header1, string Type,
            int SubReadStart, ulong SubObj, uint SubSid, uint SubRnd,
            int StablyBit, int DeletedBit, int CloseStart, int CloseVal,
            int ClassReadStart, ulong ClassObj, uint ClassSid, uint ClassRnd,
            int OuterIsActorBit, int OuterReadStart, ulong OuterObj,
            int SipStart, int SipLen, int EndBit);

        private readonly bool _condFlag;
        private readonly int _closeBits;
        private readonly StringBuilder _sb;
        private readonly byte[] _fix;

        public List<WalkBlock> Blocks { get; } = new();

        public ClientSerializeObjectWalker(bool condFlag, StringBuilder sb, byte[] fix, int closeBits = 8)
        {
            _condFlag = condFlag;
            _closeBits = closeBits;
            _sb = sb;
            _fix = fix;
        }

        private int Rd(int b, int n)
        {
            int v = 0;
            for (int i = 0; i < n; i++)
            {
                if (b + i >= _fix.Length * 8) return v; // past EOF -> zero-fill
                if (((_fix[(b + i) >> 3] >> ((b + i) & 7)) & 1) != 0) v |= 1 << i;
            }
            return v;
        }

        /// <summary>Read a byte-granular SIP (continuation bit 0x01, value bits 1-7) at bit b. Returns (consumedBits, value).</summary>
        private (int, int) ReadSipAt(int b)
        {
            int start = b;
            int len = 0, shift = 0;
            for (int n = 0; n < 10; n++)
            {
                int by = Rd(b, 8); b += 8;
                len |= (by >> 1) << shift;
                if ((by & 1) == 0) break;
                shift += 7;
            }
            return (b - start, len);
        }

        /// <summary>Read 128-bit NetGUID at absolute bit offset.</summary>
        private (int, ulong, uint, uint) ReadGuidRaw(int b)
        {
            ulong lo = (uint)Rd(b, 32);
            ulong hi = (uint)Rd(b + 32, 32);
            uint sid = (uint)Rd(b + 64, 32);
            uint rnd = (uint)Rd(b + 96, 32);
            return (128, lo | (hi << 32), sid, rnd);
        }

        /// <summary>
        /// Faithful sub_42740F0 wire read. Returns (consumedBits, guidString, objectId, serverId, randomizer).
        /// Wire reads are IDENTICAL whether or not the object resolves.
        ///
        /// NOTE: the 4-byte checksum / FString estimate follows the decompile: recursive
        /// sub_42740F0 call (outer guid), sub_1340770 (FString), optional 4-byte read when
        /// (v66[0] & 4). FString consumed-bits is estimated as 32-bit length + NUL-padded UTF-16.
        /// </summary>
        public (int Consumed, string Guid, ulong ObjectId, uint ServerId, uint Randomizer) SerializeObject(int b, int depth, string tag)
        {
            int start = b;
            var (g128, obj, sid, rnd) = ReadGuidRaw(b);
            b += g128;

            int cond = 0;
            if (_condFlag || obj == 1)
            {
                cond = Rd(b, 1);
                b += 1;
                _sb.AppendLine($"        {tag} cond-bit@{b - 1} = {cond}");
            }
            else
            {
                _sb.AppendLine($"        {tag} (no conditional bit read — flag=0 and obj!=1)");
            }

            if ((cond & 1) == 0)
            {
                if (cond == 1)
                    _sb.AppendLine($"        {tag} v66&1==0 => simple return (no outer/FString)");
                return (b - start, $"{obj}|{sid}|{rnd}", obj, sid, rnd);
            }

            // Recursion: outer guid + FString + optional 4-byte checksum
            _sb.AppendLine($"        {tag} v66&1==1 => recursion depth {depth + 1}");
            if (depth > 8)
            {
                _sb.AppendLine($"        {tag} *** recursion depth guard hit — model misaligned, aborting this walk ***");
                return (b - start, $"{obj}|{sid}|{rnd}", obj, sid, rnd);
            }
            var (oc, _, _, _, _) = SerializeObject(b, depth + 1, $"{tag}.outer");
            b += oc;
            // sub_1340770 FString — 32-bit length, then UTF-16 chars + NUL (2-byte aligned)
            int lenBytes = Rd(b, 32);
            int chars = lenBytes < 0 ? 0 : lenBytes;
            int fsConsumed = 32;
            if (chars > 0 && chars < 4096)
            {
                int bytes = (chars + 1) * 2;
                fsConsumed += ((bytes + 1) / 2) * 2 * 8;
            }
            _sb.AppendLine($"        {tag} FString len={lenBytes} consumed(est)={fsConsumed}");
            b += fsConsumed;
            int checksum = 0;
            if ((cond & 4) != 0)
            {
                checksum = Rd(b, 32);
                b += 32;
                _sb.AppendLine($"        {tag} checksum 0x{checksum:X8}");
            }
            _sb.AppendLine($"        {tag} post-recursion guid={obj}|{sid}|{rnd} outer-ok");
            return (b - start, $"{obj}|{sid}|{rnd}", obj, sid, rnd);
        }

        /// <summary>
        /// Walk content blocks from anchor using the client's ReadContentBlockHeader + payload
        /// (sub_3F2DA40/sub_3F2C340) but with sub_42740F0-style SerializeObject.
        /// </summary>
        public int Walk(int anchor, int maxBlocks = 16)
        {
            int b = anchor;
            _sb.AppendLine($"\n  === client-exact walk from {anchor} (condFlag={_condFlag} closeBits={_closeBits}) ===");
            for (int idx = 0; idx < maxBlocks && b + 2 <= _fix.Length * 8; idx++)
            {
                int blkStart = b;
                int hasRep = Rd(b, 1); b++;
                int isActor = Rd(b, 1); b++;
                string type = (hasRep, isActor) switch
                {
                    (1, 1) => "ActorRootRepLayout",
                    (1, 0) => "StablyNamedSubObject",
                    (0, 1) => "ActorRootNoRepLayout",
                    _ => "DynamicSubObject",
                };

                if (isActor == 1)
                {
                    // Actor-root: SIP(NumPayloadBits) + payload
                    var (fs, len) = ReadSipAt(b);
                    _sb.AppendLine($"    block[{idx}] @{blkStart} {type} SIP({len})@({b}..{b + fs})");
                    b += fs + len;
                    Blocks.Add(new WalkBlock(idx, blkStart, hasRep, isActor, type, 0, 0, 0, 0,
                        -1, -1, 0, -1, 0, 0, 0, 0, -1, 0, 0, b - fs, len, b));
                    continue;
                }

                int subStart = b;
                var (gc, guid, subObj, subSid, subRnd) = SerializeObject(b, 0, $"sub[{idx}]");
                b += gc;
                int stably = Rd(b, 1); b++;
                if (stably == 1)
                {
                    // Stably-named: short-circuit, no class/outer read, just SIP(payload)
                    _sb.AppendLine($"    block[{idx}] @{blkStart} {type} subGuid={guid} stably=1 -> SIP(payload)");
                    var (fs, len) = ReadSipAt(b);
                    _sb.AppendLine($"       SIP({len})@({b}..{b + fs})");
                    b += fs + len;
                    Blocks.Add(new WalkBlock(idx, blkStart, hasRep, isActor, type, subStart, subObj, subSid, subRnd,
                        stably, 0, 0, -1, 0, 0, 0, 0, -1, 0, 0, b - fs, len, b));
                    continue;
                }
                int deleted = Rd(b, 1); b++;
                if (deleted == 1)
                {
                    // Deleted: CloseReason — committed grammar says ReadByte (8 bits); fresh IDA
                    // (sub_3F2C340 ver>=0x1E) shows vtable[384] ReadBit with count=1. Both tested here.
                    int closeStart = b;
                    int close = Rd(b, _closeBits); b += _closeBits;
                    _sb.AppendLine($"    block[{idx}] @{blkStart} {type} subGuid={guid} DELETED close=0x{close:X2}");
                    Blocks.Add(new WalkBlock(idx, blkStart, hasRep, isActor, type, subStart, subObj, subSid, subRnd,
                        stably, deleted, closeStart, close, 0, 0, 0, 0, -1, 0, 0, 0, 0, b));
                    continue; // deleted: short-circuit, no class/outer/payload
                }
                int classStart = b;
                var (cc, cGuid, cObj, cSid, cRnd) = SerializeObject(b, 0, $"class[{idx}]");
                b += cc;
                int oia = -1; int outerStart = 0; ulong outerObj = 0;
                string outer;
                if (b + 1 <= _fix.Length * 8)
                {
                    oia = Rd(b, 1); b++;
                    if (oia == 1)
                        outer = "actor";
                    else
                    {
                        outerStart = b;
                        var (oc, oGuid, oObj, _, _) = SerializeObject(b, 0, $"outer[{idx}]");
                        b += oc;
                        outerObj = oObj;
                        outer = oGuid;
                    }
                }
                else
                    outer = "?";
                var (ps, plen) = ReadSipAt(b);
                _sb.AppendLine($"    block[{idx}] @{blkStart} {type} subGuid={guid} class={cGuid} outer={outer} SIP({plen})@({b}..{b + ps})");
                b += ps + plen;
                Blocks.Add(new WalkBlock(idx, blkStart, hasRep, isActor, type, subStart, subObj, subSid, subRnd,
                    stably, deleted, 0, -1, classStart, cObj, cSid, cRnd, oia, outerStart, outerObj, b - ps, plen, b));
            }
            _sb.AppendLine($"    END @{b} (remaining {_fix.Length * 8 - b}b, buffer {_fix.Length}B={_fix.Length * 8}b)");
            return b;
        }
    }

    [Xunit.Fact]
    public void DiagClientExactWalk()
    {
        // Which conditional-bit flag model reproduces the capture client byte-exact?
        // Ground truth: capture client read 10341530@3545 (SNA actor), 10341528@4142, 10341532@4592.
        // The 4140 anchor + 397-bit forceGuid walk desyncs because it ignores the conditional bit.
        byte[] fixture = LoadFixture();
        var sb = new StringBuilder();
        sb.AppendLine($"fixture {fixture.Length}B = {fixture.Length * 8}b");
        foreach (bool flag in new[] { false, true })
        {
            var w = new ClientSerializeObjectWalker(flag, sb, fixture);
            w.Walk(4140);
        }
        string report = Path.Combine(RepoRoot, "Debugging", "output", "client_exact_walk.txt");
        File.WriteAllText(report, sb.ToString());
        Console.Error.WriteLine($"[ClientExactWalk] wrote {report}\n{sb}");
    }

    /// <summary>
    /// Anchor matrix (plan step 1, 2026-08-10): CloseReason width is the OPEN question —
    /// committed grammar says ReadByte(8); fresh IDA sub_3F2C340 ver>=0x1E path shows
    /// vtable[384] ReadBit(count=1). Test closeBits {8,1} x condFlag {false,true} x
    /// anchor {4126,4140,4142} and score each tiling against the client-log ground truths:
    ///   GT1 block-0 sub-guid 10341528|60|1860730596 read STARTING @4142, deleted
    ///   GT2 block-1 header (0,1) ActorRootNoRepLayout with SIP(88)
    ///   GT3 a sub-guid read @4592 = 10341532|60|1860730596
    ///   GT4 a class/outer guid read @4722 = 485698175673737329|0|0 (GlobalGMCommands)
    /// Client log (AOC.log frame 568): after block-0 ignore(2) for 10341528 there is NO
    /// second SerializeObject line before the SpawnLocation corruption — so block-1 must
    /// be actor-root [x][1] (no sub-guid read). That REFUTES any tiling whose block-1
    /// header is [0][0].
    /// </summary>
    [Xunit.Fact]
    public void DiagAnchorMatrix()
    {
        byte[] fixture = LoadFixture();
        var sb = new StringBuilder();
        sb.AppendLine($"fixture {fixture.Length}B = {fixture.Length * 8}b");
        sb.AppendLine("Ground truths: GT1 10341528|60|1860730596 read@4142 deleted; GT2 block1 (0,1) SIP(88); " +
                      "GT3 10341532|60|1860730596 read@4592; GT4 485698175673737329|0|0 read@4722 (GlobalGMCommands).");
        sb.AppendLine("raw bits 4264..4299: " +
                      string.Join("", Enumerable.Range(4264, 36).Select(i => (fixture[i >> 3] >> (i & 7)) & 1)));
        sb.AppendLine("raw bits 4300..4399: " +
                      string.Join("", Enumerable.Range(4300, 100).Select(i => (fixture[i >> 3] >> (i & 7)) & 1)));

        foreach (int closeBits in new[] { 8, 1 })
        {
            foreach (int anchor in new[] { 4126, 4140, 4142 })
            {
                foreach (bool flag in new[] { false, true })
                {
                    var w = new ClientSerializeObjectWalker(flag, sb, fixture, closeBits);
                    int end = w.Walk(anchor);
                    var blocks = w.Blocks;

                    var wb0 = blocks.FirstOrDefault();
                    bool gt1 = wb0 is not null && wb0.SubObj == 10341528UL && wb0.SubSid == 60 && wb0.SubRnd == 1860730596U
                               && wb0.SubReadStart == 4142 && wb0.DeletedBit == 1;
                    var wb1 = blocks.ElementAtOrDefault(1);
                    bool gt2 = wb1 is not null && wb1.Header0 == 0 && wb1.Header1 == 1 && wb1.SipLen == 88;
                    bool gt3 = blocks.Any(x => x.SubReadStart == 4592 && x.SubObj == 10341532UL && x.SubSid == 60 && x.SubRnd == 1860730596U);
                    bool gt4 = blocks.Any(x => x.ClassReadStart == 4722 && x.ClassObj == 485698175673737329UL && x.ClassSid == 0 && x.ClassRnd == 0)
                               || blocks.Any(x => x.OuterReadStart == 4722 && x.OuterObj == 485698175673737329UL);
                    int score = (gt1 ? 1 : 0) + (gt2 ? 1 : 0) + (gt3 ? 1 : 0) + (gt4 ? 1 : 0);

                    string block1Note = wb1 is null ? ""
                        : wb1.Header1 == 1 ? "  [actor-root: no sub-guid read — log-consistent]"
                        : "  [sub-object: client would log a 2nd SerializeObject — log REFUTES]";
                    sb.AppendLine($"\n== SCORE close={closeBits} anchor={anchor} condFlag={(flag ? "T" : "F")}: {score}/4 (gt1={gt1} gt2={gt2} gt3={gt3} gt4={gt4}) walk-end={end}{block1Note} ==");
                    foreach (var bl in blocks)
                        sb.AppendLine($"   b[{bl.Index}] @{bl.StartBit} [{bl.Header0}][{bl.Header1}] {bl.Type} " +
                                      $"sub@({bl.SubReadStart}):{bl.SubObj}|{bl.SubSid}|{bl.SubRnd} stab={bl.StablyBit} del={bl.DeletedBit} " +
                                      $"close@({bl.CloseStart}):0x{bl.CloseVal:X2} class@({bl.ClassReadStart}):{bl.ClassObj}|{bl.ClassSid}|{bl.ClassRnd} " +
                                      $"outerIsActor={bl.OuterIsActorBit} outer@({bl.OuterReadStart}):{bl.OuterObj} SIP({bl.SipLen})@{bl.SipStart} end@{bl.EndBit}");
                }
            }
        }

        string report = Path.Combine(RepoRoot, "Debugging", "output", "anchor_matrix.txt");
        File.WriteAllText(report, sb.ToString());
        Console.Error.WriteLine($"[AnchorMatrix] wrote {report}\n{sb}");
    }

    [Xunit.Fact]
    public void DiagDumpBlock0RawBits()
    {
        // Reconcile: ContentBlockReader reads block[0] sub-guid @4128 = 169435597217,
        // but the client log read <10341528|60|1860730596> (window @4142, +14 bits).
        // Dump the raw bytes at 4126..4300 and SIP-decode the sub-guid field at 4128
        // with both ReadSip and a manual walk to see the true consumed-bit count.
        var sb = new StringBuilder();
        byte[] fixture = LoadFixture();
        sb.AppendLine($"fixture len = {fixture.Length}B = {fixture.Length * 8}b");

        // Raw bytes 4126..4300 (offset 515..537)
        int fromByte = 4126 / 8, toByte = 4300 / 8;
        sb.AppendLine($"bytes [{fromByte}..{toByte}]: " + BitConverter.ToString(fixture[fromByte..toByte]));

        // LSB-first bit stream for 4126..4300
        var bits = new List<int>();
        for (int i = 4126; i < 4300; i++)
            bits.Add((fixture[i >> 3] >> (i & 7)) & 1);
        sb.AppendLine($"bits 4126..4300: {string.Join("", bits)}");

        // Window decodes
        string DecodeWindow(int start)
        {
            var r = new Ue5BitReader(fixture, fixture.Length * 8);
            r.Position = start;
            uint lo = (uint)r.ReadBits(32), hi = (uint)r.ReadBits(32);
            uint sid = (uint)r.ReadBits(32), rnd = (uint)r.ReadBits(32);
            return $"{lo | ((ulong)hi << 32)}|{sid}|{rnd}";
        }
        sb.AppendLine($"window@4128 (raw 128b): {DecodeWindow(4128)}");
        sb.AppendLine($"window@4142 (raw 128b): {DecodeWindow(4142)}");
        sb.AppendLine($"window@4144 (raw 128b): {DecodeWindow(4144)}");
        sb.AppendLine($"window@4150 (raw 128b): {DecodeWindow(4150)}");
        sb.AppendLine($"window@4152 (raw 128b): {DecodeWindow(4152)}"); // after 24-bit SIP at 4128, no rewind
        sb.AppendLine($"window@4154 (raw 128b): {DecodeWindow(4154)}");

        // SIP decode at 4128 (Ue5BitReader.ReadSip = LSB continuation)
        var sr = new Ue5BitReader(fixture, fixture.Length * 8);
        sr.Position = 4128;
        ulong? sip = sr.ReadSip();
        sb.AppendLine($"ReadSip@4128 = {sip} consumed {sr.Position - 4128} bits ({sr.Position})");

        // Manual byte-granular SIP (WriteSipByte style: bit0=cont, bits1-7=value)
        int pos = 4128; ulong val = 0; int shift = 0; int bytesRead = 0;
        while (pos < 4128 + 64)
        {
            int byteVal = 0;
            for (int b = 0; b < 8; b++) byteVal |= ((fixture[(pos + b) >> 3] >> ((pos + b) & 7)) & 1) << b;
            val |= (ulong)(byteVal >> 1) << shift;
            pos += 8; bytesRead++;
            sb.AppendLine($"  sipByte[{bytesRead}] = 0x{byteVal:X2} cont={(byteVal & 1)} valuePart={(byteVal >> 1)}");
            if ((byteVal & 1) == 0) break;
            shift += 7;
        }
        sb.AppendLine($"manual SIP@4128 = {val} consumed {bytesRead * 8} bits");

        File.WriteAllText(Block0ReportPath, sb.ToString());
        Console.Error.WriteLine($"[ActorRootGrammarDiag] wrote {Block0ReportPath}\n{sb}");
    }

    /// <summary>
    /// Pin how the client parses the region AFTER the deleted block[0] (which ends @4281).
    /// The client log shows it reads SpawnLocation (ReceiveProperties) right there, but the
    /// raw bits @4281..4295 are all zero — no (x,1) actor-root header. Brute-force:
    ///   (a) header-wrapped actor-root blocks at every p in 4281..4340 tiling to 4590 (=10341532 anchor),
    ///   (b) RAW property delta (no header) via ActorRootReader.DecodeProperties at several p/maxHandle
    ///       tiling exactly to 4590.
    /// </summary>
    [Xunit.Fact]
    public void DiagPostDeletedRegion()
    {
        var sb = new StringBuilder();
        byte[] fixture = LoadFixture();
        sb.AppendLine($"fixture {fixture.Length}B = {fixture.Length * 8}b");
        sb.AppendLine($"deleted block[0]: @4140..4281 (sub-guid 10341528|60|1860730596 cond@4270 stably@4271 deleted@4272 close=0x05)");

        // 1) Raw bytes + LSB bit string 4260..4660 so the post-deleted region is visible.
        sb.AppendLine($"bytes [532..582]: {BitConverter.ToString(fixture[532..583])}");
        var bits = new List<int>();
        for (int i = 4260; i < 4660; i++) bits.Add((fixture[i >> 3] >> (i & 7)) & 1);
        sb.AppendLine($"bits 4260..4659: {string.Join("", bits)}");

        // 2) Header-wrapped actor-root candidates: header (x,1) at p, SIP(payload) — payload end == 4590?
        sb.AppendLine("\n-- actor-root header scan 4281..4340 (tile target 4590) --");
        for (int p = 4281; p <= 4340; p++)
        {
            var probe = new Ue5BitReader(fixture, fixture.Length * 8);
            probe.Position = p;
            int h0 = probe.ReadBit();
            int h1 = probe.ReadBit();
            if (h1 != 1) continue;
            int sipStart = probe.Position;
            ulong? len = probe.ReadSip();
            if (len == null) continue;
            int payloadEnd = probe.Position + (int)len.Value;
            string mark = payloadEnd == 4590 ? "   <== TILES to 4590 (10341532 anchor)!!"
                : payloadEnd == 4864 ? "   <== fixture end"
                : payloadEnd is > 4400 and < 4864 ? "   (mid)"
                : "";
            sb.AppendLine($"  p={p} header=({h0},{h1}) SIP({len})@({sipStart}..{probe.Position}) end={payloadEnd}{mark}");
        }

        // 3) RAW property delta (ReadPropertyChangeHeader: SerializeInt(handle,max)+SIP+payload, no header)
        sb.AppendLine("\n-- raw property delta decode, tile target 4590 --");
        foreach (int p in new[] { 4281, 4282, 4283, 4285, 4286, 4287, 4290 })
        {
            foreach (int maxH in new[] { 8, 21, 37, 64, 128 })
            {
                var r = new Ue5BitReader(fixture, fixture.Length * 8);
                r.Position = p;
                var props = ActorRootReader.DecodeProperties(ref r, maxH, bunchEnd: 4590);
                int end = r.Position;
                string ok = end == 4590 ? "   <== TILES EXACTLY to 4590" : "";
                string line = $"  p={p} maxHandle={maxH}: {props.Count} props, consumed {end - p}b (end={end}){ok}";
                sb.AppendLine(line);
                foreach (var pr in props.Take(6))
                    sb.AppendLine($"       h={pr.Handle} payBits={pr.PayloadBits} val=[{BitConverter.ToString(pr.RawValue)}]");
            }
        }

        // 4) Unbounded decode from 4281 — where does the terminator land naturally?
        foreach (int maxH in new[] { 21, 37, 128 })
        {
            var r = new Ue5BitReader(fixture, fixture.Length * 8);
            r.Position = 4281;
            var props = ActorRootReader.DecodeProperties(ref r, maxH, bunchEnd: 0);
            sb.AppendLine($"  [unbounded from 4281, maxHandle={maxH}] {props.Count} props, end={r.Position}");
            foreach (var pr in props.Take(4))
                sb.AppendLine($"       h={pr.Handle} payBits={pr.PayloadBits} val=[{BitConverter.ToString(pr.RawValue)}]");
        }

        // 5) Command-tree decode (ReceiveProperties_r sub_44E55B0) from 4281, unbounded
        var r5 = new Ue5BitReader(fixture, fixture.Length * 8);
        r5.Position = 4281;
        var cmds = ActorRootReader.Decode(ref r5);
        sb.AppendLine($"  [cmd-tree from 4281] {cmds.Count} cmds, end={r5.Position}");
        foreach (var c in cmds.Take(8))
            sb.AppendLine($"       cmd={c.CmdIndex} elem={c.ElementCount} valBits={c.ValueBits} val=[{BitConverter.ToString(c.RawValue)}] consumed={c.BitsConsumed}");

        File.WriteAllText(Block0ReportPath, sb.ToString());
        Console.Error.WriteLine($"[ActorRootGrammarDiag] wrote {Block0ReportPath}\n{sb}");
    }

    private static void DumpBlock1(StringBuilder sb, ref Ue5BitReader r)
    {
        sb.AppendLine($"  at {r.Position}/{(r.Position & 7)} (byte {(r.Position >> 3)})");
        int bhr = r.ReadBit();
        int bica = r.ReadBit();
        sb.AppendLine($"  [{bhr}][{bica}]");
        // Size: 2-byte SIP(88) = 0xB1 0x00
        byte lo = r.ReadUInt8();
        byte hi = r.ReadUInt8();
        int payloadBits = (hi << 7) | (lo >> 1);
        sb.AppendLine($"  size bytes 0x{lo:X2} 0x{hi:X2} -> payload={payloadBits}b");
        int payStart = r.Position;

        // Snapshot the raw payload bits (the b10 literal bytes)
        byte[] raw = new byte[(payloadBits + 7) / 8];
        for (int i = 0; i < payloadBits; i++)
            if (r.ReadBit() != 0) raw[i >> 3] |= (byte)(1 << (i & 7));
        sb.AppendLine($"  raw payload: {BitConverter.ToString(raw)}");
        sb.AppendLine($"  raw bits:    {string.Join("", raw.SelectMany(b => Enumerable.Range(0, 8).Select(i => ((b >> i) & 1).ToString()))).PadRight(payloadBits)}");

        // Grammar A: ReceiveProperties_r cmd tree (sub_1444E55B0) — from the raw payload bytes
        var subA = new Ue5BitReader(raw, payloadBits);
        var cmds = ActorRootReader.Decode(ref subA);
        sb.AppendLine($"  [Decoder A: cmd-tree SIP] {cmds.Count} cmds, consumed {subA.Position}/{payloadBits}b -> {(subA.Position == payloadBits ? "EXACT" : "PARTIAL")}");
        foreach (var c in cmds)
            sb.AppendLine($"     cmd={c.CmdIndex} elem={c.ElementCount} valBits={c.ValueBits} val=[{BitConverter.ToString(c.RawValue)}] consumed={c.BitsConsumed}");

        // Grammar B: ReadPropertyChangeHeader (sub_143F2DC60) — from in-place reader at payload start
        var subB = new Ue5BitReader(raw, payloadBits);
        var props = ActorRootReader.DecodeProperties(ref subB, maxHandle: 37);
        sb.AppendLine($"  [Decoder B: handle+SIP] {props.Count} props, consumed {subB.Position}/{payloadBits}b -> {(subB.Position == payloadBits ? "EXACT" : "PARTIAL")}");
        foreach (var p in props)
            sb.AppendLine($"     handle={p.Handle} payBits={p.PayloadBits} val=[{BitConverter.ToString(p.RawValue)}]");

        // Also try decoder B directly in-place on the master reader (as the client would)
        r.Position = payStart;
        var subB2 = new Ue5BitReader(raw, payloadBits);
        var props2 = ActorRootReader.DecodeProperties(ref subB2, maxHandle: 8);
        sb.AppendLine($"  [Decoder B maxHandle=8] {props2.Count} props, consumed {subB2.Position}/{payloadBits}b");
        foreach (var p in props2)
            sb.AppendLine($"     handle={p.Handle} payBits={p.PayloadBits} val=[{BitConverter.ToString(p.RawValue)}]");
    }

    private static void DumpBlock5(StringBuilder sb, ref Ue5BitReader r)
    {
        sb.AppendLine($"  at {r.Position}");
        int bhr = r.ReadBit();
        int bica = r.ReadBit();
        sb.AppendLine($"  [{bhr}][{bica}]");
        // SIP(payloadBits)
        ulong? sip = r.ReadSip();
        sb.AppendLine($"  SIP(size)={sip}");
        int payloadBits = (int)(sip ?? 0);
        int payStart = r.Position;

        byte[] raw = new byte[(payloadBits + 7) / 8];
        for (int i = 0; i < payloadBits; i++)
            if (r.ReadBit() != 0) raw[i >> 3] |= (byte)(1 << (i & 7));
        sb.AppendLine($"  raw payload: {BitConverter.ToString(raw)}");
        sb.AppendLine($"  raw bits:    {string.Join("", raw.SelectMany(b => Enumerable.Range(0, 8).Select(i => ((b >> i) & 1).ToString()))).PadRight(payloadBits)}");

        var subA = new Ue5BitReader(raw, payloadBits);
        var cmds = ActorRootReader.Decode(ref subA);
        sb.AppendLine($"  [Decoder A: cmd-tree SIP] {cmds.Count} cmds, consumed {subA.Position}/{payloadBits}b -> {(subA.Position == payloadBits ? "EXACT" : "PARTIAL")}");
        foreach (var c in cmds)
            sb.AppendLine($"     cmd={c.CmdIndex} elem={c.ElementCount} valBits={c.ValueBits} val=[{BitConverter.ToString(c.RawValue)}] consumed={c.BitsConsumed}");

        var subB = new Ue5BitReader(raw, payloadBits);
        var props = ActorRootReader.DecodeProperties(ref subB, maxHandle: 37);
        sb.AppendLine($"  [Decoder B: handle+SIP maxH=37] {props.Count} props, consumed {subB.Position}/{payloadBits}b -> {(subB.Position == payloadBits ? "EXACT" : "PARTIAL")}");
        foreach (var p in props)
            sb.AppendLine($"     handle={p.Handle} payBits={p.PayloadBits} val=[{BitConverter.ToString(p.RawValue)}]");
    }
}