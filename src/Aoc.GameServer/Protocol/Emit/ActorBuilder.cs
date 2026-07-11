// Phase D — schema-driven actor bunch builder (port of protocol/emit/actor_builder.{h,cpp}).
// Turns (ActorSchema + ActorRuntime) into UE5 bunch bytes. Three production
// methods: BuildSpawn (full actor open), BuildDelta (property delta, deferred),
// BuildDestroy (close). Session G uses byte-splicing for the RepLayout tails we
// have not yet reverse-engineered.

using System.Text;
using Aoc.Protocol.Wire;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>UE5-compressed-short rotation (quantized representation).</summary>
public struct FRotator
{
    public short Pitch;
    public short Yaw;
    public short Roll;
}

/// <summary>Float vector (3 components).</summary>
public struct FVector3
{
    public float X;
    public float Y;
    public float Z;
}

/// <summary>Runtime value for a schema property (mirrors protocol/emit/schema_value.h).</summary>
public sealed class SchemaValue
{
    public PropType Type = PropType.UInt32;
    public bool B;
    public ulong U;
    public long I;
    public double F;
    public string Str = "";
    public FVector3 Vec;
    public FRotator Rot;
    public ulong NetGuid;
    public byte[] Bytes = System.Array.Empty<byte>();

    public static SchemaValue Bool(bool v) => new() { Type = PropType.Bool, B = v };
    public static SchemaValue U8(byte v) => new() { Type = PropType.UInt8, U = v };
    public static SchemaValue U16(ushort v) => new() { Type = PropType.UInt16, U = v };
    public static SchemaValue U32(uint v) => new() { Type = PropType.UInt32, U = v };
    public static SchemaValue U64(ulong v) => new() { Type = PropType.UInt64, U = v };
    public static SchemaValue I32(int v) => new() { Type = PropType.Int32, I = v };
    public static SchemaValue Float(float v) => new() { Type = PropType.Float, F = v };
    public static SchemaValue FString(string v) => new() { Type = PropType.FString, Str = v };
    public static SchemaValue OfNetGuid(ulong v) => new() { Type = PropType.NetGUID, NetGuid = v };
    public static SchemaValue FVector(float x, float y, float z)
        => new() { Type = PropType.FVector, Vec = new FVector3 { X = x, Y = y, Z = z } };
    public static SchemaValue FRotator(short p, short y, short r)
        => new() { Type = PropType.FRotator, Rot = new FRotator { Pitch = p, Yaw = y, Roll = r } };
    public static SchemaValue OfBytes(byte[] v) => new() { Type = PropType.ByteArray, Bytes = v };
    public static SchemaValue CustomDelta(byte[] v) => new() { Type = PropType.CustomDelta, Bytes = v };
}

/// <summary>Per-emit context — client-specific details the builder needs (mirrors EmitContext).</summary>
public sealed class EmitContext
{
    public uint Channel;
    public uint ChSequence;
    public bool IsReliable = true;
    public bool IsPartial;
    public bool PartialInitial = true;
    public bool PartialFinal = true;
    public bool PartialCustomExportsFinal;
    public bool IsControl;
    public bool BOpen;
    public bool BClose;

    public bool SpliceFullPayload;

    public bool ExplicitHasPme;
    public bool HasPmeValue;
    public bool HasMbgValue;

    public List<ExportEntry> PackageMapExports = new();

    public byte[]? SplicedTailBits;
    public int SplicedTailBitCount;

    public byte[]? AppearancePayloadBits;
    public uint AppearancePayloadBitCount;
    public uint AppearanceSubobjectIndex = 7;

    public bool ChNameIsHardcoded = true;
    public uint ChNameEnameIdx = 102;
    public string ChNameString = "";
    public int ChNameNumber;
}

/// <summary>Runtime spawn state for one actor instance (mirrors ActorRuntime).</summary>
public sealed class ActorRuntime
{
    public ulong ActorNetGuid;
    public uint ActorServerId;
    public uint ActorRandomizer;
    public ulong ArchetypeNetGuid;
    public uint ArchetypeServerId;
    public uint ArchetypeRandomizer;
    public ulong LevelNetGuid;
    public uint LevelServerId;
    public uint LevelRandomizer;

    public FVector3 SpawnLocation;
    public FRotator SpawnRotation;

    public bool SerializeLocation;
    public bool SerializeRotation;
    public bool SerializeScale;
    public bool SerializeVelocity;

    public bool QuantizeLocation;
    public int LocationScaledX;
    public int LocationScaledY;
    public int LocationScaledZ;
    public int LocationMaxBits = 24;

    public Dictionary<uint, SchemaValue> RootValues = new();
    public Dictionary<ulong, SchemaValue> ComponentValues = new();

    public void SetRoot(uint handle, SchemaValue v) => RootValues[handle] = v;
    public void SetComponent(int ci, uint handle, SchemaValue v)
        => ComponentValues[(ulong)ci << 32 | handle] = v;
}

public sealed class ActorBuilder
{
    // ── Wire helpers (mirror actor_builder.cpp anonymous namespace) ──

    private static uint CeilLogTwo(uint n)
    {
        if (n <= 1) return 0;
        uint k = 0, v = n - 1;
        while (v != 0) { v >>= 1; k++; }
        return k;
    }

    private static void WriteSerializeIntBits(Ue5BitWriter w, uint value, uint maxValue)
    {
        uint numBits = CeilLogTwo(maxValue);
        if (numBits == 0) return;
        w.WriteSerializeInt(value, maxValue);
    }

    private static void WritePackedVector(Ue5BitWriter w, int ix, int iy, int iz, int maxBitsPerComponent)
    {
        ulong Abs(long v) => v < 0 ? (ulong)(-v) : (ulong)v;
        ulong ax = Abs(ix), ay = Abs(iy), az = Abs(iz);
        ulong maxAbs = Math.Max(ax, Math.Max(ay, az));
        uint bits = CeilLogTwo((uint)(maxAbs + 1)) + 1;
        if (bits > (uint)maxBitsPerComponent) bits = (uint)maxBitsPerComponent;

        WriteSerializeIntBits(w, bits, (uint)maxBitsPerComponent + 1);

        ulong bias = 1UL << (int)(bits - 1);
        ulong mask = bits == 64 ? ~0UL : ((1UL << (int)bits) - 1);
        void WriteComponent(int v)
        {
            long biased = (long)v + (long)bias;
            ulong encoded = (ulong)biased & mask;
            w.WriteBits(encoded, (int)bits);
        }
        WriteComponent(ix);
        WriteComponent(iy);
        WriteComponent(iz);
    }

    private static void WriteIntrepidGuid(Ue5BitWriter w, FIntrepidNetworkGUID g)
        => IntrepidNetGuid.Write(w, g);

    private static void WriteBitRange(Ue5BitWriter w, ReadOnlySpan<byte> src, int srcBitOffset, int bitCount)
    {
        for (int i = 0; i < bitCount; i++)
        {
            int bp = srcBitOffset + i;
            int bit = (src[bp >> 3] >> (bp & 7)) & 1;
            w.WriteBit(bit);
        }
    }

    public static void WriteBunchHeader(Ue5BitWriter w, EmitContext ctx, uint bunchDataBits)
    {
        w.WriteBit(ctx.IsControl ? 1 : 0);
        if (ctx.IsControl)
        {
            w.WriteBit(ctx.BOpen ? 1 : 0);
            w.WriteBit(ctx.BClose ? 1 : 0);
            if (ctx.BClose) w.WriteSerializeInt(0u, 7);
        }

        w.WriteBit(0); // bIsReplicationPaused
        w.WriteBit(ctx.IsReliable ? 1 : 0);

        w.WriteSip(ctx.Channel);

        bool hasPme = ctx.ExplicitHasPme ? ctx.HasPmeValue : ctx.PackageMapExports.Count > 0;
        w.WriteBit(hasPme ? 1 : 0);
        w.WriteBit(ctx.HasMbgValue ? 1 : 0);
        w.WriteBit(ctx.IsPartial ? 1 : 0);

        if (ctx.IsReliable) w.WriteSerializeInt(ctx.ChSequence, 1024);

        if (ctx.IsPartial)
        {
            w.WriteBit(ctx.PartialInitial ? 1 : 0);
            w.WriteBit(ctx.PartialCustomExportsFinal ? 1 : 0);
            w.WriteBit(ctx.PartialFinal ? 1 : 0);
        }

        bool chNamePresent = ctx.IsReliable && (!ctx.IsPartial || ctx.PartialInitial);
        if (chNamePresent)
        {
            w.WriteBit(ctx.ChNameIsHardcoded ? 1 : 0);
            if (ctx.ChNameIsHardcoded)
                w.WriteSip(ctx.ChNameEnameIdx);
            else
            {
                NmtBuilder.WriteFStringAnsi(w, ctx.ChNameString);
                w.WriteUInt32((uint)ctx.ChNameNumber);
            }
        }

        w.WriteSerializeInt(bunchDataBits, 1024 * 8);
    }

    private static void WriteSerializeNewActor(Ue5BitWriter w, ActorRuntime rt)
    {
        FIntrepidNetworkGUID actor = new()
        {
            ObjectId = rt.ActorNetGuid,
            ServerId = rt.ActorServerId,
            Randomizer = rt.ActorRandomizer,
        };
        WriteIntrepidGuid(w, actor);

        FIntrepidNetworkGUID archetype = new()
        {
            ObjectId = rt.ArchetypeNetGuid != 0 ? rt.ArchetypeNetGuid : 0,
            ServerId = rt.ArchetypeServerId,
            Randomizer = rt.ArchetypeRandomizer,
        };
        WriteIntrepidGuid(w, archetype);

        FIntrepidNetworkGUID level = new()
        {
            ObjectId = rt.LevelNetGuid != 0 ? rt.LevelNetGuid : 0,
            ServerId = rt.LevelServerId,
            Randomizer = rt.LevelRandomizer,
        };
        WriteIntrepidGuid(w, level);

        bool hasLoc = rt.SerializeLocation
            || rt.SpawnLocation.X != 0 || rt.SpawnLocation.Y != 0 || rt.SpawnLocation.Z != 0
            || rt.QuantizeLocation;
        w.WriteBit(hasLoc ? 1 : 0);
        if (hasLoc)
        {
            w.WriteBit(rt.QuantizeLocation ? 1 : 0);
            if (rt.QuantizeLocation)
                WritePackedVector(w, rt.LocationScaledX, rt.LocationScaledY, rt.LocationScaledZ, rt.LocationMaxBits);
            else
            {
                WriteDouble(w, rt.SpawnLocation.X);
                WriteDouble(w, rt.SpawnLocation.Y);
                WriteDouble(w, rt.SpawnLocation.Z);
            }
        }

        bool hasRot = rt.SerializeRotation
            || rt.SpawnRotation.Pitch != 0 || rt.SpawnRotation.Yaw != 0 || rt.SpawnRotation.Roll != 0;
        w.WriteBit(hasRot ? 1 : 0);
        if (hasRot)
        {
            WriteCompressedShort(w, rt.SpawnRotation.Pitch);
            WriteCompressedShort(w, rt.SpawnRotation.Yaw);
            WriteCompressedShort(w, rt.SpawnRotation.Roll);
        }

        w.WriteBit(rt.SerializeScale ? 1 : 0);
        if (rt.SerializeScale) WritePackedVector(w, 0, 0, 0, 24);

        w.WriteBit(rt.SerializeVelocity ? 1 : 0);
        if (rt.SerializeVelocity) WritePackedVector(w, 0, 0, 0, 20);
    }

    private static void WriteDouble(Ue5BitWriter w, double d)
    {
        long raw = BitConverter.DoubleToInt64Bits(d);
        w.WriteBits((ulong)raw, 64);
    }

    private static void WriteCompressedShort(Ue5BitWriter w, short v)
    {
        bool bShort = v < -128 || v > 127;
        w.WriteBit(bShort ? 1 : 0);
        if (bShort)
        {
            w.WriteUInt16((ushort)v);
        }
        else
        {
            byte v8 = (byte)(sbyte)v;
            for (int i = 0; i < 8; i++) w.WriteBit((v8 >> i) & 1);
        }
    }

    private static void WriteContentBlock(Ue5BitWriter w, bool isActor, ulong subobjectNetGuid,
        List<PropertySchema> props, Dictionary<uint, SchemaValue> values)
    {
        foreach (var prop in props)
        {
            if (!values.TryGetValue(prop.Handle, out var value)) continue;

            var tmp = new Ue5BitWriter(64);
            EmitProperty(prop, value, tmp);
            if (tmp.BitPosition == 0) continue;

            w.WriteUInt32(prop.Handle);
            WriteBitRange(w, tmp.RawBytes, 0, tmp.BitPosition);
        }
    }

    private static void WriteV3SubobjectStablyNamed(Ue5BitWriter w, ulong subGuid,
        ReadOnlySpan<byte> payloadBits, uint numPayloadBits)
    {
        w.WriteBit(1); // bHasRepLayout = 1 (explicit size)
        w.WriteBit(0); // bIsChannelActor = 0 (subobject)
        w.WriteSip(subGuid);
        w.WriteBit(1); // bStablyNamed = 1
        w.WriteSip(numPayloadBits);
        if (numPayloadBits > 0 && payloadBits.Length > 0)
            WriteBitRange(w, payloadBits, 0, (int)numPayloadBits);
    }

    private static void WriteV3SubobjectCreationDynamic(Ue5BitWriter w, ulong subGuid, ulong classObjId,
        ReadOnlySpan<byte> payloadBits, uint numPayloadBits)
    {
        w.WriteBit(0);
        w.WriteBit(0);
        w.WriteSip(subGuid);
        w.WriteBit(0);
        w.WriteBit(0);
        w.WriteSip(classObjId);
        w.WriteBit(1);
        w.WriteSip(numPayloadBits);
        if (numPayloadBits > 0 && payloadBits.Length > 0)
            WriteBitRange(w, payloadBits, 0, (int)numPayloadBits);
    }

    // ── Property-type emitters (public for testing) ──

    public static void EmitProperty(PropertySchema prop, SchemaValue value, Ue5BitWriter w)
    {
        switch (prop.Type)
        {
            case PropType.Bool:
                w.WriteBit(value.B ? 1 : 0);
                break;
            case PropType.UInt8:
                w.WriteUInt8((byte)value.U);
                break;
            case PropType.UInt16:
                w.WriteUInt16((ushort)value.U);
                break;
            case PropType.UInt32:
                w.WriteUInt32((uint)value.U);
                break;
            case PropType.UInt64:
                w.WriteUInt64(value.U);
                break;
            case PropType.Int8:
            case PropType.Int16:
            case PropType.Int32:
                w.WriteUInt32((uint)value.I);
                break;
            case PropType.Int64:
                w.WriteUInt64((ulong)value.I);
                break;
            case PropType.Float:
                {
                    uint u = BitConverter.SingleToUInt32Bits((float)value.F);
                    w.WriteUInt32(u);
                }
                break;
            case PropType.Double:
                WriteDouble(w, value.F);
                break;
            case PropType.FString:
                NmtBuilder.WriteFStringAnsi(w, value.Str);
                break;
            case PropType.FName:
                w.WriteSip(value.U);
                break;
            case PropType.FVector:
                {
                    uint u;
                    u = BitConverter.SingleToUInt32Bits(value.Vec.X); w.WriteUInt32(u);
                    u = BitConverter.SingleToUInt32Bits(value.Vec.Y); w.WriteUInt32(u);
                    u = BitConverter.SingleToUInt32Bits(value.Vec.Z); w.WriteUInt32(u);
                }
                break;
            case PropType.FRotator:
                w.WriteBit(1);
                w.WriteBit(value.Rot.Pitch != 0 ? 1 : 0);
                if (value.Rot.Pitch != 0) w.WriteUInt16((ushort)value.Rot.Pitch);
                w.WriteBit(value.Rot.Yaw != 0 ? 1 : 0);
                if (value.Rot.Yaw != 0) w.WriteUInt16((ushort)value.Rot.Yaw);
                w.WriteBit(value.Rot.Roll != 0 ? 1 : 0);
                if (value.Rot.Roll != 0) w.WriteUInt16((ushort)value.Rot.Roll);
                break;
            case PropType.FQuat:
                {
                    float[] q = { 0f, 0f, 0f, 1f };
                    foreach (var f in q)
                    {
                        uint u = BitConverter.SingleToUInt32Bits(f);
                        w.WriteUInt32(u);
                    }
                }
                break;
            case PropType.NetGUID:
                w.WriteSip(value.NetGuid);
                break;
            case PropType.ByteArray:
                {
                    if (value.Bytes.Length >= 0xFFFF)
                        throw new InvalidOperationException("ByteArray too large for uint16 prefix");
                    w.WriteUInt16((ushort)value.Bytes.Length);
                    foreach (var b in value.Bytes) w.WriteUInt8(b);
                }
                break;
            case PropType.CustomDelta:
                w.WriteUInt32((uint)value.Bytes.Length);
                foreach (var b in value.Bytes) w.WriteUInt8(b);
                break;
        }
    }

    // ── Public builder methods ──

    public int BuildSpawn(ActorSchema schema, ActorRuntime runtime, EmitContext ctx, Ue5BitWriter outW)
    {
        int start = outW.BitPosition;
        var payload = new Ue5BitWriter(2048);

        if (ctx.SpliceFullPayload && ctx.SplicedTailBits != null && ctx.SplicedTailBitCount > 0)
        {
            WriteBitRange(payload, ctx.SplicedTailBits, 0, ctx.SplicedTailBitCount);
            uint bunchDataBits = (uint)payload.BitPosition;
            WriteBunchHeader(outW, ctx, bunchDataBits);
            WriteBitRange(outW, payload.RawBytes, 0, (int)bunchDataBits);
            return outW.BitPosition - start;
        }

        if (ctx.PackageMapExports.Count > 0)
            PackageMapExporter.WriteExportSection(payload, ctx.PackageMapExports.ToArray());

        WriteSerializeNewActor(payload, runtime);

        if (ctx.SplicedTailBits != null && ctx.SplicedTailBitCount > 0)
        {
            WriteBitRange(payload, ctx.SplicedTailBits, 0, ctx.SplicedTailBitCount);
        }
        else
        {
            WriteContentBlock(payload, true, 0, schema.RootProperties, runtime.RootValues);

            for (int ci = 0; ci < schema.Components.Count; ci++)
            {
                var comp = schema.Components[ci];
                var compVals = new Dictionary<uint, SchemaValue>();
                foreach (var prop in comp.Properties)
                {
                    ulong key = (ulong)ci << 32 | prop.Handle;
                    if (runtime.ComponentValues.TryGetValue(key, out var cv))
                        compVals[prop.Handle] = cv;
                }
                ulong subObjId = runtime.ActorNetGuid + (ulong)(ci + 1);

                var propPayload = new Ue5BitWriter(128);
                WriteContentBlock(propPayload, false, subObjId, comp.Properties, compVals);
                uint payloadBits = (uint)propPayload.BitPosition;

                if (ci == (int)ctx.AppearanceSubobjectIndex
                    && ctx.AppearancePayloadBitCount > 0 && ctx.AppearancePayloadBits != null)
                {
                    propPayload = new Ue5BitWriter(128);
                    WriteBitRange(propPayload, ctx.AppearancePayloadBits, 0, (int)ctx.AppearancePayloadBitCount);
                    payloadBits = ctx.AppearancePayloadBitCount;
                }

                bool isAppearanceWithPayload = ci == (int)ctx.AppearanceSubobjectIndex &&
                    ((ctx.AppearancePayloadBitCount > 0 && ctx.AppearancePayloadBits != null)
                     || ctx.AppearanceSubobjectIndex < (uint)schema.Components.Count && false);

                if (isAppearanceWithPayload)
                {
                    WriteV3SubobjectStablyNamed(payload, subObjId, propPayload.RawBytes, payloadBits);
                }
                else if (compVals.Count > 0 || payloadBits > 0)
                {
                    WriteBitRange(payload, propPayload.RawBytes, 0, (int)payloadBits);
                }
            }

            bool needTrailing = (ctx.AppearancePayloadBitCount > 0 && ctx.AppearancePayloadBits != null
                && ctx.AppearanceSubobjectIndex < (uint)schema.Components.Count);
            if (needTrailing && schema.Components.Count > 0)
            {
                payload.WriteBit(0); // bHasRepLayout = 0
                payload.WriteBit(1); // bIsActor = 1
                payload.WriteSip(0); // NumPayloadBits = 0
            }
        }

        uint bunchDataBitsFinal = (uint)payload.BitPosition;
        WriteBunchHeader(outW, ctx, bunchDataBitsFinal);
        WriteBitRange(outW, payload.RawBytes, 0, (int)bunchDataBitsFinal);
        return outW.BitPosition - start;
    }

    /// <summary>
    /// Render only the bunch header + export section + SerializeNewActor (the
    /// portion we generate byte-faithfully), without content blocks or a
    /// spliced tail. Used by the Pawn spawn test and PlayerPawnSplicer to
    /// isolate the verifiable generation from the not-yet-understood
    /// RepLayout tail.
    /// </summary>
    public byte[] BuildSpawnPrefix(ActorSchema schema, ActorRuntime runtime, EmitContext ctx)
    {
        var w = new Ue5BitWriter(2048);
        var payload = new Ue5BitWriter(2048);
        if (ctx.PackageMapExports.Count > 0)
            PackageMapExporter.WriteExportSection(payload, ctx.PackageMapExports.ToArray());
        WriteSerializeNewActor(payload, runtime);
        uint bunchDataBits = (uint)payload.BitPosition;
        WriteBunchHeader(w, ctx, bunchDataBits);
        WriteBitRange(w, payload.RawBytes, 0, (int)bunchDataBits);
        return w.ToArray();
    }

    public int BuildDelta(ActorSchema schema, ActorRuntime runtime,
        List<uint> changedRootHandles, EmitContext ctx, Ue5BitWriter outW)
    {
        // Deferred to a later session (replication tick).
        return 0;
    }

    public int BuildDestroy(EmitContext ctx, Ue5BitWriter outW)
    {
        int start = outW.BitPosition;
        outW.WriteBit(1);  // bControl
        outW.WriteBit(0);  // bOpen
        outW.WriteBit(1);  // bClose
        outW.WriteSerializeInt(0u, 15);
        outW.WriteBit(0);  // bIsReplicationPaused
        outW.WriteBit(1);  // bReliable
        outW.WriteSip(ctx.Channel);
        outW.WriteBit(0);  // bHasPackageMapExports
        outW.WriteBit(0);  // bHasMustBeMappedGUIDs
        outW.WriteBit(0);  // bPartial
        outW.WriteSerializeInt(ctx.ChSequence, 1024);
        outW.WriteSerializeInt(0u, 1024 * 8); // BunchDataBits = 0
        return outW.BitPosition - start;
    }
}
