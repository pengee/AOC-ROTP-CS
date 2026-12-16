// THE CONVERSION LEDGER - CLOSED FORM (r63 2026-11-08 -> G5 2026-11-21,
// docs/archive/PLAN - Generative Emission Conversion.md).
//
// The ledger was the single declared inventory of captured-bytes debt on the emission paths:
// born because the no-splicing directive was prose-only for ten rounds and the r58-r62 arc kept
// adding gate-ON splices the aggregated metric did not name. Its four governance rules (mirrored
// by ConversionLedgerTests) were: COMPLETENESS (every capture-bearing Protocol/Emit file declared,
// no stale entries), NO-GROWTH (DefaultPathDebtBits() only shrinks; raising the baseline is a user
// decision), TAG COVERAGE (probe-byte copiers tag through EmissionProvenance), and DEBT GATED OFF
// (the default live path ships only DefaultPath regions; dead forensics must not regain defaults).
//
// G5 (round 106) ships the program's end state: BOTH lists EMPTY and the ratchet pinned at ZERO.
// Every captured region converted live-proven (r63-r105b) and the probe bytes moved to reader-side
// test oracles (src/Aoc.GameServer.Tests/Oracle/, same-FQN copies); the rollback replays are
// deleted, not gated. The types stay because ConversionLedgerTests keeps enforcing the closed
// state: a NEW capture array in Protocol/Emit fails COMPLETENESS (it would need a ledger row + a
// declared conversion phase), and DefaultPathDebtBits() <= 0 fails NO-GROWTH on contact.
namespace Aoc.GameServer.Protocol.Emit;

public enum LedgerState
{
    /// <summary>Captured bytes ship on the default live path, awaiting conversion.</summary>
    Splicing,
    /// <summary>Proven dead or retired; forensics-only behind a default-OFF gate; delete on schedule.</summary>
    DeadPendingDeletion,
    /// <summary>Converted - generative bytes ship; the source entry is removed with the probe.</summary>
    Converted,
}

public enum LedgerPhase
{
    G1a_Delete,
    G1b_LoginConstants,
    G1c_PawnDeltas,
    G2_Ch77Generative,
    G3_AppearanceRung3AndWrapper,
    G4_Ch3WindowsAndCh6,
}

/// <summary>One declared unit of captured debt. <see cref="CapturedBits"/> measures the
/// CURRENT bytes from the declaring source, so the ratchet tracks edits, not comments.</summary>
public sealed record LedgerEntry(
    string Region,
    string Source,
    Func<long> CapturedBits,
    LedgerState State,
    LedgerPhase Phase,
    string Notes);

public static class ConversionLedger
{
    /// <summary>Regions shipped on the default live path today. EMPTY since G5 (r106): the
    /// arc 536,875 -> 0 is documented round-by-round in docs/STATUS.md + the PLAN.</summary>
    public static IReadOnlyList<LedgerEntry> DefaultPath { get; } = [];

    /// <summary>Gate-OFF/dead forensic paths. EMPTY since G5 (r106): the last one (the ch77
    /// ability replay, demoted by the r63 calibration) left production with its probe.</summary>
    public static IReadOnlyList<LedgerEntry> GateOffOrDead { get; } = [];

    /// <summary>Sum of the default-path entries' captured bits (the ratchet measurement).</summary>
    public static long DefaultPathDebtBits() => DefaultPath.Sum(e => e.CapturedBits());

    /// <summary>The one-way ratchet: ZERO since G5 (r106, 2026-11-21) - the default live path
    /// emits no captured bytes. Restoring any value here requires an explicit user decision.</summary>
    public const long BaselineDefaultPathDebtBits = 0;

    /// <summary>Files exempt from the probe-tag coverage rule. EMPTY since G5 (r106) - no
    /// production file reads probe bytes any more.</summary>
    public static IReadOnlyList<string> ProxyTagExemptions { get; } = [];
}
