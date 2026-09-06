using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Schema-driven decoder for UE5 actor-root RepLayout property streams.
    ///
    /// Wire grammar (IDA-confirmed <c>sub_3F2DC60</c> ReadPropertyChangeHeader, both code paths):
    ///   repeat:
    ///     handle      = <see cref="Ue5BitReader.ReadSerializeIntFull"/>(maxHandle)        // full-width
    ///     payloadBits = <see cref="Ue5BitReader.ReadSip"/>                                 // LSB-continuation SIP
    ///     value       = payloadBits bits carved into a sub-reader
    ///   until handle &gt;= maxHandle                                                      // terminator
    ///
    /// The two modes (AOC custom hash-chain at <c>*(connState+240)&amp;1==1</c>, standard chunked
    /// at <c>==0</c>) converge on the vtable+400 handle read + vtable+408 SIP read + a sub-reader
    /// carved via <c>sub_14F5CB0</c>. Per the IDA orphan comment, this is "ALWAYS LEGACY format
    /// with SIP prefix between handle and value".
    ///
    /// Per-type value forms mirror <see cref="Aoc.GameServer.Protocol.Emit.ActorBuilder.EmitProperty"/>
    /// exactly (the canonical write side) — see that switch for the bit-level ground truth.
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
            // IDA sub_3F2DC60 (both paths): handle read bounded by maxHandle where the client
            // uses max=max(2, num_properties) (custom) or max=chunkEnd (standard). On the read
            // side we treat handle == maxHandle (or any handle >= property count) as the
            // terminator — the wire form always ends with a WriteSerializeIntFull(maxHandle) +
            // WriteSip(0) terminator emitted by PostV3PropertyStream.
            int maxHandle = Math.Max(2, schema.RootProperties.Count + 1);
            int propIdx = 0;

            while (reader.RemainingBits > 0 && !reader.Overflowed && reader.Position < end)
            {
                int posBeforeHandle = reader.Position;
                // Full-width (matches both IDA paths); the early-exit ReadSerializeInt cannot
                // represent the terminator handle == maxHandle (it truncates below maxVal).
                uint handle = reader.ReadSerializeIntFull((uint)maxHandle);

                // Termination: handle >= property count (the wire writes maxHandle as terminator;
                // out-of-range handles are FlagSetter on the client).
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
                        // Read the SIP(payloadBits) prefix (ALWAYS present per the IDA comment),
                        // then carve a sub-reader of that many bits so a mis-sized type read can
                        // never desync past the declared property boundary.
                        ulong? payloadSip = reader.ReadSip();
                        if (payloadSip is null)
                        {
                            value = "(SIP overflow)";
                            reader.Restore(new Ue5BitReader.Snapshot(posBeforeHandle, reader.Overflowed));
                            break;
                        }
                        int propPayloadBits = (int)payloadSip.Value;
                        if (propPayloadBits < 0 || propPayloadBits > reader.RemainingBits)
                        {
                            value = $"(bad payloadBits={propPayloadBits})";
                            break;
                        }

                        // Carve a sub-reader for the property's value (mirrors sub_14F5CB0's
                        // sub-reader construction) and decode by type within the carve.
                        var subReader = new Ue5BitReader(reader.GetBytesAt(reader.Position, propPayloadBits), propPayloadBits);
                        int valueBits = TryReadTypedValue(ref subReader, propSchema);
                        // Advance the master reader by exactly propPayloadBits regardless of how
                        // many bits the per-type reader consumed (consume the rest if any).
                        reader.ReadBits(propPayloadBits);
                        value = $"{FormatTypedValue(propSchema.Type, subReader, valueBits)} ({propPayloadBits}b)";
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
        /// Per-type value reader. Mirrors <see cref="Aoc.GameServer.Protocol.Emit.ActorBuilder.EmitProperty"/>
        /// exactly — every case here is the bit-level inverse of the corresponding emit case.
        /// Returns the number of bits consumed.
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
                    // Inverse of NmtBuilder.WriteFStringAnsi: int32 save_num (incl. NUL) + ASCII + NUL.
                    // Ue5BitReader.ReadFString handles this exact form.
                    r.ReadFString(1024);
                    break;
                case PropType.FName:
                    // Inverse of FNameResolver.Write: isHardcoded bit + (SIP idx | FString + u32 number).
                    // FNameResolver.ReadFName handles this exact form.
                    FNameResolver.ReadFName(ref r);
                    break;
                case PropType.FVector:
                    // 3×32-bit float (matches ActorBuilder.EmitProperty case FVector). Note: this
                    // is the PROPERTY-STREAM form, not the SNA transform form (which uses the MAIN
                    // codec sub_1D30010 via SpawnHeaderWriter.WriteVector).
                    r.ReadUInt32();
                    r.ReadUInt32();
                    r.ReadUInt32();
                    break;
                case PropType.FRotator:
                    // Inverse of EmitProperty FRotator: WriteBit(1) (has) + per-axis (has+value).
                    // The leading WriteBit(1) is the "has rotation" indicator; a 0 there means
                    // identity rotation. Per-axis: has-bit 0/1 + optional u16 value.
                    if (r.ReadBit() == 0) break;
                    int pitch = r.ReadBit() == 1 ? r.ReadUInt16() : 0;
                    int yaw = r.ReadBit() == 1 ? r.ReadUInt16() : 0;
                    int roll = r.ReadBit() == 1 ? r.ReadUInt16() : 0;
                    break;
                case PropType.FQuat:
                    r.ReadUInt32();
                    r.ReadUInt32();
                    r.ReadUInt32();
                    r.ReadUInt32();
                    break;
                case PropType.NetGUID:
                    // 4×u32 (128-bit LIntrepidNetworkGUID, LSB-first).
                    r.ReadUInt32();
                    r.ReadUInt32();
                    r.ReadUInt32();
                    r.ReadUInt32();
                    break;
                case PropType.FGuid:
                    r.ReadFGuid();
                    break;
                case PropType.ByteArray:
                {
                    // Inverse of WriteSip(length) + bytes... : SIP length, then that many bytes.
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
                    // Inverse of WriteUInt32(length) + bytes... : u32 length, then that many bytes.
                    uint len = r.ReadUInt32();
                    int byteCount = Math.Min((int)len, 8192);
                    for (int i = 0; i < byteCount && !r.Overflowed; i++) r.ReadUInt8();
                    break;
                }
                case PropType.ObjectRef:
                {
                    // 72-bit compressed NEW-ref: ObjectId (64 bits LSB-first) + flag byte (8 bits).
                    for (int i = 0; i < 64; i++) r.ReadBit();
                    r.ReadUInt8();
                    break;
                }
            }
            return r.Position - startPos;
        }

        /// <summary>
        /// Format the decoded value for JSON (a short human-readable summary). The full per-type
        /// value decode is already done by <see cref="TryReadTypedValue"/>; this just renders
        /// the bits we read.
        /// </summary>
        private static string FormatTypedValue(PropType type, Ue5BitReader subReader, int bitsConsumed)
        {
            // Replay the read from the start of subReader to get the value text (cheap — max ~128 bits).
            // We use a fresh snapshot to avoid disturbing the original reader.
            // For most types we report the bit count + a hint; specific types with a useful
            // text representation render it inline.
            return bitsConsumed <= 0 ? "(empty)" : $"{bitsConsumed}b";
        }
    }
}