// r121 GENERIC ABILITY CATALOG tests (docs/plans/PLAN - Generic Ability Catalog.md):
// the catalog snapshot, the JSON -> store import, the per-cast duration resolution and
// the extended bar-trigger set. The resolution tests hit the PURE core (explicit gate +
// knob parameters) - no env mutation, no parallel-test interference (the M4 design rule).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class AbilityCatalogTests : IDisposable
{
    // Throwaway SQLite file per test (the StoreTests harness pattern).
    private readonly string _dbFile;
    private readonly IEmulatorStore _store;

    public AbilityCatalogTests()
    {
        _dbFile = Path.GetTempFileName();
        _store = new CharacterStore($"Data Source={_dbFile}");
        _store.Initialize();
    }

    public void Dispose()
    {
        if (File.Exists(_dbFile)) { File.Delete(_dbFile); }
        GC.SuppressFinalize(this);
    }

    private static Ability Row(string recordName, ulong? guid, double? seconds, string? display = null) => new()
    {
        RecordName = recordName,
        ClassKey = recordName.Split('_')[0],
        Name = recordName.Contains('_') ? recordName.Split('_', 2)[1] : recordName,
        DisplayName = display,
        Description = "desc " + recordName,
        DesignGuid = guid,
        CooldownExpr = seconds is null ? null : "SelectFloat(upgraded, 2.0, 1.0)",
        CooldownSeconds = seconds,
        DetailJson = "{}",
    };

    // ── snapshot ──

    [Fact]
    public void Catalog_Indexes_By_Guid_RecordName_Class()
    {
        _store.UpsertAbilities([
            Row("Bard_QuickWit", 0x5429E58601CD0000UL, 1.0, "Quick Wit"),
            Row("Mage_Frostbolt", 0x5429E58601FF0001UL, 4.5),
            Row("Rogue_Unresolved", null, null),
        ]);
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);

        Assert.Equal(3, catalog.Count);
        Assert.Equal(2, catalog.ResolvedGuidCount);
        Assert.Equal(2, catalog.CooldownResolvedCount);

        Assert.True(catalog.TryGetByDesignGuid(0x5429E58601CD0000UL, out Ability qw));
        Assert.Equal("Bard_QuickWit", qw.RecordName);
        Assert.Equal("Quick Wit", catalog.GetByRecordName("Bard_QuickWit")!.DisplayName);
        Assert.Null(catalog.GetByRecordName("Nope_Nope"));
        Assert.Single(catalog.GetByClassKey("Bard"));
        Assert.Single(catalog.GetByClassKey("Mage"));
        Assert.Single(catalog.GetByClassKey("Rogue"));
        Assert.Empty(catalog.GetByClassKey("Nope"));
        Assert.Equal(1.0, catalog.GetCooldownSeconds(0x5429E58601CD0000UL));
        Assert.Null(catalog.GetCooldownSeconds(0x0000000000000099UL));
    }

    [Fact]
    public void Catalog_Empty_Store_Is_Valid()
    {
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);
        Assert.Equal(0, catalog.Count);
        Assert.False(catalog.TryGetByDesignGuid(1UL, out _));
        Assert.Empty(catalog.ResolvedCooldownRows);
    }

    // ── import (the JSON artifact -> store hand-off) ──

    [Fact]
    public void Import_Maps_Fields_Preserves_DetailJson_And_Dedups_Guid_Conflicts()
    {
        string jsonPath = Path.ChangeExtension(Path.GetTempFileName(), ".json");
        try
        {
            File.WriteAllText(jsonPath, """
            {
              "schemaVersion": 1,
              "abilities": [
                { "recordName": "Bard_QuickWit", "classKey": "Bard", "name": "QuickWit",
                  "displayName": "Quick Wit", "description": "Jest with target ally",
                  "designGuid": "0x5429E58601CD0000",
                  "expr": "const upgraded = 1; SelectFloat(upgraded, 2.0, 1.0)",
                  "cooldownSecondsBase": 1.0,
                  "assets": ["/Game/UI/Icons/TUI_AbilityIcon_QuickWit_Glee"],
                  "refs": [ { "typeId": 297887639323616934, "objectId": 6064629885900499588 } ],
                  "designGuidSource": "sec000-window-first",
                  "exprFieldAttribution": "unverified" },
                { "recordName": "Mage_Unresolved", "classKey": "Mage", "name": "Unresolved",
                  "displayName": null, "description": null, "designGuid": null, "expr": null },
                { "recordName": "Fake_Colider", "classKey": "Fake", "name": "Colider",
                  "designGuid": "0x5429E58601CD0000", "cooldownSecondsBase": 9.0 }
              ]
            }
            """);

            AbilityCatalogImport.Result result = AbilityCatalogImport.Run(_store, jsonPath);

            Assert.True(result.Found);
            Assert.Equal(3, result.Imported);
            Assert.Equal(1, result.GuidResolved);   // the colider was downgraded (unique index protection)
            Assert.Equal(1, result.GuidConflictsDropped);
            Assert.Equal(2, result.CooldownResolved);

            AbilityCatalog catalog = AbilityCatalog.FromStore(_store);
            Ability qw = catalog.GetByRecordName("Bard_QuickWit")!;
            Assert.Equal(0x5429E58601CD0000UL, qw.DesignGuid);
            Assert.Equal("Quick Wit", qw.DisplayName);
            Assert.Equal(1.0, qw.CooldownSeconds);
            // DetailJson carries the WHOLE row verbatim (assets/refs/attribution included)
            Assert.Contains("TUI_AbilityIcon_QuickWit_Glee", qw.DetailJson);
            Assert.Contains("sec000-window-first", qw.DetailJson);
            Assert.Contains("6064629885900499588", qw.DetailJson);
            // the unresolved row imports with null guid, coexisting with the unique index
            Assert.Null(catalog.GetByRecordName("Mage_Unresolved")!.DesignGuid);
            // the colider kept its cooldown (still generically useful) but lost the guid claim
            Ability colider = catalog.GetByRecordName("Fake_Colider")!;
            Assert.Null(colider.DesignGuid);
            Assert.Equal(9.0, colider.CooldownSeconds);
        }
        finally
        {
            File.Delete(jsonPath);
        }
    }

    [Fact]
    public void Import_Missing_File_Is_NonFatal()
    {
        AbilityCatalogImport.Result result = AbilityCatalogImport.Run(_store, "data/does-not-exist-abilities.json");
        Assert.False(result.Found);
        Assert.Equal(0, result.Imported);
        Assert.Empty(_store.GetAbilities());
    }

    /// <summary>THE REAL-ARTIFACT PIN (r121): the shipped SeedData/abilities.json imports clean
    /// into a real store and the Quick Wit row survives end-to-end (guid, display, the
    /// honest NULL cooldown base (r122), the ch3 map key inside DetailJson). The extractor's
    /// own pins cover generation;
    /// this covers the consumer contract against the artifact-as-shipped.</summary>
    [Fact]
    public void Import_RealArtifact_EndToEnd_QuickWit()
    {
        // Repo-root walk-up (the DocRepo/ProductionEmitDir pattern).
        string? dir = AppContext.BaseDirectory;
        string artifact = "";
        while (dir is not null)
        {
            string candidate = Path.Combine(dir, "AOC-ROTP-CS.sln");
            if (File.Exists(candidate))
            {
                artifact = Path.Combine(dir, "src", "Aoc.Server", "SeedData", "abilities.json");
                break;
            }
            dir = Path.GetDirectoryName(dir);
        }
        Assert.True(File.Exists(artifact), "real artifact missing: " + artifact);

        AbilityCatalogImport.Result result = AbilityCatalogImport.Run(_store, artifact);
        Assert.True(result.Found);
        Assert.True(result.Imported >= 1000, "row sanity: " + result.Imported);
        Assert.Equal(0, result.GuidConflictsDropped); // the extractor guarantees unique claims

        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);
        Assert.True(catalog.TryGetByDesignGuid(0x5429E58601CD0000UL, out Ability qw));
        Assert.Equal("Bard_QuickWit", qw.RecordName);
        Assert.Equal("Quick Wit", qw.DisplayName);
        Assert.NotNull(qw.Description);
        Assert.Contains("Bard_QuickWit_Apply", qw.Description);
        Assert.Null(qw.CooldownSeconds); // r122 NULL-OUT: the SelectFloat base was MIS-attributed
        // (r121 D2: the true 8 s = the character GlobalCoolDown; Cooldown @record+0x298 is a
        // compiled FAoCExpression, never dbc plain text). Re-pin only after the D3 schema dig.
        // the ch3 map key link survives - refs ride the artifact in DECIMAL (the dbc form:
        // 6064629885900499588 == 0x5429E4BFDB512A84)
        Assert.Contains("6064629885900499588", qw.DetailJson);
    }

    // ── the M4 duration resolution (PURE core - no env) ──

    private AbilityCatalog CatalogWithQw()
    {
        return BuildCatalog(Row("Bard_QuickWit", 0x5429E58601CD0000UL, 2.5, "Quick Wit"));
    }

    private AbilityCatalog BuildCatalog(Ability row)
    {
        _store.UpsertAbilities([row]);
        return AbilityCatalog.FromStore(_store);
    }

    [Fact]
    public void Resolution_GateOff_Always_Default()
    {
        AbilityCatalog catalog = CatalogWithQw();
        (double seconds, string source) = GameplayCooldownReplyEmitter.CooldownSecondsResolved(
            catalog, 0x5429E58601CD0000UL, gateEnabled: false, knobExplicitOrZero: 0);
        Assert.Equal(GameplayCooldownReplyEmitter.DefaultCooldownSeconds, seconds);
        Assert.Equal("default", source);
    }

    [Fact]
    public void Resolution_GateOn_ResolvedRow_UsesCatalog()
    {
        AbilityCatalog catalog = CatalogWithQw();
        (double seconds, string source) = GameplayCooldownReplyEmitter.CooldownSecondsResolved(
            catalog, 0x5429E58601CD0000UL, gateEnabled: true, knobExplicitOrZero: 0);
        Assert.Equal(2.5, seconds);
        Assert.Equal("catalog", source);
    }

    [Fact]
    public void Resolution_GateOn_Knob_Explicitly_Set_Knob_Wins()
    {
        // THE r121 PRECEDENCE LAW: the operator knob stays the live discriminator
        // (the r119 120 s proof rides it) - it beats the catalog.
        AbilityCatalog catalog = CatalogWithQw();
        (double seconds, string source) = GameplayCooldownReplyEmitter.CooldownSecondsResolved(
            catalog, 0x5429E58601CD0000UL, gateEnabled: true, knobExplicitOrZero: 120.0);
        Assert.Equal(120.0, seconds);
        Assert.Equal("knob", source);
    }

    [Fact]
    public void Resolution_GateOn_Unresolved_Row_Falls_To_Default()
    {
        AbilityCatalog catalog = BuildCatalog(Row("Bard_QuickWit", 0x5429E58601CD0000UL, null));
        (double seconds, string source) = GameplayCooldownReplyEmitter.CooldownSecondsResolved(
            catalog, 0x5429E58601CD0000UL, gateEnabled: true, knobExplicitOrZero: 0);
        Assert.Equal(GameplayCooldownReplyEmitter.DefaultCooldownSeconds, seconds);
        Assert.Equal("default", source);

        // a guid with NO row at all behaves the same
        (seconds, source) = GameplayCooldownReplyEmitter.CooldownSecondsResolved(
            catalog, 0x00000000DEADBEEFUL, gateEnabled: true, knobExplicitOrZero: 0);
        Assert.Equal(GameplayCooldownReplyEmitter.DefaultCooldownSeconds, seconds);
        Assert.Equal("default", source);
    }

    [Fact]
    public void Resolution_Null_Catalog_Behaves_As_Baseline()
    {
        (double seconds, string source) = GameplayCooldownReplyEmitter.CooldownSecondsResolved(
            null, 0x5429E58601CD0000UL, gateEnabled: true, knobExplicitOrZero: 0);
        Assert.Equal(GameplayCooldownReplyEmitter.DefaultCooldownSeconds, seconds);
        Assert.Equal("default", source);
    }

    // ── the M4 trigger-set seam (explicit gate param via catalog presence) ──

    [Fact]
    public void TriggerSet_NoCatalog_Or_GateOff_Is_StaticsOnly()
    {
        IReadOnlyList<(ulong, string)> statics = Abilities.BarTriggerSet(null, catalogEnabled: false);
        Assert.Single(statics);
        Assert.Equal(0x5429E58601CD0000UL, statics[0].Item1);

        _store.UpsertAbilities([
            Row("Bard_QuickWit", 0x5429E58601CD0000UL, 1.0, "Quick Wit"),
            Row("Mage_Frostbolt", 0x5429E58601FF0001UL, 4.5),
        ]);
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);
        IReadOnlyList<(ulong, string)> off = Abilities.BarTriggerSet(catalog, catalogEnabled: false);
        Assert.Single(off); // gate off = byte-identical baseline set
    }

    [Fact]
    public void TriggerSet_GateOn_Extends_With_Resolved_Cooldown_Rows()
    {
        _store.UpsertAbilities([
            Row("Bard_QuickWit", 0x5429E58601CD0000UL, 1.0, "Quick Wit"),
            Row("Mage_Frostbolt", 0x5429E58601FF0001UL, 4.5, "Frostbolt"),
            Row("Rogue_NoCooldown", 0x5429E58601FF0002UL, null), // no cooldown base -> not a trigger
        ]);
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);

        IReadOnlyList<(ulong, string)> set = Abilities.BarTriggerSet(catalog, catalogEnabled: true);
        Assert.Equal(2, set.Count);
        Assert.Contains(set, t => t.Item1 == 0x5429E58601CD0000UL);
        Assert.Contains(set, t => t.Item1 == 0x5429E58601FF0001UL && t.Item2 == "Frostbolt");
    }

    [Fact]
    public void DetectBarTrigger_Finds_Catalog_Row_Id_Under_Gate()
    {
        _store.UpsertAbilities([Row("Mage_Frostbolt", 0x5429E58601FF0001UL, 4.5, "Frostbolt")]);
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);

        byte[] payload = new byte[40];
        BitConverter.TryWriteBytes(payload.AsSpan(13), 0x5429E58601FF0001UL);

        // gate OFF: the extension is inert (the id is unknown to the statics) - the detector
        // reads the gate via GetCommandLineArg, so assert the STATIC path through the legacy
        // overload (env is clean in tests; this pins the baseline behavior).
        Assert.False(Abilities.TryDetectBarTriggerAbilityId(payload, out _, out _));

        // BarTriggerSet(catalog, true) IS the gate-on set; detection semantics on it:
        IReadOnlyList<(ulong, string)> set = Abilities.BarTriggerSet(catalog, catalogEnabled: true);
        Assert.Contains(set, t => t.Item1 == 0x5429E58601FF0001UL);
    }

    [Fact]
    public void DesignAbilityName_Catalog_First()
    {
        _store.UpsertAbilities([Row("Mage_Frostbolt", 0x5429E58601FF0001UL, 4.5, "Frostbolt")]);
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);

        Assert.Equal("Frostbolt", Abilities.GetDesignAbilityName(0x5429E58601FF0001UL, catalog));
        // statics still name Quick Wit with no catalog
        Assert.Equal("Quick Wit", Abilities.GetDesignAbilityName(0x5429E58601CD0000UL));
        Assert.Equal("Unknown Design Ability", Abilities.GetDesignAbilityName(0x1234UL, catalog));
    }

    // ── r121b: the ONE-SHOT import command surface (user decision: importing must not
    //    be part of running the server - Program.cs branches on these, then Exits) ──

    [Fact]
    public void ImportCommand_Token_Is_First_Position_Only_And_Case_Insensitive()
    {
        Assert.False(AbilityCatalogImport.IsImportCommand(null));
        Assert.False(AbilityCatalogImport.IsImportCommand([]));
        // plain server knob forms (the "NAME value" + "NAME=value" shapes) are NOT imports
        Assert.False(AbilityCatalogImport.IsImportCommand(["AOC_CH77_COOLDOWN_FROM_CATALOG", "1"]));
        Assert.False(AbilityCatalogImport.IsImportCommand(["AOC_ABILITY_CATALOG_PATH=C:/x/y.json"]));
        // the token, both accepted spellings, any case
        Assert.True(AbilityCatalogImport.IsImportCommand(["import-abilities"]));
        Assert.True(AbilityCatalogImport.IsImportCommand(["--import-abilities"]));
        Assert.True(AbilityCatalogImport.IsImportCommand(["IMPORT-Abilities", "C:/some/artifact.json"]));
        // NOT in a later position (server mode must never be hijacked by a value string)
        Assert.False(AbilityCatalogImport.IsImportCommand(["AOC_KNOB", "import-abilities"]));
    }

    [Fact]
    public void ImportCommand_Path_Positional_Beats_Default()
    {
        // the knob/default (passed in by Program) carries when no positional given...
        Assert.Equal("C:/default/abilities.json",
            AbilityCatalogImport.ImportPathFrom(["import-abilities"], "C:/default/abilities.json"));
        Assert.Equal("C:/default/abilities.json",
            AbilityCatalogImport.ImportPathFrom(["import-abilities", "   "], "C:/default/abilities.json"));
        // ...and the positional wins over it
        Assert.Equal("C:/elsewhere/abilities.json",
            AbilityCatalogImport.ImportPathFrom(["import-abilities", "C:/elsewhere/abilities.json"], "C:/default/abilities.json"));
    }
}
