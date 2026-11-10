using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

// G4 (2026-11-09, round 69): the v55 CAPTURE pinned the XPTracker (ULevelingComponent) wire stream:
//   entry h2 P=129 (ExperienceFastMap), h5 P=5255 (LevelingCertificationsFastMap),
//   h6 P=2609 at rel 5442..8051 = [161-bit map header][2,448-bit design chain] flush at payload end.
//   (rel = block-payload-relative; absolute = 3148 + rel.)
// This scratch decodes the stream framing (entry headers + the 3-bit inter-entry gaps) and the
// three payloads, testing the FastArray-delta header hypothesis [u32 count][u64 zero][u32 changed].
public class TmpXpTrackerStream(ITestOutputHelper output)
{
    [Fact]
    public void DecodeStream()
    {
        var sb = new StringBuilder();
        byte[] win = LoadWindowB(out int bits);
        const int P0 = 3148; // XPTracker block payload start (window-absolute)

        // ---- Entry headers. Wire says: H read at rel 10/152/5426, payload at rel 20/168/5442.
        (int relHeader, int relPayload, int payload)[] entries =
        [
            (4,  20,  129),
            (152, 168, 5255),
            (5426, 5442, 2609),
        ];
        sb.AppendLine($"window bits={bits}");
        foreach (var (rh, rp, pl) in entries)
        {
            sb.AppendLine($"\n== entry header rel {rh}..{rp} (abs {P0 + rh}..{P0 + rp}), payload rel {rp}..{rp + pl}:");
            DumpBits(sb, win, P0 + rh, rp - rh, "  hdr");
            var r = new Ue5BitReader(win) { Position = P0 + rh };
            ulong s1 = r.ReadSip() ?? 0xFFFFFFFF;
            ulong s2 = r.ReadSip() ?? 0xFFFFFFFF;
            sb.AppendLine($"  SIP@hdr={s1} (handle? h expected {pl switch { 129 => 2, 5255 => 5, _ => 6 }})");
            var r2 = new Ue5BitReader(win) { Position = (int)r.Position };
            sb.AppendLine($"  (pos after s1={r.Position}) next SIP={r2.ReadSip()} ; payload SIP expected={pl}");
            // Try: first 6 bits as flags, then SIPs
            var r3 = new Ue5BitReader(win) { Position = P0 + rh + 6 };
            sb.AppendLine($"  @+6 SIP={r3.ReadSip()}");
        }

        // ---- h2 ExperienceFastMap payload: 129 bits @ abs 3168.
        sb.AppendLine("\n== h2 payload 129b @abs 3168:");
        DumpBits(sb, win, 3168, 129, "  h2");
        TryFastArrayHeader(sb, win, 3168);

        // ---- h5 LevelingCertifications payload: 5255b @abs 3316.
        sb.AppendLine("\n== h5 payload 5255b @abs 3316 (first 320b):");
        DumpBits(sb, win, 3316, 320, "  h5");
        TryFastArrayHeader(sb, win, 3316);
        // Record stride candidates: first record after 128b header at 3444? (earlier cluster saw 3454)
        sb.AppendLine("  u64 pair scan @3444..3720 step 128:");
        for (int p = 3444; p + 128 <= 3720; p += 128)
        {
            var q = new Ue5BitReader(win) { Position = p };
            sb.AppendLine($"    @{p}: 0x{q.ReadUInt64():X16} 0x{q.ReadUInt64():X16}");
        }

        // ---- h6 map header: 161 bits @abs 8590..8751.
        sb.AppendLine("\n== h6 payload head 161b @abs 8590:");
        DumpBits(sb, win, 8590, 161, "  h6");
        TryFastArrayHeader(sb, win, 8590);
        // FastArray header would end at 8590+128=8718; extra 33b @8718..8751:
        var x = new Ue5BitReader(win) { Position = 8718 };
        sb.AppendLine($"  @8718 u32=0x{x.ReadUInt32():X8} +1b={new Ue5BitReader(win) { Position = 8750 }.ReadBit()}");
        var y = new Ue5BitReader(win) { Position = 8718 };
        sb.AppendLine($"  @8718 as SIP={y.ReadSip()}");
        // Alternative: SIP-based header: count at 8590?
        var z = new Ue5BitReader(win) { Position = 8590 };
        sb.AppendLine($"  SIP@8590={z.ReadSip()} (chain=16 entries)");

        // ---- Inter-entry gaps: 3 bits @rel 149..152, 5423..5426.
        sb.AppendLine("\n== gaps:");
        DumpBits(sb, win, P0 + 149, 3, "  gap1");
        DumpBits(sb, win, P0 + 5423, 3, "  gap2");

        // ---- stream preamble rel 0..4:
        DumpBits(sb, win, P0, 4, "  pre");

        output.WriteLine(sb.ToString());
    }

    private static void TryFastArrayHeader(StringBuilder sb, byte[] win, int at)
    {
        var r = new Ue5BitReader(win) { Position = at };
        uint count = r.ReadUInt32();
        ulong zero = r.ReadUInt64();
        uint changed = r.ReadUInt32();
        sb.AppendLine($"  FastArray hdr: count={count} zero=0x{zero:X16} changed={changed}");
    }

    private static void DumpBits(StringBuilder sb, byte[] win, int start, int len, string label)
    {
        var pc = new StringBuilder($"{label} @{start}: ");
        for (int i = start; i < start + len; i++)
        {
            var q = new Ue5BitReader(win) { Position = i };
            pc.Append(q.ReadBit());
            if ((i - start + 1) % 32 == 0) { pc.Append($"|{i + 1} "); }
        }
        sb.AppendLine("  " + pc);
    }

    private static byte[] LoadWindowB(out int totalBits)
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq is >= 993 and <= 996)];
        totalBits = frags.Sum(f => f.ContentBits);
        byte[] buf = new byte[(totalBits + 7) / 8];
        int dst = 0;
        foreach (var f in frags)
        {
            for (int i = 0; i < f.ContentBits; i++)
            {
                if (((f.Content[i >> 3] >> (i & 7)) & 1) != 0) { buf[dst >> 3] |= (byte)(1 << (dst & 7)); }
                dst++;
            }
        }
        return buf;
    }
}
