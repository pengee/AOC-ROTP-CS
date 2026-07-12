// xUnit tests for the persistent emulator store (EF Core + SQLite). Each test
// uses a throwaway temp DB file so the suite is hermetic.

using System;
using System.IO;
using System.Linq;
using Aoc.Store;
using Xunit;

namespace Aoc.Store.Tests;

public class StoreTests : IDisposable
{
    private readonly string _dbFile;
    private readonly IEmulatorStore _store;

    public StoreTests()
    {
        _dbFile = Path.GetTempFileName();
        _store = new CharacterStore($"Data Source={_dbFile}");
        _store.Initialize();
    }

    public void Dispose()
    {
        if (File.Exists(_dbFile)) File.Delete(_dbFile);
        GC.SuppressFinalize(this);
    }

    private static Character Sample(string id, string world = "aoc-emu-useast2-local") => new()
    {
        CharacterId = id,
        Name = "Hero_" + id,
        WorldId = world,
        ArchetypeId = 17749,
        RaceId = 2,
        GenderId = 1,
        Level = 5,
        ClassName = "Fighter",
        RaceName = "Kaelar",
        GenderName = "Male",
        CreatedAtMs = 12345,
        CustomizationJson = "{\"class\":\"Fighter\"}",
        RawProfileBytes = new byte[] { 0x0A, 0x01, 0x2A },
    };

    [Fact]
    public void World_Is_Seeded_On_Initialize()
    {
        var worlds = _store.GetWorlds();
        Assert.Single(worlds);
        Assert.Equal("aoc-emu-usweat0-local", worlds[0].WorldId);
        Assert.Equal("[EMU] Ashes of Mismanagement", worlds[0].DisplayName);
        Assert.True(worlds[0].Available);
    }

    [Fact]
    public void Character_Create_Get_Delete_RoundTrips()
    {
        var c = Sample("char-1");
        _store.UpsertCharacter(c);
        Assert.True(_store.HasAnyCharacter());

        var got = _store.GetCharacter("char-1");
        Assert.NotNull(got);
        Assert.Equal("Hero_char-1", got!.Name);
        Assert.Equal("Fighter", got.ClassName);
        Assert.Equal(5u, got.Level);
        Assert.Equal(new byte[] { 0x0A, 0x01, 0x2A }, got.RawProfileBytes);

        _store.DeleteCharacter("char-1");
        Assert.Null(_store.GetCharacter("char-1"));
        Assert.False(_store.HasAnyCharacter());
    }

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

    [Fact]
    public void Selection_Write_Read_ByToken()
    {
        _store.UpsertCharacter(Sample("sel-1"));
        _store.AddSelection("sel-1", "token-abc");

        var sel = _store.GetSelectionByToken("token-abc");
        Assert.NotNull(sel);
        Assert.Equal("sel-1", sel!.CharacterId);
        Assert.Equal("token-abc", sel.Token);
    }

    [Fact]
    public void Selection_ByToken_Returns_Null_When_Absent()
    {
        Assert.Null(_store.GetSelectionByToken("missing"));
        Assert.Null(_store.GetSelectionByToken(""));
    }

    [Fact]
    public void LatestSelection_Returns_Most_Recent()
    {
        _store.UpsertCharacter(Sample("old"));
        _store.UpsertCharacter(Sample("new"));
        _store.AddSelection("old", "tok-old");
        _store.AddSelection("new", "tok-new");

        var latest = _store.GetLatestSelection();
        Assert.NotNull(latest);
        Assert.Equal("new", latest!.CharacterId);
    }
}
