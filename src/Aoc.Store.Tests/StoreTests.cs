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
        /// <param name="world">The world ID (defaults to <see cref="RealmWorldId.Default"/>)</param>
        /// <returns>A Character instance with preset values</returns>
        private static Character Sample(string id, string world = RealmWorldId.Default) => new()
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
            Assert.Equal(RealmWorldId.Default, worlds[0].WorldId);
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

        // ── Abilities (round 121 - the generic ability catalog) ──

        /// <summary>
        /// Factory for an ability design row (the Quick Wit shape: guid-resolved).
        /// </summary>
        private static Ability SampleAbility(string recordName, ulong? designGuid = null) => new()
        {
            RecordName = recordName,
            ClassKey = recordName.Split('_')[0],
            Name = recordName.Contains('_') ? recordName.Split('_', 2)[1] : recordName,
            DisplayName = recordName,
            Description = "desc of " + recordName,
            DesignGuid = designGuid,
            CooldownExpr = "SelectFloat(upgraded, 2.0, 1.0)",
            CooldownSeconds = 1.0,
            DetailJson = "{\"assets\":[]}",
        };

        /// <summary>
        /// The Abilities table starts empty (rows are seeded by the HOST, never the store)
        /// and the batch upsert round-trips every typed field (round 121).
        /// </summary>
        [Fact]
        public void Abilities_Start_Empty_And_Upsert_RoundTrips()
        {
            Assert.Empty(_store.GetAbilities());

            Ability qwIn = SampleAbility("Bard_QuickWit", 0x5429E58601CD0000UL);
            qwIn.DisplayName = "Quick Wit";
            _store.UpsertAbilities([
                qwIn,
                SampleAbility("Mage_IceShard"),
            ]);

            var all = _store.GetAbilities();
            Assert.Equal(2, all.Count);
            Assert.Equal("Bard_QuickWit", all[0].RecordName); // ordered by RecordName
            Assert.Equal("Mage_IceShard", all[1].RecordName);

            Ability qw = all[0];
            Assert.Equal("Bard", qw.ClassKey);
            Assert.Equal("QuickWit", qw.Name);
            Assert.Equal("Quick Wit", qw.DisplayName);
            Assert.Equal(0x5429E58601CD0000UL, qw.DesignGuid);
            Assert.Equal(1.0, qw.CooldownSeconds);
            Assert.Equal("{\"assets\":[]}", qw.DetailJson);
            Assert.Null(all[1].DesignGuid); // unresolved rows coexist
        }

        /// <summary>
        /// Re-upsert of an existing RecordName updates in place (the host re-imports the
        /// artifact at every startup - idempotent, no duplicates).
        /// </summary>
        [Fact]
        public void UpsertAbilities_Updates_In_Place()
        {
            _store.UpsertAbilities([SampleAbility("Bard_QuickWit")]);
            Ability changed = SampleAbility("Bard_QuickWit", 0x5429E58601CD0000UL);
            changed.DisplayName = "Renamed Wit";
            changed.CooldownSeconds = 2.0;
            _store.UpsertAbilities([changed]);

            var all = _store.GetAbilities();
            Assert.Single(all);
            Assert.Equal("Renamed Wit", all[0].DisplayName);
            Assert.Equal(2.0, all[0].CooldownSeconds);
            Assert.Equal(0x5429E58601CD0000UL, all[0].DesignGuid);
        }

        /// <summary>
        /// DesignGuid is unique WHEN PRESENT: two unresolved rows coexist, but a second
        /// record claiming an already-owned guid violates the unique index.
        /// </summary>
        [Fact]
        public void Abilities_DesignGuid_Unique_When_Present()
        {
            _store.UpsertAbilities([SampleAbility("A_One"), SampleAbility("B_Two")]);
            _store.UpsertAbilities([SampleAbility("C_Three", 0x5429E58601CD0000UL)]);
            Assert.Equal(3, _store.GetAbilities().Count);

            Exception ex = Assert.ThrowsAny<Exception>(
                () => _store.UpsertAbilities([SampleAbility("D_Four", 0x5429E58601CD0000UL)]));
            Assert.Contains("UNIQUE", ex.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        // r129 realm-environment setting (docs/plans/PLAN - Realm Environment Watermark
        // Review.md F2, live-proven 2026-12-14): the advertised/stored world id carries
        // the case-sensitive "release" token the client's classifier (sub_6454490) scans
        // for to resolve env=Production (no NDA watermark), and Initialize() re-keys any
        // pre-flip legacy rows so advertisement and roster stay one id (r127 law).
        [Fact]
        public void RealmWorldId_Default_Carries_Release_Token()
        {
            Assert.NotEqual(RealmWorldId.Legacy, RealmWorldId.Default);

            // The client scans the session/world id (case-sensitive) for "release" to
            // resolve env=Production and skip the NDA overlay; the default must match.
            Assert.Contains("release", RealmWorldId.Default, StringComparison.Ordinal);
            Assert.DoesNotContain("release", RealmWorldId.Legacy, StringComparison.Ordinal);
        }

        [Fact]
        public void Initialize_Rekeys_Legacy_World_Rows_And_Leaves_Others()
        {
            _store.UpsertCharacter(Sample("legacy-row", RealmWorldId.Legacy));
            _store.UpsertCharacter(Sample("other-row", "aoc-some-other-world"));

            // Fresh store instance over the same DB = the startup path of a pre-r129 install.
            CharacterStore reopened = new($"Data Source={_dbFile}");
            reopened.Initialize();

            Assert.Equal(RealmWorldId.Default, reopened.GetCharacter("legacy-row")!.WorldId);

            // Unrelated worlds are never touched by the reconciliation.
            Assert.Equal("aoc-some-other-world", reopened.GetCharacter("other-row")!.WorldId);

            // Idempotent: a second Initialize does not shift the re-keyed row.
            reopened.Initialize();
            Assert.Equal(RealmWorldId.Default, reopened.GetCharacter("legacy-row")!.WorldId);
        }
    }
}
