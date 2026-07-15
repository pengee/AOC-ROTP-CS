// Step 1 (localization) — structural diff of our generated PC spawn payload against the
// captured reference fixture `captured_pc_spawn_reassembled.bin` (real-capture reassembly,
// payload-only, 6-byte bunch header stripped). Goal: locate the structural divergence that
// makes our emitter write ~30 MORE payload bytes than the real server.

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class SpawnWireStructDiffTests
{
    private readonly ITestOutputHelper _output;
    public SpawnWireStructDiffTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    private static byte[] BuildPc(bool capturedInputs, byte[] tail, int tailBits)
    {
        ulong pcObj = capturedInputs ? 10341530UL : 16777216UL;
        uint srv = 60;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = srv, CharacterName = "StevenSharif" };
        return SpawnEmitters.BuildPcSpawn(pcObj, srv, rnd, profile, tail, tailBits);
    }

    [Fact]
    public void PcSpawn_StructDiff()
    {
        byte[] tail = LoadFixture("captured_pc_tail_bytes.bin");
        byte[] built = BuildPc(capturedInputs: true, tail, tail.Length * 8);
        byte[] fixture = LoadFixture("captured_pc_spawn_reassembled.bin");

        byte[] builtPayload = built.Skip(6).ToArray();   // strip 6-byte bunch header
        byte[] fixturePayload = fixture;                  // fixture is payload-only

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"built full={built.Length}  built payload={builtPayload.Length}  fixture={fixturePayload.Length}");
        sb.AppendLine($"PAYLOAD DELTA (ours - fixture) = {builtPayload.Length - fixturePayload.Length} bytes");

        // byte diff up to min length
        int minLen = Math.Min(builtPayload.Length, fixturePayload.Length);
        int firstDiff = -1;
        for (int i = 0; i < minLen; i++)
            if (builtPayload[i] != fixturePayload[i]) { firstDiff = i; break; }
        sb.AppendLine($"first differing payload byte (within min length) = {firstDiff} (0x{firstDiff:X})");

        // hex dump both payloads in 16-byte rows, with a marker at firstDiff
        int rows = (Math.Max(builtPayload.Length, fixturePayload.Length) + 15) / 16;
        for (int r = 0; r < rows; r++)
        {
            int off = r * 16;
            string B = off < builtPayload.Length ? string.Concat(builtPayload.Skip(off).Take(16).Select(b => $"{b:X2} ")) : "";
            string F = off < fixturePayload.Length ? string.Concat(fixturePayload.Skip(off).Take(16).Select(b => $"{b:X2} ")) : "";
            string mark = (firstDiff >= off && firstDiff < off + 16) ? "  <-- first diff" : "";
            sb.AppendLine($"{off,4:X}: B[{B,-48}] F[{F,-48}]{mark}");
        }

        // structural decode of both payloads
        sb.AppendLine();
        sb.AppendLine("=== DECODE built payload ===");
        sb.AppendLine(DecodePayload(builtPayload));
        sb.AppendLine("=== DECODE fixture payload ===");
        sb.AppendLine(DecodePayload(fixturePayload));

        string path = Path.Combine(Path.GetTempPath(), "pcspawn_structdiff.txt");
        File.WriteAllText(path, sb.ToString());
        _output.WriteLine(sb.ToString());
        _output.WriteLine($"WROTE {path}");
    }

    private static string DecodePayload(byte[] payload)
    {
        var sb = new System.Text.StringBuilder();
        var reader = new Ue5BitReader(payload, payload.Length * 8);
        var hdr = PacketParser.ParseBunchHeader(ref reader, payload.Length * 8);
        if (hdr == null) { sb.AppendLine("(header parse failed — fixture may include header?)"); return sb.ToString(); }
        sb.AppendLine($"header: control={hdr.IsControl} open={hdr.IsOpen} reliable={hdr.IsReliable} ch={hdr.Channel} pme={hdr.HasPackageMapExports} mbg={hdr.HasMustMapGuids} partial={hdr.IsPartial} bdb={hdr.BunchDataBits} dataStart={hdr.DataStartBit} headerBits={hdr.HeaderBits}");
        reader.Position = hdr.DataStartBit;

        if (hdr.HasPackageMapExports)
        {
            int bRep = reader.ReadBit();
            uint num = reader.ReadUInt32();
            sb.AppendLine($"exportSection: bHasRepLayoutExport={bRep} numGUIDs={num}");
            for (int i = 0; i < (int)num; i++)
                sb.AppendLine($"  entry[{i}]: " + DecodeEntry(ref reader, 1));
        }
        else
        {
            sb.AppendLine("exportSection: NONE (pme=0)");
        }

        var actor = IntrepidNetGuid.Read(ref reader);
        var arch = IntrepidNetGuid.Read(ref reader);
        var lvl = IntrepidNetGuid.Read(ref reader);
        sb.AppendLine($"SNA actor obj={actor.ObjectId} srv={actor.ServerId} rnd={actor.Randomizer}");
        sb.AppendLine($"SNA arch  obj={arch.ObjectId} srv={arch.ServerId} rnd={arch.Randomizer}");
        sb.AppendLine($"SNA lvl   obj={lvl.ObjectId} srv={lvl.ServerId} rnd={lvl.Randomizer}");
        int hasLoc = reader.ReadBit();
        sb.AppendLine($"SNA hasLoc={hasLoc}");
        if (hasLoc == 1)
        {
            int quant = reader.ReadBit();
            sb.AppendLine($"SNA quantize={quant}");
        }
        sb.AppendLine($"bits consumed after SNA-loc = {reader.Position} (payload bits = {payload.Length * 8})");
        return sb.ToString();
    }

    private static string DecodeEntry(ref Ue5BitReader reader, int depth)
    {
        var g = IntrepidNetGuid.Read(ref reader);
        if (g.ObjectId == 0) return $"{new string(' ', depth * 2)}null(0)";
        int flags = reader.ReadUInt8();
        bool hasPath = (flags & 1) != 0, noLoad = (flags & 2) != 0, chk = (flags & 4) != 0;
        string s = $"{new string(' ', depth * 2)}obj={g.ObjectId} srv={g.ServerId} rnd={g.Randomizer} flags=0x{flags:X2}(path={hasPath},noLoad={noLoad},chk={chk})";
        if (hasPath)
        {
            string outer = DecodeEntry(ref reader, depth + 1);
            string? p = reader.ReadFString();
            string c = chk ? $" chk=0x{reader.ReadUInt32():X8}" : "";
            s += $"\n{new string(' ', depth * 2)}  outer: {outer}\n{new string(' ', depth * 2)}  path={p}{c}";
        }
        return s;
    }
}
