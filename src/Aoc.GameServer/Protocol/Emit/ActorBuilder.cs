using Aoc.GameServer.Protocol.Schema;
using static System.String;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Numerics;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// UE5-compressed-short rotation (quantized representation).
    /// Pitch, Yaw, Roll as signed shorts in the compressed format used by UE5 serialization.
    /// TODO: convert to vector and swap between half / full precision?
    /// </summary>
    public struct Short3(short pitch, short yaw, short roll)
    {
        public Short3() : this(0, 0, 0) { }

        // The pitch angle (signed short, compressed 8-bit or full 16-bit).
        public short Pitch = pitch;
        // The yaw angle (signed short, compressed 8-bit or full 16-bit).
        public short Yaw = yaw;
        // The roll angle (signed short, compressed 8-bit or full 16-bit).
        public short Roll = roll;
    }

    /// <summary>
    /// Runtime value for a schema property (mirrors protocol/emit/schema_value.h).
    /// Holds a single typed value: bool, uint, int, double, string, vector, rotator, net-guid, byte array, custom delta, enum, or FGuid.
    /// </summary>
    public sealed class SchemaValue
    {
        // The property type.
        public PropType Type = PropType.UInt32;
    
        // Bool value (used when Type == PropType.Bool).
        public bool Bool;
    
        // Unsigned integer value (used when Type is UInt8..UInt64).
        public ulong ULong;
    
        // Signed integer value (used when Type is Int8..Int64).
        public long Int;
    
        // Floating-point value (used when Type is Float or Double).
        public double Float;
    
        // String value (used when Type == PropType.FString).
        public string StringValue = Empty;
    
        // Vector value (used when Type == PropType.FVector).
        public Vector3 Vector;
    
        // Rotator value (used when Type == PropType.FRotator).
        public Short3 Rotation;
    
        // NetGUID value (used when Type == PropType.NetGUID).
        public ulong NetGuid;

        // Object-ref ObjectId (used when Type == PropType.ObjectRef). The 64-bit low half of a
        // compressed post-V3 package-map reference; the 72-bit wire form (ObjectId + 0x01 flag)
        // is produced by ObjectRefCodec.
        public ulong ObjectRefId;
    
        // NetGUID full 128-bit fields (used for MODERN format [1][1] encoding).
        public uint NetGuidServerId;
        public uint NetGuidRandomizer;
    
        // Byte array value (used when Type == PropType.ByteArray or CustomDelta).
        public byte[] Bytes = Array.Empty<byte>();
    
        // Enum value (used when Type == PropType.Enum).
        public byte EnumValue;
    
        // FGuid value (used when Type == PropType.FGuid, 16 bytes).
        public byte[] GuidValue = Array.Empty<byte>();

        #region SchemaCreators
        public static SchemaValue GetBool(bool schemaValue) => new() { Type = PropType.Bool, Bool = schemaValue };
    
        public static SchemaValue GetU8(byte schemaValue) => new() { Type = PropType.UInt8, ULong = schemaValue };
    
        public static SchemaValue GetU16(ushort schemaValue) => new() { Type = PropType.UInt16, ULong = schemaValue };
    
        public static SchemaValue GetU32(uint schemaValue) => new() { Type = PropType.UInt32, ULong = schemaValue };
    
        public static SchemaValue GetU64(ulong schemaValue) => new() { Type = PropType.UInt64, ULong = schemaValue };
    
        public static SchemaValue GetI32(int schemaValue) => new() { Type = PropType.Int32, Int = schemaValue };
    
        public static SchemaValue GetFloat(float schemaValue) => new() { Type = PropType.Float, Float = schemaValue };
    
        public static SchemaValue GetString(string schemaValue) => new() { Type = PropType.FString, StringValue = schemaValue };
    
        public static SchemaValue OfNetGuid(ulong schemaValue) => new() { Type = PropType.NetGUID, NetGuid = schemaValue };
        public static SchemaValue OfNetGuidFull(ulong obj, uint srv, uint rnd) => new() { Type = PropType.NetGUID, NetGuid = obj, NetGuidServerId = srv, NetGuidRandomizer = rnd };

        /// <summary>Compressed post-V3 object reference (UObject* property) by 64-bit ObjectId.</summary>
        public static SchemaValue OfObjectRef(ulong objectId) => new() { Type = PropType.ObjectRef, ObjectRefId = objectId };
    
        public static SchemaValue GetVector(float x, float y, float z) => new() { Type = PropType.FVector, Vector = new Vector3(x, y, z) };
    
        public static SchemaValue GetRotation(short p, short y, short r) => new() { Type = PropType.FRotator, Rotation = new Short3(p, y, r) };
    
        public static SchemaValue GetByteArray(byte[] v) => new() { Type = PropType.ByteArray, Bytes = v };
    
        public static SchemaValue GetCustomDelta(byte[] v) => new() { Type = PropType.CustomDelta, Bytes = v };
    
        public static SchemaValue OfEnum<T>(T value) where T : Enum => new() { Type = PropType.Enum, EnumValue = (byte)Convert.ToUInt64(value) };
    
        public static SchemaValue OfByteEnum(byte value) => new() { Type = PropType.Enum, EnumValue = value };
    
        public static SchemaValue OfFGuid(byte[] guidBytes) => new() { Type = PropType.FGuid, GuidValue = guidBytes };
        #endregion
    }

    /// <summary>
    /// Per-emit context — client-specific details the builder needs (mirrors EmitContext).
    /// Holds channel info, reliability flags, partial-bunch state, package map exports, spliced tail bits,
    /// and appearance sub-object payload data.
    /// </summary>
    public sealed class EmitContext
    {
        // The channel index for this emit.
        public uint Channel;
        // The current channel sequence number.
        public uint ChSequence;
        // True if this bunch is reliable.
        public bool IsReliable = true;
        // True if this is a partial bunch.
        public bool IsPartial;
        // True if this is the initial part of a partial bunch.
        public bool PartialInitial = true;
        // True if this is the final part of a partial bunch.
        public bool PartialFinal = true;
        // True if partial custom exports are final.
        public bool PartialCustomExportsFinal;
        // True if this is a control bunch (NMT opcode, not replication data).
        public bool IsControl;
        // True if this bunch opens a channel.
        public bool BOpen;
        // True if this bunch closes a channel.
        public bool BClose;

        // Explicit package map exports flags.
        public bool ExplicitHasPme;
        public bool HasPmeValue;
        public bool HasMbgValue;

        // The list of export entries for this bunch.
        public List<ExportEntry> PackageMapExports = [];

        // Appearance sub-object payload bits.
        public byte[]? AppearancePayloadBits;
        public uint AppearancePayloadBitCount;
        public uint AppearanceSubObjectIndex = 7;

        // Channel name configuration.
        public bool ChNameIsHardcoded = true;
        public uint ChNameENameIdx = 102;
        public string ChNameString = Empty;
        public int ChNameNumber;
        // When set, the channel name is resolved through FNameResolver (engine EName form only —
        // ParseStaticName's channel-name wire form), overriding ChNameENameIdx/ChNameString when the
        // name maps to a hardcoded EName. This is the human-readable entry point for the generative
        // pipeline (e.g. ChName = "Actor" => EName 102).
        public string? ChName;
    }

    /// <summary>
    /// Runtime spawn state for one actor instance (mirrors ActorRuntime).
    /// Contains NetGUIDs, spawn location/rotation, serialization flags, quantization data,
    /// and dictionaries of root/component property values.
    /// </summary>
    public sealed class ActorRuntime
    {
        // Actor identity NetGUID fields (128-bit split into 3 uint32s).
        public ulong ActorNetGuid;
        public uint ActorServerId;
        public uint ActorRandomizer;
    
        // Archetype (class default object) NetGUID fields.
        public ulong ArchetypeNetGuid;
        public uint ArchetypeServerId;
        public uint ArchetypeRandomizer;
    
        // Level NetGUID fields.
        public ulong LevelNetGuid;
        public uint LevelServerId;
        public uint LevelRandomizer;

        // Spawn position and rotation.
        public Vector3 SpawnLocation;
        public Short3 SpawnRotation;

        // Serialization flags for which fields to include on the wire.
        public bool SerializeLocation;
        public bool SerializeRotation;
        public bool SerializeScale;
        public bool SerializeVelocity;

        // Quantization settings for location.
        public bool QuantizeLocation;
        public int LocationScaledX;
        public int LocationScaledY;
        public int LocationScaledZ;
        public int LocationMaxBits = 24;

        // Root-level property values keyed by handle.
        public Dictionary<uint, SchemaValue> RootValues = new();
    
        // Component-level property values keyed by (componentIndex << 32 | handle).
        public Dictionary<ulong, SchemaValue> ComponentValues = new();

        // Set a root-level property value by handle
        public void SetRoot(uint handle, SchemaValue schemaValue) => RootValues[handle] = schemaValue;
    
        // Set a component-level property value by component index and handle.
        public void SetComponent(int index, uint handle, SchemaValue schemaValue) => ComponentValues[(ulong) index << 32 | handle] = schemaValue;
    }

    /// <summary>
    /// Schema-driven actor bunch builder. Converts ActorSchema + ActorRuntime into UE5 bunch bytes.
    /// Contains wire helpers (WriteIntrepidGuid), property-type emitters, and production methods
    /// (BuildSpawn/BuildDelta/BuildDestroy). SNA vectors (loc/scale/vel) use SpawnHeaderWriter's
    /// IDA-grounded MAIN codec, not the retired bias-grammar.
    /// </summary>
    public sealed class ActorBuilder
    {
        /// <summary>Write an FIntrepidNetworkGUID using IntrepidNetGuid.Write.</summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="networkGuid">The GUID to write.</param>
        private static void WriteIntrepidGuid(Ue5BitWriter writer, FIntrepidNetworkGUID networkGuid) => IntrepidNetGuid.Write(writer, networkGuid);

        /// <summary>
        /// Copy bitCount bits from src starting at srcBitOffset into the writer LSB-first.
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="array">The source byte span.</param>
        /// <param name="srcBitOffset">The starting bit offset in the source.</param>
        /// <param name="bitCount">The number of bits to copy.</param>
        private static void WriteBitRange(Ue5BitWriter writer, ReadOnlySpan<byte> array, int srcBitOffset, int bitCount)
        {
            for (int i = 0; i < bitCount; i++)
            {
                int bp = srcBitOffset + i;
                int bit = (array[bp >> 3] >> (bp & 7)) & 1;
                writer.WriteBit(bit);
            }
        }

        /// <summary>
        /// Write a replication bunch header: control/open/close flags, reliability, channel index,
        /// package map exports, must-be-mapped GUIDs, partial flags, channel name, and bunch data bits.
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="context">The emit context with channel flags and configuration.</param>
        /// <param name="bunchDataBits">The number of bits in the bunch payload (to be written as the final field).</param>
        public static void WriteBunchHeader(Ue5BitWriter writer, EmitContext context, uint bunchDataBits)
        {
            writer.WriteBit(context.IsControl ? 1 : 0);
            if (context.IsControl)
            {
                writer.WriteBit(context.BOpen ? 1 : 0);
                writer.WriteBit(context.BClose ? 1 : 0);
                if (context.BClose)
                {
                    writer.WriteSerializeInt(0u, 7);
                }
            }

            // bIsReplicationPaused
            writer.WriteBit(0);
            writer.WriteBit(context.IsReliable ? 1 : 0);

            writer.WriteSip(context.Channel);

            bool hasPme = context.ExplicitHasPme ? context.HasPmeValue : context.PackageMapExports.Count > 0;
            writer.WriteBit(hasPme ? 1 : 0);
            writer.WriteBit(context.HasMbgValue ? 1 : 0);
            writer.WriteBit(context.IsPartial ? 1 : 0);

            if (context.IsReliable)
            {
                writer.WriteSerializeInt(context.ChSequence, 1024);
            }

            if (context.IsPartial)
            {
                // Client read order (IDA sub_4230D50, T2.5): Initial -> CustomExportsFinal
                // -> Final. Kept in sync with PacketParser.ParseBunchHeader. No emit site
                // currently sets IsPartial, so this branch is unreachable on the live wire.
                writer.WriteBit(context.PartialInitial ? 1 : 0);
                writer.WriteBit(context.PartialCustomExportsFinal ? 1 : 0);
                writer.WriteBit(context.PartialFinal ? 1 : 0);
            }

            bool chNamePresent = context.IsReliable && (!context.IsPartial || context.PartialInitial);
            if (chNamePresent)
            {
                // Prefer the human-readable ChName when it resolves to a hardcoded EName
                // (channel names use ParseStaticName's EName form; e.g. "Actor" => 102).
                if (context.ChName != null && FNameResolver.TryGetHardcodedIndex(context.ChName, out int nameIdx))
                {
                    writer.WriteBit(1);
                    writer.WriteSip((ulong)nameIdx);
                }
                else
                {
                    writer.WriteBit(context.ChNameIsHardcoded ? 1 : 0);
                    if (context.ChNameIsHardcoded)
                    {
                        writer.WriteSip(context.ChNameENameIdx);
                    }
                    else
                    {
                        NmtBuilder.WriteFStringAnsi(writer, context.ChNameString);
                        writer.WriteUInt32((uint)context.ChNameNumber);
                    }
                }
            }

            writer.WriteSerializeInt(bunchDataBits, 1024 * 8);
        }

        /// <summary>
        /// Write a V3 outermost content-block header for a CHANNEL-ACTOR (non-sub-object)
        /// block: [bOutermostEnd=0][bIsChannelActor=1][SIP(numPayloadBits)], then the inner
        /// payload bits. No trailing end marker — AOC reads [bOutermostEnd][bIsChannelActor]
        /// first and, once the inner is consumed, exits the block loop with zero bits left.
        /// Mirrors C++ v3_end_content_block (property_update_bunch_builder.cpp:810-847) and the
        /// actor-open terminator in BuildSpawn. Used by PossessionBunch.Build to wrap the
        /// ClientRestart / ClientInitializeCharacter / PC.PlayerState-link inner payload.
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="inner">The pre-built inner payload (already bit-aligned).</param>
        public static void WriteV3ChannelActorBlock(Ue5BitWriter writer, Ue5BitWriter inner)
        {
            writer.WriteBit(1); // bHasRepLayout = 1 (actor-root WITH layout)
            writer.WriteBit(1); // bIsChannelActor = 1
            writer.WriteSip((uint)inner.BitPosition);
            WriteBitRange(writer, inner.RawBytes, 0, (int)inner.BitPosition);
        }

        internal static int ComputeByteAlignmentPad(EmitContext context, uint payloadBits)
        {
            Ue5BitWriter headerTemp = new Ue5BitWriter(128);
            WriteBunchHeader(headerTemp, context, payloadBits);
            int headerBits = headerTemp.BitPosition;
            return (8 - ((headerBits + (int)payloadBits) % 8)) % 8;
        }

        /// <summary>
        /// Serialize a new actor: actor NetGUID + archetype NetGUID + level NetGUID + location
        /// (SpawnHeaderWriter MAIN codec) + rotation (compressed short) + scale + velocity, then the
        /// 113-bit SNA-caller residual. Emission order matches SpawnHeaderReader (loc → rot-has →
        /// scale-has → vel-has → residual). Rotation keeps WriteCompressedShort, which diverges from
        /// the reader's sub_14436C0 quant (flag[1]+16b) for |v|&lt;128 values; rot has=0 in the fixture
        /// so the divergence is unverifiable and documented rather than fixed.
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="runtime">The actor runtime state.</param>
        public static void WriteSerializeNewActor(Ue5BitWriter writer, ActorRuntime runtime)
        {
            FIntrepidNetworkGUID actor = new()
            {
                ObjectId = runtime.ActorNetGuid,
                ServerId = runtime.ActorServerId,
                Randomizer = runtime.ActorRandomizer,
            };
        
            WriteIntrepidGuid(writer, actor);

            FIntrepidNetworkGUID archetype = new()
            {
                ObjectId = runtime.ArchetypeNetGuid != 0 ? runtime.ArchetypeNetGuid : 0,
                ServerId = runtime.ArchetypeServerId,
                Randomizer = runtime.ArchetypeRandomizer,
            };
        
            WriteIntrepidGuid(writer, archetype);

            FIntrepidNetworkGUID level = new()
            {
                ObjectId = runtime.LevelNetGuid != 0 ? runtime.LevelNetGuid : 0,
                ServerId = runtime.LevelServerId,
                Randomizer = runtime.LevelRandomizer,
            };
        
            WriteIntrepidGuid(writer, level);

            bool hasLoc = runtime.SerializeLocation
                          || runtime.SpawnLocation.X != 0 || runtime.SpawnLocation.Y != 0 || runtime.SpawnLocation.Z != 0
                          || runtime.QuantizeLocation;

            // Location uses the IDA-grounded MAIN codec (SpawnHeaderWriter.WriteVector): prefix
            // SerializeInt(128) with v7/numBits + 2's-complement scaled comps (cm × 10). The old
            // WritePackedVector bias-grammar was structurally incompatible with the client.
            if (runtime.QuantizeLocation)
            {
                double lx = runtime.LocationScaledX / SpawnHeaderWriter.VectorScale;
                double ly = runtime.LocationScaledY / SpawnHeaderWriter.VectorScale;
                double lz = runtime.LocationScaledZ / SpawnHeaderWriter.VectorScale;
                SpawnHeaderWriter.WriteVector(writer, has: true, quantize: true,
                    lx, ly, lz, runtime.LocationMaxBits, useScale: true);
            }
            else
            {
                SpawnHeaderWriter.WriteVector(writer, hasLoc, quantize: false,
                    runtime.SpawnLocation.X, runtime.SpawnLocation.Y, runtime.SpawnLocation.Z, 0, useScale: false);
            }

            bool hasRot = runtime.SerializeRotation
                          || runtime.SpawnRotation.Pitch != 0 || runtime.SpawnRotation.Yaw != 0 || runtime.SpawnRotation.Roll != 0;
        
            writer.WriteBit(hasRot ? 1 : 0);
        
            if (hasRot)
            {
                WriteCompressedShort(writer, runtime.SpawnRotation.Pitch);
                WriteCompressedShort(writer, runtime.SpawnRotation.Yaw);
                WriteCompressedShort(writer, runtime.SpawnRotation.Roll);
            }

            writer.WriteBit(runtime.SerializeScale ? 1 : 0);

            if (runtime.SerializeScale)
            {
                SpawnHeaderWriter.WriteVector(writer, has: true, quantize: true, 0, 0, 0, 24, useScale: false);
            }

            writer.WriteBit(runtime.SerializeVelocity ? 1 : 0);

            if (runtime.SerializeVelocity)
            {
                SpawnHeaderWriter.WriteVector(writer, has: true, quantize: true, 0, 0, 0, 20, useScale: false);
            }

            // No SNA-caller residual: the genuine PC-spawn capture has the V3 content-block loop
            // begin immediately after the transform's rot/scale/vel has-bits, so SpawnTailResidualBits
            // is 0 (see SpawnHeaderWriter). This call is the single source of truth that emits nothing.
            SpawnHeaderWriter.WriteSpawnTailResidual(writer);
        }

        /// <summary>Write a double as 64 bits (BitConverter.DoubleToInt64Bits).</summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="doubleValue">The double value.</param>
        private static void WriteDouble(Ue5BitWriter writer, double doubleValue)
        {
            long raw = BitConverter.DoubleToInt64Bits(doubleValue);
            writer.WriteBits((ulong) raw, 64);
        }

        /// <summary>
        /// Write a UE5 compressed short: 1-bit flag (8-bit vs 16-bit) followed by the value.
        /// Values in [-128, 127] are encoded as 8 LSB bits; others as full 16-bit ushort.
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="shortValue">The short value.</param>
        private static void WriteCompressedShort(Ue5BitWriter writer, short shortValue)
        {
            bool bShort = shortValue is < -128 or > 127;
        
            writer.WriteBit(bShort ? 1 : 0);
        
            if (bShort)
            {
                writer.WriteUInt16((ushort)shortValue);
            }
            else
            {
                byte v8 = (byte)(sbyte)shortValue;
                for (int i = 0; i < 8; i++) writer.WriteBit((v8 >> i) & 1);
            }
        }

        /// <summary>
        /// Write a content block: property handles + serialized values for root or component properties.
        /// Skips properties with zero-length encoding.
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="isActor">True if this is the actor root (not a sub-object).</param>
        /// <param name="subObjectNetGuid">The sub-object NetGUID (ignored for root-level blocks).</param>
        /// <param name="props">The list of property schemas to write.</param>
        /// <param name="values">The dictionary of property values keyed by handle.</param>
        private static void WriteContentBlock(Ue5BitWriter writer, bool isActor, ulong subObjectNetGuid, List<PropertySchema> props, Dictionary<uint, SchemaValue> values)
        {
            foreach (PropertySchema prop in props)
            {
                if (!values.TryGetValue(prop.Handle, out SchemaValue? value)) { continue; }

                Ue5BitWriter bitWriter = new Ue5BitWriter(64);
                EmitProperty(prop, value, bitWriter);
            
                if (bitWriter.BitPosition == 0) { continue; }

                writer.WriteUInt32(prop.Handle);
                WriteBitRange(writer, bitWriter.RawBytes, 0, bitWriter.BitPosition);
            }
        }

        /// <summary>
        /// Write a V3-style stably-named sub-object: bHasRepLayout=1 + bIsChannelActor=0 + subGuid(SIP)
        /// + bStablyNamed=[stable] + (if stable: numPayloadBits(SIP) + payload bits).
        /// When stable=0, no payload field follows (matching captured [1][0] subGuid=1 stable=0 blocks).
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="subGuid">The sub-object NetGUID.</param>
        /// <param name="stable">True if this is a stably-named sub-object with a payload size field.</param>
        /// <param name="payloadBits">The sub-object payload bytes (used only when stable=true).</param>
        /// <param name="numPayloadBits">The number of payload bits (used only when stable=true).</param>
        private static void WriteV3SubObjectStablyNamed(Ue5BitWriter writer, ulong subGuid, bool stable, ReadOnlySpan<byte> payloadBits = default, uint numPayloadBits = 0)
        {
            writer.WriteBit(1); // bHasRepLayout = 1
            writer.WriteBit(0); // bIsChannelActor = 0
            writer.WriteSip(subGuid);
            writer.WriteBit(stable ? 1 : 0);
            if (stable && numPayloadBits > 0 && payloadBits.Length > 0)
            {
                writer.WriteSip(numPayloadBits);
                WriteBitRange(writer, payloadBits, 0, (int)numPayloadBits);
            }
        }

        /// <summary>
        /// Write a V3-style dynamically-created sub-object: bHasRepLayout=0 + bIsChannelActor=0 + subGuid(SIP)
        /// + bStablyNamed=0 + bIsDynamic=0 + classObjId(SIP) + bHasPayload=1 + numPayloadBits(SIP) + payload bits.
        /// </summary>
        /// <param name="writer">The bit writer.</param>
        /// <param name="subGuid">The sub-object NetGUID.</param>
        /// <param name="classObjId">The class object ID (SIP-encoded).</param>
        /// <param name="payloadBits">The sub-object payload bits.</param>
        /// <param name="numPayloadBits">The number of payload bits.</param>
        private static void WriteV3SubObjectCreationDynamic(Ue5BitWriter writer, ulong subGuid, ulong classObjId, ReadOnlySpan<byte> payloadBits, uint numPayloadBits)
        {
            writer.WriteBit(0);
            writer.WriteBit(0);
            writer.WriteSip(subGuid);
            writer.WriteBit(0);
            writer.WriteBit(0);
            writer.WriteSip(classObjId);
            writer.WriteBit(1);
            writer.WriteSip(numPayloadBits);
            if (numPayloadBits > 0 && payloadBits.Length > 0)
            {
                WriteBitRange(writer, payloadBits, 0, (int) numPayloadBits);
            }
        }

        // ── Property-type emitters (public for testing) ──

        /// <summary>
        /// Emit a single property value to the bit writer based on its PropType.
        /// Handles all 21 property types: Bool, UInt8..UInt64, Int8..Int64, Float, Double, FString,
        /// FName, FVector, FRotator, FQuat, NetGUID, ByteArray, CustomDelta, FGuid, Enum.
        /// </summary>
        /// <param name="property">The property schema defining the type and encoding hints.</param>
        /// <param name="value">The SchemaValue containing the actual value.</param>
        /// <param name="writer">The bit writer to emit to.</param>
        public static void EmitProperty(PropertySchema property, SchemaValue value, Ue5BitWriter writer)
        {
            switch (property.Type)
            {
                case PropType.Bool:
                    writer.WriteBit(value.Bool ? 1 : 0);
                    break;
                case PropType.UInt8:
                    writer.WriteUInt8((byte) value.ULong);
                    break;
                case PropType.UInt16:
                    writer.WriteUInt16((ushort) value.ULong);
                    break;
                case PropType.UInt32:
                    writer.WriteUInt32((uint) value.ULong);
                    break;
                case PropType.UInt64:
                    writer.WriteUInt64(value.ULong);
                    break;
                case PropType.Int8:
                case PropType.Int16:
                case PropType.Int32:
                    writer.WriteUInt32((uint) value.Int);
                    break;
                case PropType.Int64:
                    writer.WriteUInt64((ulong) value.Int);
                    break;
                case PropType.Float:
                {
                    uint u = BitConverter.SingleToUInt32Bits((float) value.Float);
                    writer.WriteUInt32(u);
                }
                    break;
                case PropType.Double:
                    WriteDouble(writer, value.Float);
                    break;
                case PropType.FString:
                    NmtBuilder.WriteFStringAnsi(writer, value.StringValue);
                    break;
                case PropType.FName:
                    // Property-value FName: route through FNameResolver.Write — the exact inverse of
                    // FNameResolver.ReadFName and of UE5's generic FName::Serialize (isHardcoded bit
                    // + SIP for engine/hardcoded names, FString + 32-bit number for pool names). This
                    // wires the dictionary into the WRITE (emit) pipeline too. The resolved name is
                    // available for diagnostics via FNameResolver.Resolve((int)value.ULong); an emitter
                    // that holds a name instead of an index resolves it via FNameResolver.TryGetIndex.
                    FNameResolver.Write(writer, (int)value.ULong);
                    break;
                case PropType.FVector:
                {
                    uint u = BitConverter.SingleToUInt32Bits(value.Vector.X); writer.WriteUInt32(u);
                    u = BitConverter.SingleToUInt32Bits(value.Vector.Y); writer.WriteUInt32(u);
                    u = BitConverter.SingleToUInt32Bits(value.Vector.Z); writer.WriteUInt32(u);
                }
                    break;
                case PropType.FRotator:
                    writer.WriteBit(1);
                
                    writer.WriteBit(value.Rotation.Pitch != 0 ? 1 : 0);
                
                    if (value.Rotation.Pitch != 0)
                    {
                        writer.WriteUInt16((ushort)value.Rotation.Pitch);
                    }
                
                    writer.WriteBit(value.Rotation.Yaw != 0 ? 1 : 0);
                
                    if (value.Rotation.Yaw != 0)
                    {
                        writer.WriteUInt16((ushort)value.Rotation.Yaw);
                    }
                
                    writer.WriteBit(value.Rotation.Roll != 0 ? 1 : 0);
                
                    if (value.Rotation.Roll != 0)
                    {
                        writer.WriteUInt16((ushort)value.Rotation.Roll);
                    }
                    break;
                case PropType.FQuat:
                {
                    float[] q = [0f, 0f, 0f, 1f];
                    foreach (float f in q)
                    {
                        uint u = BitConverter.SingleToUInt32Bits(f);
                        writer.WriteUInt32(u);
                    }
                }
                    break;
                case PropType.NetGUID:
                {
                    uint objLo = (uint)(value.NetGuid & 0xFFFFFFFFUL);
                    uint objHi = (uint)(value.NetGuid >> 32);
                    writer.WriteUInt32(objLo);
                    writer.WriteUInt32(objHi);
                    writer.WriteUInt32(value.NetGuidServerId);
                    writer.WriteUInt32(value.NetGuidRandomizer);
                }
                    break;
                case PropType.FGuid:
                    foreach (byte b in value.GuidValue)
                    {
                        writer.WriteUInt8(b);
                    }
                    break;
                case PropType.Enum:
                    writer.WriteUInt8(value.EnumValue);
                    break;
                case PropType.ByteArray:
                {
                    if (value.Bytes.Length >= 0xFFFF)
                    {
                        throw new InvalidOperationException("ByteArray too large for uint16 prefix");
                    }
                    
                    writer.WriteSip((ulong)value.Bytes.Length);
                    foreach (byte b in value.Bytes)
                    {
                        writer.WriteUInt8(b);
                    }
                }
                    break;
                case PropType.CustomDelta:
                    writer.WriteUInt32((uint)value.Bytes.Length);
                    foreach (byte b in value.Bytes)
                    {
                        writer.WriteUInt8(b);
                    }
                    break;
                case PropType.ObjectRef:
                    ObjectRefCodec.WriteNew(writer, value.ObjectRefId);
                    break;
            }
        }

        // ── Public builder methods ──

        /// <summary>
        /// Build a full spawn bunch: package map exports + SerializeNewActor (actor/archetype/level GUIDs, location, rotation, scale, velocity)
        /// + spliced tail or content blocks (root properties + component properties) + appearance sub-object handling.
        /// Returns the total bits written.
        /// </summary>
        /// <param name="schema">The ActorSchema defining the property layout.</param>
        /// <param name="runtime">The ActorRuntime with spawn state and property values.</param>
        /// <param name="context">The emit context with channel flags and configuration.</param>
        /// <param name="outW">The output bit writer.</param>
        /// <returns>The total number of bits written to outW.</returns>
        public int BuildSpawn(ActorSchema schema, ActorRuntime runtime, EmitContext context, Ue5BitWriter outW)
        {
            int start = outW.BitPosition;
            Ue5BitWriter payload = new Ue5BitWriter(2048);

            if (context.PackageMapExports.Count > 0)
            {
                PackageMapExporter.WriteExportSection(payload, context.PackageMapExports.ToArray());
            }

            WriteSerializeNewActor(payload, runtime);

            // The payload ends right after SNA for empty-content actor-opens.
            // Use exact payload bits in the BDB header — no alignment padding.
            // Padding bits inside the reader are read by the content-block parser
            // as content block headers, eventually hitting handle 0 → close.
            // This matches the C++ default path (actor_builder.cpp, need_trailing=false
            // when components.empty()).

            uint bunchDataBitsFinal = (uint) payload.BitPosition;
            WriteBunchHeader(outW, context, bunchDataBitsFinal);
            WriteBitRange(outW, payload.RawBytes, 0, (int) bunchDataBitsFinal);
            return outW.BitPosition - start;
        }

        /// <summary>
        /// Build a spawn bunch with an embedded possession V3 block after SNA.
        /// Generates export section + SNA (same as BuildSpawn), then appends a
        /// V3 channel-actor block ([1][1]) containing a stably-named sub-object
        /// ([1][0], subGuid=0 / null) whose payload is the AOC-intrepid
        /// field-command stream (ClientRestart handle 45, CIC handle 142,
        /// PlayerState-link handle 13). Mirrors the real AOC server where
        /// ClientRestart fires during PC ActorOpen processing, before
        /// Pawn/PlayerState channels open.
        /// </summary>
        public int BuildSpawnWithPossession(ActorSchema schema, ActorRuntime runtime, EmitContext context,
            Ue5BitWriter possessionInner, Ue5BitWriter outW)
        {
            int start = outW.BitPosition;
            Ue5BitWriter payload = new Ue5BitWriter(2048);

            if (context.PackageMapExports.Count > 0)
            {
                PackageMapExporter.WriteExportSection(payload, context.PackageMapExports.ToArray());
            }

            WriteSerializeNewActor(payload, runtime);

            // Wrap possession inner in [1][0] stably-named null sub-object (subGuid=0),
            // then wrap that in a [1][1] V3 channel-actor block.
            // The null sub-object pattern matches the captured tail which wraps
            // AOC-intrepid field commands (ClientRestart / CIC / PlayerState link)
            // inside a sub-object content block so the V3 reader does not
            // misinterpret them as raw RepLayout/RPC commands.
            Ue5BitWriter subObjPayload = new Ue5BitWriter(512);
            WriteV3SubObjectStablyNamed(subObjPayload,
                subGuid: 0, stable: true,
                payloadBits: possessionInner.RawBytes,
                numPayloadBits: (uint)possessionInner.BitPosition);
            WriteV3ChannelActorBlock(payload, subObjPayload);

            // V3 end marker: [bhr=0][bica=1][SIP(0)]
            payload.WriteBit(0);
            payload.WriteBit(1);
            payload.WriteSip(0);

            uint bunchDataBitsFinal = (uint) payload.BitPosition;
            WriteBunchHeader(outW, context, bunchDataBitsFinal);
            WriteBitRange(outW, payload.RawBytes, 0, (int) bunchDataBitsFinal);
            return outW.BitPosition - start;
        }

        /// <summary>
        /// Build a spawn bunch with captured V3 content blocks spliced after SNA.
        /// Generates export section + SNA (same as BuildSpawn), then appends the
        /// captured V3 block bytes verbatim (with GUIDs already substituted).
        /// Used by the structural re-emitter path (V3BlockSplicer).
        /// </summary>
        public int BuildSpawnWithCapturedV3(ActorSchema schema, ActorRuntime runtime, EmitContext context,
            byte[] v3Blocks, int v3BlockBits, Ue5BitWriter outW)
        {
            int start = outW.BitPosition;
            Ue5BitWriter payload = new Ue5BitWriter(2048);

            if (context.PackageMapExports.Count > 0)
            {
                PackageMapExporter.WriteExportSection(payload, context.PackageMapExports.ToArray());
            }

            WriteSerializeNewActor(payload, runtime);

            // Append captured V3 content blocks after SNA (GUIDs already substituted).
            for (int i = 0; i < v3BlockBits; i++)
            {
                int bit = (v3Blocks[i >> 3] >> (i & 7)) & 1;
                payload.WriteBit(bit);
            }

            uint bunchDataBitsFinal = (uint) payload.BitPosition;
            WriteBunchHeader(outW, context, bunchDataBitsFinal);
            WriteBitRange(outW, payload.RawBytes, 0, (int) bunchDataBitsFinal);
            return outW.BitPosition - start;
        }

        /// <summary>
        /// Render only the bunch header + export section + SerializeNewActor (the
        /// portion we generate byte-faithfully), without content blocks or a
        /// spliced tail. Used by the Pawn spawn test and PlayerPawnSplicer to
        /// isolate the verifiable generation from the not-yet-understood
        /// RepLayout tail.
        /// </summary>
        public byte[] BuildSpawnPrefix(ActorSchema schema, ActorRuntime runtime, EmitContext context)
        {
            Ue5BitWriter writer = new Ue5BitWriter(2048);
            Ue5BitWriter payload = new Ue5BitWriter(2048);
        
            if (context.PackageMapExports.Count > 0)
            {
                PackageMapExporter.WriteExportSection(payload, context.PackageMapExports.ToArray());
            }
        
            WriteSerializeNewActor(payload, runtime);
            uint bunchDataBits = (uint) payload.BitPosition;
            WriteBunchHeader(writer, context, bunchDataBits);
            WriteBitRange(writer, payload.RawBytes, 0, (int) bunchDataBits);
            return writer.ToArray();
        }

        /// <summary>
        /// Build a property delta bunch (deferred — not yet implemented).
        /// Returns 0 bits. Deferred to a later session (replication tick).
        /// </summary>
        /// <param name="schema">The ActorSchema defining the property layout.</param>
        /// <param name="runtime">The ActorRuntime with current property values.</param>
        /// <param name="changedRootHandles">The list of root property handles that changed.</param>
        /// <param name="context">The emit context.</param>
        /// <param name="writer">The output bit writer.</param>
        /// <returns>0 (deferred — not yet implemented).</returns>
        public int BuildDelta(ActorSchema schema, ActorRuntime runtime, List<uint> changedRootHandles, EmitContext context, Ue5BitWriter writer)
        {
            // Deferred to a later session (replication tick).
            return 0;
        }

        /// <summary>
        /// Build a destroy bunch: control + close flags + channel + sequence + zero data bits.
        /// Returns the total bits written.
        /// </summary>
        /// <param name="context">The emit context with channel and sequence info.</param>
        /// <param name="writer">The output bit writer.</param>
        /// <returns>The total number of bits written to outW.</returns>
        public int BuildDestroy(EmitContext context, Ue5BitWriter writer)
        {
            int start = writer.BitPosition;
            // bControl
            writer.WriteBit(1);
            // bOpen
            writer.WriteBit(0);
            // bClose
            writer.WriteBit(1);
            writer.WriteSerializeInt(0u, 15);
            // bIsReplicationPaused
            writer.WriteBit(0);
            // bReliable
            writer.WriteBit(1);
            writer.WriteSip(context.Channel);
            // bHasPackageMapExports
            writer.WriteBit(0);
            // bHasMustBeMappedGUIDs
            writer.WriteBit(0);
            // bPartial
            writer.WriteBit(0);
            writer.WriteSerializeInt(context.ChSequence, 1024);
            // BunchDataBits = 0
            writer.WriteSerializeInt(0u, 1024 * 8);
            return writer.BitPosition - start;
        }
    }
}
