using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// How the fork's container byte-gates the pending (second) move record. The serializer
    /// (<c>sub_3DFC5B0</c>, container vtable slot 2) gates on the WHOLE container byte
    /// (<c>cmp byte ptr [rsi+8], 0</c>) while writing only that byte's LOW bit to the wire
    /// (<c>SerializeBits(&amp;container[8], 1)</c>) — so a byte of 2 sends the record with a 0 wire
    /// bit. The 2026-09-24 ch19 capture shows all three states.
    /// </summary>
    public enum ServerMovePendingMode
    {
        /// <summary>Container byte 0 — no pending record; only the f8 wire bit (0) is written. 161/622 captured rows.</summary>
        None = 0,
        /// <summary>
        /// Container byte 2 — rec1 present with f8-wire = 0 (460 captured multis); the pending
        /// record's accel flag is <c>SerializeInt(m,8)</c> = 3 bits. f9 (= container byte 9) = 1.
        /// </summary>
        Sticky = 1,
        /// <summary>
        /// Container byte 1 — rec1 present with f8-wire = 1; the accel flag is
        /// <c>SerializeInt(m,16)</c> = 4 bits. f9 = 0. (1 captured 2-move + all 5 captured 3-move rows.)
        /// </summary>
        Direct = 2,
    }

    /// <summary>
    /// One quantized movement vector on the wire: <c>[SerializeInt(h,128) = 7 bits][3 × w-bit
    /// two's-complement ints]</c> with <c>w = h &amp; 63</c> and <c>h = w | (precision &lt;&lt; 6)</c> —
    /// the fallback codec <c>sub_1D31C60</c> that the record serializer's version gate
    /// (<c>ver &lt; 23 || ver == 26</c>) selects for this build (the thunks
    /// <c>sub_1D4A150</c>/save and <c>sub_1D44A60</c>/load are the write/read twins).
    /// The component width is <c>msb(|int|) + 2</c> (1 when all three are zero), and the ints are
    /// <c>round(component × scale)</c> — scale 10 for acceleration, 100 for location.
    /// </summary>
    public readonly struct ServerMoveVector
    {
        public readonly long X;
        public readonly long Y;
        public readonly long Z;
        /// <summary>
        /// The h header's bit 6 — the fork's precision flag (the raw double magnitudes are below
        /// 2^52, so the scaled quantization path applies). 1 on every captured vector.
        /// </summary>
        public readonly bool PrecisionFlag;

        public ServerMoveVector(long x, long y, long z, bool precisionFlag)
        {
            X = x; Y = y; Z = z; PrecisionFlag = precisionFlag;
        }

        /// <summary>Component = int / 10 for acceleration, / 100 for location (the reader twin's dequant).</summary>
        public double Component(long v, double scale) => v / scale;

        /// <summary><c>w = h &amp; 63</c>: msb(|int|) + 2 per nonzero component, 1 when all are zero.</summary>
        public int Width
        {
            get
            {
                static int ComponentWidth(long v)
                {
                    ulong a = v < 0 ? (ulong)-v : (ulong)v;
                    if (a == 0) return 1;
                    int msb = 0;
                    while ((a >>= 1) != 0) msb++;
                    return msb + 2;
                }
                return Math.Max(ComponentWidth(X), Math.Max(ComponentWidth(Y), ComponentWidth(Z)));
            }
        }

        /// <summary>The 7-bit SerializeInt header: w | (precision &lt;&lt; 6). Widths 0 (h=0) and the
        /// 64 marker (raw 3×u64) are the untested edge paths and throw.</summary>
        public uint Header => (uint)(Width | (PrecisionFlag ? 64 : 0));

        public static ServerMoveVector Read(ref Ue5BitReader r)
        {
            uint h = r.ReadSerializeInt(128);
            int w = (int)(h & 63);
            bool precision = (h & 64) != 0;
            if (w == 0)
                throw new InvalidDataException(
                    $"ServerMove vector: quantize header h={h} (w=0) — the h==0 (3×f32 raw) and h==64 " +
                    "(3×u64 raw) edge paths of sub_1D31C60 are not exercised by the capture (the " +
                    "171-bit first-send anomaly is the one known h=0 row)");
            long x = SignExtend(r.ReadBits(w), w);
            long y = SignExtend(r.ReadBits(w), w);
            long z = SignExtend(r.ReadBits(w), w);
            return new ServerMoveVector(x, y, z, precision);
        }

        public void Write(Ue5BitWriter w)
        {
            w.WriteSerializeInt(Header, 128);
            ulong mask = Width == 64 ? ulong.MaxValue : (1ul << Width) - 1;
            w.WriteBits((ulong)X & mask, Width);
            w.WriteBits((ulong)Y & mask, Width);
            w.WriteBits((ulong)Z & mask, Width);
        }

        private static long SignExtend(ulong raw, int bits)
        {
            if (bits >= 64 || raw < (1ul << (bits - 1))) return (long)raw;
            return (long)(raw - (1ul << bits));
        }
    }

    /// <summary>
    /// One packed client movement record — the move-data vtable slot-2 serializer
    /// (<c>sub_3DFC1C0</c>, vtable <c>off_A82EA70</c>), called by the container once per buffered
    /// move with the type index (0 = new, 1 = pending, 2 = old) stored at record+8. Field offsets
    /// in the comment are the decompiled record struct layout.
    /// </summary>
    public sealed class ServerMoveRecord
    {
        /// <summary>Record+12: the move timestamp as RAW f32 wire bits (a byte-aligned fixed 4-byte
        /// field; strictly increasing per sent move). Carried as bits so synthetic patterns round-trip.</summary>
        public uint TimestampBits;
        /// <summary>Record+16..32: the acceleration vector, quantized ×10.</summary>
        public ServerMoveVector Acceleration;
        /// <summary>Record+40..56: the location vector, quantized ×100.</summary>
        public ServerMoveVector Location;
        /// <summary>Record+64: control rotation, per-axis <c>[1-bit non-zero][u16 if non-zero]</c>
        /// (sub_14436C0; quantize (a·364.0889+0.5)&gt;&gt;1, dequant ×0.0054931640625 = 360/65536).</summary>
        public ushort RotationPitch;
        public ushort RotationYaw;
        public ushort RotationRoll;
        /// <summary>Record+88: compressed movement flags (delta-byte, default 0 — on the wire iff ≠ 0).</summary>
        public byte MovementFlags;
        /// <summary>Record+92: the movement base as a 128-bit Intrepid network GUID (bare, the
        /// package-map slot-104 family). Never set in the capture — value format untested.</summary>
        public bool HasMovementBase;
        public ulong BaseGuidLo;
        public ulong BaseGuidHi;
        /// <summary>Record+100: the base bone name as a package-map FName (slot 105). Never set in
        /// the capture — the wire format is untested and decode/encode throw.</summary>
        public bool HasBaseBoneName;
        /// <summary>Record+89: second delta-byte field (semantics unnamed; default 1 — on the wire iff ≠ 1).</summary>
        public byte FlagsByte2 = 1;
        /// <summary>
        /// The container's per-record acceleration flag, written by the container right after this
        /// record as <c>SerializeInt(m, 16)</c> (3 bits with max 8 for a Sticky pending). Empirically
        /// 1 ⟺ the record's acceleration ≠ 0 — the two capture outliers are best explained as the
        /// PRE-quantization saved-move acceleration, so the flag is a model field the emitter
        /// derives from its own move, not from the quantized wire value.
        /// </summary>
        public bool HasAcceleration;

        /// <summary>The timestamp field interpreted as the IEEE f32 it is on the wire.</summary>
        public float Timestamp => BitConverter.UInt32BitsToSingle(TimestampBits);
        public double PitchDegrees => RotationPitch * (360.0 / 65536.0);
        public double YawDegrees => RotationYaw * (360.0 / 65536.0);
        public double RollDegrees => RotationRoll * (360.0 / 65536.0);
    }

    /// <summary>
    /// The byte-verified C→S <c>ServerMovePacked</c> bunch-payload grammar: the 2026-09-24 ch19
    /// capture (629 bunches) decodes 627/628 bit-exactly into this typed model (the one failure =
    /// the 171-bit first-send anomaly, sub_1D31C60's h=0 edge path; the 28th row is below the
    /// frame minimum). Grounded in the send-path decompiles: the RPC dispatch frame
    /// (<c>sub_1D32D00</c>), the container serializer (<c>sub_3DFC5B0</c> at comp+0x1390, vtable
    /// RVA 0xB110928 slot 2), the record serializer (<c>sub_3DFC1C0</c>), the vector codec
    /// (<c>sub_1D31C60</c>), the rotation codec (<c>sub_14436C0</c>) and the delta-byte helper
    /// (<c>sub_3D8B770</c>).
    ///
    /// Payload layout (LSB-first; bit offsets payload-relative):
    /// <code>
    ///   [0]      ModeFlag    — 0 in this build (sub_44ECAB0 writes the bit (dword_D85F3D0 == 1))
    ///   [1]      PresentFlag — 1
    ///   [2,18)   SIP(DataBits) — DataBits = the bit count AFTER the SIP field
    ///                         (= BunchDataBits − 18; verified exact on every captured bunch)
    ///   [18,27)  HeaderConst1 — u9 = 300 on regular bunches (the first-send anomaly: 433)
    ///   [27,38)  HeaderA      — u11, size-dependent (command-tree mirror, named residual)
    ///   [38,44)  HeaderMid    — u6 = 48 (anomaly: 16)
    ///   [44,55)  HeaderB      — u11, size-dependent (residual; B = A − 17)
    ///   [55,59)  HeaderConst2 — u4 = 0 (anomaly: 12)
    ///   [59,...) Container — the records START HERE (the old "[59,95) timestamp+tail" reading =
    ///                         rec0's f32 timestamp + the low 4 bits of rec0's accel header)
    /// </code>
    /// Container (up to three records — the fork's move buffering):
    /// <code>
    ///   [rec0][I0 = SerializeInt(m0,16) = 4b][f8 = container[8]&amp;1]
    ///   [if container[8] != 0: [f9 = container[9]][rec1][I1 = SerializeInt(m1, 16|8)]]
    ///   [f10 = container[10]&amp;1][if container[10] != 0: [rec2][I2 = SerializeInt(m2,16)]][f11]
    /// </code>
    /// rec1/rec2 re-send earlier buffered moves verbatim (UE's pending/old move bookkeeping; the
    /// capture's hunt log drops packets, so rec1 is the previous SENT move, not necessarily the
    /// previous LOGGED one). The SIP must be the 2-chunk (16-bit) form: DataBits ∈ [128, 16383]
    /// holds for every captured bunch and the fixed field offsets depend on it.
    /// </summary>
    public sealed class ServerMovePayload
    {
        public bool ModeFlag;
        public bool PresentFlag = true;
        public ulong DataBits;
        public uint HeaderConst1 = 300;
        public ushort HeaderA;
        public uint HeaderMid = 48;
        public ushort HeaderB;
        public uint HeaderConst2;

        /// <summary>The newest buffered move — always present (the container's unconditional first record).</summary>
        public ServerMoveRecord NewMove = new();
        /// <summary>How rec1 is gated (and its accel-flag width selected). See <see cref="ServerMovePendingMode"/>.</summary>
        public ServerMovePendingMode PendingMode = ServerMovePendingMode.None;
        /// <summary>The pending move record; non-null iff <see cref="PendingMode"/> != None.</summary>
        public ServerMoveRecord? PendingMove;
        /// <summary>The old buffered move (rec2); non-null iff the old-move byte-gate admits it. Never null with the f10 wire bit set.</summary>
        public ServerMoveRecord? OldMove;
        /// <summary>The f10 wire bit (container byte 10's low bit). 1 on every captured 3-move row.</summary>
        public bool OldMoveGateWire;
        /// <summary>The f9 wire bit (container byte 9). 1 on Sticky rows, 0 on Direct rows; written only when a pending record is.</summary>
        public bool PendingFlagF9;
        /// <summary>The f11 wire bit — the container's final unconditional bit.</summary>
        public bool FinalFlagF11;

        /// <summary>Total payload bit count; set by <see cref="Decode"/> and <see cref="Encode"/>.</summary>
        public int WireBitCount = -1;
        public int BitCount => WireBitCount;

        /// <summary>The newest move's timestamp interpreted as the IEEE f32 it is on the wire.</summary>
        public float Timestamp => NewMove.Timestamp;

        public static ServerMovePayload Decode(ReadOnlySpan<byte> payload, int bitCount)
        {
            var r = new Ue5BitReader(payload, bitCount);
            var p = new ServerMovePayload
            {
                ModeFlag = r.ReadBit() != 0,
                PresentFlag = r.ReadBit() != 0,
                DataBits = r.ReadSip() ?? throw new InvalidDataException("ServerMove payload: SIP(DataBits) overflowed"),
            };
            if (r.Position != 18)
                throw new InvalidDataException(
                    $"ServerMove payload: SIP(DataBits) took {r.Position - 2} wire bits (expected 16; " +
                    "the fixed offsets require the 2-chunk form, DataBits ≥ 128)");
            if (p.DataBits != (ulong)(bitCount - 18))
                throw new InvalidDataException(
                    $"ServerMove payload: SIP(DataBits)={p.DataBits} != BunchDataBits−18={bitCount - 18}");

            p.HeaderConst1 = (uint)r.ReadBits(9);
            p.HeaderA = (ushort)r.ReadBits(11);
            p.HeaderMid = (uint)r.ReadBits(6);
            p.HeaderB = (ushort)r.ReadBits(11);
            p.HeaderConst2 = (uint)r.ReadBits(4);
            p.NewMove = ReadRecord(ref r);
            p.NewMove.HasAcceleration = ReadAccelFlag(ref r, 16);

            bool f8 = r.ReadBit() != 0;
            if (f8)
            {
                // a1[8] odd ⇒ the byte gate is set ⇒ rec1 present, Direct form (I1 = SerializeInt(m,16)).
                p.PendingMode = ServerMovePendingMode.Direct;
                p.PendingFlagF9 = r.ReadBit() != 0;
                p.PendingMove = ReadRecord(ref r);
                p.PendingMove.HasAcceleration = ReadAccelFlag(ref r, 16);
                ReadOldMoveAndFinal(ref r, p, bitCount);
            }
            else
            {
                // a1[8] even: either 0 (no pending) or 2 (Sticky — rec1 present behind the 0 wire bit).
                // The sticky attempt is committed only when the WHOLE remainder lands exactly.
                var snap = r.Save();
                bool sticky = false;
                try
                {
                    p.PendingMode = ServerMovePendingMode.Sticky;
                    p.PendingFlagF9 = r.ReadBit() != 0;
                    p.PendingMove = ReadRecord(ref r);
                    p.PendingMove.HasAcceleration = ReadAccelFlag(ref r, 8);
                    ReadOldMoveAndFinal(ref r, p, bitCount);
                    sticky = true;
                }
                catch (InvalidDataException) { }
                finally
                {
                    if (!sticky)
                    {
                        p.PendingMode = ServerMovePendingMode.None;
                        p.PendingFlagF9 = false;
                        p.PendingMove = null;
                        p.OldMove = null;
                        r.Restore(snap);
                    }
                }
                if (!sticky)
                {
                    ReadOldMoveAndFinal(ref r, p, bitCount);
                }
            }

            p.WireBitCount = bitCount;
            return p;
        }

        public byte[] Encode()
        {
            if (PendingMode != ServerMovePendingMode.None && PendingMove is null)
                throw new ArgumentException(
                    $"ServerMove PendingMode={PendingMode} requires a PendingMove record", nameof(PendingMode));

            // Two-pass: the container's bit length feeds the prelude's SIP(DataBits).
            var container = new Ue5BitWriter(1024);
            WriteContainer(container);
            int totalBits = 59 + container.BitPosition;
            WireBitCount = totalBits;
            ulong dataBits = (ulong)(totalBits - 18);
            if (dataBits is < 128 or > 16383)
                throw new ArgumentException(
                    $"ServerMove DataBits={dataBits} outside the 2-chunk SIP range [128, 16383]", nameof(DataBits));

            var w = new Ue5BitWriter(totalBits / 8 + 16);
            w.WriteBit(ModeFlag ? 1 : 0);
            w.WriteBit(PresentFlag ? 1 : 0);
            w.WriteSip(dataBits);
            w.WriteBits(HeaderConst1, 9);
            w.WriteBits(HeaderA, 11);
            w.WriteBits(HeaderMid, 6);
            w.WriteBits(HeaderB, 11);
            w.WriteBits(HeaderConst2, 4);
            if (w.BitPosition != 59)
                throw new InvalidOperationException("unreachable: prelude must be exactly 59 bits");

            // Copy the container region bit-exact (its writer starts at bit 0).
            for (int done = 0; done < container.BitPosition; )
            {
                int take = Math.Min(64, container.BitPosition - done);
                w.WriteBits(ReadBitsFrom(container.RawBytes, done, take), take);
                done += take;
            }
            return w.ToArray();
        }

        private void WriteContainer(Ue5BitWriter w)
        {
            WriteRecord(w, NewMove);
            w.WriteSerializeInt(NewMove.HasAcceleration ? 1u : 0u, 16);

            w.WriteBit(PendingMode == ServerMovePendingMode.Direct ? 1 : 0);
            if (PendingMode != ServerMovePendingMode.None)
            {
                w.WriteBit(PendingFlagF9 ? 1 : 0);
                WriteRecord(w, PendingMove!);
                w.WriteSerializeInt(PendingMove!.HasAcceleration ? 1u : 0u,
                    PendingMode == ServerMovePendingMode.Direct ? 16u : 8u);
            }

            w.WriteBit(OldMoveGateWire ? 1 : 0);
            if (OldMove != null)
            {
                WriteRecord(w, OldMove);
                w.WriteSerializeInt(OldMove.HasAcceleration ? 1u : 0u, 16);
            }

            w.WriteBit(FinalFlagF11 ? 1 : 0);
        }

        private static ServerMoveRecord ReadRecord(ref Ue5BitReader r)
        {
            var rec = new ServerMoveRecord { TimestampBits = (uint)r.ReadBits(32) };
            rec.Acceleration = ServerMoveVector.Read(ref r);
            rec.Location = ServerMoveVector.Read(ref r);
            rec.RotationPitch = ReadRotationAxis(ref r);
            rec.RotationYaw = ReadRotationAxis(ref r);
            rec.RotationRoll = ReadRotationAxis(ref r);
            rec.MovementFlags = r.ReadBit() != 0 ? (byte)r.ReadBits(8) : (byte)0;
            rec.HasMovementBase = r.ReadBit() != 0;
            if (rec.HasMovementBase)
            {
                rec.BaseGuidLo = r.ReadBits(64);
                rec.BaseGuidHi = r.ReadBits(64);
            }
            rec.HasBaseBoneName = r.ReadBit() != 0;
            if (rec.HasBaseBoneName)
                throw new InvalidDataException(
                    "ServerMove record: base-bone FName present — the package-map slot-105 wire format " +
                    "is untested (the field never occurs in the capture)");
            rec.FlagsByte2 = r.ReadBit() != 0 ? (byte)r.ReadBits(8) : (byte)1;
            return rec;
        }

        private static void WriteRecord(Ue5BitWriter w, ServerMoveRecord rec)
        {
            w.WriteBits(rec.TimestampBits, 32);
            rec.Acceleration.Write(w);
            rec.Location.Write(w);
            WriteRotationAxis(w, rec.RotationPitch);
            WriteRotationAxis(w, rec.RotationYaw);
            WriteRotationAxis(w, rec.RotationRoll);
            if (rec.MovementFlags != 0)
            {
                w.WriteBit(1);
                w.WriteBits(rec.MovementFlags, 8);
            }
            else
            {
                w.WriteBit(0);
            }
            w.WriteBit(rec.HasMovementBase ? 1 : 0);
            if (rec.HasMovementBase)
            {
                w.WriteBits(rec.BaseGuidLo, 64);
                w.WriteBits(rec.BaseGuidHi, 64);
            }
            w.WriteBit(rec.HasBaseBoneName ? 1 : 0);
            if (rec.HasBaseBoneName)
                throw new NotSupportedException(
                    "ServerMove record: base-bone FName encode is untested (the package-map slot-105 " +
                    "format never occurs in the capture)");
            if (rec.FlagsByte2 != 1)
            {
                w.WriteBit(1);
                w.WriteBits(rec.FlagsByte2, 8);
            }
            else
            {
                w.WriteBit(0);
            }
        }

        private static ushort ReadRotationAxis(ref Ue5BitReader r) =>
            r.ReadBit() != 0 ? (ushort)r.ReadBits(16) : (ushort)0;

        private static void WriteRotationAxis(Ue5BitWriter w, ushort quantized)
        {
            if (quantized != 0)
            {
                w.WriteBit(1);
                w.WriteBits(quantized, 16);
            }
            else
            {
                w.WriteBit(0);
            }
        }

        private static bool ReadAccelFlag(ref Ue5BitReader r, uint serializeIntMax) =>
            r.ReadSerializeInt(serializeIntMax) != 0;

        /// <summary>
        /// The old-move gate + final bit: <c>[f10][if container[10] != 0: [rec2][I2 = SerializeInt(m,16)]][f11]</c>.
        /// With the f10 wire bit 0 the old move is either absent (container byte 0) or present behind
        /// the byte gate (byte 2) — the sticky form is tried and committed only when the whole
        /// payload lands exactly.
        /// </summary>
        private static void ReadOldMoveAndFinal(ref Ue5BitReader r, ServerMovePayload p, int bitCount)
        {
            p.OldMoveGateWire = r.ReadBit() != 0;
            if (p.OldMoveGateWire)
            {
                p.OldMove = ReadRecord(ref r);
                p.OldMove.HasAcceleration = ReadAccelFlag(ref r, 16);
                p.FinalFlagF11 = r.ReadBit() != 0;
                EnsureConsumed(ref r, bitCount);
                return;
            }

            var snap = r.Save();
            bool oldCommitted = false;
            try
            {
                var rec2 = ReadRecord(ref r);
                rec2.HasAcceleration = ReadAccelFlag(ref r, 16);
                bool f11 = r.ReadBit() != 0;
                EnsureConsumed(ref r, bitCount);
                p.OldMove = rec2;
                p.FinalFlagF11 = f11;
                oldCommitted = true;
            }
            catch (InvalidDataException) { }
            finally
            {
                if (!oldCommitted)
                {
                    p.OldMove = null;
                    r.Restore(snap);
                }
            }
            if (!oldCommitted)
            {
                p.FinalFlagF11 = r.ReadBit() != 0;
                EnsureConsumed(ref r, bitCount);
            }
        }

        private static void EnsureConsumed(ref Ue5BitReader r, int bitCount)
        {
            if (r.Overflowed || r.Position != bitCount)
                throw new InvalidDataException(
                    $"ServerMove container misaligned: consumed {r.Position} of {bitCount} wire bits");
        }

        /// <summary>LSB-first bit read from a byte array packed the same way <see cref="Ue5BitReader"/> sees data.</summary>
        internal static ulong ReadBitsFrom(ReadOnlySpan<byte> data, int bitOffset, int count)
        {
            ulong v = 0;
            for (int i = 0; i < count; i++)
            {
                int abs = bitOffset + i;
                v |= (ulong)((data[abs >> 3] >> (abs & 7)) & 1) << i;
            }
            return v;
        }
    }
}
