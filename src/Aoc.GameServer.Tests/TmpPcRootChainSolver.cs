using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// SCRATCH (r72): the PC-root / FTUE WALK-CHAIN tiling solver. Grammar (r47 + v56):
/// [flag 0][SIP visit-ord][layout-sized value] xN [SIP 0]. Structural key: v55 MAP-A proved the
/// wire head of each chain = the class's rep-layout ENTRY LIST with start=0x401 (1025) cnt=6 for
/// BP_C - a sparse visit list - so each chain entry = [SIP list-index][value], values sized by
/// the property type. Enumerations are anchored on bits we already know:
///   wB root: pawn guid @1476 (entry valStart), FString-name ord 53 @2865/@2873, SIP(0) @2993->3001
///   wA root: payload 1027..1850 flush only
///   FTUE   : payload 26513..26842 flush only
/// Reports all consistent tilings with per-entry (index, size, value decode).
/// </summary>
public class TmpPcRootChainSolver(ITestOutputHelper output)
{
    private static byte[] Merge(out int totalBits, int lo, int hi)
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq >= lo && f.ChSeq <= hi)];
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

    private static bool Bit(byte[] b, int i) => ((b[i >> 3] >> (i & 7)) & 1) != 0;

    private static uint ReadU32(byte[] b, int at)
    {
        uint v = 0;
        for (int q = 0; q < 32; q++) { if (Bit(b, at + q)) { v |= 1u << q; } }
        return v;
    }

    private static (ulong Value, int NewPos)? ReadSipAt(byte[] b, int pos, int hardEnd)
    {
        ulong value = 0;
        int shift = 0;
        for (int chunks = 0; chunks < 10; chunks++)
        {
            if (pos + 8 > hardEnd) { return null; }
            int byteVal = 0;
            for (int q = 0; q < 8; q++) { if (Bit(b, pos + q)) { byteVal |= 1 << q; } }
            pos += 8;
            value |= (ulong)((byteVal >> 1) & 0x7F) << shift;
            shift += 7;
            if ((byteVal & 1) == 0) { return (value, pos); }
        }
        return null;
    }

    private static readonly int[] Sizes = [1, 2, 4, 8, 16, 24, 32, 64, 96, 128, 160, 192, 224, 256, 320, 384, 448, 512];

    private sealed record Entry(int OrdPos, ulong Ord, int ValStart, int ValSize, bool IsFString);

    private static long _budget;
    private static readonly List<List<Entry>> Found = [];
    private static readonly HashSet<int> Dead = [];

    private static void Solve(byte[] b, int pos, int end, List<Entry> acc)
    {
        if (Found.Count >= 50 || --_budget < 0) { return; }
        if (pos == end) { Found.Add([.. acc]); return; }
        if (pos > end || Dead.Contains(pos) || acc.Count > 300) { return; }
        int mark = Found.Count;
        var sip = ReadSipAt(b, pos, end);
        if (sip is null) { Dead.Add(pos); return; }
        int vStart = sip.Value.NewPos;
        ulong ord = sip.Value.Value;
        if (ord == 0) { if (vStart == end) { Found.Add([.. acc]); } else { Dead.Add(pos); } return; }
        if (ord > 4096) { Dead.Add(pos); return; }

        // FString self-describing candidate.
        if (vStart + 32 <= end)
        {
            int len = (int)ReadU32(b, vStart);
            if (len is > 0 and <= 4096 && vStart + 32 + len * 8 <= end)
            {
                bool ok = true;
                for (int q = 0; q < len && ok; q++)
                {
                    int c = 0;
                    int bb = vStart + 32 + q * 8;
                    for (int r = 0; r < 8; r++) { if (Bit(b, bb + r)) { c |= 1 << r; } }
                    ok = q == len - 1 ? c == 0 : c is >= 0x20 and <= 0x7E;
                }
                if (ok)
                {
                    acc.Add(new Entry(pos, ord, vStart, 32 + len * 8, true));
                    Solve(b, vStart + 32 + len * 8, end, acc);
                    acc.RemoveAt(acc.Count - 1);
                }
            }
        }

        foreach (int size in Sizes)
        {
            if (vStart + size > end) { continue; }
            acc.Add(new Entry(pos, ord, vStart, size, false));
            Solve(b, vStart + size, end, acc);
            acc.RemoveAt(acc.Count - 1);
            if (Found.Count >= 50 || _budget < 0) { return; }
        }
        if (Found.Count == mark) { Dead.Add(pos); }
    }

    private void Dump(string tag, List<Entry> tiling)
    {
        output.WriteLine($"--- {tag} entries={tiling.Count}");
        foreach (Entry e in tiling)
        {
            byte[] w = _w;
            string hint = "";
            if (e.IsFString)
            {
                int len = (int)ReadU32(w, e.ValStart);
                var sb = new StringBuilder();
                for (int q = 0; q < len; q++)
                {
                    int c = 0;
                    for (int r = 0; r < 8; r++) { if (Bit(w, e.ValStart + 32 + q * 8 + r)) { c |= 1 << r; } }
                    sb.Append((char)c);
                }
                hint = $" FString '{sb.ToString().TrimEnd('\0')}'";
            }
            else if (e.ValSize == 128)
            {
                ulong o0 = ReadU32(w, e.ValStart), o1 = ReadU32(w, e.ValStart + 32),
                      srv = ReadU32(w, e.ValStart + 64), rnd = ReadU32(w, e.ValStart + 96);
                hint = $" guid {o0 | (o1 << 32)}/{srv}/{rnd}";
            }
            else if (e.ValSize >= 32 && e.ValSize % 32 == 0)
            {
                hint = $" [{string.Join(",", Enumerable.Range(0, e.ValSize / 32).Select(k => ReadU32(w, e.ValStart + k * 32)))}]";
            }
            else
            {
                var sb = new StringBuilder();
                for (int q = 0; q < Math.Min(e.ValSize, 64); q++) { sb.Append(Bit(w, e.ValStart + q) ? '1' : '0'); }
                hint = $" bits {sb}{(e.ValSize > 64 ? "..." : "")}";
            }
            output.WriteLine($"  idx{e.Ord}@{e.OrdPos} val@{e.ValStart} size{e.ValSize}{hint}");
        }
    }

    private byte[] _w = [];

    [Fact]
    public void Solve_WindowB_Root_FromGuidAnchor()
    {
        byte[] w = Merge(out int bits, 993, 996);
        _w = w;
        // entry (0): SIP 9 @1468, value = pawn guid @1476. Enumerate entry(1) at 1604 -> end 3001
        // with the name constraint: tiling must contain FString entry starting at 2865 with ord 53
        // and SIP(0) @2993 (i.e. flush at 3001) - enforced by post-filter.
        var sip0 = ReadSipAt(w, 1468, 3001);
        Assert.NotNull(sip0);
        Assert.Equal(9UL, sip0.Value.Value);
        Assert.Equal(1476, sip0.Value.NewPos);

        _budget = 12_000_000;
        Dead.Clear();
        Found.Clear();
        var head = new List<Entry> { new(1468, 9, 1476, 128, false) };
        Solve(w, 1604, 3001, head);
        var good = Found.Where(t =>
            t.Any(e => e.IsFString && e.OrdPos == 2865 && e.Ord == 53 && e.ValStart == 2873)).ToList();
        output.WriteLine($"wB (from guid@1476 + name@2865): raw={Found.Count}, name-consistent={good.Count}, budget={_budget}");
        foreach (var t in good.OrderBy(x => x.Count).Take(4)) { Dump("wB", t); }
    }

    [Fact]
    public void Solve_WindowB_Root_AllFromStart()
    {
        byte[] w = Merge(out int bits, 993, 996);
        _w = w;
        _budget = 12_000_000;
        Dead.Clear();
        Found.Clear();
        Solve(w, 1468, 3001, []);
        var good = Found.Where(t =>
            t.Any(e => e.IsFString && e.OrdPos == 2865 && e.Ord == 53 && e.ValStart == 2873) &&
            t.Any(e => e.ValStart == 1476 && e.ValSize == 128)).ToList();
        output.WriteLine($"wB all-from-1468: raw={Found.Count}, anchor-consistent={good.Count}, budget={_budget}");
        foreach (var t in good.OrderBy(x => x.Count).Take(3)) { Dump("wB*", t); }
    }

    [Fact]
    public void Solve_WindowA_Root_And_Ftue()
    {
        byte[] w = Merge(out int bits, 960, 964);
        _w = w;
        _budget = 10_000_000;
        Dead.Clear();
        Found.Clear();
        Solve(w, 1028, 1850, []);   // flag @1027, first ord SIP @1028
        output.WriteLine($"wA root tilings: {Found.Count} (budget {_budget})");
        foreach (var t in Found.OrderBy(x => x.Count).Take(6)) { Dump("wA", t); }

        _budget = 10_000_000;
        Dead.Clear();
        Found.Clear();
        Solve(w, 26514, 26842, []);  // flag @26513
        output.WriteLine($"FTUE tilings: {Found.Count} (budget {_budget})");
        foreach (var t in Found.OrderBy(x => x.Count).Take(6)) { Dump("FTUE", t); }
    }
}
