// Temporary decoder: parses captured_pc_spawn_reassembled.bin (raw PC actor-open
// bunch payload) and dumps its structure so we can derive PcSchema / BuildPcSpawn
// and generate it from schema instead of replaying the capture.
// Output goes to a temp file; the test itself just asserts it ran.

using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;

namespace Aoc.GameServer.Tests;

public class PcCaptureDecodeTests
{
    [Fact]
    public void Decode_Captured_Pc_Open()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] payload = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));

        StringBuilder log = new StringBuilder();
        log.AppendLine($"=== captured_pc_spawn_reassembled.bin ({payload.Length}B) ===");

        // The fixture omits a 6-byte leading header per AGENTS.md; verify the first
        // byte looks like a bHasRepLayoutExport(0) bit then a 32-bit NumGUIDs.
        {
            Ue5BitReader probe = new Ue5BitReader(payload);
            int b0 = (int)probe.ReadBits(8);
            log.AppendLine($"first byte = 0x{b0:X2} (bit0 = bHasRepLayoutExport = {b0 & 1})");
        }

        Ue5BitReader reader = new Ue5BitReader(payload, payload.Length * 8);

        // ---- Export section ----
        int bHasRepLayout = (int)reader.ReadBits(1);
        uint numGuids = reader.ReadUInt32();
        log.AppendLine($"bHasRepLayoutExport = {bHasRepLayout}, NumGUIDs(top-level) = {numGuids}");
        for (int i = 0; i < numGuids; i++)
        {
            log.AppendLine($"-- top-level export {i} --");
            DecodeExport(ref reader, log, 1);
        }

        // ---- SerializeNewActor ----
        log.AppendLine("== SerializeNewActor ==");
        FIntrepidNetworkGUID actor = IntrepidNetGuid.Read(ref reader);
        FIntrepidNetworkGUID archetype = IntrepidNetGuid.Read(ref reader);
        FIntrepidNetworkGUID level = IntrepidNetGuid.Read(ref reader);
        log.AppendLine($"actor      = {GuidStr(actor)}");
        log.AppendLine($"archetype  = {GuidStr(archetype)}");
        log.AppendLine($"level      = {GuidStr(level)}");

        bool hasLoc = reader.ReadBit() == 1;
        log.AppendLine($"hasLoc = {hasLoc}");
        if (hasLoc)
        {
            bool quantize = reader.ReadBit() == 1;
            log.AppendLine($"quantize = {quantize}");
            if (quantize)
            {
                (int x, int y, int z) = ReadPackedVector(ref reader, 24);
                log.AppendLine($"location(quantized) = ({x}, {y}, {z})");
            }
            else
            {
                double x = ReadDouble(ref reader); double y = ReadDouble(ref reader); double z = ReadDouble(ref reader);
                log.AppendLine($"location(double) = ({x}, {y}, {z})");
            }
        }
        bool hasRot = reader.ReadBit() == 1;
        log.AppendLine($"hasRot = {hasRot}");
        if (hasRot)
        {
            (short p, short yaw, short r) = ReadCompressedShort3(ref reader);
            log.AppendLine($"rotation = (pitch {p}, yaw {yaw}, roll {r})");
        }
        bool hasScale = reader.ReadBit() == 1;
        log.AppendLine($"hasScale = {hasScale}");
        if (hasScale) { ReadPackedVector(ref reader, 24); }
        bool hasVel = reader.ReadBit() == 1;
        log.AppendLine($"hasVelocity = {hasVel}");
        if (hasVel) { ReadPackedVector(ref reader, 20); }

        // ---- Property stream / content blocks (best-effort) ----
        log.AppendLine($"== remaining bits after SerializeNewActor = {reader.RemainingBits} (pos {reader.Position}) ==");
        int propIdx = 0;
        while (reader.RemainingBits > 32 && !reader.Overflowed)
        {
            int before = reader.Position;
            uint handle = reader.ReadUInt32();
            // Try to decode the value using PcSchema handle->type if known.
            string valDesc = TryDecodeValue(ref reader, handle, out int bitsUsed);
            log.AppendLine($"  prop[{propIdx}] handle={handle} value={valDesc} (consumed {reader.Position - before} bits)");
            if (reader.Position == before + 32) // only the handle, no value consumed -> stop
            {
                log.AppendLine("  (no value bytes after handle; stopping property scan)");
                break;
            }
            propIdx++;
            if (propIdx > 40) { log.AppendLine("  (prop scan limit hit)"); break; }
        }

        log.AppendLine($"== tail bits after property scan: remaining {reader.RemainingBits} ==");
        // Dump raw tail hex
        int tailBytes = (reader.RemainingBits + 7) / 8;
        if (tailBytes > 0)
        {
            int startByte = reader.Position / 8;
            StringBuilder hex = new StringBuilder();
            for (int i = 0; i < Math.Min(tailBytes, 64); i++)
            {
                if (startByte + i < payload.Length)
                    hex.Append($"{payload[startByte + i]:X2} ");
            }
            log.AppendLine($"tail hex (first {Math.Min(tailBytes, 64)}B from byte {startByte}): {hex}");
        }

        string outPath = Path.Combine(Path.GetTempPath(), "pc_capture_decode.txt");
        File.WriteAllText(outPath, log.ToString());
        Console.Error.WriteLine($"[decode] wrote {outPath}");
        Assert.True(true);
    }

    private static void DecodeExport(ref Ue5BitReader r, StringBuilder log, int depth)
    {
        if (depth > 8) { log.AppendLine("  !! export recursion depth exceeded"); return; }
        FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
        if (guid.ObjectId == 0)
        {
            log.AppendLine($"  [null terminator]");
            return;
        }
        byte flags = r.ReadUInt8();
        bool hasPath = (flags & 1) != 0;
        bool noLoad = (flags & 2) != 0;
        bool hasChecksum = (flags & 4) != 0;
        log.AppendLine($"  guid={GuidStr(guid)} flags(path={hasPath},noLoad={noLoad},checksum={hasChecksum})");
        if (hasPath)
        {
            log.AppendLine($"  -- outer --");
            DecodeExport(ref r, log, depth + 1);
            string? path = r.ReadFString();
            log.AppendLine($"  path='{path}'");
            if (hasChecksum)
            {
                uint cs = r.ReadUInt32();
                log.AppendLine($"  checksum=0x{cs:X8}");
            }
        }
    }

    private static (int, int, int) ReadPackedVector(ref Ue5BitReader r, int maxBitsPerComponent)
    {
        uint bits = r.ReadSerializeInt((uint)maxBitsPerComponent + 1);
        ulong bias = 1UL << (int)(bits - 1);
        int x = (int)((long)r.ReadBits((int)bits) - (long)bias);
        int y = (int)((long)r.ReadBits((int)bits) - (long)bias);
        int z = (int)((long)r.ReadBits((int)bits) - (long)bias);
        return (x, y, z);
    }

    private static (short, short, short) ReadCompressedShort3(ref Ue5BitReader r)
    {
        short P = ReadCompressedShort(ref r);
        short Y = ReadCompressedShort(ref r);
        short R = ReadCompressedShort(ref r);
        return (P, Y, R);
    }

    private static short ReadCompressedShort(ref Ue5BitReader r)
    {
        bool bShort = r.ReadBit() == 1;
        if (bShort) return (short)r.ReadUInt16();
        byte v8 = r.ReadUInt8();
        return (short)(sbyte)v8;
    }

    private static double ReadDouble(ref Ue5BitReader r)
    {
        ulong raw = r.ReadBits(64);
        return BitConverter.Int64BitsToDouble((long)raw);
    }

    private static string GuidStr(FIntrepidNetworkGUID g)
        => $"obj={g.ObjectId} srv={g.ServerId} rnd={g.Randomizer}";

    // Attempt to decode a property value after its handle, using PcSchema handle->type.
    // Returns a description and sets bitsUsed (approx) via reader advancement.
    private static string TryDecodeValue(ref Ue5BitReader r, uint handle, out int bitsUsed)
    {
        bitsUsed = 0;
        var schema = PcSchema.Build();
        PropertySchema? prop = schema.RootProperties.FirstOrDefault(p => p.Handle == handle);
        if (prop == null)
        {
            // unknown handle: dump next 32 bits as raw
            int before = r.Position;
            uint raw = r.ReadUInt32();
            bitsUsed = r.Position - before;
            return $"<unknown handle> rawU32=0x{raw:X8}";
        }
        int before2 = r.Position;
        string desc = prop.Type switch
        {
            PropType.Bool => r.ReadBit() == 1 ? "true" : "false",
            PropType.UInt8 => $"0x{r.ReadUInt8():X2}",
            PropType.UInt16 => $"0x{r.ReadUInt16():X4}",
            PropType.UInt32 => $"0x{r.ReadUInt32():X8}",
            PropType.Int32 => $"{r.ReadUInt32()}",
            PropType.NetGUID => GuidStr(IntrepidNetGuid.Read(ref r)),
            PropType.FString => r.ReadFString() ?? "<null>",
            _ => $"<type {prop.Type} not decoded>"
        };
        bitsUsed = r.Position - before2;
        return $"{prop.Name}({prop.Type})={desc}";
    }
}
