using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// B6 (2026-08-16): the 646-byte pawn spawn FAMILY — ch90/100/101/104/108/110, content
/// 5167 bits, session srv=0x3C rnd=0x6EE87EE4 (the same session as the PC ch3).
///
/// Topology (GUID anchors at IDENTICAL bit positions across all six channels):
///   [0, 892, 1039, 1175, 1381, 2057, 2357, 2953, 3110, 3459]
///   with ObjectIds pawn+{0,2,0,2,6,8,10,12,14,16} — the same 10-GUID structure as the
///   619B family. The +217 bits vs Standard619: residual 136b (vs 127), B3 tail carries an
///   18b per-player region (8b pre-const + 18b param + 50b post), B6 post 289b (vs 82).
///   B7/B8 payloads and the B1/B2/B4-pre/S0-tail constants are byte-identical ACROSS
///   families; B5 payload, B6 pre and B9 payload are family-level constants.
///
/// Gates: BitDiff Passed=true in both frames (export-stripped, v3Start 816; full bunch,
/// 2793+816) — proving the template generalizes across sessions/families.
/// </summary>
public class PawnVariant646Tests
{
    private readonly ITestOutputHelper _output;
    public PawnVariant646Tests(ITestOutputHelper output) => _output = output;

    private static readonly int[] Channels = [90, 100, 101, 104, 108, 110];
    private static readonly int[] Anchors = [0, 892, 1039, 1175, 1381, 2057, 2357, 2953, 3110, 3459];
    private static readonly int[] Deltas = [0, 2, 0, 2, 6, 8, 10, 12, 14, 16];

    private static string OutputDir
    {
        get
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                        return Path.Combine(d.FullName, "Debugging", "output");
            return Path.Combine(Path.GetTempPath(), "pawn-variant");
        }
    }

    private static byte[] Load(int ch) =>
        File.ReadAllBytes(Path.Combine(OutputDir, $"captured_pawn_spawn_reassembled_ch{ch}.bin"));

    private static int Bit(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;

    private static ulong Bits(byte[] d, int pos, int n)
    {
        ulong v = 0;
        for (int i = 0; i < n; i++)
            if (Bit(d, pos + i) != 0) v |= 1UL << i;
        return v;
    }

    [Fact]
    public void Anchors_And_FamilyConstancy_Hold()
    {
        byte[][] data = Channels.Select(Load).ToArray();
        Assert.All(data, d => Assert.Equal(646, d.Length));

        foreach (byte[] d in data)
        {
            for (int i = 0; i < Anchors.Length; i++)
            {
                Assert.Equal(Bits(d, 0, 64) + (ulong)Deltas[i], Bits(d, Anchors[i], 64));
                Assert.Equal(0x6EE87EE4u, (uint)Bits(d, Anchors[i] + 96, 32));
            }
            // session + headers
            Assert.Equal(0x3Cu, (uint)Bits(d, 64, 32));
            Assert.Equal(1, Bit(d, 816));  Assert.Equal(0, Bit(d, 817));  // S0 [1][0]
            Assert.Equal(1, Bit(d, 3587)); // B9 bStablyNamed
        }

        // family-constancy: all class-constant regions bit-identical across the six channels.
        (int, int)[] constRegions =
        [
            (128, 384),        // archetype + level GUIDs
            (384, 393),        // loc prefix
            (485, 680),        // scale+vel
            (882, 890),        // S0 tail
            (1020, 1037),      // B1 tail
            (1167, 1173),      // B2 tail
            (1303, 1311),      // B3 pre
            (1329, 1379),      // B3 post
            (1509, 1887),      // B4 pre
            (2185, 2213),      // B5 st+SIP+payload const prefix
            (2251, 2355),      // B5 payload const suffix (2213..2251 is a per-channel
                               //  window — ch108 differs there; five of six identical)
            (2485, 2511),      // B6 pre const
            (2663, 2951),      // B6 post const (2511..2663 is the per-player window;
                               //  the emitter's ch90-derived split gates 90/100)
            (3081, 3108),      // B7 st+SIP+payload
            (3238, 3457),      // B8 tail
            (3587, 5167),      // B9 st+SIP+payload
        ];
        foreach ((int lo, int hi) in constRegions)
        {
            for (int c = 1; c < data.Length; c++)
            {
                for (int i = lo; i < hi; i++)
                {
                    Assert.True(Bit(data[0], i) == Bit(data[c], i),
                        $"const region [{lo}..{hi}) differs between ch{Channels[0]} and ch{Channels[c]} at {i}");
                }
            }
        }
    }

    /// <summary>Per-player params of a variant channel (test-side source for the gates).</summary>
    public static PawnSpawnTemplate.Profile DecodeProfile(int ch)
    {
        byte[] d = Load(ch);
        string Hex(int lo, int hi)
        {
            var bytes = new byte[(hi - lo + 7) / 8];
            for (int i = 0; i < hi - lo; i++)
                if (Bit(d, lo + i) != 0) bytes[i >> 3] |= (byte)(1 << (i & 7));
            return Convert.ToHexString(bytes);
        }
        long Raw(int lo) => (long)Bits(d, lo, 24) << 40 >> 40; // sign-extend 24-bit
        return new PawnSpawnTemplate.Profile(
            Raw(393), Raw(417), Raw(441),
            Bits(d, 818, 64),
            Convert.FromHexString(Hex(465, 485)),
            Convert.FromHexString(Hex(680, 816)),
            Convert.FromHexString(Hex(1887, 2055)),
            Convert.FromHexString(Hex(2512, 2662)),
            Convert.FromHexString(Hex(1311, 1329)));
    }

    [Theory]
    [InlineData(90)]
    [InlineData(100)]
    public void StrippedFrame_Gate_Passes(int ch)
    {
        byte[] capture = Load(ch);
        var block = PawnSpawnBitDiffTests.EmulatorBlock();
        uint serverId = 60;
        var map = PawnGuidRemap.BuildCh78Map(capture, block, serverId);
        byte[] remapped = PawnGuidRemap.Remap(capture, map);

        int payloadBits;
        byte[] emit = PawnV3BlockGenerator.Build(
            block.Pawn, serverId, SpawnEmitters.RndFor(block.Pawn),
            new SpawnProfile { ServerId = serverId }, block, out payloadBits,
            includeExports: false, captureProfile: DecodeProfile(ch),
            family: PawnSpawnTemplate.Family.Variant646);

        string remappedPath = Path.Combine(OutputDir, $"pawn_gate646_remapped_ch{ch}.bin");
        string emitPath = Path.Combine(OutputDir, $"pawn_gate646_emit_ch{ch}.bin");
        File.WriteAllBytes(remappedPath, remapped);
        File.WriteAllBytes(emitPath, emit);

        var result = BitDiff.Compare(remappedPath, emitPath,
            Path.Combine(OutputDir, $"pawn_gate646_bitdiff_ch{ch}.md"),
            startBit: 0, v3StartBit: 816, maxHandle: 31);

        _output.WriteLine($"ch{ch}: capture={capture.Length}B emit={emit.Length}B payloadBits={payloadBits} " +
                          $"FirstDiffBit={result.FirstDiffBit} TotalDiffBits={result.TotalDiffBits} Passed={result.Passed}");
        Assert.True(result.Passed,
            $"variant stripped gate failed for ch{ch}: FirstDiffBit={result.FirstDiffBit}, " +
            $"TotalDiffBits={result.TotalDiffBits}, report={result.ReportPath}");
    }

    [Theory]
    [InlineData(90)]
    [InlineData(100)]
    public void FullBunch_Gate_Passes(int ch)
    {
        string capturePath = Path.Combine(OutputDir, $"captured_pawn_fullbunch_ch{ch}.bin");
        Assert.True(File.Exists(capturePath), $"full-bunch fixture missing for ch{ch}");
        byte[] capture = File.ReadAllBytes(capturePath);

        var block = PawnSpawnBitDiffTests.EmulatorBlock();
        uint serverId = 60;
        var map = PawnGuidRemap.BuildCh78Map(capture, block, serverId);
        byte[] remapped = PawnGuidRemap.Remap(capture, map);

        int payloadBits;
        byte[] emit = PawnV3BlockGenerator.Build(
            block.Pawn, serverId, SpawnEmitters.RndFor(block.Pawn),
            new SpawnProfile { ServerId = serverId }, block, out payloadBits,
            includeExports: true, captureProfile: DecodeProfile(ch),
            family: PawnSpawnTemplate.Family.Variant646);

        string remappedPath = Path.Combine(OutputDir, $"pawn_gate646_fullbunch_remapped_ch{ch}.bin");
        string emitPath = Path.Combine(OutputDir, $"pawn_gate646_fullbunch_emit_ch{ch}.bin");
        File.WriteAllBytes(remappedPath, remapped);
        File.WriteAllBytes(emitPath, emit);

        var result = BitDiff.Compare(remappedPath, emitPath,
            Path.Combine(OutputDir, $"pawn_gate646_fullbunch_bitdiff_ch{ch}.md"),
            startBit: 0, v3StartBit: 2793 + 816, maxHandle: 31);

        _output.WriteLine($"ch{ch}: capture={capture.Length}B emit={emit.Length}B payloadBits={payloadBits} " +
                          $"FirstDiffBit={result.FirstDiffBit} TotalDiffBits={result.TotalDiffBits} Passed={result.Passed}");
        Assert.True(result.Passed,
            $"variant full-bunch gate failed for ch{ch}: FirstDiffBit={result.FirstDiffBit}, " +
            $"TotalDiffBits={result.TotalDiffBits}, report={result.ReportPath}");
    }
}
