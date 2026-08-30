using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Schema-driven decoder for UE5 actor-root RepLayout property streams.
    ///
    /// Ports the validated property-decode logic previously embedded in
    /// <c>PcSpawnDecoderTests.FullDecode</c> into a production component so the
    /// replay transcript can resolve property <c>Handle</c> → <c>Name</c> + typed
    /// <c>Value</c> instead of emitting a raw command index.
    ///
    /// Wire grammar (handle-based, IDA-confirmed for [x1] actor-root blocks with
    /// RepLayout): <c>SerializeInt(handle, maxHandle)</c> + value read directly by
    /// property type. <c>handle == 0</c> or <c>handle &gt; property-count</c>
    /// terminates the stream. There is NO <c>SIP(payloadBits)</c> between the handle
    /// and the value — values are read by type (per the client-truth ground truth).
    /// </summary>
    public static class PropertyValueDecoder
    {
        /// <summary>One decoded replicated property (handle → name + typed value).</summary>
        public readonly record struct DecodedProperty(
            uint Handle,
            string Name,
            string TypeName,
            string Value);

        /// <summary>
        /// Decode an actor-root RepLayout property stream using <paramref name="schema"/>.
        /// Returns null when no properties were decoded (so callers can fall back to the
        /// schema-agnostic command-tree reader).
        /// </summary>
        /// <param name="reader">Bit reader positioned at the start of the property payload.</param>
        /// <param name="schema">Per-class schema (Name + Type per handle).</param>
        /// <param name="payloadBits">Declared payload bit length (termination guard).</param>
        public static List<DecodedProperty>? DecodeRepLayout(
            ref Ue5BitReader reader, ActorSchema schema, int payloadBits)
        {
            var props = new List<DecodedProperty>();
            int end = reader.Position + payloadBits;
            int maxHandle = schema.RootProperties.Count + 1; // terminator = handle >= maxHandle
            int propIdx = 0;

            while (reader.RemainingBits > 0 && !reader.Overflowed && reader.Position < end)
            {
                int posBeforeHandle = reader.Position;
                uint handle = reader.ReadSerializeInt((uint)maxHandle);

                // Termination: handle == 0 or handle > property count
                if (handle == 0 || handle > (uint)schema.RootProperties.Count)
                    break;

                PropertySchema? propSchema = schema.FindByHandle(handle);
                string name = propSchema?.Name ?? $"?h{handle}";
                string typeName = propSchema?.Type.ToString() ?? "?";

                string value = "";
                if (propSchema != null)
                {
                    try
                    {
                        int before = reader.Position;
                        value = ReadPropValue(ref reader, propSchema, end - reader.Position);
                        value = $"{value} ({reader.Position - before}b)";
                    }
                    catch
                    {
                        value = "(error)";
                    }
                }

                props.Add(new DecodedProperty(handle, name, typeName, value));

                if (++propIdx > 50) break; // safety: prevent infinite loops
            }

            return props.Count > 0 ? props : null;
        }

        /// <summary>
        /// Read a typed property value from <paramref name="reader"/> based on
        /// <paramref name="prop"/>.Type, honoring <paramref name="payloadBits"/> as a
        /// guard for unknown/oversized types.
        /// </summary>
        private static string ReadPropValue(ref Ue5BitReader r, PropertySchema prop, int payloadBits)
        {
            if (prop == null)
            {
                int bytes = Math.Min((payloadBits + 7) / 8, 32);
                if (bytes <= 0) return "(0b)";
                var b = new byte[bytes];
                for (int i = 0; i < bytes && !r.Overflowed; i++)
                    b[i] = r.ReadUInt8();
                r.ReadBits(payloadBits - bytes * 8); // skip remainder
                return Convert.ToHexString(b);
            }

            try
            {
                return ReadTypedPropertyValue(ref r, prop, payloadBits);
            }
            catch
            {
                r.ReadBits(Math.Min(payloadBits, r.RemainingBits));
                return $"(error, skipped {payloadBits}b)";
            }
        }

        private static string ReadTypedPropertyValue(ref Ue5BitReader r, PropertySchema prop, int payloadBits)
        {
            int propStart = r.Position;
            var type = prop.Type;

            // String types. UE FString length is a signed SerializeInt (top bit = unicode flag);
            // reading it via SIP is approximate, so we always re-seek to the exact payload end
            // (ConsumeRemainder) to keep the property stream aligned even if the length read is off.
            if (type == PropType.FString || type == PropType.FName)
            {
                int len = (int)r.ReadSerializeInt(1 << 20);
                // len <= 0 → empty/null string; treat as consumed (ConsumeRemainder handles the rest).
                if (len <= 0 || len > 1024)
                {
                    ConsumeRemainder(ref r, propStart, payloadBits);
                    return len <= 0 ? "\"\"" : "(FString too long)";
                }
                // Best-effort: assume wide (16-bit) chars for display; alignment guaranteed by ConsumeRemainder.
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < len && !r.Overflowed; i++)
                    sb.Append((char)r.ReadUInt16());
                ConsumeRemainder(ref r, propStart, payloadBits);
                return $"\"{sb}\"";
            }

            // Boolean
            if (type == PropType.Bool)
                return (r.ReadBit() == 1).ToString();

            // Integer types
            if (type == PropType.UInt8 || type == PropType.Int8) return r.ReadUInt8().ToString();
            if (type == PropType.UInt16 || type == PropType.Int16) return r.ReadUInt16().ToString();
            if (type == PropType.UInt32 || type == PropType.Int32) return r.ReadUInt32().ToString();
            if (type == PropType.UInt64 || type == PropType.Int64) return r.ReadUInt64().ToString();

            // Float / Double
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

            // Network GUID (128-bit FIntrepidNetworkGUID)
            if (type == PropType.NetGUID)
            {
                FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
                return $"Obj={g.ObjectId} Srv={g.ServerId} Rnd=0x{g.Randomizer:X8}";
            }

            // Byte array / bitfield
            if (type == PropType.ByteArray)
            {
                ulong? esip = r.ReadSip();
                ulong elemCount = esip == null ? 0 : esip.Value;
                if (elemCount > 0)
                {
                    ulong? vbSip = r.ReadSip();
                    int valBits = vbSip == null ? 0 : (int)vbSip.Value;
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

            // Compressed package-map object reference (PropType.ObjectRef): 72 bits =
            // ObjectId (64, LSB-first) + flag byte (8). Well-defined, fixed width.
            if (type == PropType.ObjectRef)
            {
                ulong objId = 0;
                for (int i = 0; i < 64; i++)
                    if (r.ReadBit() == 1) objId |= 1UL << i;
                int flag = r.ReadUInt8();
                ConsumeRemainder(ref r, propStart, payloadBits);
                return $"Obj=0x{objId:X16} flag=0x{flag:X2}";
            }

            // Struct / other: skip the payload and label it. ConsumeRemainder keeps alignment.
            ConsumeRemainder(ref r, propStart, payloadBits);
            return $"({type}, {payloadBits}b consumed)";
        }

        /// <summary>Force the reader to exactly <paramref name="propStart"/> + <paramref name="payloadBits"/>,
        /// guaranteeing property-stream alignment even when a per-type read was approximate.</summary>
        private static void ConsumeRemainder(ref Ue5BitReader r, int propStart, int payloadBits)
        {
            int target = propStart + payloadBits;
            int rem = target - r.Position;
            if (rem > 0) r.ReadBits(rem);
        }
    }
}
