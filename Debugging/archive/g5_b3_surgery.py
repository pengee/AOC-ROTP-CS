# G5 B3 surgery: AppearanceChainEmitter -> generative-only (run once, then delete)
import sys
sys.stdout.reconfigure(encoding='utf-8')
p='src/Aoc.GameServer/Protocol/Emit/AppearanceChainEmitter.cs'
d=open(p,encoding='utf-8').read()

def cut(a,b,rep=''):
    global d
    i=d.find(a); assert i>=0, f"missing start {a[:60]!r}"
    j=d.find(b,i); assert j>i, f"missing end {b[:60]!r}"
    d=d[:i]+rep+d[j:]

# bind class-chain unconditional
old="""        if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BIND_RESOURCE_STORAGE, true))
        {
            chainExports.AddRange(ResourceStorageBind.ClassExportEntries());
        }"""
assert d.count(old)==1
d=d.replace(old,"        chainExports.AddRange(ResourceStorageBind.ClassExportEntries());   // the bind rides the wrapper (G5)")

# OwnerCapturedGuid drop (its only consumer ApplyGuidRemaps goes below)
cut("    // The region's actor-root block carries the capture's PC (10341530) as the pawn's",
    "    /// <summary>THE DEFAULT APPEARANCE")

# ---- tail loop
TAIL = """        // THE TAIL (chSeq 959-983): every fragment has a GENERATIVE source (G5: the verbatim
        // replay fall-through is DELETED; the role TOPOLOGY - flags + sizes - is ours now, the
        // captured bytes live only in the test oracle). Storage windows (959/962/967 + the 971
        // push) via StoragePayloadEmitter; the 972-983 component chunk via the eleven-block
        // generative concatenation (r89-r97b).
        List<byte[]> tailBunches = new(Ch19TailTopology.Fragments.Length);
        Ch19TailTopology.Fragment[] tailFrags = Ch19TailTopology.Fragments;
        int fi = 0;
        while (fi < tailFrags.Length)
        {
            Ch19TailTopology.Fragment tail = tailFrags[fi];
            int win = StoragePayloadEmitter.Ch19WindowIndex(tail.ChSeq);
            if (win < 0)
            {
                if (tail.ChSeq == 972)
                {
                    EmitComponentWindow(tailBunches, ref chSeq, tailFrags, ref fi, block);
                    continue;
                }
                throw new InvalidOperationException($"ch19 tail: fragment {tail.ChSeq} has no generative source (G5)");
            }
            // r85 (P6-b): the emitted splits follow the GRID LAW lengths (708+89*count); the
            // per-emit flags ride the role fragment (head = the window's PI bunch, final = the
            // pFinal pattern), the header BDB takes the emitted size. The tail's chSeq range
            // shrinks accordingly - contiguous (the r76c seed law intact).
            int span = StoragePayloadEmitter.Ch19CapturedSpan(win);
            if (fi + span > tailFrags.Length)
            {
                throw new InvalidOperationException($"ch19 storage window {tail.ChSeq}: span {span} overruns the tail");
            }
            byte[] window = StoragePayloadEmitter.BuildCh19Window(block, win, out int wBits);
            int[] emit = StoragePayloadEmitter.Ch19WindowSplit(win);
            int winOffset = 0;
            for (int s = 0; s < emit.Length; s++)
            {
                Ch19TailTopology.Fragment role =
                    tailFrags[s == emit.Length - 1 ? fi + span - 1 : Math.Min(fi + s, fi + span - 1)];
                if (emit[s] > 7616)
                {
                    throw new InvalidOperationException($"ch19 window {tail.ChSeq} frag {s}: {emit[s]} > the 7616 cap");
                }
                byte[] frag = new byte[(emit[s] + 7) / 8];
                for (int b = 0; b < emit[s]; b++)
                {
                    if (((window[(winOffset + b) >> 3] >> ((winOffset + b) & 7)) & 1) != 0)
                    {
                        frag[b >> 3] |= (byte)(1 << (b & 7));
                    }
                }
                AppendTailFragment(tailBunches, chSeq, role, frag, generative: true, bitsOverride: emit[s]);
                winOffset += emit[s];
                chSeq++;
            }
            if (winOffset != wBits)
            {
                throw new InvalidOperationException($"ch19 storage window {tail.ChSeq}: emit {winOffset} != window {wBits}");
            }
            fi += span;
        }

        return (bunches, tailBunches);"""
i=d.find("        List<byte[]> tailBunches = new(AppearanceChainTailProbe.Fragments.Length);")
assert i>0
j=d.find("        return (bunches, tailBunches);", i)
assert j>i
d=d[:i]+TAIL+d[j+len("        return (bunches, tailBunches);"):]

# ---- component window: generative concatenation (keep the v80 bounds consts)
kb=d.find("    /// <summary>v80 client-verified window-absolute bounds"); assert kb>0
i=d.find("    /// <summary>\n    /// r89/r90 (P6-c increment 1): rebuild the ch19 972-983"); assert i>0
j=d.find("    /// <summary>\n    /// The guid remaps shared by", i); assert j>i
BOUNDS=d[kb:d.find("    private static void EmitComponentWindowWithStats", kb)]

NEW_HEAD = """    /// <summary>THE ch19 972-983 COMPONENT WINDOW, GENERATIVE CONCATENATION (G5, 2026-11-21):
    /// the r89-r97b conversions made all regions same-size bit-exact re-encodes and the r97
    /// ELEVEN-SWAP identity proves this concatenation IS the window the live runs validated -
    /// the merged-capture splice mechanics are DELETED (the capture lives in the test oracle).
    /// Split: the pInit export head stays whole in the first bunch, then 7,616b units; roles
    /// clone the topology's flag pattern per position.</summary>
"""

NEW_FN = """    private static void EmitComponentWindow(List<byte[]> bunches, ref ushort chSeq,
        Ch19TailTopology.Fragment[] tailFrags, ref int fi, PlayerNetGuidBlock block)
    {
        var win = new List<Ch19TailTopology.Fragment>();
        while (fi < tailFrags.Length && tailFrags[fi].ChSeq >= 972) { win.Add(tailFrags[fi]); fi++; }
        if (win.Count != 12 || win.Sum(f => f.ContentBits) != 82_444)
        {
            throw new InvalidOperationException(
                $"ch19 component window: {win.Count} frags / {win.Sum(f => f.ContentBits)} bits, expected 12 / 82,444");
        }

        Ue5BitWriter pinit = new(1024); ComponentChainEmitter.WritePInitExportHead(pinit, block);
        CheckSize(pinit, ComponentChainEmitter.PInitHeadBits, "pInit");
        Ue5BitWriter root = new(128); ComponentChainEmitter.WritePawnRootBlock(root, block.Pawn, block.PlayerState, block.PlayerController);
        CheckSize(root, ComponentChainEmitter.RootBlockBits, "root");
        Ue5BitWriter align = new(256); ComponentChainEmitter.WriteAlignmentBlock(align, block.AlignmentComponent, 60, SpawnEmitters.RandomHash(block.AlignmentComponent));
        CheckSize(align, ComponentChainEmitter.AlignmentBlockBits, "alignment");
        Ue5BitWriter baseChar = new(1024); ComponentChainEmitter.WriteBaseCharBlock(baseChar, block.BaseCharacterInfo, 60, SpawnEmitters.RandomHash(block.BaseCharacterInfo));
        CheckSize(baseChar, ComponentChainEmitter.BaseCharBlockBits, "basechar");
        Ue5BitWriter combat = new(64); ComponentChainEmitter.WriteCombatInfoBlock(combat, block.CombatComponent, 60, SpawnEmitters.RandomHash(block.CombatComponent));
        CheckSize(combat, ComponentChainEmitter.CombatBlockBits, "combat");
        Ue5BitWriter ability = new(4096); ComponentChainEmitter.WriteAbilityBlock(ability, block.AbilityComponent, 60, SpawnEmitters.RandomHash(block.AbilityComponent));
        CheckSize(ability, ComponentChainEmitter.AbilityBlockBits, "ability");
        Ue5BitWriter stats = new(8192); StatsStreamEmitter.WriteStatsBlock(stats, block.StatsComponent, 60, SpawnEmitters.RandomHash(block.StatsComponent));
        CheckSize(stats, StatsEnd - StatsStart, "stats");
        Ue5BitWriter owner = new(128); ComponentChainEmitter.WriteOwnerInfoBlock(owner);
        CheckSize(owner, ComponentChainEmitter.OwnerBlockBits, "owner");
        Ue5BitWriter appearance = new(256); ComponentChainEmitter.WriteAppearanceBlock(appearance, block.Appearance, 60, SpawnEmitters.RandomHash(block.Appearance));
        CheckSize(appearance, ComponentChainEmitter.AppearanceBlockBits, "appearance");
        Ue5BitWriter resource = new(128); ComponentChainEmitter.WriteResourceBlock(resource);
        CheckSize(resource, ComponentChainEmitter.ResourceBlockBits, "resource");
        Ue5BitWriter[] parts = [pinit, root, align, baseChar, combat, ability, stats, owner, appearance, resource];

        int total = (int)parts.Sum(p => p.BitPosition);
        if (total != 82_444)
        {
            throw new InvalidOperationException($"ch19 component window generative total {total} != 82,444");
        }
        byte[] merged = new byte[(total + 7) / 8];
        int bit = 0;
        foreach (Ue5BitWriter pw in parts)
        {
            for (int b = 0; b < pw.BitPosition; b++)
            {
                if (((pw.RawBytes[b >> 3] >> (b & 7)) & 1) != 0) { merged[(bit + b) >> 3] |= (byte)(1 << ((bit + b) & 7)); }
            }
            bit += (int)pw.BitPosition;
        }

        var sizes = new List<int> { win[0].ContentBits };   // the pInit export section stays whole
        for (int pos = win[0].ContentBits; pos < total;)
        {
            int n = Math.Min(7616, total - pos);
            sizes.Add(n);
            pos += n;
        }
        int dst = 0;
        for (int s = 0; s < sizes.Count; s++)
        {
            int len = sizes[s];
            byte[] frag = new byte[(len + 7) / 8];
            for (int b = 0; b < len; b++)
            {
                if (((merged[(dst + b) >> 3] >> ((dst + b) & 7)) & 1) != 0) { frag[b >> 3] |= (byte)(1 << (b & 7)); }
            }
            Ch19TailTopology.Fragment role = win[s == sizes.Count - 1 ? win.Count - 1 : Math.Min(s, win.Count - 1)];
            AppendTailFragment(bunches, chSeq, role, frag, bitsOverride: len, genBitsOverride: len);
            dst += len;
            chSeq++;
        }
    }

    private static void CheckSize(Ue5BitWriter w, int expect, string what)
    {
        if (w.BitPosition != expect)
        {
            throw new InvalidOperationException($"ch19 component window {what}: {w.BitPosition} bits, expected {expect}");
        }
    }

"""
d=d[:i]+NEW_HEAD+BOUNDS+NEW_FN+d[j:]

# ---- delete ApplyGuidRemaps + RemapGuid
cut("    /// <summary>\n    /// The guid remaps shared by the region-955 content",
    "    /// <summary>\n    /// Append one verbatim tail fragment")
cut("    /// <summary>\n    /// Find every 128-bit captured guid [objLo][objHi=0][sid][rnd]",
    "    private static void AppendFragment(")

# AppendTailFragment param type
old="        AppearanceChainTailProbe.TailFragment frag, byte[] content, bool generative = false, int bitsOverride = -1,"
assert d.count(old)==1
d=d.replace(old,"        Ch19TailTopology.Fragment frag, byte[] content, bool generative = false, int bitsOverride = -1,")
assert "AppearanceChainTailProbe" not in d

TOPO = """
/// <summary>The ch19 tail fragment TOPOLOGY (G5, 2026-11-21): the 959-983 framing law adopted as
/// our own - flags + content sizes only. The captured BYTES moved to the test oracle
/// (Oracle/AppearanceChainTailProbe.cs); the walk/swap tests there keep re-asserting these rows
/// against the capture. Storage windows span + the component-window 12/82,444 geometry assert on
/// these sizes at runtime.</summary>
public static class Ch19TailTopology
{
    public sealed record Fragment(int ChSeq, bool Reliable, bool Open, bool Close,
        bool Partial, bool PartialInitial, bool PartialFinal, bool HasExports, int ContentBits);

    public static readonly Fragment[] Fragments =
    [
        new(959, true, false, false, true, true,  false, true,  513),
        new(960, true, false, false, true, false, false, false, 7616),
        new(961, true, false, false, true, false, true,  false, 5722),
        new(962, true, false, false, true, true,  false, true,  521),
        new(963, true, false, false, true, false, false, false, 7616),
        new(964, true, false, false, true, false, false, false, 7616),
        new(965, true, false, false, true, false, false, false, 7616),
        new(966, true, false, false, true, false, true,  false, 7055),
        new(967, true, false, false, true, true,  false, true,  545),
        new(968, true, false, false, true, false, false, false, 7616),
        new(969, true, false, false, true, false, false, false, 7616),
        new(970, true, false, false, true, false, true,  false, 3462),
        new(971, true, false, false, false, false, false, false, 5150),
        new(972, true, false, false, true, true,  false, true,  4209),
        new(973, true, false, false, true, false, false, false, 7616),
        new(974, true, false, false, true, false, false, false, 7616),
        new(975, true, false, false, true, false, false, false, 7616),
        new(976, true, false, false, true, false, false, false, 7616),
        new(977, true, false, false, true, false, false, false, 7616),
        new(978, true, false, false, true, false, false, false, 7616),
        new(979, true, false, false, true, false, false, false, 7616),
        new(980, true, false, false, true, false, false, false, 7616),
        new(981, true, false, false, true, false, false, false, 7616),
        new(982, true, false, false, true, false, false, false, 7616),
        new(983, true, false, false, true, false, true,  false, 2075),
    ];
}
"""
d=d+TOPO
open(p,'w',encoding='utf-8',newline='').write(d)
print('B3 appearance emitter done')
