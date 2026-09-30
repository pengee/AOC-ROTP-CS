using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Decode a single bunch's content bits as an actor property-change stream (the
    /// post-V3 / delta bunch wire form) using <paramref name="schema"/>'s root-property
    /// handle map. Routes <c>(handle, type)</c> through the same per-type readers as
    /// <see cref="PropertyValueDecoder"/> but at the BUNCH level (not the actor-root
    /// block level).
    ///
    /// Wire form (IDA-confirmed sub_3F2DC60 ReadPropertyChangeHeader; both code
    /// paths converge on this; handle form reconciled 2026-09-19 to the fh-oracle's
    /// 904/904-verified client grammar):
    ///   repeat:
    ///     handle      = <see cref="Ue5BitReader.ReadSerializeInt"/>(maxHandle)   // VARIABLE-width (sub_14F5520)
    ///     payloadBits = <see cref="Ue5BitReader.ReadSip"/>                       // ≡ NumPayloadBits (sub_14F5750, 5-chunk cap)
    ///     value       = payloadBits bits carved into a sub-reader
    ///   until handle >= maxHandle (the client's terminator rule) or the reader is exhausted
    ///
    /// Returns null when the bunch has no payload bits or no schema-routed property was
    /// decoded (callers can fall back to the schema-agnostic reader).
    /// </summary>
    public static class ActorPropertyReader
    {
        /// <summary>One decoded property from a single bunch.</summary>
        public readonly record struct BunchProperty(
            int Channel,
            int BunchIdx,
            ushort PktSeq,
            uint Handle,
            string Name,
            string TypeName,
            int PayloadBits,
            int ValueBitsConsumed,
            string Value);

        /// <summary>
        /// Decode every property-change entry in <paramref name="bunchPayload"/>, using
        /// <paramref name="schema"/>'s root handle map. Returns an empty list when the
        /// bunch carries no root-level property updates (e.g. a pure control bunch).
        /// <paramref name="maxHandleOverride"/> pins the bounded-read Max to the
        /// client-derived per-channel range (S+1+C from the trace's range node, the
        /// fh-oracle source) instead of the schema's root count — the schema count
        /// excludes child properties, so it under-reads the handle width on real captures.
        /// </summary>
        public static List<BunchProperty> Decode(
            int channel, int bunchIdx, ushort pktSeq,
            byte[] bunchPayload, ActorSchema schema, int? maxHandleOverride = null)
        {
            var props = new List<BunchProperty>();
            if (bunchPayload is null || bunchPayload.Length == 0 || schema is null)
                return props;

            int totalBits = bunchPayload.Length * 8;
            var reader = new Ue5BitReader(bunchPayload, totalBits);
            int maxHandle = maxHandleOverride ?? Math.Max(2, schema.RootProperties.Count + 1);

            while (reader.RemainingBits > 0 && !reader.Overflowed)
            {
                int posBefore = reader.Position;
                uint handle = reader.ReadSerializeInt((uint)maxHandle);

                // Termination (the client's rule, fh-oracle-verified 904/904): the
                // bounded-read Max (the writer's terminator truncates to >= maxHandle
                // read-back), or reader exhaustion/overflow.
                if (reader.Overflowed || handle >= (uint)maxHandle)
                    break;

                ulong? payloadSip = reader.ReadSip();
                if (payloadSip is null)
                {
                    reader.Restore(new Ue5BitReader.Snapshot(posBefore, reader.Overflowed));
                    break;
                }
                int propPayloadBits = (int)payloadSip.Value;
                if (propPayloadBits < 0 || propPayloadBits > reader.RemainingBits)
                    break;

                PropertySchema? propSchema = schema.FindByHandle(handle);
                string name = propSchema?.Name ?? $"?h{handle}";
                string typeName = propSchema?.Type.ToString() ?? "?";

                int valueBits = 0;
                string value = "(skipped — unknown schema)";
                if (propSchema != null)
                {
                    try
                    {
                        var subReader = new Ue5BitReader(reader.GetBytesAt(reader.Position, propPayloadBits), propPayloadBits);
                        valueBits = TryReadTypedValue(ref subReader, propSchema);
                        value = $"{valueBits}b ({FormatTypedValue(propSchema.Type, valueBits)})";
                    }
                    catch
                    {
                        value = "(error)";
                    }
                }

                // Advance past the SIP-declared boundary regardless of what the per-type
                // reader consumed (keeps the master reader aligned for the next property).
                reader.ReadBits(propPayloadBits);

                props.Add(new BunchProperty(channel, bunchIdx, pktSeq, handle, name, typeName,
                    propPayloadBits, valueBits, value));

                if (props.Count > 256) break; // safety: prevent infinite loops
            }

            return props;
        }

        /// <summary>
        /// Per-type value reader. Mirrors <see cref="Aoc.GameServer.Protocol.Emit.ActorBuilder.EmitProperty"/>
        /// exactly. Returns the number of bits consumed.
        /// </summary>
        private static int TryReadTypedValue(ref Ue5BitReader r, PropertySchema prop)
        {
            int startPos = r.Position;
            switch (prop.Type)
            {
                case PropType.Bool:
                    r.ReadBit();
                    break;
                case PropType.UInt8:
                case PropType.Int8:
                case PropType.Enum:
                    r.ReadUInt8();
                    break;
                case PropType.UInt16:
                case PropType.Int16:
                    r.ReadUInt16();
                    break;
                case PropType.UInt32:
                case PropType.Int32:
                case PropType.Float:
                    r.ReadUInt32();
                    break;
                case PropType.UInt64:
                case PropType.Int64:
                case PropType.Double:
                    r.ReadUInt64();
                    break;
                case PropType.FString:
                    r.ReadFString(1024);
                    break;
                case PropType.FName:
                    FNameResolver.ReadFName(ref r);
                    break;
                case PropType.FVector:
                    r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();
                    break;
                case PropType.FRotator:
                    if (r.ReadBit() == 0) break;
                    if (r.ReadBit() == 1) r.ReadUInt16();
                    if (r.ReadBit() == 1) r.ReadUInt16();
                    if (r.ReadBit() == 1) r.ReadUInt16();
                    break;
                case PropType.FQuat:
                    r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();
                    break;
                case PropType.NetGUID:
                    r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();
                    break;
                case PropType.FGuid:
                    r.ReadFGuid();
                    break;
                case PropType.ByteArray:
                {
                    ulong? lenSip = r.ReadSip();
                    if (lenSip is not null && lenSip.Value > 0)
                    {
                        int byteCount = Math.Min((int)lenSip.Value, 8192);
                        for (int i = 0; i < byteCount && !r.Overflowed; i++) r.ReadUInt8();
                    }
                    break;
                }
                case PropType.CustomDelta:
                {
                    uint len = r.ReadUInt32();
                    int byteCount = Math.Min((int)len, 8192);
                    for (int i = 0; i < byteCount && !r.Overflowed; i++) r.ReadUInt8();
                    break;
                }
                case PropType.ObjectRef:
                    for (int i = 0; i < 64; i++) r.ReadBit();
                    r.ReadUInt8();
                    break;
            }
            return r.Position - startPos;
        }

        private static string FormatTypedValue(PropType type, int bitsConsumed)
        {
            return type switch
            {
                PropType.Bool => $"{bitsConsumed}b bool",
                PropType.FString => $"{bitsConsumed}b fstring",
                PropType.FName => $"{bitsConsumed}b fname",
                PropType.FVector => $"{bitsConsumed}b fvector",
                PropType.FRotator => $"{bitsConsumed}b frotator",
                PropType.FQuat => $"{bitsConsumed}b fquat",
                PropType.Float => $"{bitsConsumed}b float",
                PropType.Double => $"{bitsConsumed}b double",
                PropType.NetGUID => $"{bitsConsumed}b netguid",
                PropType.FGuid => $"{bitsConsumed}b fguid",
                PropType.ByteArray => $"{bitsConsumed}b bytearray",
                PropType.CustomDelta => $"{bitsConsumed}b customdelta",
                PropType.ObjectRef => $"{bitsConsumed}b objectref",
                _ => $"{bitsConsumed}b"
            };
        }
    }
}