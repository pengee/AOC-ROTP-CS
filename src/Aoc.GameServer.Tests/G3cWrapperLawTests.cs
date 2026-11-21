// G3c LAW SOLVER (2026-11-20) - the generative-wrapper decode of the ch19 region-955
// wrapper streams (last ~2.3Kb captured on the live path; docs G3c).
//
// The v81b r96 trace (Debugging/output/v81b_walk_table_ch19_region.md) NAMED the leaves per
// stream: root = AuthServerIDReplicated / ReplicatedMovement / RemoteRole / Owner / Role;
// BaseCharacterInfo = CharacterGuid x4 / CharacterName / CurrentBreathingTime;
// CombatInfo = bIsDead / PrimaryClassId (bIsDead's tail twin is the LIVE-PROVEN visit 5).
//
// This solver DISCOVERS the chain (the ords are read, not assumed - the CNTB column turned
// out not to be a fixed idx+1): flag(0) + [ SIP(ord) + value ]* + SIP(0), tiling the payload
// EXACTLY. Width candidates = our proven value set; the pins (Owner = the captured PC
// 10341530 triple, the RandomChar FString at the r17 anchor, bIsDead = false) arbitrate.
using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class G3cWrapperLawTests(ITestOutputHelper output)
{
    private static (byte[] Data, int PayloadStart, int PayloadBits) Stream(ulong subObjTail)
    {
        byte[] c = AppearanceChainRegionProbe.Content;
        int bits = AppearanceChainRegionProbe.ContentBits;
        Ue5BitReader r = new(c, bits);
        r.SetBunchEnd(bits);
        r.Position = 487;
        while (r.Position < bits)
        {
            int s = r.Position;
            var b = ContentBlockReaderShim.Read(ref r, c, s);
            if (b.SubObjTail == subObjTail) return (c, s + b.Consumed - b.PayloadBits, b.PayloadBits);
        }
        throw new InvalidOperationException($"block {subObjTail:X} not found");
    }

    private readonly record struct Node(uint Ord, ulong Value, int Width, int Pos, string Str);

    private static readonly int[] Widths = [1, 2, 3, 4, 5, 6, 7, 8, 16, 24, 26, 28, 30, 32, 40, 48, 52, 56, 64, 72, 80, 96, 104, 112, 120, 128];

    private static List<Node[]> Solve(byte[] data, int start, int payloadBits, int maxNodes,
        Func<uint, ulong, bool>? valueOk = null, int maxSolutions = 400)
    {
        List<Node[]> sols = new();
        List<Node> cur = new();

        void Rec(int pos)
        {
            if (sols.Count >= maxSolutions || cur.Count > maxNodes) return;
            if (pos + 8 > start + payloadBits) return;
            int ord = ReadSip(data, pos, out int sipBits);
            if (ord == 0)
            {
                if (pos + sipBits == start + payloadBits && cur.Count > 0) sols.Add(cur.ToArray());
                return;
            }
            foreach (int w in Widths)
            {
                if (pos + sipBits + w + 8 > start + payloadBits) continue;
                ulong v = ReadBitsLE(data, pos + sipBits, w);
                if (valueOk is not null && !valueOk((uint)ord, v)) continue;
                cur.Add(new Node((uint)ord, v, w, pos + sipBits, TryAscii(data, pos + sipBits, w)));
                Rec(pos + sipBits + w);
                cur.RemoveAt(cur.Count - 1);
            }
        }
        Assert.Equal(0, (data[start >> 3] >> (start & 7)) & 1);   // chain flag
        Rec(start + 1);
        sols.Sort((a, b) => a.Length.CompareTo(b.Length));
        return sols;
    }

    private static int ReadSip(byte[] d, int pos, out int bits)
    {
        ulong v = 0; int shift = 0; bits = 0;
        while (true)
        {
            int p = pos + bits;
            int cont = (d[p >> 3] >> (p & 7)) & 1;
            int group = 0;
            for (int i = 1; i < 8; i++) group |= ((d[(p + i) >> 3] >> ((p + i) & 7)) & 1) << (i - 1);
            v |= (ulong)group << shift; shift += 7; bits += 8;
            if (cont == 0) break;
            if (bits > 64) throw new InvalidOperationException("SIP overflow");
        }
        return (int)v;
    }

    private static ulong ReadBitsLE(byte[] d, int pos, int count)
    {
        ulong v = 0;
        for (int i = 0; i < count; i++)
            v |= (ulong)((d[(pos + i) >> 3] >> ((pos + i) & 7)) & 1) << i;
        return v;
    }

    private static string TryAscii(byte[] d, int pos, int width)
    {
        if (width % 8 != 0 || width > 64) return "";
        byte[] b = new byte[width / 8];
        for (int i = 0; i < b.Length; i++)
        {
            int p = pos + i * 8;
            for (int j = 0; j < 8; j++) b[i] |= (byte)(((d[(p + j) >> 3] >> ((p + j) & 7)) & 1) << j);
        }
        if (b[0] is < 0x20 or >= 0x7f) return "";
        int end = b.Length;
        for (int i = 0; i < b.Length; i++) if (b[i] == 0) { end = i; break; }
        for (int i = 0; i < end; i++) if (b[i] is < 0x20 or >= 0x7f) return "";
        return end > 0 ? System.Text.Encoding.ASCII.GetString(b, 0, end) : "";
    }

    private static string Render(Node[] s) => string.Join(" | ", s.Select(n =>
        $"ord{n.Ord}@{n.Pos} w{n.Width} = 0x{n.Value:x16}" + (n.Str.Length > 0 ? $" '{n.Str}'" : "")));

    private static string BitDump(byte[] d, int start, int count, int perLine = 64)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < count; i++)
        {
            int p = start + i;
            sb.Append(((d[p >> 3] >> (p & 7)) & 1).ToString());
            if ((i + 1) % perLine == 0) sb.Append($"\n     +{i + 1}: ");
        }
        return sb.ToString();
    }

    [Fact]
    public void CombatInfo_90b_Chain_Enumerates()
    {
        (byte[] d, int p, int pb) = Stream(0x9DCCA6);
        Assert.Equal(90, pb);
        List<Node[]> sols = Solve(d, p, pb, maxNodes: 4,
            (ord, v) => ord == 5 && v <= 1 || ord != 5);   // first leaf = bIsDead bool at ord 5 (tail law)
        // hand-anchor: flag SIP5 bool SIP<ord> ... SIP0. Print the 2-node solutions.
        foreach (Node[] s in sols.Where(s => s.Length <= 3).Take(20)) output.WriteLine("COMBAT: " + Render(s));
        Assert.NotEmpty(sols);
    }

    [Fact]
    public void BaseCharacterInfo_337b_Chain_Guid_Name_Breathing()
    {
        (byte[] d, int p, int pb) = Stream(0x9DCCA4);
        Assert.Equal(337, pb);
        output.WriteLine("BCI payload bits:\n     " + BitDump(d, p, pb));
        // SIP sequence from the trace next-ord law: [3,4,5,6,8,61,0]
        int pos = p + 1;
        List<Node> nodes = new();
        foreach (uint ord in new uint[] { 3, 4, 5, 6, 8, 61 })
        {
            int got = ReadSip(d, pos, out int sbits);
            output.WriteLine($"BCI sip@{pos - p} = {got} (want {ord})");
            Assert.Equal((int)ord, got);
            pos += sbits;
            int w = ord == 8 ? 120 : ord == 61 ? 32 : 32;
            nodes.Add(new Node(ord, ReadBitsLE(d, pos, w), w, pos, TryAscii(d, pos, w)));
            pos += w;
        }
        Assert.Equal(0u, (uint)ReadSip(d, pos, out int tb));
        Assert.Equal(p + pb, pos + tb);
        output.WriteLine("BCI: " + Render(nodes.ToArray()));
    }

    [Fact]
    public void Root_332b_Chain_Anchored_On_Owner()
    {
        (byte[] d, int p, int pb) = Stream(0x9DCCA2);
        Assert.Equal(332, pb);
        // locate the Owner triple [u32 10341530][u32 0][u32 60][u32 1860730596] by bit scan
        int ownerAt = -1;
        for (int s = p + 20; s + 128 <= p + pb; s++)
        {
            if ((ReadBitsLE(d, s, 32) & 0xFFFFFFFF) == 10341530 && ReadBitsLE(d, s + 32, 32) == 0
                && ReadBitsLE(d, s + 64, 32) == 60 && ReadBitsLE(d, s + 96, 32) == 1860730596)
            { ownerAt = s; break; }
        }
        Assert.True(ownerAt > 0, "Owner triple not found in the root payload");
        output.WriteLine($"owner triple anchored at payload+{ownerAt - p}");
        output.WriteLine("ROOT payload bits:\n     " + BitDump(d, p, pb));
        // dump the RemoteRole candidate window (16 bits before the SIP15) + V1 window
        output.WriteLine($"ROOT pre-owner (payload+1 .. +177) as u32s: " +
            string.Join(" ", Enumerable.Range(1, 176 / 32).Select(i => $"0x{ReadBitsLE(d, p + i * 32, 32):x8}")));

        // SIP before the owner = ord 15; enumerate V1/RemoteRole widths so the SIPs land:
        // [flag][SIP1][V1 w1][SIP7][Movement wM][SIP8][RemoteRole w8][SIP15][Owner 128][SIP16][Role][SIP0]
        int pos = p + 1;
        Assert.Equal(1, ReadSip(d, pos, out int sb1));
        int preSip = ownerAt - 8;
        Assert.Equal(15, ReadSip(d, preSip, out _));
        int v1 = pos + sb1;
        List<string> cands = new();
        foreach (int w1 in Widths)
        {
            int s7 = v1 + w1;
            if (s7 + 8 > preSip) continue;
            if (ReadSip(d, s7, out int sb7) != 7) continue;
            int m0 = s7 + sb7;
            foreach (int w8 in Widths)
            {
                int s8 = preSip - 8 - w8;
                if (s8 < m0) continue;
                if (ReadSip(d, s8, out _) != 8) continue;
                int wM = s8 - m0;
                if (wM < 1 || wM > 192) continue;
                var sb = new StringBuilder();
                for (int i = m0; i < m0 + wM; i += 8) sb.Append(ReadBitsLE(d, i, Math.Min(8, m0 + wM - i)).ToString("x2") + " ");
                ulong vAuth = ReadBitsLE(d, v1, w1);
                ulong rr = ReadBitsLE(d, s8 + 8, w8);
                cands.Add($"w1={w1} AuthServerID=0x{vAuth:x} | Movement w={wM}: {sb}| RemoteRole w={w8} = {rr} | MOVBITS: " + BitDump(d, m0, wM, 32));
            }
        }
        Assert.NotEmpty(cands);
        foreach (string c in cands.Take(12)) output.WriteLine("ROOT: " + c);

        // The Movement struct (117b) vs the SNA's transform codec: run the IDA-modeled
        // ReadSpawnTransformTail over the window; if the values match the SNA loc/rot the
        // struct rides the SAME sub_42618D0 vector codec = PcV3BlockGenerator's writer.
        var mvR = new Ue5BitReader(d, p + 49 + 117);
        mvR.SetBunchEnd(p + 49 + 117);
        mvR.Position = p + 49;
        var mv = Aoc.GameServer.Replay.SpawnHeaderReader.ReadSpawnTransformTail(ref mvR);
        output.WriteLine($"ROOT movement-decoded ({mvR.Position - (p + 49)} of 117 consumed): {mv}");
        ulong mvLo = ReadBitsLE(d, p + 49, 64), mvHi = ReadBitsLE(d, p + 49 + 64, 53);
        output.WriteLine($"MOVEMENT117 lo=0x{mvLo:x16} hi=0x{mvHi:x14}");

        // SNA transform round-trip through OUR writer (SpawnHeaderWriter = the reader-mirrored
        // writer): re-emit the decoded transform and demand bit-identity with probe [384..487).
        var sna = AppearanceChainRegionProbe.Content;
        var w = new Ue5BitWriter(64);
        var rSna = new Ue5BitReader(sna, 487);
        rSna.SetBunchEnd(487);
        rSna.Position = 384;
        var t = Aoc.GameServer.Replay.SpawnHeaderReader.ReadSpawnTransformTail(ref rSna);
        Aoc.GameServer.Replay.SpawnHeaderWriter.WriteSpawnTransformTail(w, t);
        Assert.Equal(103, w.BitPosition);
        bool same = true;
        for (int i = 0; i < 103; i++)
            same &= (((w.RawBytes[i >> 3] >> (i & 7)) & 1) == ((sna[(384 + i) >> 3] >> ((384 + i) & 7)) & 1));
        output.WriteLine($"SNA transform round-trip: {w.BitPosition}b, bit-identical={same}");
        Assert.True(same);

        int afterOwner = ownerAt + 128;
        Assert.Equal(16, ReadSip(d, afterOwner, out int sb16));
        int roleEnd = afterOwner + sb16;
        ulong role = ReadBitsLE(d, roleEnd, p + pb - roleEnd - 8);
        Assert.Equal(0, ReadSip(d, p + pb - 8, out _));
        output.WriteLine($"ROOT: Role ord16 width {p + pb - roleEnd - 8} value {role}");
    }
}

/// <summary>Minimal block-header skipper: header bits + sub-guid + stably (+ class/outer on
/// dynamic-unstably) + payload SIP; reports consumed (incl payload)/payload bits.</summary>
internal static class ContentBlockReaderShim
{
    public readonly record struct Blk(ulong SubObjTail, int Consumed, int PayloadBits);

    public static Blk Read(ref Ue5BitReader r, byte[] d, int start)
    {
        int b0 = r.ReadBit(), b1 = r.ReadBit();
        if (b1 == 1)
        {
            int sip0 = (int)r.ReadSip();
            r.Position += sip0;                                        // skip the payload
            return new Blk(0x9DCCA2UL, r.Position - start, sip0);      // actor root: no sub-guid (region: exactly one)
        }
        ulong objLo = r.ReadBits(32), objHi = r.ReadBits(32), sid = r.ReadBits(32), rnd = r.ReadBits(32);
        int stably = r.ReadBit();
        if (stably == 0)
        {
            r.ReadBits(128);                                   // class guid
            if (r.ReadBit() == 0) r.ReadBits(128);             // outer guid (bOuterIsActor==0)
        }
        int p = r.Position;
        int sipBits = 0; ulong v = 0; int shift = 0;
        while (true)
        {
            int cont = (d[(p + sipBits) >> 3] >> ((p + sipBits) & 7)) & 1;
            int g = 0;
            for (int i = 1; i < 8; i++) g |= ((d[(p + sipBits + i) >> 3] >> ((p + sipBits + i) & 7)) & 1) << (i - 1);
            v |= (ulong)g << shift; shift += 7; sipBits += 8;
            if (cont == 0) break;
        }
        r.Position = p + sipBits + (int)v;                             // past the SIP + the payload
        return new Blk(objLo | (objHi << 32), r.Position - start, (int)v);
    }
}
