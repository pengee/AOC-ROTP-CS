using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.Protocol.Tests
{
    /// <summary>
    /// Validation tests for <see cref="ChatWireFormatReader"/> against the 9 captured
    /// chat payload fixtures extracted from replay_data.bin.
    ///
    /// The fixtures are named chat_p{packetIndex}.bin and are the byte slices starting
    /// exactly at the [0][1] block header (dataStart bit 208, byte-aligned), so the
    /// reader parses each from bit 0.
    ///
    /// Ground truth (message/sender) comes from the two-phase verification during the
    /// format analysis: the user-supplied live chat list was located in the replay,
    /// extracted, and decoded — every message/sender came back verbatim.
    /// </summary>
    public class ChatWireFormatReaderTests
    {
        private static byte[] LoadFixture(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

        /// <summary>Fixture name → (packet index, expected message, expected sender).</summary>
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

        [Theory]
        [MemberData(nameof(CapturedChats))]
        public void Decode_recognizes_envelope_and_strips_message_sender(string fixture, string expectedMsg, string expectedSender)
        {
            byte[] payload = LoadFixture(fixture);
            var env = ChatWireFormatReader.Decode(payload);

            Assert.NotNull(env);
            Assert.Equal(expectedMsg, env.Value.Message);
            Assert.Equal(expectedSender, env.Value.Sender);
        }

        [Theory]
        [MemberData(nameof(CapturedChats))]
        public void Decode_structural_invariants_hold(string fixture, string _, string __)
        {
            byte[] payload = LoadFixture(fixture);
            var env = ChatWireFormatReader.Decode(payload);

            Assert.NotNull(env);
            Assert.True(ChatWireFormatReader.IsValidChatEnvelope(env.Value));

            // [0][1] actor-root block header imply hasRep == 1; Decode rejects otherwise,
            // so reaching here confirms the header bits.
            Assert.Equal(ChatWireFormatReader.MessageBitOffset, env.Value.MessageBitPos);

            // field0's low byte is constant 0x6D across all captures.
            Assert.Equal(0x6Du, env.Value.Field0 & 0xFF);

            // The trailing 26 bits (value 0x32) are the documented constant.
            Assert.True(ChatWireFormatReader.TailMatchesConstant(env.Value.TailBits));
        }

        [Fact]
        public void Decode_rejects_non_chat_payload()
        {
            // A captured non-chat payload (PC spawn reassembled block) must NOT decode
            // as a chat envelope — [0][1] + valid size won't line up.
            byte[] payload = LoadFixture("captured_pc_spawn_reassembled.bin");
            var env = ChatWireFormatReader.Decode(payload, bunchDataBits: payload.Length * 8);
            Assert.Null(env);
        }
    }
}