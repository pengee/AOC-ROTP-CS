using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Focused unit tests for <see cref="PropertyValueDecoder"/> (schema-driven RepLayout
    /// property-stream decoder). Validates the fh-oracle-verified post-V3 wire form
    /// (reconciled 2026-09-20): variable-width bounded handle (<c>WriteSerializeInt</c>,
    /// sub_14F5520) + unconditional SIP(payloadBits) + per-type value, ending by reader
    /// exhaustion — no terminator handle (the earlier full-width terminator form is
    /// superseded). Also the per-type value encodings round-trip here — the
    /// GrammarCoverageMatrix per-type row's "PropertyValueDecoder round-trips" oracle
    /// (previously a dangling citation with no such tests on disk).
    /// </summary>
    public sealed class PropertyValueDecoderTests
    {
        private static ActorSchema TestSchema() => new()
        {
            ClassName = "TestActor",
            RootProperties = new List<PropertySchema>
            {
                new() { Handle = 1, Name = "bHidden", Type = PropType.Bool },
                new() { Handle = 2, Name = "Health", Type = PropType.Int32 },
                new() { Handle = 3, Name = "Speed", Type = PropType.Float },
                new() { Handle = 4, Name = "Tier", Type = PropType.UInt8 },
                new() { Handle = 5, Name = "Location", Type = PropType.FVector },
                new() { Handle = 6, Name = "Rotation", Type = PropType.FRotator },
                new() { Handle = 7, Name = "Label", Type = PropType.FString },
                new() { Handle = 8, Name = "Name", Type = PropType.FName },
                new() { Handle = 9, Name = "Owner", Type = PropType.NetGUID },
                new() { Handle = 10, Name = "AppearanceRef", Type = PropType.ObjectRef },
                new() { Handle = 11, Name = "Blob", Type = PropType.ByteArray },
            }
        };

        private static (byte[] Bytes, int Bits) EncodeWire(Action<Ue5BitWriter> emit)
        {
            var w = new Ue5BitWriter(256);
            emit(w);
            int byteCount = (w.BitPosition + 7) / 8;
            return (w.RawBytes.Slice(0, byteCount).ToArray(), w.BitPosition);
        }

        private static void WriteProperty(Ue5BitWriter w, uint handle, uint maxHandle, Action<Ue5BitWriter> valueWriter)
        {
            var inner = new Ue5BitWriter(128);
            valueWriter(inner);
            w.WriteSerializeInt(handle, maxHandle);
            w.WriteSip((ulong)inner.BitPosition);
            for (int i = 0; i < inner.BitPosition; i++)
            {
                int bit = (inner.RawBytes[i >> 3] >> (i & 7)) & 1;
                w.WriteBit(bit);
            }
        }

        private static (List<PropertyValueDecoder.DecodedProperty> Props, int ConsumedBits) DecodeOne(
            PropertySchema prop, Action<Ue5BitWriter> valueWriter, uint maxHandle = 16)
        {
            var schema = new ActorSchema
            {
                ClassName = "T",
                RootProperties = new List<PropertySchema> { prop },
            };
            (byte[] bytes, int bits) = EncodeWire(w => WriteProperty(w, prop.Handle, maxHandle, valueWriter));
            var r = new Ue5BitReader(bytes, bits);
            var props = PropertyValueDecoder.DecodeRepLayout(ref r, schema, bits, (int)maxHandle);
            Assert.True(props is not null, "decode returned null for a single-property stream");
            return (props!, r.Position);
        }

        [Fact]
        public void Decode_VariableWidthHandle_ConsumesExactBits()
        {
            // THE reconcile regression: the variable-width bounded handle (early-exit) reads
            // 2 bits for handle 3 with Max=6 (mask 1: acc 1; mask 2: 1+2=3 < 6 -> acc 3;
            // mask 4: 3+4=7 >= 6 -> stop). The earlier full-width read consumed ceil(log2(6))=3
            // bits and desynced the SIP read by 1 bit. fh-verified (fh oracle 904/904).
            const uint maxHandle = 6;
            (byte[] bytes, int bits) = EncodeWire(w =>
            {
                WriteProperty(w, handle: 3, maxHandle, v => v.WriteUInt32(0xAB));
            });
            // 2 (handle) + 8 (SIP(32)) + 32 (value) = 42 bits
            Assert.Equal(42, bits);

            var r = new Ue5BitReader(bytes, bits);
            var props = PropertyValueDecoder.DecodeRepLayout(ref r, TestSchema(), bits, (int)maxHandle);

            Assert.False(r.Overflowed);
            Assert.NotNull(props);
            Assert.Single(props);
            Assert.Equal(3u, props[0].Handle);
            Assert.Equal("Speed", props[0].Name);
            Assert.Equal("32b (32b)", props[0].Value);
            Assert.Equal(42, r.Position);
        }

        [Fact]
        public void Decode_BoolProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "bHidden", Type = PropType.Bool },
                v => v.WriteBit(1));
            Assert.Single(props);
            Assert.Equal(1u, props[0].Handle);
            Assert.Equal("Bool", props[0].TypeName);
            Assert.Equal("1b (1b)", props[0].Value);
        }

        [Fact]
        public void Decode_UInt8Property_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Tier", Type = PropType.UInt8 },
                v => v.WriteUInt8(7));
            Assert.Single(props);
            Assert.Equal("UInt8", props[0].TypeName);
            Assert.Equal("8b (8b)", props[0].Value);
        }

        [Fact]
        public void Decode_Int32Property_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Health", Type = PropType.Int32 },
                v => v.WriteUInt32((uint)42));
            Assert.Single(props);
            Assert.Equal("Int32", props[0].TypeName);
            Assert.Equal("32b (32b)", props[0].Value);
        }

        [Fact]
        public void Decode_FloatProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Speed", Type = PropType.Float },
                v => v.WriteUInt32(BitConverter.SingleToUInt32Bits(1.5f)));
            Assert.Single(props);
            Assert.Equal("Float", props[0].TypeName);
            Assert.Equal("32b (32b)", props[0].Value);
        }

        [Fact]
        public void Decode_FVectorProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Location", Type = PropType.FVector },
                v =>
                {
                    v.WriteUInt32(BitConverter.SingleToUInt32Bits(1.5f));
                    v.WriteUInt32(BitConverter.SingleToUInt32Bits(2.5f));
                    v.WriteUInt32(BitConverter.SingleToUInt32Bits(3.5f));
                });
            Assert.Single(props);
            Assert.Equal("FVector", props[0].TypeName);
            Assert.Equal("96b (96b)", props[0].Value);
        }

        [Fact]
        public void Decode_FRotatorProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Rotation", Type = PropType.FRotator },
                v =>
                {
                    // FRotator: has-bit, then per-axis (has + u16).
                    v.WriteBit(1);
                    v.WriteBit(1); v.WriteUInt16(100); // pitch
                    v.WriteBit(1); v.WriteUInt16(200); // yaw
                    v.WriteBit(0);                     // roll = 0
                });
            Assert.Single(props);
            Assert.Equal("FRotator", props[0].TypeName);
            Assert.Equal("36b (36b)", props[0].Value); // 1 + 17 + 17 + 1
        }

        [Fact]
        public void Decode_FStringProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Label", Type = PropType.FString },
                v =>
                {
                    // NmtBuilder.WriteFStringAnsi form: u32 length (incl. NUL) + ASCII + NUL.
                    v.WriteUInt32(6); // "hello" + NUL
                    foreach (char c in "hello") v.WriteUInt8((byte)c);
                    v.WriteUInt8(0);
                });
            Assert.Single(props);
            Assert.Equal("FString", props[0].TypeName);
            Assert.Equal("80b (80b)", props[0].Value); // 32 + 6*8
        }

        [Fact]
        public void Decode_FNameProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Name", Type = PropType.FName },
                v => FNameResolver.Write(v, comparisonIndex: 102)); // hardcoded form: bit + SIP(102)
            Assert.Single(props);
            Assert.Equal("FName", props[0].TypeName);
            Assert.Equal("9b (9b)", props[0].Value); // 1 + 8
        }

        [Fact]
        public void Decode_NetGUIDProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Owner", Type = PropType.NetGUID },
                v =>
                {
                    // 128-bit LIntrepidNetworkGUID, LSB-first (4x u32).
                    v.WriteUInt32(0x44443333);
                    v.WriteUInt32(0x22221111);
                    v.WriteUInt32(0x00000000);
                    v.WriteUInt32(0x00000000);
                });
            Assert.Single(props);
            Assert.Equal("NetGUID", props[0].TypeName);
            Assert.Equal("128b (128b)", props[0].Value);
        }

        [Fact]
        public void Decode_ObjectRefProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "AppearanceRef", Type = PropType.ObjectRef },
                v => ObjectRefCodec.WriteNew(v, 0x2696_8802_A14F_38FDUL));
            Assert.Single(props);
            Assert.Equal("ObjectRef", props[0].TypeName);
            Assert.Equal("72b (72b)", props[0].Value); // 64-bit ObjectId + 8-bit flag
        }

        [Fact]
        public void Decode_ByteArrayProperty_RoundTrips()
        {
            var (props, _) = DecodeOne(
                new PropertySchema { Handle = 1, Name = "Blob", Type = PropType.ByteArray },
                v =>
                {
                    // Inverse of TryReadTypedValue ByteArray: SIP(length) + bytes.
                    v.WriteSip(3);
                    v.WriteUInt8(0xAA);
                    v.WriteUInt8(0xBB);
                    v.WriteUInt8(0xCC);
                });
            Assert.Single(props);
            Assert.Equal("ByteArray", props[0].TypeName);
            Assert.Equal("32b (32b)", props[0].Value); // 8 (SIP) + 24
        }

        [Fact]
        public void Decode_FollowingGarbage_NotConsumed()
        {
            // The fh-verified grammar has no terminator handle: the loop ends at exhaustion
            // or the garbage guard. Trailing garbage must NOT be decoded as properties.
            const uint maxHandle = 6;
            (byte[] bytes, int bits) = EncodeWire(w =>
            {
                WriteProperty(w, handle: 1, maxHandle, v => v.WriteBit(1)); // bool true
                w.WriteSerializeIntFull(99, 127);
                w.WriteSip(0);
            });

            var r = new Ue5BitReader(bytes, bits);
            var props = PropertyValueDecoder.DecodeRepLayout(ref r, TestSchema(), bits, (int)maxHandle);

            Assert.False(r.Overflowed);
            Assert.NotNull(props);
            Assert.Single(props);
            Assert.Equal(1u, props[0].Handle);
        }

        [Fact]
        public void Decode_MaxHandleOverride_PinsClientRange()
        {
            // The pawn case (TRACE - Delta Bunch Grammar.md §6 item 4): the schema's root
            // count under-reads the client's Max (6 roots -> default 7 vs the client's 31).
            // Handle 15 written with Max=31 is 4 bits (1111; early-exit stops at
            // 15+16=31) — the default Max=7 reads only 2 bits (value 3), misses the
            // property, and the misplaced SIP read overruns (1793 bits) -> null.
            var schema = new ActorSchema
            {
                ClassName = "Pawn",
                RootProperties = new List<PropertySchema>
                {
                    new() { Handle = 1, Name = "P1", Type = PropType.UInt32 },
                    new() { Handle = 2, Name = "P2", Type = PropType.UInt32 },
                    new() { Handle = 3, Name = "P3", Type = PropType.UInt32 },
                    new() { Handle = 4, Name = "P4", Type = PropType.UInt32 },
                    new() { Handle = 5, Name = "P5", Type = PropType.UInt32 },
                    new() { Handle = 15, Name = "Extra", Type = PropType.UInt32 },
                },
            };
            (byte[] bytes, int bits) = EncodeWire(w => WriteProperty(w, handle: 15, maxHandle: 31, v => v.WriteUInt32(7)));
            // 4 (handle 15) + 8 (SIP(32)) + 32 (value) = 44 bits
            Assert.Equal(44, bits);

            // Without the override (default maxHandle=7): 3-bit handle read -> value 7 ->
            // handle 7 unknown -> SIP misread from bit 3 decodes 960 -> bad payloadBits
            // -> break with nothing decoded.
            var r1 = new Ue5BitReader(bytes, bits);
            var props1 = PropertyValueDecoder.DecodeRepLayout(ref r1, schema, bits);
            Assert.Null(props1);

            // With the override=31 (the client's per-channel range): handle 15 reads 4 bits
            // and decodes; the stream ends exactly at the last value's end.
            var r2 = new Ue5BitReader(bytes, bits);
            var props2 = PropertyValueDecoder.DecodeRepLayout(ref r2, schema, bits, 31);
            Assert.False(r2.Overflowed);
            Assert.NotNull(props2);
            Assert.Single(props2);
            Assert.Equal(15u, props2[0].Handle);
            Assert.Equal(44, r2.Position);
        }

        [Fact]
        public void Decode_TwoProperties_SequentialRoundTrip()
        {
            const uint maxHandle = 6;
            (byte[] bytes, int bits) = EncodeWire(w =>
            {
                WriteProperty(w, handle: 2, maxHandle, v => v.WriteUInt32((uint)42));
                WriteProperty(w, handle: 4, maxHandle, v => v.WriteUInt8(9));
            });
            // handle 2: 2 bits (010, early-exit); SIP(32): 8; value: 32;
            // handle 4: 3 bits (100); SIP(8): 8; value: 8
            Assert.Equal(61, bits);

            var r = new Ue5BitReader(bytes, bits);
            var props = PropertyValueDecoder.DecodeRepLayout(ref r, TestSchema(), bits, (int)maxHandle);

            Assert.False(r.Overflowed);
            Assert.NotNull(props);
            Assert.Equal(2, props.Count);
            Assert.Equal(2u, props[0].Handle);
            Assert.Equal("Health", props[0].Name);
            Assert.Equal(4u, props[1].Handle);
            Assert.Equal("Tier", props[1].Name);
            Assert.Equal(61, r.Position);
        }
    }
}
