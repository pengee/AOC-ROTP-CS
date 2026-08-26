using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class PcSpawnDecoderTests
    {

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

            // 3. V3 content blocks — client-truth grammar (sub_42740F0 / AssertBlockIsValid)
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

                if (bica == 1)
                {
                    // [x1] actor-root: no sub-guid. Payload SIP directly.
                    bi.DeclaredBits = (int)(r.ReadSip() ?? 0);
                    if (bi.DeclaredBits > r.RemainingBits) { bi.DeclaredBits = 0; }
                    int beforePayload = r.Position;
                    bi.PayloadStartBit = beforePayload;
                    if (bi.DeclaredBits > 0)
                    {
                        bi.PayloadBytes = ExtractBits(data, r.Position, bi.DeclaredBits);
                        r.ReadBits(bi.DeclaredBits);
                    }
                    bi.ConsumedBits = r.Position - beforePayload;
                    bi.EndBit = r.Position;

                    // V3 terminator: the actor-block WITHOUT rep layout ([0][1]) with 0 payload
                    // bits ends the content-block walk. A [1][1] block with 0 payload is a
                    // legitimate (empty) rep-layout root block and must NOT terminate (per the
                    // client-truth content-block grammar — only bHasRepLayout=0 + 0 payload ends).
                    if (!bi.HasRep && bi.DeclaredBits == 0)
                    {
                        result.Blocks.Add(bi);
                        idx++;
                        break;
                    }

                    // Decode [11] blocks with RepLayout handle-based property-change headers
                    // [01] blocks use command-tree grammar (decoded separately below)
                    if (bi.HasRep && bi.PayloadBytes != null && bi.PayloadBytes.Length > 0)
                    {
                        var r2 = new Ue5BitReader(data, data.Length * 8);
                        r2.Position = beforePayload;
                        var props = DecodeRepLayoutPropsFromReader(ref r2, schema, bi.DeclaredBits);
                        if (props != null) bi.Properties = props;
                    }

                    result.Blocks.Add(bi);
                    idx++;
                    if (r.Overflowed && idx > 20) { overflow = true; break; }
                    continue;
                }

                // [x0] sub-object: full 128-bit IntrepidNetGuid (client truth)
                var subGuid = Aoc.GameServer.Wire.IntrepidNetGuid.Read(ref r);
                bi.SubGuid = subGuid.ObjectId;
                bi.StablyNamed = r.ReadBit() == 1;

                if (bi.StablyNamed)
                {
                    // Stably-named: SIP(payloadBits) + payload
                    bi.DeclaredBits = (int)(r.ReadSip() ?? 0);
                    // Sanity: cap to remaining data
                    if (bi.DeclaredBits > r.RemainingBits) { bi.DeclaredBits = 0; }
                    int beforePayload = r.Position;
                    bi.PayloadStartBit = beforePayload;
                    if (bi.DeclaredBits > 0)
                    {
                        bi.PayloadBytes = ExtractBits(data, r.Position, bi.DeclaredBits);
                        r.ReadBits(bi.DeclaredBits);
                    }
                    bi.ConsumedBits = r.Position - beforePayload;
                }
                else
                {
                    // Not stably-named: bDeleted + (CloseReason | ClassGuid + bOuterIsActor + payload)
                    bool bDeleted = r.ReadBit() == 1;
                    if (bDeleted)
                    {
                        bi.BDeleted = true;
                        bi.CloseReason = r.ReadUInt8();
                    }
                    else
                    {
                        var classGuid = Aoc.GameServer.Wire.IntrepidNetGuid.Read(ref r);
                        bi.ClassObjId = classGuid.ObjectId;
                        r.ReadBit(); // bOuterIsActor (always 1 per emitter)
                        bi.DeclaredBits = (int)(r.ReadSip() ?? 0);
                        if (bi.DeclaredBits > r.RemainingBits) { bi.DeclaredBits = 0; }
                        int beforePayload = r.Position;
                        bi.PayloadStartBit = beforePayload;
                        if (bi.DeclaredBits > 0)
                        {
                            bi.PayloadBytes = ExtractBits(data, r.Position, bi.DeclaredBits);
                            r.ReadBits(bi.DeclaredBits);
                        }
                        bi.ConsumedBits = r.Position - beforePayload;
                    }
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

        // DecodeDynamicSubobj removed — client truth reads full 128-bit IntrepidNetGuid (not SIP)

        private static List<PropValue>? DecodeRepLayoutPropsFromReader(ref Ue5BitReader r, ActorSchema schema, int payloadBits, bool trace = false)
        {
            var props = new List<PropValue>();
            int end = r.Position + payloadBits;
            int maxHandle = schema.RootProperties.Count + 1; // 37 for PC schema (terminator = handle >= maxHandle)
            int propIdx = 0;

            while (r.RemainingBits > 0 && !r.Overflowed && r.Position < end)
            {
                int posBeforeHandle = r.Position;
                // Handle-based grammar (ground truth verified): SerializeInt(handle, maxHandle) + value directly
                // NOTE: SIP(payloadBits) is NOT read between handle and value.
                // Values are read directly based on property type (per PcSpawnGroundTruthTest.DecodeProperties).
                uint handle = r.ReadSerializeInt((uint)maxHandle);

                // Termination: handle == 0 or handle > max_properties
                if (handle == 0 || handle > (uint)schema.RootProperties.Count)
                {
                    break;
                }

                var propSchema = schema.RootProperties.FirstOrDefault(p => p.Handle == handle);
                string name = propSchema?.Name ?? $"?h{handle}";
                string typeName = propSchema?.Type.ToString() ?? "?";

                // Read value directly based on type (no SIP(payloadBits) between handle and value)
                string value = "";
                if (propSchema != null)
                {
                    try
                    {
                        int before = r.Position;
                        value = ReadPropValueFromReader(ref r, propSchema, end - r.Position);
                        int consumed = r.Position - before;
                        value = $"{value} ({consumed}b)";
                    }
                    catch
                    {
                        value = "(error)";
                    }
                }

                props.Add(new PropValue
                {
                    Handle = handle,
                    Name = name,
                    TypeName = typeName,
                    Value = value,
                });

                propIdx++;
                if (propIdx > 50) break; // safety: prevent infinite loops
            }

            return props.Count > 0 ? props : null;
        }

        private static string ReadPropValueFromReader(ref Ue5BitReader r, PropertySchema? prop, int payloadBits)
        {
            if (prop == null)
            {
                // Unknown property, show raw hex
                int bytes = Math.Min((payloadBits + 7) / 8, 32);
                if (bytes <= 0) return "(0b)";
                var b = new byte[bytes];
                for (int i = 0; i < bytes && !r.Overflowed; i++)
                    b[i] = r.ReadUInt8();
                r.ReadBits(payloadBits - bytes * 8); // skip remainder
                return Convert.ToHexString(b);
            }

            // Read based on property type
            try
            {
                return ReadTypedPropertyValue(ref r, prop, payloadBits);
            }
            catch
            {
                // Fallback: skip and return raw
                r.ReadBits(Math.Min(payloadBits, r.RemainingBits));
                return $"(error, skipped {payloadBits}b)";
            }
        }

        private static string ReadTypedPropertyValue(ref Ue5BitReader r, PropertySchema prop, int payloadBits)
        {
            var type = prop.Type;

            // String types
            if (type == PropType.FString || type == PropType.FName)
            {
                ulong? sip = r.ReadSip();
                int len = sip == null ? 0 : (int)sip.Value;
                if (len > 1024 || r.Overflowed) { r.ReadBits(Math.Max(0, payloadBits - 8)); return "(too long)"; }
                var chars = new char[len];
                for (int i = 0; i < len && !r.Overflowed; i++)
                    chars[i] = (char)r.ReadUInt16();
                string str = new string(chars);
                // Skip remaining payload bits (FName has extra compare-id uint32)
                int consumed = payloadBits; // approximate - just skip remainder
                r.ReadBits(Math.Max(0, payloadBits - consumed));
                return $"\"{str}\"";
            }

            // Boolean
            if (type == PropType.Bool)
            {
                bool val = r.ReadBit() == 1;
                return val.ToString();
            }

            // Integer types
            if (type == PropType.UInt8 || type == PropType.Int8)
            {
                return r.ReadUInt8().ToString();
            }
            if (type == PropType.UInt16 || type == PropType.Int16)
            {
                return r.ReadUInt16().ToString();
            }
            if (type == PropType.UInt32 || type == PropType.Int32)
            {
                return r.ReadUInt32().ToString();
            }
            if (type == PropType.UInt64 || type == PropType.Int64)
            {
                return r.ReadUInt64().ToString();
            }

            // Float
            if (type == PropType.Float)
            {
                uint bits = r.ReadUInt32();
                return System.BitConverter.Int32BitsToSingle((int)bits).ToString("F2");
            }
            if (type == PropType.Double)
            {
                ulong bits = r.ReadUInt64();
                return System.BitConverter.Int64BitsToDouble((long)bits).ToString("F2");
            }

            // Byte array / bitfield
            if (type == PropType.ByteArray)
            {
                ulong? sip = r.ReadSip();
                ulong elemCount = sip == null ? 0 : sip.Value;
                if (elemCount > 0)
                {
                    ulong? valBitsSip = r.ReadSip();
                    int valBits = valBitsSip == null ? 0 : (int)valBitsSip.Value;
                    if (valBits > 0 && !r.Overflowed)
                    {
                        int bytes = Math.Min((valBits + 7) / 8, 64);
                        var b = new byte[bytes];
                        for (int i = 0; i < bytes && !r.Overflowed; i++)
                            b[i] = r.ReadUInt8();
                        r.ReadBits(Math.Max(0, valBits - bytes * 8));
                        return $"[{elemCount}e, {valBits}b] {Convert.ToHexString(b)}";
                    }
                }
                return $"[{elemCount}e]";
            }

            // Struct types (FVector, FRotator, FQuat, NetGUID, FGuid, CustomDelta) - skip payload bits
            r.ReadBits(Math.Min(payloadBits, r.RemainingBits));
            return $"({type}, {payloadBits}b consumed)";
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

        private static PropertySchema? CmdIndexToProp(uint cmdIndex, ActorSchema schema)
        {
            if (cmdIndex < (uint)schema.RootProperties.Count)
                return schema.RootProperties[(int)cmdIndex];
            return null;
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
            public bool StablyNamed, BNew, BDeleted;
            public byte CloseReason;
            public ulong ClassObjId;
            public int DeclaredBits, ConsumedBits, StartBit, EndBit;
            public int PayloadStartBit; // bit position where payload data starts (for ActorRoot decode)
            public bool Match => DeclaredBits == ConsumedBits;
            public byte[]? PayloadBytes;
            public List<PropValue>? Properties;
        }

        public class PropValue
        {
            public uint Handle;
            public string Name = "", TypeName = "", Value = "";
        }
    }
}
