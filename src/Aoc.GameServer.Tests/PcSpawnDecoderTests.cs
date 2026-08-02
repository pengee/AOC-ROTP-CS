using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class PcSpawnDecoderTests
{
    private static readonly byte[] CapturedPayload = File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    [Fact]
    public void DecodeCapture()
    {
        var result = FullDecode(CapturedPayload);

        var sb = new StringBuilder();
        sb.AppendLine($"=== PC Spawn Ground-Truth Decoder ===");
        sb.AppendLine($"File: {CapturedPayload.Length}B = {CapturedPayload.Length * 8} bits");
        sb.AppendLine($"Exports: {result.Exports.Count}");
        for (int i = 0; i < result.Exports.Count; i++)
        {
            var e = result.Exports[i];
            sb.AppendLine($"  Export[{i}]: GUID=Obj={e.Guid.ObjectId} Srv={e.Guid.ServerId} Rnd=0x{e.Guid.Randomizer:X8} Flags=0x{e.Flags:X2} HasPath={e.HasPath} Path={e.Path}");
        }
        sb.AppendLine($"After exports: bit {result.AfterExports}");
        sb.AppendLine($"After SNA: bit {result.AfterSna}");
        sb.AppendLine($"SNA actor: Obj={result.Actor.ObjectId} Srv={result.Actor.ServerId} Rnd=0x{result.Actor.Randomizer:X8}");
        sb.AppendLine($"SNA archetype: Obj={result.Archetype.ObjectId}");
        sb.AppendLine($"SNA level: Obj={result.Level.ObjectId}");
        if (result.SnaLocation != null)
        {
            var loc = result.SnaLocation;
            sb.AppendLine($"SNA loc: has={loc.HasLocation} q={loc.Quantized} bits={loc.Bits} ({loc.X}, {loc.Y}, {loc.Z})");
        }
        sb.AppendLine($"V3 blocks: {result.Blocks.Count} valid, overflow={result.Overflow}, remaining_bits={result.RemainingBits}");

        foreach (var b in result.Blocks)
        {
            string tag = $"[{(b.HasRep ? '1' : '0')}{(b.IsActor ? '1' : '0')}]";
            sb.AppendLine($"  Block[{b.Index}] {tag} sub={b.SubGuid} stably={b.StablyNamed} bNew={b.BNew} class={b.ClassObjId} dec={b.DeclaredBits}b act={b.ConsumedBits}b match={b.Match}");
            if (b.PayloadBytes != null)
            {
                int show = Math.Min(b.PayloadBytes.Length, 16);
                sb.AppendLine($"    Payload: {Convert.ToHexString(b.PayloadBytes, 0, show)} ({b.PayloadBytes.Length}B)");
            }
            if (b.Properties != null)
            {
                foreach (var p in b.Properties)
                    sb.AppendLine($"    [{p.Name}] ({p.TypeName}) = {p.Value}");
            }
            // For [01] blocks, decode as ActorRoot (UInt32 handles)
            if (!b.HasRep && b.IsActor && b.PayloadBytes != null && b.PayloadBytes.Length > 0)
            {
                var r2 = new Ue5BitReader(b.PayloadBytes, b.DeclaredBits);
                var cmds = V3PayloadDecoder.DecodeActorRootStream(
                    ref r2, b.DeclaredBits);
                foreach (var cmd in cmds)
                {
                    var prop = V3PayloadDecoder.CmdIndexToProp(cmd.CmdIndex, PcSchema.Build());
                    string name = prop?.Name ?? "<no mapping>";
                    string val = $"bytes[{cmd.RawValue.Length}]";
                    sb.AppendLine($"    [ActorRoot cmdIdx={cmd.CmdIndex} {name}] {val}");
                }
            }
            // Decode [11] blocks with RepLayout (SIP handles)
            if (b.HasRep && b.IsActor && b.PayloadBytes != null && b.PayloadBytes.Length > 0)
            {
                var r2 = new Ue5BitReader(b.PayloadBytes, b.DeclaredBits);
                var props = V3PayloadDecoder.DecodeRepLayoutStream(ref r2, b.DeclaredBits, PcSchema.Build());
                foreach (var item in props)
                {
                    string val = item.type switch
                    {
                        PropType.NetGUID => $"Obj={item.value.NetGuid} Srv={item.value.NetGuidServerId} Rnd={item.value.NetGuidRandomizer}",
                        PropType.Bool => $"Bool={item.value.Bool}",
                        PropType.UInt32 => $"0x{item.value.ULong:X8}",
                        PropType.ByteArray => $"ByteArray[{item.value.Bytes.Length}]",
                        _ => $"({item.type})"
                    };
                    sb.AppendLine($"    [RepLayout h={item.handle}] {val}");
                }
            }
        }
        sb.AppendLine($"EOF");

        var dumpPath = Path.Combine(AppContext.BaseDirectory, "pc_ground_truth.txt");
        File.WriteAllText(dumpPath, sb.ToString());
    }

    [Fact]
    public void RoundTripMatches()
    {
        var result = FullDecode(CapturedPayload);
        var w = new Ue5BitWriter(2048);

        // Re-encode exports
        w.WriteUInt32((uint)result.Exports.Count);
        var r = new Ue5BitReader(CapturedPayload, CapturedPayload.Length * 8);
        r.Position = 32;
        for (int i = 0; i < result.Exports.Count; i++)
            CopyExport(ref r, ref w);

        // Copy SNA + V3 blocks verbatim
        int remainingBits = CapturedPayload.Length * 8 - r.Position;
        for (int i = 0; i < remainingBits; i++)
        {
            int bit = (CapturedPayload[(r.Position + i) >> 3] >> ((r.Position + i) & 7)) & 1;
            w.WriteBit(bit);
        }

        byte[] reEncoded = w.ToArray();
        bool match = CapturedPayload.AsSpan(0, reEncoded.Length).SequenceEqual(reEncoded);
        Assert.True(match, $"Round-trip: src={CapturedPayload.Length}B re-enc={reEncoded.Length}B");
    }

    // ─── Full Decoder ──────────────────────────────────────────

    public static DecodeResult FullDecode(byte[] data)
    {
        int totalBits = data.Length * 8;
        var r = new Ue5BitReader(data, totalBits);

        var result = new DecodeResult();

        // 0. NumGUIDs (uint32, no leading bit in reassembled payload)
        result.NumGuids = r.ReadUInt32();

        // 1. Exports
        for (int i = 0; i < result.NumGuids; i++)
        {
            var exp = new ExportInfo();
            exp.Guid = IntrepidNetGuid.Read(ref r);
            if (exp.Guid.ObjectId != 0)
            {
                exp.Flags = r.ReadUInt8();
                exp.HasPath = (exp.Flags & 1) != 0;
                if (exp.HasPath)
                {
                    exp.OuterObj = ReadOuterChain(ref r);
                    exp.Path = r.ReadFString() ?? "";
                    if ((exp.Flags & 4) != 0)
                        exp.Checksum = r.ReadUInt32();
                }
            }
            result.Exports.Add(exp);
        }
        result.AfterExports = r.Position;

        // 2. SerializeNewActor
        result.Actor = IntrepidNetGuid.Read(ref r);
        result.Archetype = IntrepidNetGuid.Read(ref r);
        result.Level = IntrepidNetGuid.Read(ref r);

        // SNA location
        bool hasLoc = r.ReadBit() == 1;
        if (hasLoc)
        {
            var loc = new SnaLocation();
            loc.HasLocation = true;
            loc.Quantized = r.ReadBit() == 1;
            if (loc.Quantized)
            {
                loc.Bits = (int)r.ReadSerializeInt(25);
                loc.X = r.ReadBits(loc.Bits);
                loc.Y = r.ReadBits(loc.Bits);
                loc.Z = r.ReadBits(loc.Bits);
            }
            result.SnaLocation = loc;
        }
        r.ReadBit(); // hasRot (skip)
        r.ReadBit(); // hasScale (skip)
        r.ReadBit(); // hasVel (skip)

        result.AfterSna = r.Position;

        // 3. V3 content blocks
        var schema = PcSchema.Build();
        int idx = 0;
        bool overflow = false;

        while (r.RemainingBits > 1 && !r.Overflowed)
        {
            int bhr = r.ReadBit();
            int bica = r.ReadBit();
            if (r.Overflowed) { overflow = true; break; }

            var bi = new BlockInfo
            {
                Index = idx,
                HasRep = bhr == 1,
                IsActor = bica == 1,
                StartBit = r.Position,
            };

            if (bhr == 0 && bica == 0)
            {
                DecodeDynamicSubobj(ref r, bi);
            }
            else if (bhr == 1 && bica == 0)
            {
                bi.SubGuid = r.ReadSip() ?? 0;
                bi.StablyNamed = r.ReadBit() == 1;
            }
            else
            {
                bi.DeclaredBits = (int)(r.ReadSip() ?? 0);
                int before = r.Position;
                if (bi.DeclaredBits > 0)
                {
                    bi.PayloadBytes = ExtractBits(data, r.Position, bi.DeclaredBits);
                    if (bhr == 1 && bica == 1)
                        bi.Properties = DecodeRepLayoutProps(data, r.Position, bi.DeclaredBits, schema);
                    r.ReadBits(bi.DeclaredBits);
                }
                bi.ConsumedBits = r.Position - before;
            }

            bi.EndBit = r.Position;
            result.Blocks.Add(bi);
            idx++;

            // Safety: stop if we overflow and have many blocks already
            if (r.Overflowed && idx > 20) { overflow = true; break; }
        }

        result.Overflow = r.Overflowed;
        result.RemainingBits = r.RemainingBits;
        return result;
    }

    private static void DecodeDynamicSubobj(ref Ue5BitReader r, BlockInfo bi)
    {
        bi.SubGuid = r.ReadSip() ?? 0;
        bi.StablyNamed = r.ReadBit() == 1;
        if (!bi.StablyNamed)
        {
            bi.BNew = r.ReadBit() == 1;
            if (bi.BNew)
                bi.ClassObjId = r.ReadSip() ?? 0;
            if (r.ReadBit() == 1) // hasPayload
            {
                bi.DeclaredBits = (int)(r.ReadSip() ?? 0);
                int before = r.Position;
                if (bi.DeclaredBits > 0)
                    r.ReadBits(bi.DeclaredBits);
                bi.ConsumedBits = r.Position - before;
            }
        }
    }

    private static List<PropValue> DecodeRepLayoutProps(byte[] data, int startBit, int bits, ActorSchema schema)
    {
        byte[] bytes = ExtractBits(data, startBit, bits);
        var r = new Ue5BitReader(bytes, bits);
        var props = new List<PropValue>();

        while (r.RemainingBits > 0 && !r.Overflowed)
        {
            ulong? sip = r.ReadSip();
            if (sip == null || sip == 0) break;

            uint handle = (uint)sip;
            var propSchema = schema.RootProperties.FirstOrDefault(p => p.Handle == handle);
            string name = propSchema?.Name ?? $"?h{handle}";
            string typeName = propSchema?.Type.ToString() ?? "?";

            string value = ReadPropValue(ref r, propSchema);
            props.Add(new PropValue { Name = name, TypeName = typeName, Value = value });
        }

        return props;
    }

    private static string ReadPropValue(ref Ue5BitReader r, PropertySchema? prop)
    {
        if (prop == null) return "(unknown)";
        return prop.Type switch
        {
            PropType.Bool => r.ReadBit() == 1 ? "true" : "false",
            PropType.NetGUID => FormatGuid(IntrepidNetGuid.Read(ref r)),
            PropType.UInt32 => $"0x{r.ReadUInt32():X8}",
            PropType.UInt8 => $"0x{r.ReadUInt8():X2}",
            PropType.Float => $"0x{r.ReadUInt32():X8}",
            PropType.FRotator or PropType.FVector =>
                $"({r.ReadUInt32()}, {r.ReadUInt32()}, {r.ReadUInt32()})",
            PropType.ByteArray => ReadByteArray(ref r),
            _ => $"(type {(int)prop.Type})",
        };
    }

    private static string ReadByteArray(ref Ue5BitReader r)
    {
        int len = (int)(r.ReadSip() ?? 0);
        if (len <= 0) return "[]";
        if (len > 4096) { r.ReadBits(len); return $"[{len}b (too large)]"; }
        var b = new byte[(len + 7) / 8];
        for (int i = 0; i < len; i++)
            if (r.ReadBit() == 1) b[i >> 3] |= (byte)(1 << (i & 7));
        return $"[{len}b] {Convert.ToHexString(b, 0, Math.Min(b.Length, 16))}";
    }

    private static string FormatGuid(FIntrepidNetworkGUID g) =>
        $"Obj={g.ObjectId} Srv={g.ServerId} Rnd=0x{g.Randomizer:X8}";

    private static ulong ReadOuterChain(ref Ue5BitReader r)
    {
        var g = IntrepidNetGuid.Read(ref r);
        if (g.ObjectId == 0) return 0;
        int flags = r.ReadUInt8();
        if ((flags & 1) != 0)
            return ReadOuterChain(ref r);
        return g.ObjectId;
    }

    private static void CopyExport(ref Ue5BitReader r, ref Ue5BitWriter w)
    {
        var g = IntrepidNetGuid.Read(ref r);
        IntrepidNetGuid.Write(w, g);
        if (g.ObjectId == 0) return;
        int flagsByte = r.ReadUInt8();
        w.WriteUInt8((byte)flagsByte);
        if ((flagsByte & 1) == 0) return;
        CopyExport(ref r, ref w);
        int len = (int)r.ReadUInt32();
        w.WriteUInt32((uint)len);
        for (int i = 0; i < len; i++)
            w.WriteUInt8(r.ReadUInt8());
        if ((flagsByte & 4) != 0)
            w.WriteUInt32(r.ReadUInt32());
    }

    private static byte[] ExtractBits(byte[] data, int startBit, int bits)
    {
        int bytes = (bits + 7) / 8;
        var result = new byte[bytes];
        for (int i = 0; i < bits; i++)
        {
            int srcByte = (startBit + i) >> 3;
            int srcBit = (startBit + i) & 7;
            if (srcByte < data.Length && ((data[srcByte] >> srcBit) & 1) != 0)
                result[i >> 3] |= (byte)(1 << (i & 7));
        }
        return result;
    }

    // ─── Data types ────────────────────────────────────────────

    public class DecodeResult
    {
        public uint NumGuids;
        public List<ExportInfo> Exports = new();
        public int AfterExports;
        public FIntrepidNetworkGUID Actor, Archetype, Level;
        public SnaLocation? SnaLocation;
        public int AfterSna;
        public List<BlockInfo> Blocks = new();
        public bool Overflow;
        public int RemainingBits;
    }

    public class ExportInfo
    {
        public FIntrepidNetworkGUID Guid;
        public byte Flags;
        public bool HasPath;
        public ulong OuterObj;
        public string Path = "";
        public uint Checksum;
    }

    public class SnaLocation
    {
        public bool HasLocation, Quantized;
        public int Bits;
        public ulong X, Y, Z;
    }

    public class BlockInfo
    {
        public int Index;
        public bool HasRep, IsActor;
        public ulong SubGuid;
        public bool StablyNamed, BNew;
        public ulong ClassObjId;
        public int DeclaredBits, ConsumedBits, StartBit, EndBit;
        public bool Match => DeclaredBits == ConsumedBits;
        public byte[]? PayloadBytes;
        public List<PropValue>? Properties;
    }

    public class PropValue
    {
        public string Name = "", TypeName = "", Value = "";
    }
}
