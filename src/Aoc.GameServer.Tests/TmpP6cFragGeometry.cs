// P6-c sweep 6 (scratch): per-fragment geometry of the 972-983 component window. The heuristic
// AND forced production walks agree on exactly two big root blocks (@4209->21809 ActorRootRepLayout
// 17,574b, @21809->33611 ActorRootNoRepLayout 11,784b) then derail at 33611 with garbage headers.
// Hypothesis: the merged stream is really per-BUNCH framed - blocks are bounded by each bunch's
// BDB, and the walk derails at a bunch boundary. This probe prints each fragment's chSeq/flags/
// size + cumulative merge offsets (is 21809/33611 a boundary?) and the raw first bits of every
// fragment (does a fragment start mid-block or with a fresh header?). Scratch: prints.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6cFragGeometry(ITestOutputHelper output)
{
    [Fact]
    public void Print_Fragment_Geometry()
    {
        var frags = AppearanceChainTailProbe.Fragments;
        output.WriteLine($"total tail fragments: {frags.Length}");
        int cum = 0;
        for (int i = 0; i < frags.Length; i++)
        {
            var f = frags[i];
            string mark = i >= 13 ? " <== WINDOW" : "";
            output.WriteLine($"[{i:00}] chSeq={f.ChSeq} rel={f.Reliable} open={f.Open} close={f.Close} "
                + $"part={f.Partial} pInit={f.PartialInitial} pFin={f.PartialFinal} exp={f.HasExports} "
                + $"bits={f.ContentBits} cumStart={cum}{mark}");
            if (i >= 13)
            {
                var r = new Ue5BitReader(f.Content, f.ContentBits);
                string s = "";
                for (int b = 0; b < System.Math.Min(48, f.ContentBits); b++) s += r.ReadBit();
                output.WriteLine($"      first48: {s}");
            }
            cum += f.ContentBits;
        }
        output.WriteLine($"window (13..24) starts at cum=check; total all = {cum}");
    }
}
