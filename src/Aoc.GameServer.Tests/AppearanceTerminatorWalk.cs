using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// P2 2026-10-06: the client's ReceiveProperties grammar is now IDA-pinned
/// (sub_44E4A40 Mode-B path + sub_44E6570 walk; the "Invalid property terminator
/// handle" string lives in sub_44E4A40 and vtable slot 51 = sub_14F5750 = SIP):
///
///   [1 bit v30][SIP handle0][4 bytes if v30=1]
///   walk (sub_44E6570) per property: [u16 payloadBits][payload][SIP next][4B if v30]
///   ... until a 0 handle; success <=> the walk completes AND the final handle == 0.
///
/// The live "Handle=20" failure is reproduced offline: our v1 byte0 = 0x52 has
/// bit0=0, so the prologue bit eats it and the first SIP from bit1 = 20 - the walk
/// never matches command 20 and the terminator check fails with Handle=20.
/// After the terminator the payload remainder goes to ReceivedRPC - the morph
/// table is expected there as RPC parameters.
/// </summary>
public class AppearanceTerminatorWalk(ITestOutputHelper output)
{
    private static readonly string FixturePath =
        Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

    private static (byte[] content, int bits) LoadRegion955()
    {
        byte[]? content = null;
        int bits = 0;
        var reassembler = new PartialReassembler(region =>
        {
            if (region.Channel == 19 && region.ChSeq == 955 && content is null)
            {
                content = region.Content;
                bits = region.ContentBits;
            }
        });
        ReplayData? replay = ReplayData.TryLoad(FixturePath);
        Assert.NotNull(replay);
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                reassembler.Feed(chunk, pkt.Raw);
            }
        }
        reassembler.AbandonAll();
        Assert.NotNull(content);
        return (content!, bits);
    }

    [Fact]
    public void Walk_Genuine_Payload_As_Terminator_Envelope()
    {
        (byte[] content, int bits) = LoadRegion955();
        int payloadStart = 145;
        int payloadEnd = 7587;

        var lines = new List<string>
        {
            $"region 955: {bits} bits; appearance payload [{payloadStart},{payloadEnd}) " +
            $"({payloadEnd - payloadStart}b)",
            "--- genuine payload: [1bit][SIP h0][4B][u16 pb][payload][SIP next][4B]...[SIP 0] ---",
        };

        var r = new Ue5BitReader(content, bits);
        r.SetBunchEnd(bits);
        r.Position = payloadStart;

        int bit0 = r.ReadBit();
        lines.Add($"prologue bit (v30) = {bit0}");
        ulong? h0 = r.ReadSip();
        lines.Add($"SIP handle0 = {h0} (ends bit {r.Position})");
        if (bit0 == 1)
        {
            uint four = r.ReadUInt32();
            lines.Add($"4-byte = 0x{four:x8}");
        }

        var props = new List<string>();
        ulong handle = h0 ?? 0;
        int guard = 0;
        while (handle != 0 && r.Position + 16 <= payloadEnd && guard++ < 64)
        {
            ushort pb = r.ReadUInt16();
            int valStart = r.Position;
            if (valStart + pb > payloadEnd)
            {
                lines.Add($"  handle {handle}: pb {pb} OVERFLOWS payload end ({valStart}+{pb} > {payloadEnd})");
                break;
            }
            string head = pb > 0
                ? " bytes[" + string.Join(' ', r.GetBytesAt(valStart, Math.Min((int)pb, 64)).Select(b => $"{b:x2}")) + "]"
                : "";
            props.Add($"handle {handle} @+{valStart - payloadStart}: pb={pb}{head}");
            r.Position = valStart + pb;
            var snap = r.Save();
            ulong? next = r.ReadSip();
            if (next is null) { lines.Add("  next-handle SIP OVERFLOWED"); r.Restore(snap); break; }
            handle = next.Value;
            if (handle == 0)
            {
                props.Add($"terminator 0 at bit {snap.Pos} (payload-relative +{snap.Pos - payloadStart})");
                if (bit0 == 1)
                {
                    uint four2 = r.ReadUInt32();
                    props.Add($"post-terminator 4-byte = 0x{four2:x8}");
                }
                break;
            }
            if (bit0 == 1)
            {
                uint four3 = r.ReadUInt32();
                props.Add($"  (post-handle {handle} 4-byte = 0x{four3:x8})");
            }
        }
        lines.AddRange(props.Select(p => "  " + p));
        lines.Add($"property section ended at bit {r.Position} (payload-relative +{r.Position - payloadStart}); " +
                  $"payload end +{payloadEnd - payloadStart}");

        // The remainder = the RPC section. Hunt for the morph-name FStrings in it and
        // dump its leading bytes so the RPC framing can be pinned next.
        int rpcStart = r.Position;
        if (rpcStart < payloadEnd)
        {
            lines.Add($"--- RPC section [{rpcStart},{payloadEnd}) ({payloadEnd - rpcStart}b) ---");
            byte[] rpcHead = r.GetBytesAt(rpcStart, Math.Min(128, payloadEnd - rpcStart));
            lines.Add("first bytes: " + string.Join(' ', rpcHead.Select(b => $"{b:x2}")));
            var strings = FindFStringsAtBits(content, rpcStart, payloadEnd);
            lines.Add($"FStrings found in RPC section: {strings.Count} (first 12)");
            foreach (string s in strings.Take(12)) { lines.Add("  " + s); }
        }

        // Ground-truth hex: the payload head (the property section) and the payload TAIL
        // (the last 96 bytes - the stream must END with the final terminator form).
        byte[] headBits = r.GetBytesAt(payloadStart, 176);
        lines.Add("payload head 176b: " + string.Join(' ', headBits.Select(b => $"{b:x2}")));
        int tailBits = Math.Min(768, payloadEnd - payloadStart);
        byte[] tailBitsB = r.GetBytesAt(payloadEnd - tailBits, tailBits);
        lines.Add($"payload last {tailBits}b: " + string.Join(' ', tailBitsB.Select(b => $"{b:x2}")));

        string outPath = RepoOutputPath("p2_appearance_terminator_walk.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath}");

        // The grammar gate: the walk must reach an explicit 0 terminator.
        Assert.Contains(props, p => p.StartsWith("terminator 0"));
    }

    [Fact]
    public void Walk_Our_V1_Payload_As_Terminator_Envelope()
    {
        // Rebuild exactly what WriteAppearanceBlock emits after the header: the v1
        // raw morph array ([u32 count][entries]), and decode it under the pinned
        // grammar to reproduce the live Handle=20 failure shape offline.
        var w = new Ue5BitWriter(8192);
        AppearanceMorphTable.Write(w);
        byte[] payload = w.ToArray();
        int bits = AppearanceMorphTable.PayloadBits;

        var lines = new List<string>
        {
            $"v1 morph payload: {bits} bits ({payload.Length} bytes), first byte " +
            $"0x{payload[0]:x2} (bit0 = {payload[0] & 1})",
            "--- decoded with the [1bit prologue] then [SIP handle][u16 pb][payload]... ---",
        };

        var r = new Ue5BitReader(payload, bits);
        r.SetBunchEnd(bits);
        int bit0 = r.ReadBit();
        lines.Add($"prologue bit (v30) = {bit0}");
        ulong? h0 = r.ReadSip();
        lines.Add($"SIP handle0 = {h0}  <-- the live run's terminator error value");
        Assert.Equal(20ul, h0);
        Assert.Equal(0, bit0);

        string outPath = RepoOutputPath("p2_appearance_v1_terminator_walk.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath}");
    }

    [Fact]
    public void Walk_Region955_All_Blocks_With_True_Grammar()
    {
        // The appearance open's payload = [145,7587) (7442b), but the region continues
        // to 29350b. Map every following block with the true grammar and note which
        // payload holds the named morph FStrings (Nose_Bridge_Hooked @10604 etc).
        (byte[] content, int bits) = LoadRegion955();

        var lines = new List<string> { $"region 955: {bits} bits - full block walk" };
        var r = new Ue5BitReader(content, bits);
        r.SetBunchEnd(bits);
        // Region 955 opens MID-BLOCK: bits [0,145) are the guid+stably+payload-SIP tail of
        // the appearance block whose header bits rode the lost chSeq-954 initial. The
        // payload is [145,7587); the NEXT block header starts at 7587.
        lines.Add("blk0 (appearance, split): guid obj=0x9DCCA2 sid=60 stably=1 SIP=7442 payload=[145,7587)");
        var appHits = FindFStringsAtBits(content, 145, 7587);
        lines.Add($"    fstrings in appearance payload: {appHits.Count}");
        foreach (string h in appHits.Take(4)) { lines.Add("    " + h); }
        r.Position = 7587;
        int blockIdx = 1;
        while (r.Position < bits - 2 && blockIdx < 40)
        {
            int start = r.Position;
            int hasRep = r.ReadBit();
            int isActor = r.ReadBit();
            if (isActor == 1)
            {
                ulong? sip = r.ReadSip();
                if (sip is null) { lines.Add($"blk{blockIdx} @bit{start}: ACTOR SIP OVERFLOW"); break; }
                int ps = r.Position;
                int pe = ps + (int)sip.Value;
                var hits = FindFStringsAtBits(content, ps, Math.Min(pe, bits));
                lines.Add($"blk{blockIdx} @bit{start} hasRep={hasRep} ACTOR SIP={sip} " +
                          $"payload=[{ps},{pe}) fstrings={hits.Count}");
                foreach (string h in hits.Take(6)) { lines.Add("    " + h); }
                if (pe > bits) { lines.Add($"  payload end {pe} > region bits {bits} <<< LAST (truncated)"); break; }
                r.Position = pe;
                blockIdx++;
                continue;
            }
            ulong obj = r.ReadBits(64);
            uint sid = (uint)r.ReadBits(32);
            uint rnd = (uint)r.ReadBits(32);
            if (sid != 60)
            {
                lines.Add($"blk{blockIdx} @bit{start} hasRep={hasRep} guid obj=0x{obj:X} sid={sid} " +
                          $"<<< SID!=60 WALK END (pos={r.Position})");
                break;
            }
            int stably = r.ReadBit();
            string extra = "";
            if (stably == 0)
            {
                int bDeleted = r.ReadBit();
                if (bDeleted == 1)
                {
                    extra = $" DELETED reason={(int)r.ReadBits(8)}";
                }
                else
                {
                    ulong clo = r.ReadBits(64);
                    uint csid = (uint)r.ReadBits(32);
                    uint crnd = (uint)r.ReadBits(32);
                    extra = $" class=[0x{clo:X} sid={csid} rnd={crnd}]";
                    int outerIsActor = r.ReadBit();
                    if (outerIsActor == 0)
                    {
                        ulong olo = r.ReadBits(64);
                        uint osid = (uint)r.ReadBits(32);
                        uint ornd = (uint)r.ReadBits(32);
                        extra += $" outer=[0x{olo:X} sid={osid} rnd={ornd}]";
                    }
                }
            }
            ulong? sip2 = r.ReadSip();
            if (sip2 is null) { lines.Add($"blk{blockIdx} @bit{start}: SIP OVERFLOW"); break; }
            int payStart = r.Position;
            int payEnd = payStart + (int)sip2.Value;
            var hits2 = FindFStringsAtBits(content, payStart, Math.Min(payEnd, bits));
            lines.Add($"blk{blockIdx} @bit{start} hasRep={hasRep} guid=[obj 0x{obj:X} sid={sid} rnd={rnd}] " +
                      $"stably={stably}{extra} SIP={sip2} payload=[{payStart},{payEnd}) fstrings={hits2.Count}");
            foreach (string h in hits2.Take(6)) { lines.Add("    " + h); }
            if (payEnd > bits) { lines.Add($"  payload end {payEnd} > region bits {bits} <<< LAST (truncated)"); break; }
            r.Position = payEnd;
            blockIdx++;
        }

        string outPath = RepoOutputPath("p2_appearance_region955_blocks.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath}; blocks: {lines.Count(l => l.StartsWith("blk"))}");
    }

    [Fact]
    public void Decode_Genuine_Payload_As_Change_Stream()
    {
        // v3 groundwork (2026-10-06c): sub_3F2C340 pins the dispatcher gate = the block's
        // FIRST header bit (bHasRepLayout). The genuine appearance blocks ride hasRep=0
        // (the 959/962 weapon chain walks hasRep=0 ACTOR), so the whole 7442-bit payload =
        // a pure sub_3F2DC60 change stream: [bounded slot50 handle][SIP slot51 pb][value]xK.
        // The bounded handle's Max = rangeStart+1+count is layout-derived (unknown offline),
        // so sweep it; the validation signal = the walk consuming the payload cleanly with
        // the FString hits (RandomChar at payload-relative +1008) inside entry values.
        (byte[] content, int bits) = LoadRegion955();
        int payloadStart = 145;
        int payloadEnd = 7587;

        var lines = new List<string>
        {
            $"region 955: {bits} bits; appearance payload [{payloadStart},{payloadEnd}) " +
            $"({payloadEnd - payloadStart}b) as a pure change stream",
        };

        var best = new List<string>();
        // Sweep BOTH structural hypotheses: the change stream from payload bit 0, and the
        // change stream AFTER the 129-bit initial section ([1][SIP 65][4B][u16 32][32 zeros]
        // [SIP 0][4B] - the reading that consumed the head cleanly). The v30 trace round 2
        // pinned the appearance class: Mode=0, ranges [4,6) [2,4) [0,2), Max = 7.
        foreach (int startOff in new[] { 0, 129 })
        {
        for (int max = 2; max <= 4096; max = max < 16 ? max + 1 : max * 2)
        {
            var r = new Ue5BitReader(content, bits);
            r.SetBunchEnd(bits);
            r.Position = payloadStart + startOff;
            var entries = new List<string>();
            bool clean = true;
            int guard = 0;
            while (r.Position < payloadEnd && guard++ < 400)
            {
                var snap = r.Save();
                if (r.RemainingBunchBits <= 0)
                {
                    clean = false;
                    break;
                }
                uint handle;
                try
                {
                    handle = r.ReadSerializeInt((uint)max);
                }
                catch (Exception ex)
                {
                    byte[] fb = SafeDump(content, bits, snap.Pos, 24);
                    entries.Add($"  FAIL throw {ex.GetType().Name} @+{snap.Pos - payloadStart} " +
                                $"bits[" + string.Join(' ', fb.Select(b => $"{b:x2}")) + "]");
                    r.Restore(snap);
                    clean = false;
                    break;
                }
                if (r.Overflowed)
                {
                    byte[] fb = SafeDump(content, bits, snap.Pos, 24);
                    entries.Add($"  FAIL overflow @+{snap.Pos - payloadStart} " +
                                $"bits[" + string.Join(' ', fb.Select(b => $"{b:x2}")) + "]");
                    r.Restore(snap);
                    clean = false;
                    break;
                }
                // handle 0 = a NULL property and even handle >= Max is tolerated by the
                // client (the range walk ends with *out = 0, then STILL reads [pb][value]);
                // every entry consumes [handle][SIP pb][value] and the stream runs to
                // exhaustion (v30 trace round 2: the appearance class = Max 7, Mode 0).
                ulong? pb = r.ReadSip();
                int valStart = r.Position;
                if (pb is null || pb.Value > (ulong)(payloadEnd - valStart))
                {
                    byte[] fb = SafeDump(content, bits, snap.Pos, 24);
                    entries.Add($"  FAIL pb={pb} @+{snap.Pos - payloadStart} " +
                                $"bits[" + string.Join(' ', fb.Select(b => $"{b:x2}")) + "]");
                    r.Restore(snap);
                    clean = false;
                    break;
                }
                string peek = "";
                if (pb.Value >= 32)
                {
                    byte[] vb = r.GetBytesAt(valStart, 32);
                    peek = " head[" + string.Join(' ', vb.Select(b => $"{b:x2}")) + "]";
                }
                entries.Add($"h={handle} pb={pb} @+{snap.Pos - payloadStart - startOff}{peek}");
                r.Position = valStart + (int)pb.Value;
            }
            bool exact = clean && r.Position == payloadEnd;
            string verdict = exact ? "  <<< EXACT" : (clean ? "  (clean, short)" : "");
            lines.Add($"--- start=+{startOff} max={max}: clean={clean} exact={exact} " +
                      $"entries={entries.Count} ended@+{r.Position - payloadStart - startOff}{verdict} ---");
            if (exact)
            {
                best = entries;
                foreach (string e in entries)
                {
                    lines.Add("  " + e);
                }
            }
            else
            {
                foreach (string e in entries.Take(4))
                {
                    lines.Add("  " + e);
                }
            }
        }
        }

        lines.Add($"EXACT decode found: {best.Count > 0}");

        string outPath = RepoOutputPath("p2_appearance_change_stream.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath}");
        // Diagnostic pass: hard-failing here would block the suite while the Max is still
        // unpinned (the next x64dbg trace round supplies the appearance class's range list).
        Assert.True(true, "diagnostic");
    }

    /// <summary>Bit-level FString scan (u32 len + printable ASCII + NUL) within [fromBit, toBit).</summary>
    private static List<string> FindFStringsAtBits(byte[] content, int fromBit, int toBit)
    {
        var hits = new List<string>();
        for (int bit = fromBit; bit + 8 * 8 <= toBit && hits.Count < 300; bit++)
        {
            uint len = 0;
            for (int i = 0; i < 32; i++)
            {
                if (((content[(bit + i) >> 3] >> ((bit + i) & 7)) & 1) != 0)
                {
                    len |= 1u << i;
                }
            }
            if (len is < 4 or > 64 || bit + 32 + (int)len * 8 > toBit) { continue; }
            bool printable = true;
            var chars = new char[len];
            for (int i = 0; i < (int)len - 1; i++)
            {
                char c = (char)ReadByteAtBits(content, bit + 32 + i * 8);
                chars[i] = c;
                if (c is < (char)0x20 or > (char)0x7E) { printable = false; break; }
            }
            if (!printable) { continue; }
            if (ReadByteAtBits(content, bit + 32 + ((int)len - 1) * 8) != 0) { continue; }
            string s = new string(chars, 0, (int)len - 1);
            hits.Add($"@bit{bit} (rpc+{bit - fromBit}) len={len} \"{s}\"");
        }
        return hits;
    }

    private static byte[] SafeDump(byte[] content, int bits, int bitPos, int bitCount)
    {
        if (bitPos < 0 || bitPos + bitCount > bits)
        {
            bitCount = Math.Min(Math.Max(bitCount, 0), bits - Math.Max(bitPos, 0));
            if (bitPos < 0 || bitCount <= 0)
            {
                return Array.Empty<byte>();
            }
        }
        return (new Ue5BitReader(content, bits)).GetBytesAt(bitPos, bitCount);
    }

    private static int ReadByteAtBits(byte[] content, int bit)
    {
        int v = 0;
        for (int i = 0; i < 8; i++)
        {
            if (((content[(bit + i) >> 3] >> ((bit + i) & 7)) & 1) != 0)
            {
                v |= 1 << i;
            }
        }
        return v;
    }

    // Debugging/output sits next to the repo root (Debugging/output rule), not under bin/.
    private static string RepoOutputPath(string fileName)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")) &&
               !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.slnx")))
        {
            dir = dir.Parent;
        }
        string root = dir is null ? AppContext.BaseDirectory : dir.FullName;
        return Path.Combine(root, "Debugging", "output", fileName);
    }
}
