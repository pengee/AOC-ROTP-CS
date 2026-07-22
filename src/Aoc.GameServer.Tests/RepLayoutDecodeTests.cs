using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class RepLayoutDecodeTests
{
    private readonly ITestOutputHelper _output;
    public RepLayoutDecodeTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    [Fact]
    public void DumpRepLayoutHandles()
    {
        byte[] payload = LoadFixture("captured_pc_spawn_reassembled.bin");
        var log = new List<string>();
        log.Add($"=== PC Spawn Payload: {payload.Length} bytes ({payload.Length * 8} bits) ===");

        var reader = new Ue5BitReader(payload, payload.Length * 8);
        SkipToSna(payload, ref reader, log);
        SkipSna(ref reader, log);
        reader.ReadBit(); reader.ReadBit(); reader.ReadBit(); // flags
        int v3Start = reader.Position;
        log.Add($"V3 content starts at bit {v3Start}");
        log.Add("");

        int blockIdx = 0;
        while (reader.RemainingBits > 16 && !reader.Overflowed && blockIdx < 20)
        {
            int blockBit = reader.Position;
            int bhr = reader.ReadBit();
            int bica = reader.ReadBit();
            log.Add($"block[{blockIdx}] @ bit {blockBit} (rel {blockBit - v3Start}): bhr={bhr} bica={bica}");

            if (bhr == 1 && bica == 1) // RepLayout actor-root
            {
                ulong? numBits = reader.ReadSip();
                log.Add($"  SIP(numPayloadBits)={numBits}");
                if (numBits == null || numBits == 0) { log.Add("  -> END MARKER"); break; }
                DecodeRepLayoutPayload(ref reader, log, (int)numBits);
            }
            else if (bhr == 0 && bica == 1) // dynamic actor-root or end marker
            {
                ulong? numBits = reader.ReadSip();
                log.Add($"  SIP(numPayloadBits)={numBits}");
                if (numBits == null || numBits == 0) { log.Add("  -> END MARKER"); break; }
                // Dump raw hex, no property handle decoding
                DumpHex(ref reader, log, (int)numBits);
            }
            else if (bhr == 0 && bica == 0) // dynamic sub-object
            {
                ulong? subGuid = reader.ReadSip();
                int stable = reader.ReadBit();
                int dyn = reader.ReadBit();
                log.Add($"  dynamic: subGuid={subGuid} stable={stable} dyn={dyn}");
                if (dyn == 1) { ulong? cid = reader.ReadSip(); log.Add($"    classObjId={cid}"); }
                int hp = reader.ReadBit();
                if (hp == 1)
                {
                    ulong? nb = reader.ReadSip();
                    log.Add($"    payloadBits={nb}");
                    if (nb > 0) reader.ReadBits((int)nb);
                }
            }
            else if (bhr == 1 && bica == 0) // stably-named sub-object
            {
                ulong? subGuid = reader.ReadSip();
                int stable = reader.ReadBit();
                log.Add($"  stably-named: subGuid={subGuid} stable={stable}");
            }

            blockIdx++;
        }

        string text = string.Join("\n", log);
        _output.WriteLine(text);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "replayout_handles_dump.txt"), text);
    }

    private static void DecodeRepLayoutPayload(ref Ue5BitReader reader, List<string> log, int numBits)
    {
        int start = reader.Position;
        int end = start + numBits;
        int propIdx = 0;
        log.Add($"    RepLayout payload: {numBits} bits at bit {start}");

        while (reader.Position < end && !reader.Overflowed)
        {
            int posBefore = reader.Position;
            ulong? handle = reader.ReadSip();
            if (handle == null || handle == 0)
            {
                log.Add($"    terminator: handle=0 SIP at bit {posBefore} ({reader.Position - posBefore}b)");
                break;
            }

            // Record a slice of the value as raw hex
            int valStart = reader.Position;
            int remaining = end - valStart;

            // Probe for next SIP handle at common value sizes.
            // This is heuristic — we try fixed sizes and see which one aligns to a valid next handle.
            int foundSize = -1;
            foreach (int tryBits in new[] { 1, 8, 16, 32, 64, 128, 192, 256 })
            {
                if (valStart + tryBits > end) break;
                int saved = reader.Position;
                reader.Position = valStart + tryBits;
                ulong? next = reader.ReadSip();
                bool validNext = next != null && (next > 0 || valStart + tryBits + 8 <= end);
                reader.Position = saved;
                if (validNext) { foundSize = tryBits; break; }
            }

            // Dump the first few bytes
            int dumpBytes = Math.Min((Math.Min(remaining, foundSize > 0 ? foundSize : remaining) + 7) / 8, 8);
            var hex = new List<string>();
            for (int i = 0; i < dumpBytes && valStart + i * 8 < end; i++)
            {
                int saved = reader.Position;
                reader.Position = valStart + i * 8;
                hex.Add($"{reader.ReadUInt8():X2}");
                reader.Position = saved;
            }

            string sizeInfo = foundSize > 0 ? $"probedSize={foundSize}b" : "lastProp";
            log.Add($"    prop[{propIdx}] handle={handle} valStart={valStart} remaining={remaining}b " +
                    $"hex=[{string.Join(" ", hex)}] ({sizeInfo})");

            if (foundSize > 0) reader.Position = valStart + foundSize;
            else { reader.Position = end; break; }
            propIdx++;
        }

        int consumed = reader.Position - start;
        if (consumed != numBits)
            log.Add($"    ** mismatch: consumed {consumed}b of {numBits}b **");
    }

    private static void DumpHex(ref Ue5BitReader reader, List<string> log, int numBits)
    {
        int start = reader.Position;
        int bytes = (numBits + 7) / 8;
        var hex = new List<string>();
        for (int i = 0; i < Math.Min(bytes, 16); i++)
        {
            int saved = reader.Position;
            reader.Position = start + i * 8;
            hex.Add($"{reader.ReadUInt8():X2}");
            reader.Position = saved;
        }
        log.Add($"    hex ({Math.Min(bytes, 16)}/{bytes}B): {string.Join(" ", hex)}");
        reader.Position = start + numBits;
    }

    private static void SkipToSna(byte[] payload, ref Ue5BitReader reader, List<string> log)
    {
        int bHasRepLayoutExport = reader.ReadBit();
        uint numGuids = reader.ReadUInt32();
        log.Add($"Export: bHasRepLayoutExport={bHasRepLayoutExport} numGUIDs={numGuids}");
        for (int i = 0; i < numGuids; i++) SkipExport(ref reader);
    }

    private static void SkipSna(ref Ue5BitReader reader, List<string> log)
    {
        var a = IntrepidNetGuid.Read(ref reader);
        var b = IntrepidNetGuid.Read(ref reader);
        var c = IntrepidNetGuid.Read(ref reader);
        log.Add($"SNA: actor=({a.ObjectId},{a.ServerId}) arch=({b.ObjectId},{b.ServerId}) level=({c.ObjectId},{c.ServerId})");
        int hasLoc = reader.ReadBit();
        if (hasLoc == 1)
        {
            int quant = reader.ReadBit();
            if (quant == 1)
            {
                uint bits = reader.ReadSerializeInt(25);
                reader.ReadBits((int)bits); reader.ReadBits((int)bits); reader.ReadBits((int)bits);
            }
        }
    }

    private static void SkipExport(ref Ue5BitReader reader)
    {
        var g = IntrepidNetGuid.Read(ref reader);
        if (g.ObjectId == 0) return;
        int flags = reader.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipExport(ref reader);
            reader.ReadFString();
            if ((flags & 4) != 0) reader.ReadUInt32();
        }
    }
}
