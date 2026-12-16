// WORLD-STATE FIDELITY (r108, F1c): OUR world-state seeds for the registry pushes the
// genuine server sends at world entry (docs/archive/PLAN - World-State Fidelity.md, content
// model (b) B-MINIMAL, user-signed-off 2026-11-27).
//
// THE NODE SET is NOT fabricated: these are the node design-object ids the GENUINE server
// pushed to this exact character at this exact spawn (the fixture spawn
// -777664.5/616578.7/15952.0 = our spawn) as plain17's three ClientRecieveNodeSummary
// calls. The first resolves in the shipped dbc catalogue (Debugging/dbc_dump.py guid) to
// record "Befallen Forge", payload string "Verra_RVR_Dungeon_BefallenForge" — a real Verra
// RvR-dungeon node; the other two are referenced inside that same record (a spawn-region
// cluster). Static ownership (no org), zero plots, no maintenance: an UNINHABITED node IS
// state, not invented outcome (F0 §4).
//
// THE WIRE LAW (WorldStateLawProbeTests, dead-exact 2026-11-27 — triple-verified: fixture
// arithmetic + the 11.22 v81d property narration (fn 119588) + the v81c RPCRET registers).
// The client's LIVE FAoCNodeSummary is 17 net fields — the SDK dump (10) is STALE:
//   [has 1][Node i64][Layout i64][NodeLevel i32][Culture u4]
//   [PlotOverview cnt16][AvailableWars cnt16][NodeSkillPoints cnt16]
//   [A i64][I i32][B i64][b0 u8][b1 u8][b2 u8]
//   [EvaluatedBuildingCostData cnt16][EvaluatedExpansionCostData cnt16]  = 429 b
// The empty-node constants the fixture's own unowned summaries carry: Layout=0, Level=0,
// every array count=0, A=0, I=0, B=MAX_int64 ("no maintenance"), b=0,0,0.
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.World;

public static class WorldStateRegistry
{
    // ── Wire identity (the fixed-11-bit [0][1]-block field, ch3) ─────────────────────
    /// <summary>ClientRecieveNodeSummary's ch3 client-RPC function index (v81c 232;
    /// extracted bit-exact by WorldStateLawProbeTests from the fixture plain17 headers).</summary>
    public const uint NodeSummaryHandle = 232;

    /// <summary>ClientReceiveSiegeSummary's ch3 index (233) — carried for completeness;
    /// B-MINIMAL pushes ZERO sieges (none exist), so no siege block is ever emitted.</summary>
    public const uint SiegeSummaryHandle = 233;

    /// <summary>ClientReceiveRequestedActiveWars' function-EXPORT handle (the 17-bit-header
    /// record grammar; pd986 block1 = [SIP 107][SIP window]).</summary>
    public const uint RequestedActiveWarsExport = 107;

    /// <summary>ClientReceiveOrgWarStats' function-export handle (pd986 block2 = SIP 106) —
    /// adjacent to 108 = ClientReceiveStoragePayload, the r31 anchor-2.</summary>
    public const uint OrgWarStatsExport = 106;

    /// <summary>The unowned-node "no maintenance scheduled" sentinel the fixture carries
    /// in the B scalar (MAX_int64).</summary>
    public const long NoMaintenanceSentinel = long.MaxValue;

    /// <summary>The fixture's spawn-region culture value (plain17 blocks 1+3 read 9).</summary>
    public const byte SpawnRegionCulture = 9;

    public readonly record struct NodeSeed(ulong Node, byte Culture, string Design);

    /// <summary>OUR world-entry node set: the genuine plain17 triple (spawn-region, RvR
    /// dungeon node + its cluster; Befallen Forge named via the shipped dbc catalogue).</summary>
    public static readonly NodeSeed[] SpawnRegionNodes =
    [
        new(0x5429E89C_7DCF02C6UL, SpawnRegionCulture, "Verra_RVR_Dungeon_BefallenForge"),
        new(0x5429E572_11280029UL, SpawnRegionCulture, "BefallenForge cluster (dbc ref +441)"),
        new(0x5429E89C_7ABB0012UL, SpawnRegionCulture, "BefallenForge cluster (dbc ref +945)"),
    ];

    /// <summary>Value bits of an empty (unowned, unplotted, unmaintained) node summary.</summary>
    public const int EmptyNodeSummaryBits = 429;

    /// <summary>Value bits of an empty TArray RPC param: [has 1][count u16 = 0] (the no-
    /// trailer array law, dead-exact on both pd986 windows).</summary>
    public const int EmptyArrayParamBits = 17;

    /// <summary>Write the 429-bit empty NodeSummary param stream for one seed (field order +
    /// widths = the header law; constants = the fixture's unowned values).</summary>
    public static void WriteEmptyNodeSummaryValue(Ue5BitWriter w, in NodeSeed seed)
    {
        w.WriteBit(1);                                       // param presence bit (the [has][value] law, r103 camera precedent)
        w.WriteBits(seed.Node, 64);                          // Node (design-object id)
        w.WriteBits(0, 64);                                  // Layout (unlanded)
        w.WriteBits(0, 32);                                  // NodeLevel
        w.WriteBits(seed.Culture, 4);                        // Culture (ECharacterRace, 4-bit read)
        w.WriteBits(0, 16);                                  // PlotOverview count (uninhabited)
        w.WriteBits(0, 16);                                  // AvailableWars count
        w.WriteBits(0, 16);                                  // NodeSkillPoints count
        w.WriteBits(0, 64);                                  // A (fixture 0)
        w.WriteBits(0, 32);                                  // I (fixture 0)
        w.WriteBits((ulong)NoMaintenanceSentinel, 64);       // B (no maintenance scheduled)
        w.WriteBits(0, 8); w.WriteBits(0, 8); w.WriteBits(0, 8);   // b0/b1/b2 (fixture 0)
        w.WriteBits(0, 16);                                  // EvaluatedBuildingCostData count
        w.WriteBits(0, 16);                                  // EvaluatedExpansionCostData count
    }

    /// <summary>Write an empty TArray param value ([has 1][count u16 = 0], no trailer) —
    /// the zero-wars / zero-org-stats answer shape.</summary>
    public static void WriteEmptyArrayParamValue(Ue5BitWriter w)
    {
        w.WriteBit(1);
        w.WriteBits(0, 16);
    }
}
