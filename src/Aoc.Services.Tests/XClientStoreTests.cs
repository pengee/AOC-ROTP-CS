using Aoc.Services.XClient;
using Google.Protobuf;
using IcsXClient;
using System.IO;
using Aoc.Store;
using IcsCommon;
using Xunit;

namespace Aoc.Services.Tests
{
    /// <summary>
    /// Verifies the XClient emulator persists characters and the active play
    /// selection to the store (IEmulatorStore) end-to-end.
    /// </summary>
    public class XClientStoreTests
    {
        /// <summary>
        /// Constructs a MessageWrapper with the given type name and protobuf payload,
        /// tagging it with client="test" in SystemData.
        /// </summary>
        /// <param name="typeName">The protobuf message type name (e.g., "ics_xclient.PlayRequest").</param>
        /// <param name="inner">The serialized protobuf message payload.</param>
        /// <returns>A ready-to-send MessageWrapper for the XClient emulator.</returns>
        private static MessageWrapper Request(string typeName, IMessage inner) => new()
        {
            SystemData = new SystemData { Tags = { ["client"] = "test" } },
            MessageTypeName = typeName,
            MessageData = inner.ToByteString(),
        };

        /// <summary>
        /// Creates a character named "NerdKiller", then plays it — verifies the character
        /// is persisted to the store and the PlayReply token records an active selection.
        /// </summary>
        [Fact]
        public void Play_Writes_Selection_And_Character_To_Store()
        {
            string fileName = Path.GetTempFileName();
            try
            {
                CharacterStore store = new CharacterStore($"Data Source={fileName}");
                XClientEmulator emu = new XClientEmulator(charactersPath: null, store);
                const string world = "aoc-emu-uswest0-local";

                // Build a CreateCharacterRequest wrapped in a MessageWrapper with test tags.
                MessageWrapper request = Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest, new CreateCharacterRequest { CharacterName = "NerdKiller", WorldId = world });

                // Parse the CreateCharacterReply to extract the newly assigned character ID.
                string? id = CreateCharacterReply.Parser.ParseFrom(emu.BuildCreateCharacter(request).MessageData).CharacterId;

                // Character persists to the store and is readable back.
                Character? stored = store.GetCharacter(id);
                Assert.NotNull(stored);
                Assert.Equal("NerdKiller", stored!.Name);

                // Execute PlayRequest and parse the final PlayReply to get the session token.
                MessageWrapper playRequest = Request(ProtocolStrings.GrpcXClient.PlayRequest, new PlayRequest { CharacterId = id, WorldId = world });
                PlayReply? final = PlayReply.Parser.ParseFrom(emu.BuildPlayReplyFinal(playRequest).MessageData);

                // The PlayReply token is recorded as the active selection, keyed for
                // the game server to look up via cs.Token.
                Selection? selection = store.GetSelectionByToken(final.GameConnectionToken);
                Assert.NotNull(selection);
                Assert.Equal(id, selection!.CharacterId);
            }
            finally
            {
                // Clean up the temp database file to avoid leaking disk space.
                if (File.Exists(fileName))
                {
                    File.Delete(fileName);
                }
            }
        }
    }
}
