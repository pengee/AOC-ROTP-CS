using Aoc.GameServer.Wire;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using System.IO;

// Paths: [capture.bin] [emit.bin] [bitdiff.md]. Defaults are repo-relative and
// resolved against the checkout root (walked up from the CWD for AOC-ROTP-CS.sln).
var capturePath = Resolve(args.Length > 0 ? args[0] : null,
    "src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin");
var emitPath = Resolve(args.Length > 1 ? args[1] : null,
    "Debugging/output/pc_emit_firstprinciples.bin");
var outputPath = Resolve(args.Length > 2 ? args[2] : null,
    "Debugging/output/bitdiff_pc_emit_vs_capture.md");

Directory.CreateDirectory(Path.GetDirectoryName(emitPath)!);
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

ulong pcObjId = 10341528;
uint pcServerId = 60;
uint pcRandomizer = 1860730596;

var profile = new SpawnProfile
{
    PcChannel = 3,
    PcChSequence = 954,
    ServerId = 60,
    SpawnX = -77766.45,
    SpawnY = 61657.87,
    SpawnZ = 1595.20,
    LocationMaxBits = 21,
    CharacterName = "Test"
};

var block = new PlayerNetGuidBlock
{
    PlayerController = pcObjId,
    PlayerState = pcObjId + 1,
    Pawn = pcObjId + 2
};

byte[] payload = PcV3BlockGenerator.Build(pcObjId, pcServerId, pcRandomizer, profile, block, out int bits);
File.WriteAllBytes(emitPath, payload);
Console.WriteLine($"Emitted {payload.Length} bytes, {bits} bits to {emitPath}");

BitDiff.Compare(capturePath, emitPath, outputPath);
Console.WriteLine($"BitDiff report written to {outputPath}");

var report = File.ReadAllText(outputPath);
Console.WriteLine(report.Contains("First diff bit: -1") ? "ZERO DIVERGENCE" : "DIVERGENCE PRESENT");

static string Resolve(string? arg, string defaultValue)
{
    var p = string.IsNullOrWhiteSpace(arg) ? defaultValue : arg;
    return Path.IsPathRooted(p) ? p : Path.GetFullPath(Path.Combine(FindRepoRoot(), p));
}

static string FindRepoRoot()
{
    var dir = new DirectoryInfo(Environment.CurrentDirectory);
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")))
            return dir.FullName;
        dir = dir.Parent;
    }
    return Environment.CurrentDirectory;
}
