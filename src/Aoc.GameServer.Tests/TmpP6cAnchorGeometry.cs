// P6-c sweep 5 (scratch): ANCHOR-BASED geometry of the 972 window. Forget both prior parsers'
// start assumptions: locate the 128-bit guid triples of the KNOWN components (Alignment 0x9DCCB8,
// Ability 0x9DCCBC, Stats 0x9DCCBE, Appearance 0x9DCCB2 - all |60|1860730596) by the RemapGuid
// scan. Each block's SubGuid sits right after its tag bit(s); try tag positions at guidStart-2
// (Stably/Dynamic carry [hasRep][isActor] then guid) and parse the header with the PRODUCTION
// ReadBlock - the positions that parse to exactly this guid with a plausible payload identify the
// true framing. Then chain forward/backward consistency decides the layout. Scratch.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6cAnchorGeometry(ITestOutputHelper output)
{
    private const uint Rnd = 1860730596;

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

    private static List<int> FindTriplePositions(byte[] buf, int bits, ulong obj, uint srv)
    {
        var res = new List<int>();
        ulong[] pat = [obj & 0xFFFFFFFF, obj >> 32, srv, Rnd];
        for (int start = 0; start + 128 <= bits; start++)
        {
            bool match = true;
            for (int w = 0; w < 4 && match; w++)
            {
                ulong v = 0;
                var r = new Ue5BitReader(buf, bits) { Position = start + w * 32 };
                v = r.ReadUInt32();
                if (v != pat[w]) match = false;
            }
            if (match) res.Add(start);
        }
        return res;
    }

    [Fact]
    public void Anchor_The_Component_Blocks()
    {
        byte[] buf = MergeTail(13, 12);
        int bits = 82444;
        (ulong obj, string name)[] anchors =
        [
            (0x9DCCB8UL, "Alignment"), (0x9DCCA4UL, "BaseCharInfo"), (0x9DCCA6UL, "CombatInfo"),
            (0x9DCCBCUL, "Ability"), (0x9DCCBEUL, "Stats"), (0x9DCCA8UL, "OwnerInfo"),
            (0x9DCCB2UL, "Appearance"), (0x9DCCB4UL, "Resource"),
        ];
        foreach ((ulong obj, string name) in anchors)
        {
            var pos = FindTriplePositions(buf, bits, obj, 60);
            output.WriteLine($"{name} (0x{obj:X}): triple @ {string.Join(",", pos)}");
            foreach (int g in pos)
            {
                // try tag at g-2 (sub-object blocks: tag then guid) and g-1
                foreach (int tagPos in new[] { g - 2, g - 1 })
                {
                    if (tagPos < 0) continue;
                    var w = new Ue5BitReader(buf, bits) { Position = tagPos };
                    w.SetBunchEnd(bits);
                    ContentBlockReader.ContentBlock? blk;
                    try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true); }
                    catch { continue; }
                    if (blk is null) continue;
                    if (blk.Value.SubGuid.ObjectId == obj && blk.Value.SubGuid.ServerId == 60)
                    {
                        output.WriteLine($"    tag@{tagPos}: {blk.Value.Type} stably={blk.Value.StablyNamed} "
                            + $"payload={blk.Value.PayloadBits} consumed={blk.Value.ConsumedBits} -> end {w.Position}");
                    }
                }
            }
        }
    }
}
