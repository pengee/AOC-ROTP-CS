// Verifies the XClient emulator persists characters and the active play
// selection to the store (IEmulatorStore) end-to-end.

using System;
using System.IO;
using Aoc.Services.XClient;
using Aoc.Store;
using Google.Protobuf;
using IcsCommon;
using IcsXClient;
using Xunit;

namespace Aoc.Services.Tests;

public class XClientStoreTests
{
    private static MessageWrapper Request(string typeName, IMessage inner)
        => new MessageWrapper
        {
            SystemData = new SystemData { Tags = { ["client"] = "test" } },
            MessageTypeName = typeName,
            MessageData = inner.ToByteString(),
        };

    [Fact]
    public void Play_Writes_Selection_And_Character_To_Store()
    {
        var db = Path.GetTempFileName();
        try
        {
            var store = new CharacterStore($"Data Source={db}");
            var emu = new XClientEmulator(charactersPath: null, store);
            const string world = "aoc-emu-useast2-local";

            var id = CreateCharacterReply.Parser.ParseFrom(
                emu.BuildCreateCharacter(Request("ics_xclient.CreateCharacterRequest",
                    new CreateCharacterRequest { CharacterName = "Gandalf", WorldId = world })).MessageData).CharacterId;

            // Character persists to the store and is readable back.
            var stored = store.GetCharacter(id);
            Assert.NotNull(stored);
            Assert.Equal("Gandalf", stored!.Name);

            var final = PlayReply.Parser.ParseFrom(emu.BuildPlayReplyFinal(Request("ics_xclient.PlayRequest",
                new PlayRequest { CharacterId = id, WorldId = world })).MessageData);

            // The PlayReply token is recorded as the active selection, keyed for
            // the game server to look up via cs.Token.
            var sel = store.GetSelectionByToken(final.GameConnectionToken);
            Assert.NotNull(sel);
            Assert.Equal(id, sel!.CharacterId);
        }
        finally
        {
            if (File.Exists(db)) File.Delete(db);
        }
    }
}
