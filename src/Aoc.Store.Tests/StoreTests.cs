// xUnit tests for the persistent emulator store (EF Core + SQLite). Each test
// uses a throwaway temp DB file so the suite is hermetic.

using System.IO;
using System;
using Xunit;

namespace Aoc.Store.Tests
{
    /// <summary>
    /// xUnit tests for the persistent emulator store (EF Core + SQLite). Each test
    /// uses a throwaway temp DB file so the suite is hermetic.
    /// </summary>
    public class StoreTests : IDisposable
    {
        // Temp file path for the per-test SQLite database.
        private readonly string _dbFile;

        // CharacterStore instance backed by the temp DB file.
        private readonly IEmulatorStore _store;

        /// <summary>
        /// Creates a temp SQLite file and initializes a CharacterStore on it.
        /// </summary>
        public StoreTests()
        {
            _dbFile = Path.GetTempFileName();
            _store = new CharacterStore($"Data Source={_dbFile}");
            _store.Initialize();
        }

        /// <summary>
        /// Deletes the temp DB file after each test.
        /// </summary>
        public void Dispose()
        {
            if (File.Exists(_dbFile)) File.Delete(_dbFile);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Factory method that creates a Character fixture with default values:
        /// Fighter archetype, Kaelar race, Male gender, level 5.
        /// </summary>
        /// <param name="id">The character ID</param>
        /// <param name="world">The world ID (defaults to "aoc-emu-uswest0-local")</param>
        /// <returns>A Character instance with preset values</returns>
        private static Character Sample(string id, string world = "aoc-emu-uswest0-local") => new()
        {
            CharacterId = id,
            Name = "Hero_" + id,
            WorldId = world,
            ArchetypeId = 17749,
            RaceId = 2,
            IsFemale = false,
            Level = 5,
            CreatedAtMs = 12345,
            CustomizationJson = "{\"class\":\"Fighter\"}",
            RawProfileBytes = [0x0A, 0x01, 0x2A],
        };

        /// <summary>
        /// Verifies that Initialize() seeds exactly one world with the expected
        /// world ID, display name, and available flag.
        /// </summary>
        [Fact]
        public void World_Is_Seeded_On_Initialize()
        {
            var worlds = _store.GetWorlds();
            Assert.Single(worlds);
            Assert.Equal("aoc-emu-uswest0-local", worlds[0].WorldId);
            Assert.Equal("[EMU] Ashes of Mismanagement", worlds[0].DisplayName);
            Assert.True(worlds[0].Available);
        }

        /// <summary>
        /// Full character lifecycle: upsert, get, verify fields, delete, confirm gone.
        /// </summary>
        [Fact]
        public void Character_Create_Get_Delete_RoundTrips()
        {
            var c = Sample("char-1");
            _store.UpsertCharacter(c);
            Assert.True(_store.HasAnyCharacter());

            var got = _store.GetCharacter("char-1");
            Assert.NotNull(got);
            Assert.Equal("Hero_char-1", got!.Name);
            Assert.Equal(5u, got.Level);
            Assert.False(got.IsFemale);
            Assert.Equal(new byte[] { 0x0A, 0x01, 0x2A }, got.RawProfileBytes);

            _store.DeleteCharacter("char-1");
            Assert.Null(_store.GetCharacter("char-1"));
            Assert.False(_store.HasAnyCharacter());
        }

        /// <summary>
        /// Verifies that an existing character updates its fields (name, world)
        /// rather than creating a duplicate entry.
        /// </summary>
        [Fact]
        public void Character_Upsert_Updates_Existing()
        {
            _store.UpsertCharacter(Sample("char-2", "w1"));
            var updated = Sample("char-2", "w2");
            updated.Name = "Renamed";
            _store.UpsertCharacter(updated);

            var all = _store.GetAllCharacters();
            Assert.Single(all);
            Assert.Equal("Renamed", all[0].Name);
            Assert.Equal("w2", all[0].WorldId);
        }

        /// <summary>
        /// Verifies that CountInWorld returns the correct count per world for a multi-character roster.
        /// </summary>
        [Fact]
        public void CountInWorld_Reflects_Roster()
        {
            _store.UpsertCharacter(Sample("a", "wX"));
            _store.UpsertCharacter(Sample("b", "wX"));
            _store.UpsertCharacter(Sample("c", "wY"));

            Assert.Equal(2, _store.CountInWorld("wX"));
            Assert.Equal(1, _store.CountInWorld("wY"));
            _store.SetWorldCharacterCount("wX", _store.CountInWorld("wX"));
        }

        /// <summary>
        /// Verifies that MarkPlayed stamps LastPlayedMs and GetLatestPlayedCharacter
        /// returns the most recently played character (round 36: the Selections table
        /// replaced by Characters.LastPlayedMs).
        /// </summary>
        [Fact]
        public void MarkPlayed_Updates_Timestamp_And_LatestPlayed_Returns_Most_Recent()
        {
            _store.UpsertCharacter(Sample("old"));
            _store.UpsertCharacter(Sample("new"));

            Assert.Null(_store.GetLatestPlayedCharacter());

            _store.MarkPlayed("old");
            Assert.Equal("old", _store.GetLatestPlayedCharacter()!.CharacterId);

            _store.MarkPlayed("new");
            Assert.Equal("new", _store.GetLatestPlayedCharacter()!.CharacterId);

            Character? played = _store.GetCharacter("new");
            Assert.NotNull(played);
            Assert.True(played!.LastPlayedMs > 0);
        }

        /// <summary>
        /// Verifies that MarkPlayed is a no-op for an unknown character id.
        /// </summary>
        [Fact]
        public void MarkPlayed_UnknownCharacter_Is_NoOp()
        {
            _store.MarkPlayed("does-not-exist");
            Assert.Null(_store.GetLatestPlayedCharacter());
        }
    }
}
