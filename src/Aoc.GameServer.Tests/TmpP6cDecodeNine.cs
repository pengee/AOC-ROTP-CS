// P6-c DECODE (scratch): the 972-983 archive is now CLIENT-VERIFIED geometry (v80 trace: the nine
// block boundaries tile 78,235 exactly at 0/495/1619/4634/4791/18829/76535/77148/77944; payloads =
// r75's sizes). Decode every block PAYLOAD as PostV3 property-stream records
// [SerializeInt(handle, maxH)][SIP(valueBits)][valueBits] with the maxH uniqueness sweep (T16/R69
// method) - the semantic inventory for the generative component window. Value print: <=128 bits full
// hex, else head/tail + recognizable guid triples. Scratch: prints to Debugging/output/v80_decode.txt.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6cDecodeNine(ITestOutputHelper output)
{
    private const int ContentStart = 4209;                       // post-pInit (v80: archive tot = 78,235)
    private static readonly (string Name, int Start, int Payload)[] Blocks =
    [
        ("root-chain",        0,      477),
        ("Alignment",         495,    977),
        ("BaseCharacterInfo", 1619,   2868),
        ("CombatInfo",        4634,   18),
        ("Ability",           4791,   13891),
        ("Stats",             18829,  57551),
        ("OwnerInfo",         76535,  466),
        ("Appearance",        77148,  649),
        ("Resource",          77944,  22),
    ];

    private static byte[] MergeTail(int fragStart, int fragCount)
    {
        var frags = AppearanceChainTailProbe.Fragments;
        int total = 0; for (int i = fragStart; i < fragStart + fragCount; i++) total += frags[i].ContentBits;
        var dst = new byte[(total + 7) / 8]; int bit = 0;
        for (int i = fragStart; i < fragStart + fragCount; i++)
            for (int b = 0; b < frags[i].ContentBits; b++, bit++)
                if (((frags[i].Content[b >> 3] >> (b & 7)) & 1) != 0)
                    dst[bit >> 3] |= (byte)(1 << (b & 7));
        return dst;
    }

    private static string BitHex(byte[] buf, int pos, int bits)
    {
        if (bits > 256)
        {
            string h1 = BitHex(buf, pos, 128), h2 = BitHex(buf, pos + bits - 128, 128);
            return $"{h1}..({bits}b)..{h2}";
        }
        var sb = new System.Text.StringBuilder();
        for (int b = 0; b < bits; b++)
        {
            if (b % 8 == 0) sb.Append(b == 0 ? "" : " ");
            sb.Append(((buf[(pos + b) >> 3] >> ((pos + b) & 7)) & 1) switch { 0 => '0', _ => '1' });
        }
        // MSB display: reverse nibble groups -> use binary string (LSB-first within byte) as-is, prefixed
        return $"0b{sb}";
    }

    [Fact]
    public void Decode_All_Nine()
    {
        byte[] buf = MergeTail(13, 12);
        using var outw = new StreamWriter("D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/v80_decode.txt", false);
        void P(string s) { outw.WriteLine(s); }

        P("=== v80-confirmed nine-block payload decode (PostV3 records, maxH uniqueness sweep) ===");
        foreach ((string name, int start, int payload) in Blocks)
        {
            int pStart = ContentStart + start + ((payload == 477) ? 18 :
                (name switch { "Alignment" => 147, "BaseCharacterInfo" => 147, "CombatInfo" => 139,
                    "Ability" => 147, "Stats" => 155, "OwnerInfo" => 147, "Appearance" => 147,
                    "Resource" => 269, _ => 0 }));
            int pEnd = ContentStart + start + payload + (payload == 477 ? 18 :
                (name switch { "Alignment" => 147, "BaseCharacterInfo" => 147, "CombatInfo" => 139,
                    "Ability" => 147, "Stats" => 155, "OwnerInfo" => 147, "Appearance" => 147,
                    "Resource" => 269, _ => 0 }));
            // NOTE: payload starts AFTER the header; block 'start' is the block start, payload = trailing bits.
            // Header size per r75 = blockConsumed - payloadBits.
            int hdr = pStart - (ContentStart + start);
            P($"---- {name}: block @{ContentStart + start} consumed={pEnd - (ContentStart + start)} header={hdr} payload={payload} @payload {pStart}..{pEnd}");

            var winners = new List<(uint max, int records)>();
            for (uint max = 2; max <= 2048; max++)
            {
                var r = new Ue5BitReader(buf, 82444) { Position = pStart };
                r.SetBunchEnd(pEnd);
                int records = 0; bool ok = true;
                try
                {
                    while (r.Position < pEnd && records < 4000)
                    {
                        uint hv = r.ReadSerializeInt(max);
                        if (hv >= max) { ok = false; break; }
                        ulong len = r.ReadSip() ?? 0xFFFF_FFFF;
                        if (r.Position + (long)len > pEnd) { ok = false; break; }
                        r.Position += (int)len;
                        records++;
                    }
                }
                catch { ok = false; }
                if (ok && r.RemainingBunchBits == 0 && records > 0) winners.Add((max, records));
            }
            if (winners.Count == 0) { P("  NO tiling max found (not the plain PostV3 record grammar)"); continue; }
            P($"  tiling maxes: {winners.Count}  (min {winners[0].max} recs {winners[0].records}"
              + (winners.Count > 1 ? $", max {winners[^1].max} recs {winners[^1].records}" : ", UNIQUE"));
            // dump at the SMALLEST winning max (r69: builder head = wire head; smallest consistent max)
            uint best = winners[0].max;
            var rr = new Ue5BitReader(buf, 82444) { Position = pStart };
            rr.SetBunchEnd(pEnd);
            int rc = 0;
            var sb = new System.Text.StringBuilder();
            try
            {
                while (rr.Position < pEnd && rc < 4000)
                {
                    uint hv = rr.ReadSerializeInt(best);
                    ulong len = rr.ReadSip() ?? 0xFFFF_FFFF;
                    sb.Append($"[{hv}:{len}]");
                    if (rc < 120) sb.Append($"({BitHex(buf, rr.Position, (int)Math.Min(len, 256))})");
                    rr.Position += (int)len;
                    rc++;
                }
            }
            catch { sb.Append("(tail-fail)"); }
            P($"  records@max={best}: {rc}  {sb}");
            output.WriteLine($"{name}: {rc} records max={best} (winners {winners.Count})");
        }
        outw.Flush();
    }
}
