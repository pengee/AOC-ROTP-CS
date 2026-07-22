using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;

namespace Aoc.GameServer.Tests;

public class V3BlockDecodeTests
{
    [Fact]
    public void DecodeV3Blocks_FromCapture()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] payload = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));
        var sb = new StringBuilder();
        sb.AppendLine($"=== captured_pc_spawn_reassembled.bin ({payload.Length}B) ===");

        var reader = new Ue5BitReader(payload, payload.Length * 8);

        // Export section (same format as PcCaptureDecodeTests with ref)
        int bHasRepLayout = (int)reader.ReadBits(1);
        uint numGuids = reader.ReadUInt32();
        sb.AppendLine($"bHasRepLayoutExport={bHasRepLayout} numGuids={numGuids}");
        for (int i = 0; i < numGuids; i++)
            DecodeExport(ref reader, sb, 1);

        // SNA
        var a = IntrepidNetGuid.Read(ref reader);
        var ar = IntrepidNetGuid.Read(ref reader);
        var l = IntrepidNetGuid.Read(ref reader);
        sb.AppendLine($"SNA: actor={GuidStr(a)} arch={GuidStr(ar)} level={GuidStr(l)}");

        // SNA tail (quantized location etc)
        bool hasLoc = reader.ReadBit() != 0;
        sb.AppendLine($"SNA hasLoc={hasLoc}");
        if (hasLoc)
        {
            bool quantize = reader.ReadBit() != 0;
            sb.AppendLine($"SNA quantize={quantize}");
            if (quantize)
            {
                var (x, y, z) = ReadPackedVector(ref reader, 24);
                sb.AppendLine($"SNA location=({x},{y},{z})");
            }
        }
        bool hasRot = reader.ReadBit() != 0;
        sb.AppendLine($"SNA hasRot={hasRot}");
        if (hasRot)
        {
            var (p, yaw, r) = ReadCompressedShort3(ref reader);
            sb.AppendLine($"SNA rotation=({p},{yaw},{r})");
        }
        bool hasScale = reader.ReadBit() != 0;
        sb.AppendLine($"SNA hasScale={hasScale}");
        if (hasScale)
            ReadPackedVector(ref reader, 24);
        bool hasVel = reader.ReadBit() != 0;
        sb.AppendLine($"SNA hasVel={hasVel}");
        if (hasVel)
            ReadPackedVector(ref reader, 20);

        int v3Start = reader.Position;
        sb.AppendLine($"\nV3 start @ bit {v3Start} (byte {v3Start / 8}.{v3Start % 8}), remaining={reader.RemainingBits}");

        // Decode all content blocks recursively
        int totalTop = DecodeBlocks(ref reader, sb, 0, "top");
        int totalBits = reader.Position - v3Start;
        sb.AppendLine($"\nSummary: {totalTop} top-level blocks, V3 consumed {totalBits}b, " +
            $"remaining={reader.RemainingBits}, overflow={reader.Overflowed}, " +
            $"cleanEnd={reader.RemainingBits == 0 && !reader.Overflowed}");

        string output = sb.ToString();
        string outPath = Path.Combine(resDir, "v3_block_decode_output.txt");
        File.WriteAllText(outPath, output);
        Console.Error.WriteLine($"[V3BlockDecodeTests] wrote {outPath}");
    }

    private static int DecodeBlocks(ref Ue5BitReader r, StringBuilder sb, int depth, string label)
    {
        int count = 0;
        while (r.RemainingBits > 0 && !r.Overflowed)
        {
            int start = r.Position;
            if (!DecodeOneBlock(ref r, sb, depth, $"{label}[{count}]"))
                break;
            count++;
            if (count > 100) { sb.AppendLine($"  [too many blocks at {label}]"); break; }
        }
        return count;
    }

    private static bool DecodeOneBlock(ref Ue5BitReader r, StringBuilder sb, int depth, string prefix)
    {
        int start = r.Position;
        if (r.RemainingBits < 2) return false;

        int hasRep = (int)r.ReadBits(1);
        int bNewSubobj = (int)r.ReadBits(1);
        sb.AppendLine($"{prefix} @{start}: [{hasRep}][{bNewSubobj}]");

        if (r.Overflowed) return false;

        if (bNewSubobj == 0)
        {
            int beforeGuid = r.Position;
            ulong subIdx = r.ReadPackedUInt32() ?? 0;
            int sipBits = r.Position - beforeGuid;
            sb.AppendLine($"  {prefix}.subIdx=SIP({subIdx}) [{sipBits}b]");

            if (subIdx > 65535)
            {
                sb.AppendLine($"  {prefix}.subIdx too large ({subIdx}), rewinding -> full IntrepidNetGuid");
                r.Position = beforeGuid;
                var guid = IntrepidNetGuidRead(ref r);
                sb.AppendLine($"  {prefix}.subObjGuid={GuidStr(guid)} [{r.Position - beforeGuid}b]");
            }

            if (r.Overflowed) return false;

            int stably = (int)r.ReadBits(1);
            sb.AppendLine($"  {prefix}.stably={stably}");

            if (stably == 0)
            {
                if (r.RemainingBits < 30)
                {
                    var guid2 = IntrepidNetGuidRead(ref r);
                    sb.AppendLine($"  {prefix}.secondGuid={GuidStr(guid2)}");
                }
                else
                {
                    int bNew = (int)r.ReadBits(1);
                    sb.AppendLine($"  {prefix}.bNew={bNew}");
                    if (bNew != 0)
                    {
                        int subType = (int)r.ReadBits(8);
                        sb.AppendLine($"  {prefix}.subobjType={subType}");
                    }
                }
            }

            if (r.Overflowed) return false;
        }

        if (hasRep == 0)
        {
            ulong paySip = r.ReadPackedUInt32() ?? 0;
            sb.AppendLine($"  {prefix}.payload=SIP({paySip})b");
            if (paySip > 0 && paySip < 100000)
            {
                int payStart = r.Position;
                if (bNewSubobj == 1 && hasRep == 0)
                {
                    DecodePropStream(ref r, sb, prefix, (int)paySip);
                }
                else
                {
                    long remaining = (long)paySip;
                    while (remaining > 0)
                    {
                        int chunk = (int)Math.Min(remaining, 200L);
                        r.ReadBits(chunk);
                        remaining -= chunk;
                    }
                }
                sb.AppendLine($"  {prefix}.payload consumed {r.Position - payStart}b (declared {paySip})");
            }
            else if (paySip >= 100000)
            {
                sb.AppendLine($"  {prefix}.payload TOO LARGE, aborting decode");
                return false;
            }
        }
        else
        {
            sb.AppendLine($"  {prefix}.hasRep=1: 0 payload bits -> decoding inner blocks");
            DecodeBlocks(ref r, sb, depth + 1, prefix + ".inner");
        }

        int total = r.Position - start;
        sb.AppendLine($"  {prefix}.total={total}b (to {r.Position})");
        return !r.Overflowed;
    }

    private static void DecodeExport(ref Ue5BitReader r, StringBuilder sb, int depth)
    {
        if (depth > 8) { sb.AppendLine("  !! export recursion depth exceeded"); return; }
        var guid = IntrepidNetGuidRead(ref r);
        if (guid.ObjectId == 0)
        {
            sb.AppendLine($"  [null terminator]");
            return;
        }
        int flags = (int)r.ReadBits(8);
        bool hasPath = (flags & 0x01) != 0;
        bool noLoad = (flags & 0x02) != 0;
        bool hasChecksum = (flags & 0x04) != 0;
        sb.AppendLine($"  export[{depth}] {GuidStr(guid)} flags(path={hasPath},noLoad={noLoad},checksum={hasChecksum})");
        if (hasPath)
        {
            DecodeExport(ref r, sb, depth + 1);
            int saveNum = (int)r.ReadBits(32);
            string path = "";
            if (saveNum > 0 && saveNum < 1000)
            {
                var bytes = new byte[saveNum - 1];
                for (int i = 0; i < saveNum - 1; i++)
                    bytes[i] = (byte)r.ReadBits(8);
                r.ReadBits(8); // NUL
                path = Encoding.UTF8.GetString(bytes);
            }
            else
            {
                if (saveNum > 0) r.ReadBits(saveNum * 8);
            }
            sb.AppendLine($"  path='{path}'");

            if (hasChecksum)
            {
                uint cs = (uint)r.ReadBits(32);
                sb.AppendLine($"  checksum=0x{cs:X8}");
            }
        }
    }

    private static void DecodePropStream(ref Ue5BitReader r, StringBuilder sb, string prefix, int maxBits)
    {
        var schema = Aoc.GameServer.Protocol.Schema.PcSchema.Build();
        int start = r.Position;
        int propIdx = 0;
        int endBit = start + maxBits;
        while (r.Position + 32 <= endBit && !r.Overflowed)
        {
            int before = r.Position;
            uint handle = (uint)r.ReadBits(32);
            if (handle == 0)
            {
                sb.AppendLine($"  {prefix}.prop[{propIdx}] handle=0 (END) [{r.Position - before}b]");
                break;
            }
            var prop = schema.RootProperties.FirstOrDefault(p => p.Handle == handle);
            string valDesc;
            if (prop != null)
            {
                valDesc = ReadPropValue(ref r, prop.Type);
            }
            else
            {
                uint raw = r.ReadUInt32();
                valDesc = $"<unknown> raw=0x{raw:X8}";
            }
            int consumed = r.Position - before;
            sb.AppendLine($"  {prefix}.prop[{propIdx}] handle={handle} {valDesc} [{consumed}b]");
            propIdx++;
            if (propIdx > 200) { sb.AppendLine($"  {prefix}.prop scan limit"); break; }
        }
    }

    private static string ReadPropValue(ref Ue5BitReader r, Aoc.GameServer.Protocol.Schema.PropType type)
    {
        switch (type)
        {
            case Aoc.GameServer.Protocol.Schema.PropType.Bool:
                return r.ReadBit() == 1 ? "true" : "false";
            case Aoc.GameServer.Protocol.Schema.PropType.UInt8:
                return $"0x{r.ReadUInt8():X2}";
            case Aoc.GameServer.Protocol.Schema.PropType.UInt16:
                return $"0x{r.ReadUInt16():X4}";
            case Aoc.GameServer.Protocol.Schema.PropType.UInt32:
                return $"0x{r.ReadUInt32():X8}";
            case Aoc.GameServer.Protocol.Schema.PropType.Int32:
                return $"{r.ReadUInt32()}";
            case Aoc.GameServer.Protocol.Schema.PropType.FString:
                return r.ReadFString() ?? "<null>";
            case Aoc.GameServer.Protocol.Schema.PropType.NetGUID:
                return GuidStr(IntrepidNetGuidRead(ref r));
            case Aoc.GameServer.Protocol.Schema.PropType.FRotator:
                var (p, y, r2) = ReadCompressedShort3(ref r);
                return $"FRotator({p},{y},{r2})";
            default:
                return $"<raw:{r.ReadUInt32():X8}>";
        }
    }

    private static (int, int, int) ReadPackedVector(ref Ue5BitReader r, int maxBitsPerComponent)
    {
        uint bits = ReadSerializeInt(ref r, (uint)maxBitsPerComponent + 1);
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

    private static uint ReadSerializeInt(ref Ue5BitReader r, uint maxVal)
    {
        if (maxVal <= 1) return 0;
        uint value = 0;
        uint mask = 1;
        while (value + mask < maxVal && mask != 0)
        {
            if (r.ReadBits(1) != 0)
                value |= mask;
            mask <<= 1;
        }
        return value;
    }

    private static FIntrepidNetworkGUID IntrepidNetGuidRead(ref Ue5BitReader r)
    {
        uint objLo = (uint)r.ReadBits(32);
        uint objHi = (uint)r.ReadBits(32);
        uint serverId = (uint)r.ReadBits(32);
        uint randomizer = (uint)r.ReadBits(32);
        return new FIntrepidNetworkGUID
        {
            ObjectId = objLo | ((ulong)objHi << 32),
            ServerId = serverId,
            Randomizer = randomizer,
        };
    }

    private static string GuidStr(FIntrepidNetworkGUID g) => $"Obj={g.ObjectId} Srv={g.ServerId} Rnd={g.Randomizer}";
}
