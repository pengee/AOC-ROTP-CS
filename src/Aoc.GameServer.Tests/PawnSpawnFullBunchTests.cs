using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// A2+A3 (2026-08-16): re-extract the pawn ActorOpen channels with the export section
/// PRESERVED (PartialReassembler preserveExports mode) and decode the real export entries
/// with the resolved grammar (NetGUID_Exports_Wire_Format.md: gate(1)+count(int32),
/// per-entry GUID(128)+flags(8)+optional recursive outer+path FString+checksum,
/// null-GUID entry end).
///
/// Output: Debugging/output/captured_pawn_fullbunch_chNN.bin (layout [exports][SNA][blocks])
/// + pawn_fullbunch_exports.md — the pawn export-entry table the emitter must reproduce.
/// </summary>
public class PawnSpawnFullBunchTests
{
    private readonly ITestOutputHelper _output;
    public PawnSpawnFullBunchTests(ITestOutputHelper output) => _output = output;

    private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97UL;
    private static readonly int[] Channels = [78, 94, 111, 90, 100, 101, 104, 108, 110];

    private static string OutputDir
    {
        get
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                        return Path.Combine(d.FullName, "Debugging", "output");
            return Path.Combine(Path.GetTempPath(), "pawn-fullbunch");
        }
    }

    public sealed record ExportEntryDec(
        int Depth, ulong ObjectId, uint ServerId, uint Randomizer, byte Flags,
        string? Path, uint? Checksum, bool NullTerminator);

    /// <summary>
    /// Re-extract pawn channels with exports preserved; verify the pawn's export section
    /// parse closes exactly (bit-length sanity) and the export-stripped suffix equals the
    /// committed export-stripped fixture (bit-for-bit) — the strongest possible check that
    /// the full-bunch fixture = old fixture + exact export prefix.
    /// </summary>
    [Fact]
    public void ExtractAndDecode()
    {
        string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        var replay = ReplayData.TryLoad(fx);
        Assert.NotNull(replay);

        var full = new Dictionary<int, (byte[] Content, int Bits, int ExportBits, int ChSeq)>();
        var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: false, preserveExports: true);
        void OnRegion(CompletedRegion region)
        {
            if (full.ContainsKey(region.Channel)) return;
            if (region.ContentBits < 384 + region.ExportBits) return;
            // pawn filter: archetype GUID at ExportBits+128..ExportBits+256
            int archStart = region.ExportBits + 128;
            if (archStart + 64 > region.ContentBits) return;
            ulong arch = ReadBits(region.Content, archStart, 64);
            if (arch != PawnArchetype) return;
            full[region.Channel] = (region.Content, region.ContentBits, region.ExportBits, region.ChSeq);
        }

        foreach (var rpkt in replay!.Packets)
        {
            if (rpkt.BunchBits == 0) continue;
            foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                reasm.Feed(chunk, rpkt.Raw);
        }
        reasm.AbandonAll();

        var sb = new StringBuilder();
        sb.AppendLine("# Pawn full-bunch extraction (2026-08-16) — [exports][SNA][blocks]");
        sb.AppendLine();
        int exportEntriesCh78 = 0;

        foreach (int ch in Channels)
        {
            Assert.True(full.TryGetValue(ch, out var region), $"channel {ch} not re-extracted");
            // The export-stripped suffix must equal the committed fixture bit-for-bit.
            string strippedPath = Path.Combine(OutputDir, $"captured_pawn_spawn_reassembled_ch{ch}.bin");
            Assert.True(File.Exists(strippedPath), $"missing stripped fixture: {strippedPath}");
            byte[] stripped = File.ReadAllBytes(strippedPath);

            Assert.True(region.ExportBits > 0, $"ch{ch}: no export section found");
            int contentOnly = region.Bits - region.ExportBits;
            // The committed stripped fixture is the byte-padded content region.
            Assert.Equal((contentOnly + 7) / 8, stripped.Length);
            for (int i = 0; i < contentOnly; i++)
            {
                int a = (region.Content[(region.ExportBits + i) >> 3] >> ((region.ExportBits + i) & 7)) & 1;
                int b = (stripped[i >> 3] >> (i & 7)) & 1;
                Assert.True(a == b, $"ch{ch}: stripped-suffix mismatch at content bit {i}");
            }

            // Decode the export section entries.
            var entries = DecodeExportSection(region.Content, region.ExportBits);
            if (ch == 78) exportEntriesCh78 = entries.Count;

            sb.AppendLine($"## ch{ch}: total={region.Bits}b export={region.ExportBits}b content={contentOnly}b entries={entries.Count}");
            foreach (var e in entries)
                sb.AppendLine($"  d{e.Depth} obj=0x{e.ObjectId:X16} srv=0x{e.ServerId:X} rnd=0x{e.Randomizer:X} " +
                              $"flags=0x{(int)e.Flags:X2} path='{e.Path ?? ""}' checksum={(e.Checksum is null ? "-" : $"0x{e.Checksum:X8}")}");
            sb.AppendLine();

            string outPath = Path.Combine(OutputDir, $"captured_pawn_fullbunch_ch{ch}.bin");
            File.WriteAllBytes(outPath, region.Content);
        }

        Assert.True(exportEntriesCh78 > 0, "ch78 export entries not decoded");
        sb.Insert(0, $"ch78 export entry count: {exportEntriesCh78}\n\n");
        string md = Path.Combine(OutputDir, "pawn_fullbunch_exports.md");
        File.WriteAllText(md, sb.ToString());
        _output.WriteLine($"wrote {md} ({exportEntriesCh78} ch78 entries)");
    }

    /// <summary>
    /// A5: the FULL-BUNCH gate — emit (includeExports:true, real derived export entries) vs
    /// the export-preserving capture with value-based GUID remap. Certifies the entire
    /// pawn ActorOpen payload region: [export section][SNA][V3 blocks] end to end.
    /// </summary>
    [Theory]
    [InlineData(78)]
    [InlineData(94)]
    [InlineData(111)]
    public void FullBunch_RemappedVsEmit_Passes(int ch)
    {
        string capturePath = Path.Combine(OutputDir, $"captured_pawn_fullbunch_ch{ch}.bin");
        Assert.True(File.Exists(capturePath), $"full-bunch fixture missing: {capturePath} (run ExtractAndDecode first)");
        byte[] capture = File.ReadAllBytes(capturePath);

        var block = PawnSpawnBitDiffTests.EmulatorBlock();
        uint serverId = 60;
        var map = PawnGuidRemap.BuildCh78Map(capture, block, serverId);
        byte[] remapped = PawnGuidRemap.Remap(capture, map);

        var profile = new SpawnProfile { ServerId = serverId };
        var captureProfile = ch == 78
            ? PawnSpawnTemplate.Profile.Ch78
            : PawnSpawnTopologyTests.DecodeProfile(ch);
        int payloadBits;
        byte[] emit = PawnV3BlockGenerator.Build(
            block.Pawn, serverId, SpawnEmitters.RndFor(block.Pawn),
            profile, block, out payloadBits,
            includeExports: true, captureProfile: captureProfile);

        string remappedPath = Path.Combine(OutputDir, $"pawn_gate_fullbunch_remapped_ch{ch}.bin");
        string emitPath = Path.Combine(OutputDir, $"pawn_gate_fullbunch_emit_ch{ch}.bin");
        File.WriteAllBytes(remappedPath, remapped);
        File.WriteAllBytes(emitPath, emit);

        // export section = 2793b, V3 blocks start at 2793+807 = 3600 in the full-bunch frame.
        var result = BitDiff.Compare(remappedPath, emitPath,
            Path.Combine(OutputDir, $"pawn_gate_fullbunch_bitdiff_ch{ch}.md"),
            startBit: 0, v3StartBit: 2793 + 807, maxHandle: 31);

        _output.WriteLine($"ch{ch}: capture={capture.Length}B emit={emit.Length}B payloadBits={payloadBits} " +
                          $"FirstDiffBit={result.FirstDiffBit} TotalDiffBits={result.TotalDiffBits} Passed={result.Passed}");
        Assert.True(result.Passed,
            $"full-bunch gate failed for ch{ch}: FirstDiffBit={result.FirstDiffBit}, " +
            $"TotalDiffBits={result.TotalDiffBits}, report={result.ReportPath}");
    }

    /// <summary>Decode one export section with the resolved grammar, capturing full entries.</summary>
    private static List<ExportEntryDec> DecodeExportSection(byte[] content, int exportBits)
    {
        var r = new Ue5BitReader(content, content.Length * 8);
        var list = new List<ExportEntryDec>();
        Assert.Equal(0, r.ReadBit());          // gate bit (bHasRepLayoutExport=0 path)
        uint count = r.ReadUInt32();
        Assert.InRange(count, 1u, 1000u);

        for (int i = 0; i < count; i++)
        {
            ReadEntry(ref r, 0, list);
        }
        // Authoritative shape (closure-verified 2026-08-16): 6 leaf entries, each leaf
        // flags=0x07 (hasPath|noLoad|hasChecksum) with a recursive outer (the pawn GUID,
        // flags=0x06, no path) + component-name FString + checksum.
        Assert.Equal(6, list.Count(e => e.Depth == 0 && e.Flags == 0x07));
        Assert.Equal(6, list.Count(e => e.Depth == 1 && e.Flags == 0x06));
        // Parser must consume exactly the recorded export length (the A1 verification).
        Assert.Equal(exportBits, r.Position);
        return list;
    }

    private static void ReadEntry(ref Ue5BitReader r, int depth, List<ExportEntryDec> list)
    {
        if (depth > 16) throw new InvalidOperationException("outer chain too deep");
        ulong low = r.ReadUInt64();
        ulong high = r.ReadUInt64();
        if (low == 0 && high == 0)
        {
            list.Add(new ExportEntryDec(depth, 0, 0, 0, 0, null, null, true));
            return;
        }
        byte flags = r.ReadUInt8();
        string? path = null;
        uint? checksum = null;
        if ((flags & 1) != 0)
        {
            ReadEntry(ref r, depth + 1, list);  // recursive outer entry first
            path = ReadFStringTest(ref r);
            if ((flags & 4) != 0) checksum = r.ReadUInt32();
        }
        list.Add(new ExportEntryDec(depth, low, (uint)high, (uint)(high >> 32), flags, path, checksum, false));
    }

    private static string ReadFStringTest(ref Ue5BitReader r)
    {
        int len = unchecked((int)r.ReadUInt32());
        if (len == 0) return "";
        Assert.True(len > 0 && len < 0x100000, $"bad FString len {len}");
        var sb = new StringBuilder(len - 1);
        for (int i = 0; i < len; i++)
        {
            byte b = r.ReadUInt8();
            if (i < len - 1) sb.Append((char)b);
        }
        return sb.ToString();
    }

    private static ulong ReadBits(byte[] d, int pos, int n)
    {
        ulong v = 0;
        for (int i = 0; i < n; i++)
            if ((d[(pos + i) >> 3] >> ((pos + i) & 7) & 1) != 0) v |= 1UL << i;
        return v;
    }
}
