using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Focused unit tests for <see cref="ActorPropertyReader"/> (Layer 1 read-only decoder).
    /// Validates the IDA-confirmed post-V3 wire form: <c>SerializeIntFull(handle)</c> +
    /// <c>SIP(payloadBits)</c> + per-type value, terminating on handle &gt;= maxHandle.
    /// </summary>
    public sealed class ActorPropertyReaderTests
    {
        private static ActorSchema TestSchema() => new()
        {
            ClassName = "TestActor",
            RootProperties = new List<PropertySchema>
            {
                new() { Handle = 1, Name = "Health", Type = PropType.Int32 },
                new() { Handle = 2, Name = "Name", Type = PropType.FString },
                new() { Handle = 3, Name = "Location", Type = PropType.FVector },
                new() { Handle = 4, Name = "Rotation", Type = PropType.FRotator },
                new() { Handle = 5, Name = "Hidden", Type = PropType.Bool },
            }
        };

        private static byte[] EncodeWire(Action<Ue5BitWriter> emit)
        {
            var w = new Ue5BitWriter(256);
            emit(w);
            int byteCount = (w.BitPosition + 7) / 8;
            return w.RawBytes.Slice(0, byteCount).ToArray();
        }

        private static void WriteProperty(Ue5BitWriter w, uint handle, uint maxHandle, Action<Ue5BitWriter> valueWriter)
        {
            var inner = new Ue5BitWriter(128);
            valueWriter(inner);
            w.WriteSerializeIntFull(handle, maxHandle);
            w.WriteSip((ulong)inner.BitPosition);
            for (int i = 0; i < inner.BitPosition; i++)
            {
                int bit = (inner.RawBytes[i >> 3] >> (i & 7)) & 1;
                w.WriteBit(bit);
            }
        }

        [Fact]
        public void Decode_EmptyBunch_ReturnsEmpty()
        {
            var props = ActorPropertyReader.Decode(channel: 3, bunchIdx: 0, pktSeq: 1,
                bunchPayload: Array.Empty<byte>(), schema: TestSchema());
            Assert.Empty(props);
        }

        [Fact]
        public void Decode_NullSchema_ReturnsEmpty()
        {
            var props = ActorPropertyReader.Decode(3, 0, 1, new byte[] { 0xFF }, null!);
            Assert.Empty(props);
        }

        [Fact]
        public void Decode_OneInt32Property_RoundTrips()
        {
            const uint maxHandle = 6; // schema has 5 props, terminator = 6
            byte[] bytes = EncodeWire(w =>
            {
                WriteProperty(w, handle: 1, maxHandle, v => v.WriteUInt32((uint)42));
                w.WriteSerializeIntFull(maxHandle, maxHandle); // terminator
                w.WriteSip(0);
            });
            var props = ActorPropertyReader.Decode(3, 0, 1, bytes, TestSchema());
            Assert.Single(props);
            Assert.Equal(1u, props[0].Handle);
            Assert.Equal("Health", props[0].Name);
            Assert.Equal(32, props[0].PayloadBits);
        }

        [Fact]
        public void Decode_FStringProperty_RoundTrips()
        {
            const uint maxHandle = 6;
            byte[] bytes = EncodeWire(w =>
            {
                WriteProperty(w, handle: 2, maxHandle, v =>
                {
                    // NmtBuilder.WriteFStringAnsi: u32 length (incl. NUL) + ASCII + NUL.
                    v.WriteUInt32(6); // "hello\0"
                    foreach (char c in "hello") v.WriteUInt8((byte)c);
                    v.WriteUInt8(0);
                });
                w.WriteSerializeIntFull(maxHandle, maxHandle);
                w.WriteSip(0);
            });
            var props = ActorPropertyReader.Decode(3, 0, 1, bytes, TestSchema());
            Assert.Single(props);
            Assert.Equal(2u, props[0].Handle);
            Assert.Equal("Name", props[0].Name);
        }

        [Fact]
        public void Decode_FVectorProperty_RoundTrips()
        {
            const uint maxHandle = 6;
            byte[] bytes = EncodeWire(w =>
            {
                WriteProperty(w, handle: 3, maxHandle, v =>
                {
                    v.WriteUInt32(BitConverter.SingleToUInt32Bits(1.5f));
                    v.WriteUInt32(BitConverter.SingleToUInt32Bits(2.5f));
                    v.WriteUInt32(BitConverter.SingleToUInt32Bits(3.5f));
                });
                w.WriteSerializeIntFull(maxHandle, maxHandle);
                w.WriteSip(0);
            });
            var props = ActorPropertyReader.Decode(3, 0, 1, bytes, TestSchema());
            Assert.Single(props);
            Assert.Equal("Location", props[0].Name);
            Assert.Equal(96, props[0].PayloadBits);
        }

        [Fact]
        public void Decode_FRotatorProperty_RoundTrips()
        {
            const uint maxHandle = 6;
            byte[] bytes = EncodeWire(w =>
            {
                WriteProperty(w, handle: 4, maxHandle, v =>
                {
                    // FRotator: WriteBit(1) has, then per-axis (has + u16).
                    v.WriteBit(1);
                    v.WriteBit(1); v.WriteUInt16(100); // pitch
                    v.WriteBit(1); v.WriteUInt16(200); // yaw
                    v.WriteBit(0);                     // roll = 0
                });
                w.WriteSerializeIntFull(maxHandle, maxHandle);
                w.WriteSip(0);
            });
            var props = ActorPropertyReader.Decode(3, 0, 1, bytes, TestSchema());
            Assert.Single(props);
            Assert.Equal("Rotation", props[0].Name);
        }

        [Fact]
        public void Decode_TerminatorHandle_StopsAtBoundary()
        {
            const uint maxHandle = 6;
            byte[] bytes = EncodeWire(w =>
            {
                WriteProperty(w, handle: 5, maxHandle, v => v.WriteBit(1)); // bool true
                w.WriteSerializeIntFull(maxHandle, maxHandle);             // terminator
                w.WriteSip(0);
                // Following garbage must NOT be consumed.
                w.WriteSerializeIntFull(99, 127);
                w.WriteSip(0);
            });
            var props = ActorPropertyReader.Decode(3, 0, 1, bytes, TestSchema());
            Assert.Single(props);
            Assert.Equal(5u, props[0].Handle);
            Assert.Equal("Hidden", props[0].Name);
        }

        [Fact]
        public void Decode_OutOfRangeHandle_StopsImmediately()
        {
            const uint maxHandle = 6;
            byte[] bytes = EncodeWire(w =>
            {
                // First a valid property
                WriteProperty(w, handle: 1, maxHandle, v => v.WriteUInt32(7));
                // Then an out-of-range handle (= terminator, written with the same maxHandle
                // the reader uses so the encoding matches the read width).
                w.WriteSerializeIntFull(maxHandle, maxHandle);
                w.WriteSip(0);
            });
            var props = ActorPropertyReader.Decode(3, 0, 1, bytes, TestSchema());
            Assert.Single(props);
            Assert.Equal(1u, props[0].Handle);
        }

        [Fact]
        public void Decode_BoolProperty_ConsumesOneBit()
        {
            const uint maxHandle = 6;
            byte[] bytes = EncodeWire(w =>
            {
                WriteProperty(w, handle: 5, maxHandle, v => v.WriteBit(0));
                w.WriteSerializeIntFull(maxHandle, maxHandle);
                w.WriteSip(0);
            });
            var props = ActorPropertyReader.Decode(3, 0, 1, bytes, TestSchema());
            Assert.Single(props);
            Assert.Equal(1, props[0].PayloadBits);
        }
    }
}