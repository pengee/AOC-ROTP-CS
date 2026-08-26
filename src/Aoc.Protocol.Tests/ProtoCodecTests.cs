using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Tests
{
    public class ProtoCodecTests
    {
        [Fact]
        public void VarintRoundTrip()
        {
            ulong[] values = { 0, 1, 127, 128, 255, 300, 1UL << 32, ulong.MaxValue };
            foreach (var v in values)
            {
                List<byte> buf = [];
                ProtoVarint.Write(buf, v);
                int offset = 0;
                Assert.True(ProtoVarint.TryRead(buf.ToArray(), ref offset, out ulong decoded));
                Assert.Equal(v, decoded);
            }
        }

        [Fact]
        public void WriterReaderStringRoundTrip()
        {
            List<byte> buf = [];
            ProtoWriter.WriteString(buf, 2, "hello");
            ProtoReader reader = new ProtoReader(buf.ToArray());
            Assert.True(reader.TryReadField(out ProtoField f));
            Assert.Equal(2u, f.FieldNumber);
            Assert.Equal(2u, f.WireType);
            string s = System.Text.Encoding.UTF8.GetString(f.BytesValue.Span);
            Assert.Equal("hello", s);
        }

        [Fact]
        public void MultipleFields()
        {
            List<byte> buf = [];
            ProtoWriter.WriteString(buf, 1, "a");
            // Write a proper varint field with tag
            ProtoWriter.WriteTag(buf, 2, 0);
            ProtoVarint.Write(buf, 12345);
            ProtoWriter.WriteString(buf, 3, "c");

            ProtoReader reader = new ProtoReader(buf.ToArray());
            var fields = new List<ProtoField>();
            while (reader.TryReadField(out var f))
                fields.Add(f);

            Assert.Equal(3, fields.Count);
            Assert.Equal(1u, fields[0].FieldNumber);
            Assert.Equal(2u, fields[0].WireType);
            Assert.Equal(2u, fields[1].FieldNumber);
            Assert.Equal(0u, fields[1].WireType);
            Assert.Equal(12345ul, fields[1].VarintValue);
            Assert.Equal(3u, fields[2].FieldNumber);
        }

        [Fact]
        public void LengthDelimitedRoundTrip()
        {
            byte[] payload = { 1, 2, 3, 4 };
            List<byte> buf = [];
            ProtoWriter.WriteLengthDelimited(buf, 5, payload);
            ProtoReader reader = new ProtoReader(buf.ToArray());
            Assert.True(reader.TryReadField(out ProtoField f));
            Assert.Equal(5u, f.FieldNumber);
            Assert.Equal(2u, f.WireType);
            Assert.Equal(payload, f.BytesValue.ToArray());
        }
    }
}
