// Decode the REAL captured PC actor-open payload (captured_pc_spawn_reassembled.bin, which is
// byte-identical to captured_pc_actoropen_full.bin) directly (no bunch header — the fixture is
// payload-only). This reveals whether the real server uses bare references + a PackageMap export
// section (what our emitter does) or inline NetGUID exports inside SerializeNewActor (the "larger
// form" the C++ comment claims the real pkt#22 uses). That determines the fix direction.

using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class SpawnWireRealCaptureDecodeTests
{
    private readonly ITestOutputHelper _output;
    public SpawnWireRealCaptureDecodeTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    [Fact]
    public void DecodeRealCapturePayload()
    {
        byte[] payload = LoadFixture("captured_pc_spawn_reassembled.bin");
        var sb = new System.Text.StringBuilder();
        DecodeDirect(payload, sb);
        string txt = sb.ToString();
        _output.WriteLine(txt);
        File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "realcapture_decode.txt"), txt);
    }

    private static void DecodeDirect(byte[] payload, System.Text.StringBuilder sb)
    {
        sb.AppendLine($"payload bytes = {payload.Length} ({payload.Length * 8} bits)");
        var reader = new Ue5BitReader(payload, payload.Length * 8);
        int start = reader.Position;

        int bRep = reader.ReadBit();
        uint num = reader.ReadUInt32();
        sb.AppendLine($"[export section] bHasRepLayoutExport={bRep} numGUIDs={num}");
        for (int i = 0; i < (int)num; i++)
            sb.AppendLine($"  entry[{i}]: " + DecodeEntry(ref reader, 1));

        sb.AppendLine($"bit after export section = {reader.Position}");

        var actor = IntrepidNetGuid.Read(ref reader);
        var arch = IntrepidNetGuid.Read(ref reader);
        var lvl = IntrepidNetGuid.Read(ref reader);
        sb.AppendLine($"[SNA] actor obj={actor.ObjectId} srv={actor.ServerId} rnd={actor.Randomizer}");
        sb.AppendLine($"[SNA] arch  obj={arch.ObjectId} srv={arch.ServerId} rnd={arch.Randomizer}");
        sb.AppendLine($"[SNA] lvl   obj={lvl.ObjectId} srv={lvl.ServerId} rnd={lvl.Randomizer}");

        // After the 3 GUIDs, in BARE-REFERENCE mode we expect hasLoc(1) + quantize(1) + packed vec.
        // In INLINE-EXPORT mode, instead of a bare arch/lvl we'd see a flag bit + path. Check what
        // follows: read the next bits and report.
        int afterGuids = reader.Position;
        sb.AppendLine($"bit after 3 SNA GUIDs = {afterGuids} ({(double)afterGuids / 8.0:F2} bytes)");

        // Peek: is there an inline export flag (a '1' bit) right after each GUID?
        // Re-decode fresh to show the bits immediately following the actor GUID.
        var r2 = new Ue5BitReader(payload, payload.Length * 8);
        r2.Position = start;
        r2.ReadBit(); r2.ReadUInt32(); // skip export header
        for (int i = 0; i < (int)num; i++) SkipEntry(ref r2);
        // now at SNA actor GUID
        IntrepidNetGuid.Read(ref r2); // actor
        // next bit after actor GUID:
        int b0 = r2.ReadBit();
        sb.AppendLine($"bit immediately after ACTOR guid = {b0} (0=likely bare ref / 1=inline export flag)");
        IntrepidNetGuid.Read(ref r2); // arch
        int b1 = r2.ReadBit();
        sb.AppendLine($"bit immediately after ARCH guid = {b1} (0=likely bare ref / 1=inline export flag)");
        IntrepidNetGuid.Read(ref r2); // lvl
        int b2 = r2.ReadBit();
        sb.AppendLine($"bit immediately after LEVEL guid = {b2} (0=likely bare ref / 1=inline export flag)");

        // Continue decoding SNA as bare reference to show location/rotation/etc.
        reader.Position = afterGuids;
        int hasLoc = reader.ReadBit();
        sb.AppendLine($"SNA hasLoc={hasLoc}");
        if (hasLoc == 1)
        {
            int quant = reader.ReadBit();
            sb.AppendLine($"SNA quantize={quant}");
            if (quant == 1)
            {
                // packed vector: bits(5) + 3 components
                int bits = (int)reader.ReadSerializeInt(25);
                sb.AppendLine($"SNA packedVec bits={bits}");
                for (int c = 0; c < 3; c++)
                {
                    long v = 0;
                    for (int k = 0; k < bits; k++) v |= (long)reader.ReadBit() << k;
                    sb.AppendLine($"  comp[{c}] = {v}");
                }
            }
        }
        sb.AppendLine($"bit after SNA location = {reader.Position} ({(double)reader.Position / 8.0:F2} bytes) — remaining {(payload.Length * 8 - reader.Position)} bits are the RepLayout tail.");
    }

    private static void SkipEntry(ref Ue5BitReader reader)
    {
        var g = IntrepidNetGuid.Read(ref reader);
        if (g.ObjectId == 0) return;
        int flags = reader.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipEntry(ref reader); // outer
            reader.ReadFString();
            if ((flags & 4) != 0) reader.ReadUInt32();
        }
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
