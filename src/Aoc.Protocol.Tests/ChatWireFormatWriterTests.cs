using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.Protocol.Tests
{
    /// <summary>
    /// M3 oracle: the chat envelope writer must re-emit each captured chat bunch byte-for-byte.
    /// The 9 <c>chat_p*.bin</c> fixtures are the ground truth; the writer is fed the decoded
    /// envelope (round-trip of the capture's unmapped header fields, per the M3 plan), and the
    /// result is compared with <see cref="BitDiff"/>.
    ///
    /// Only the chat envelope region <c>[0, 2 + size)</c> is compared: every fixture carries
    /// exactly 2 trailing bytes of packet residue (the next bunch) beyond <c>contentEnd</c>, which
    /// is not chat payload and is excluded from the oracle. The boundary bit (MSB of the envelope's
    /// last byte) is packet residue too, so it is cleared on the capture side before comparison.
    /// </summary>
    public class ChatWireFormatWriterTests
    {
        private readonly ITestOutputHelper _output;
        public ChatWireFormatWriterTests(ITestOutputHelper output) => _output = output;

        private static byte[] LoadFixture(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

        /// <summary>Fixture name → (expected message, expected sender).</summary>
        public static TheoryData<string, string, string> CapturedChats() => new()
        {
            { "chat_p3649.bin",  "hairless KITTY lol", "GladIateher" },
            { "chat_p4052.bin",  "facts", "Sumchad" },
            { "chat_p15298.bin", "how goes today?", "Cartaen" },
            { "chat_p17216.bin", "it goes", "Sumchad" },
            { "chat_p17923.bin", "that good eh heh", "Cartaen" },
            { "chat_p18361.bin", "as good as it gets", "Sumchad" },
            { "chat_p18967.bin", "just ask GladIateher", "Sumchad" },
            { "chat_p23888.bin", "any JM carpenters, do you have the recipe for Glassveil Sunshard Shortbow", "MrDe" },
            { "chat_p24399.bin", "get to play my favorite game and eat some well you know lol", "GladIateher" },
        };

        /// <summary>Build the chat-envelope byte buffer (region [0, contentEnd)) from a fixture.</summary>
        private static byte[] EnvelopeRegion(byte[] capture, out int contentEnd)
        {
            var env = ChatWireFormatReader.Decode(capture)!.Value;
            contentEnd = (int)env.Size + 2; // == env.BunchDataBits
            int envBytes = (contentEnd + 7) / 8;
            byte[] region = new byte[envBytes];
            Buffer.BlockCopy(capture, 0, region, 0, envBytes);
            // Clear residue bits in the last byte beyond contentEnd (the boundary bit is the next
            // bunch's first bit, not chat payload). All captures have contentEnd % 8 == 7, so this
            // clears the MSB of the last byte; handled generally below.
            int lastByteBits = contentEnd % 8;
            if (lastByteBits != 0)
                region[envBytes - 1] &= (byte)((1 << lastByteBits) - 1);
            return region;
        }

        [Theory]
        [MemberData(nameof(CapturedChats))]
        public void WriteChatEnvelope_byte_faithful_to_fixture_BitDiff(string fixture, string expectedMsg, string expectedSender)
        {
            byte[] capture = LoadFixture(fixture);
            var env = ChatWireFormatReader.Decode(capture)!.Value;

            byte[] emit = ChatWireFormatWriter.WriteChatEnvelope(env);

            // Capture side: the chat envelope region only (residue excluded).
            int contentEnd = (int)env.Size + 2;
            byte[] capRegion = EnvelopeRegion(capture, out _);

            Assert.Equal(capRegion.Length, emit.Length);
            Assert.Equal((contentEnd + 7) / 8, emit.Length);

            string capPath = Path.GetTempFileName();
            string emitPath = Path.GetTempFileName();
            string reportPath = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(capPath, capRegion);
                File.WriteAllBytes(emitPath, emit);

                var res = BitDiff.Compare(capPath, emitPath, reportPath);
                _output.WriteLine(File.ReadAllText(reportPath));

                Assert.Equal(capRegion.Length, emit.Length);
                Assert.True(res.Passed,
                    $"BitDiff.Passed false for {fixture} (firstDiffBit={res.FirstDiffBit}, total={res.TotalDiffBits})");
                Assert.Equal(-1, res.FirstDiffBit);
                Assert.Equal(0, res.TotalDiffBits);
            }
            finally
            {
                File.Delete(capPath);
                File.Delete(emitPath);
                File.Delete(reportPath);
            }

            // Sanity: the decoded emit still carries the right chat text.
            var emitEnv = ChatWireFormatReader.Decode(emit)!.Value;
            Assert.Equal(expectedMsg, emitEnv.Message);
            Assert.Equal(expectedSender, emitEnv.Sender);
        }

        [Theory]
        [MemberData(nameof(CapturedChats))]
        public void WriteChatEnvelope_roundtrips_all_envelope_fields(string fixture, string expectedMsg, string expectedSender)
        {
            byte[] capture = LoadFixture(fixture);
            var capEnv = ChatWireFormatReader.Decode(capture)!.Value;
            byte[] emit = ChatWireFormatWriter.WriteChatEnvelope(capEnv);
            var emitEnv = ChatWireFormatReader.Decode(emit)!.Value;

            Assert.Equal(expectedMsg, emitEnv.Message);
            Assert.Equal(expectedSender, emitEnv.Sender);
            Assert.Equal(capEnv.Size, emitEnv.Size);
            Assert.Equal(capEnv.Field0, emitEnv.Field0);
            Assert.Equal(capEnv.Field1, emitEnv.Field1);
            Assert.Equal(capEnv.Field2, emitEnv.Field2);
            Assert.Equal(capEnv.GapBits, emitEnv.GapBits);
            Assert.Equal(capEnv.GapBitLength, emitEnv.GapBitLength);
            Assert.Equal(capEnv.MessageBitPos, emitEnv.MessageBitPos);
            Assert.True(ChatWireFormatReader.TailMatchesConstant(emitEnv.TailBits));
        }

        [Fact]
        public void Writer_is_pure_function_of_the_envelope_not_raw_capture()
        {
            // The writer consumes only the structured ChatEnvelope — it never takes a raw capture
            // byte slice. Two writes of the same envelope are byte-identical, and the emit length
            // equals the chat envelope length (residue excluded).
            byte[] capture = LoadFixture("chat_p4052.bin");
            var env = ChatWireFormatReader.Decode(capture)!.Value;

            byte[] a = ChatWireFormatWriter.WriteChatEnvelope(env);
            byte[] b = ChatWireFormatWriter.WriteChatEnvelope(env);
            Assert.Equal(a, b);

            byte[] capRegion = EnvelopeRegion(capture, out int contentEnd);
            Assert.Equal(capRegion.Length, a.Length);
            Assert.Equal((contentEnd + 7) / 8, a.Length);
        }
    }
}
