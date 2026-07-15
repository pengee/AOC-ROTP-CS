// Diagnostic: scan the ENTIRE emitted PC spawn bunch for any foreign captured NetGUID
// (ServerId==60, fits in u32, non-zero randomizer) that is NOT in our minted GUID range
// (>= 16777000). The current SubstitutePcTailGuids only remaps the [10341500,10341600]
// block, so any other captured GUID (e.g. 14476 = CharacterAppearanceComponent) is left
// verbatim — an unresolvable reference the client cannot map -> parse failure / overflow.
// This test reports every such GUID + its bit offset so we can confirm the gap and fix it.

using Aoc.GameServer.Protocol.Emit;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class SpawnTailCapturedGuidScanTests
{
    private readonly ITestOutputHelper _output;
    public SpawnTailCapturedGuidScanTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    private static uint ReadU32Le(byte[] b, int bitOff)
    {
        uint v = 0;
        for (int i = 0; i < 32; i++)
        {
            int bp = bitOff + i;
            if (((b[bp >> 3] >> (bp & 7)) & 1) != 0)
            {
                v |= (uint)1 << i;
            }
        }
        return v;
    }

    [Fact]
    public void ScanForUnsubstitutedCapturedGuids()
    {
        byte[] tail = LoadFixture("captured_pc_tail_bytes.bin");
        // Realistic emit: OUR minted PC GUID (16777216) so the SNA body uses our GUIDs
        // and only the captured tail carries foreign GUIDs.
        const ulong pcObj = 16777216UL;
        const uint srv = 60;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = srv, CharacterName = "StevenSharif" };
        byte[] built = SpawnEmitters.BuildPcSpawn(pcObj, srv, rnd, profile, tail, tail.Length * 8);

        int bitCount = built.Length * 8;
        var foreign = new List<(int off, ulong obj, uint srv, uint rnd, bool inTail)>();
        int tailBitStart = built.Length * 8 - tail.Length * 8;

        for (int off = 0; off + 128 <= bitCount; off++)
        {
            ulong obj = ReadU32Le(built, off) | ((ulong)ReadU32Le(built, off + 32) << 32);
            uint guidSvr = ReadU32Le(built, off + 64);
            uint guidRand = ReadU32Le(built, off + 96);
            if (guidSvr != 60) continue;
            if (obj == 0) continue;
            if ((obj >> 32) != 0) continue;          // captured GUIDs fit in u32
            if (guidRand == 0) continue;                 // captured GUIDs have non-zero rnd
            if (obj >= 16777000UL) continue;         // our minted range — leave alone
            foreign.Add((off, obj, guidSvr, guidRand, off >= tailBitStart));
        }

        var lines = new List<string>();
        lines.Add($"built={built.Length} bytes ({bitCount} bits); tail starts at bit {tailBitStart}");
        lines.Add($"FOREIGN captured GUIDs (srv==60, <16777000, non-zero rnd) = {foreign.Count}");
        foreach (var f in foreign)
            lines.Add($"  off={f.off} (0x{f.off:X}) inTail={f.inTail} obj={f.obj} srv={f.srv} rnd=0x{f.rnd:X8}");

        // The captured 103415xx subobjects ARE substituted by the current code (in the tail).
        // Any OTHER captured GUID (e.g. 14476) is NOT. Report the unhandled ones.
        var unhandled = foreign.Where(f => f.obj < 10341500 || f.obj > 10341600).ToList();
        lines.Add($"UNHANDLED by current substitution (outside [10341500,10341600]) = {unhandled.Count}");
        foreach (var f in unhandled)
            lines.Add($"  >>> off={f.off} obj={f.obj} (inTail={f.inTail})");

        string path = Path.Combine(Path.GetTempPath(), "pcspawn_guidscan.txt");
        File.WriteAllLines(path, lines);
        _output.WriteLine(string.Join("\n", lines));
        _output.WriteLine($"WROTE {path}");
    }
}
