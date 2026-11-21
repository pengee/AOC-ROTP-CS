// THE CONVERSION LEDGER (r63, 2026-11-08 - the generative-emission program,
// docs/plans/PLAN - Generative Emission Conversion.md).
//
// This is the single declared inventory of captured-bytes debt on the emission paths.
// It exists because the no-splicing directive was prose-only for ten rounds and the
// r58-r62 arc kept adding gate-ON splices the aggregated metric did not name. The
// governance (mirrored by ConversionLedgerTests):
//   1. COMPLETENESS - every production file in Protocol/Emit carrying embedded capture
//      arrays must appear in this ledger; and every ledger line must still point at a
//      real file (stale entries are errors - the ledger is maintained, not remembered).
//   2. NO-GROWTH - DefaultPathDebtBits() (measured from the probes themselves) may only
//      shrink; raising BaselineDefaultPathDebtBits requires a user decision, never an
//      incidental one. A new splice can therefore only ship as a swap.
//   3. TAG COVERAGE - every file that copies probe bytes tags them through
//      EmissionProvenance (or is a declared proxy whose consumer tags on its behalf).
//   4. DEBT IS GATED OFF - the default live path may only ship regions in the
//      DefaultPath list; DeadPendingDeletion entries are forensic gate-OFF paths and
//      MUST NOT gain new defaults (the ch77 replay was demoted here by the 2026-11-08
//      calibration run: captured component checksums 594/596/598 = NetChecksumMismatch
//      fatal; the replay can never match a fresh world and is replaced by G2).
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
    /// <summary>Regions shipped on the default live path today (per session, unless the
    /// notes say otherwise). r63 baseline total: 536,875 bits.</summary>
    public static IReadOnlyList<LedgerEntry> DefaultPath { get; } =
    [
        new(
            EmissionProvenance.Regions.Ch6GameState,
            nameof(GameStateChainRegionProbe),
            () => GameStateChainRegionProbe.ContentBits,               // 127,314
            LedgerState.Splicing, LedgerPhase.G4_Ch3WindowsAndCh6,
            "the r23 begin-play window, verbatim, no remaps. Geometry (r78 sweep): 3,473b export trio "
            + "388b SNA (actor 4608|60|1860730596) + ONE ActorRootRepLayout block [3861..127,314) = the "
            + "FRepLayout walk chain (same family as the ch19 actor root, NOT the [handle][SIP] changelist; "
            + "r78 'No Max in [2..1200]' was the pre-r89 tiling). Handle map v79/v78: GameState node 18..33 "
            + "(GameTimeScalar=6.0, CombatSettings, the NodeIDToClientNodeData VERRA registry, war rewards, "
            + "quest cache). r98 (P5) GENERATIVE TWIN behind AOC_GAMESTATE_GENERATIVE: export head re-encoded "
            + "through PackageMapExporter + SNA from the pinned triples, BOTH bit-identical to the capture "
            + "(swap test). The r98 SPARSE block LOST the live A/B (2026-11-16: world entered BROKEN - no "
            + "environment, no mesh, no UI - world entry rides CONTENT, not just COMPLETION). r99 adds the "
            + "ENGINE-STATE HEAD to the walk chain (GameStateRootBlockEmitter: v81b-anchored wire ordinals "
            + "1,8,16,19,21,23,28,30 = AuthServerID=0, RemoteRole=1, Role=4, GameMode static ref "
            + "0xF417B1429E1749E1, begunPlay=1, ReplicatedWorldTimeSecondsDouble = session clock, "
            + "GameTimeScalar=6.0, GameTimeNightAccelerationScalar=6.0; round-trip bit-exact through bit 360, "
            + "Debugging/p5_ch6_head_roundtrip.py). The per-session registry/war/quest containers stay omitted "
            + "(no-splice directive). FLIPPED DEFAULT ON AT r99b (r99 live run PASSED 2026-11-17: ch6 Completed "
            + "at exactly 774 bits, Channel 6 fully open + SetChannelActor AoCGameStateBP_C + checksum 21241939, "
            + "zero Mismatch/bIncompatible, world alive - environment, pawn mesh, HUD/UI; known benign deltas "
            + "only: 1 PVP-effect line + 3 UNodeAudioComponent lines = the omitted node-registry's audio side). "
            + "EMITTED-captured (EmissionProvenance) ~268,552 -> ~141,238; the probe's 127,314 stays "
            + "the ratchet measure until the field deletes at G5 (Ch3Config precedent)."),
        new(
            EmissionProvenance.Regions.Ch3PostInit,
            nameof(PcPostInitWindowProbe),
            () => PcPostInitWindowProbe.Window1Bits + PcPostInitWindowProbe.Window2Bits
                + PcPostInitWindowProbe.Window3Bits + PcPostInitWindowProbe.PlainTotalBits
                + PcPostInitWindowProbe.Wrapped1Bits + PcPostInitWindowProbe.Wrapped2Bits,   // 168,668
            LedgerState.Splicing, LedgerPhase.G4_Ch3WindowsAndCh6,
            "3 storage windows + 17 plains + 2 wrapped; 1 pawn-guid remap; FItemStorageData head pinned, node array = the G4 sweep | r77: THE THREE STORAGE WINDOWS (63,523) GENERATIVE and DEFAULT ON (AOC_STORAGE_GENERATIVE, live-proven r76c: three completions 13,341/29,906/18,697 + minted trio resolved + spell bar back). Live emission from this region = 105,145b ONLY; the 63,523 stays listed until the PcPostInitWindowProbe Window1/2/3 fields are deleted (G5, after the replay-quarantine retire window). Remaining 105,145 = the war/name-registry plains+wrapped (separate track, P4b). "
            + "r100 GATE SHIPPED: AOC_CH3_REGISTRY_GENERATIVE (default OFF = the captured continuation still ships; ON = "
            + "sparse-omit, storage trio only). v81c live decode 2026-11-18 named EVERY content block: "
            + "ClientReceiveSiegeSummary x38 + ClientReceiveNodeSummary x5 + ClientUpdateGroup + "
            + "ClientReceiveActionbarSlotPayload + ClientReceiveStoragePayload + RequestRegisterWithEACServer "
            + "(Debugging/output/v81c_ch3_registry_tables.md) = 100% per-session display RPC pushes, zero bootstrap. "
            + "r101 LIVE A/B VERDICT 2026-11-18 (docs/RUNBOOK-batch-r100.md): gate ON = spell bar DEAD (Quick Wit uncastable) - "
            + "plain1's ClientReceiveActionbarSlotPayload (handle 213) is LOAD-BEARING after all: the client's own "
            + "ServerSetActionbarSlotUseData uplinks wait for this server push; its TArray<FActionbarSlotRuntimeData> carries the "
            + "authoritative slots (e0 = Quick Wit AbilityId 0x5429E58601CD0000 / SkillRankId 0x5429E58602DA0000, decoded offline). "
            + "Elements 1-4 framing resisted offline decode -> v81d property-narration run (docs/RUNBOOK-trace-v81d.md) then "
            + "r102 LAW-FORM (WriteRpcBlock(213) from server state, same gate); the other 20 blocks stay sparse-omit. "
            + "r102 SHIPPED 2026-11-19: the v81d run PASSED and the client narrated the whole value region - "
            + "[1b has][u16 Num=5][5 x FIXED-495-bit element (Bank32|Slot32|Use4|Inst3|Ability64|Rank64|PetCommand64 "
            + "(wire-real, not in the SDK dump)|ItemRecord64|FGuid 4x32|Rarity4|Quality32|Combo4)][1b ReturnValue]; "
            + "rank id corrected 0x5429E58602DA0005; handle 213 re-verified bit-exact (fixed 11-bit h<<1 field, "
            + "canonical WriteRpcBlock unchanged). World/ActionbarSlotTable + ActionbarRpcEmitter ship the generative "
            + "2,537-bit trailer bunch when the gate is ON (re-encode BIT-EXACT vs the capture, ActionbarLawFormTests); "
            + "the gate-OFF default path is byte-unchanged; live A/B = docs/RUNBOOK-batch-r102.md. "
            + "r102b FLIPPED DEFAULT ON 2026-11-19 (live PASS, stamp r102: Quick Wit present + CASTABLE off the "
            + "generative push, trio 13341/15655/18697, zero framing errors, profile = baseline; the client's "
            + "AddPropertyCmd fallback names ActionbarSlotUseData:PetCommandId independently; siege/node request "
            + "loops volume 100 = expected benign). THE REGISTRY TRACK IS CLOSED on the default path - 0 = replay "
            + "rollback; gate-ON drops the region's EMITTED-captured "
            + "to 0, the probe's 105,145 stays listed until field deletion at G5 (Ch3Config precedent). "
            + "r83 KNOWN DEFECT: W2 (Equipment, 30,427b) zero-fill Mismatch-reads since r76b (its value length is "
            + "content-shaped - item records; the client read comes up short -> the PC's ClientReceiveStoragePayload "
            + "field cache goes bIncompatible and W3 is then SKIPPED (r82 timeline); no functional loss observed - the "
            + "functional trio is the ch19 one, ch3 pushes ride post-race by design). r85 FIX SHIPPED: the GRID LAW "
            + "(valueBits = 837 + 89 x SlotCount, one 89-bit empty FItemStorageNode per slot) - W2 now emits at its own "
            + "law length (ch3 processed 15,655 / ch19 15,652, f1==f2==count; the r75 41 was a read artifact) + the 971 "
            + "push generative (bind-contract 10341556, 48 slots). r85b CONFIRMATION RUN PASSED (no-flags live run): ZERO "
            + "Mismatch/bIncompatible anywhere + ch3 W3 lands + completions 13,341/15,655/18,697 and 13,338/15,652/18,694."),
        new(
            EmissionProvenance.Regions.Ch3Config,
            nameof(PlayerConfigWindowProbe),
            () => PlayerConfigWindowProbe.Fragments.Sum(f => f.ContentBits),                  // 50,113 captured-baseline
            LedgerState.Splicing, LedgerPhase.G4_Ch3WindowsAndCh6,
            "DEFAULT-GENERATIVE r72b (LIVE-PROVEN r72 - windows complete at 1,315/4,638 all-generative: minted exports + "
            + "XPTracker + sparse QC + minimal walk-chains [ord9 pawn][ord53 name][SIP0] + empty FTUE). Captured bits ride "
            + "ONLY the two gate-0 rollback paths + the walk-test oracle now; the entry leaves with the probe when the "
            + "rollback obligation releases (G5). Splicing kept honest per NoConvertedEntry_RidesTheDefaultPathList."),
        new(
            EmissionProvenance.Regions.Ch19AppearanceRegion,
            nameof(AppearanceChainRegionProbe),
            () => AppearanceChainRegionProbe.ContentBits,                                     // 29,350
            LedgerState.Splicing, LedgerPhase.G3_AppearanceRung3AndWrapper,
            "incl. the 26,950b morph block. RUNG-3 CLOSED 2026-11-20: the ord-7 struct interior = the M1 law "
            + "(MorphBlockSynthesizer.WriteStructValue/ReadStructValue; record Debugging/output/G3-header-law-2026-11-19.txt), "
            + "generative end-to-end bit-exact vs the genuine payload (MorphStructLawTests) - r104c LIVE PASSED "
            + "(ch19 29,638b completed, zero errors, per-character store face) and the gates "
            + "AOC_SYNTH_MORPH + AOC_APPEARANCE_FROM_STORE are DEFAULT ON since r104d: the morph struct value "
            + "emitted on the live path is 100% GENERATED. WRAPPER CLOSED r105b 2026-11-21: the SNA + all blocks are "
            + "emitted END-TO-END by Ch19WrapperEmitter (AOC_CH19_WRAPPER_GENERATIVE DEFAULT ON; live A/B PASSED - "
            + "ch19 29,638b completed on-par with baseline, zero property-receive errors). The region's EMITTED-captured "
            + "reads ZERO; the probe bytes remain ONLY as the gate-0 rollback replay + the W1 swap/law oracles "
            + "(state stays Splicing per NoConvertedEntry_RidesTheDefaultPathList; entry leaves with the probe at G5)."),
        new(
            EmissionProvenance.Regions.Ch19AppearanceTail,
            nameof(AppearanceChainTailProbe),
            () => AppearanceChainTailProbe.Fragments.Sum(f => f.ContentBits),                 // 151,108
            LedgerState.Splicing, LedgerPhase.G3_AppearanceRung3AndWrapper,
            "chSeq 959-983: GUIDExport pInits + storage pushes + the 972 component-state window + the 983 equip delta. "
            + "r82-r85b (P6-a + P6-b) CLOSED LIVE: the storage chunk 959-971 (68,664b) is FULLY GENERATIVE behind "
            + "AOC_STORAGE_CH19_GENERATIVE (DEFAULT ON since r84/r85; pawn-space h108/128, minted trio + the bind "
            + "10341556) at the GRID-LAW geometry (valueBits = 837 + 89 x SlotCount; one 89-bit empty node per slot). "
            + "r86-r97 (P6-c) CLOSED the 972-983 component chunk (82,444b) DECODE + generative WRITERS: all 11 regions "
            + "(pInit head + 9 blocks) now have ZERO-BIT-DIFF generative emitters. 7 are DEFAULT ON (Stats r90b; "
            + "Combat/Resource/Root/Alignment r94b; pInit head r95b) - only 18,462b (Owner 613 + Appearance 796 + "
            + "Ability 14,038 + BaseChar 3,015) still ride the replay, each behind a gate-OFF generative twin "
            + "(AOC_CH19_{OWNER,APPEARANCE,ABILITY,BASECHAR}_GENERATIVE); the ELEVEN-SWAP test = whole-window "
            + "base64-identical with every gate ON. THE FOUR FLIPPED DEFAULT ON AT r97b (batch run PASSED 2026-11-16: "
            + "Completed 78,235 bits exact, zero Mismatch/bIncompatible/ConnectionLost) - 0 replayed bits remain. The "
            + "probe's 151,108 stays the ratchet measure until the fields delete at G5 (Ch3Config precedent). r85b "
            + "live evidence (storage): pawn completions 13,338/15,652/18,694 law-exact, ZERO Mismatch/bIncompatible."),
        new(
            EmissionProvenance.Regions.Ch19PawnDelta,
            nameof(PawnPostInitDeltaProbe),
            () => PawnPostInitDeltaProbe.TotalBits,                                           // 6,725
            LedgerState.Splicing, LedgerPhase.G1c_PawnDeltas,
            "984/985/986 post-init deltas; 985 = the granted-ability state (action bar); BackwardsCompatible_r grammar | "
            + "r101 GATE SHIPPED: AOC_PAWN_DELTAS_GENERATIVE (default OFF = replay; ON = omit all three). v81c decode 2026-11-18: "
            + "984 = ReliableClientMoveResponsePacked (the NetDormancy guess overturned), 986 = ClientReceiveRequestedActiveWars + "
            + "ClientReceiveOrgWarStats (war display, the P4b law), and 985 is a BYTE-EXACT DUPLICATE of the ch19-tail 971 storage "
            + "push (zero byte diff vs AppearanceChainTailProbe; that content generative since r85) - the trio carries NOTHING our "
            + "session does not already emit. FLIPPED DEFAULT ON AT r101b (batch run 2026-11-18: world alive, movement clean, "
            + "error profile IDENTICAL to baseline - the IsError/corrupted-seq pair proven genuine-session-side by the v81c trace "
            + "too; the r101 batch PARTIAL verdict belongs to the registry gate, not this one). The 6,725 stays listed "
            + "until probe deletion at G5 (Ch3Config precedent)."),
        new(
            EmissionProvenance.Regions.Ch3LoginConstants,
            nameof(PcPostOpenPropertyEmitter),
            () => PcPostOpenPropertyEmitter.CapturedValueBitsTotal,                           // 3,449 (h69 behind the retired gate only - camera law-formed at r103)
            LedgerState.Splicing, LedgerPhase.G1b_LoginConstants,
            "RETIRED r74 (LIVE-PROVEN r73 A/B 2026-11-10: environment activates identically WITHOUT the h69 push - the default route now carries ONLY the camera 18b; default path 3,467 -> 18). h69 blob 3,449 = SDK-pinned (r63) ClientUpdateMultipleLevelsStreamingStatusCompressed(const TArray<uint8>&); decode did not close (shift-1-ASCII streaming-region path list + state tables = capture-session region state); blob kept ONLY behind AOC_SEND_H69_STATUS=1 until G5 deletion. Camera h50 RESOLVED at v81c 2026-11-18 (RPCRET p0 = FName index 759 = \"Default\") + width-pinned at v81d (SIMP pos 1 tot 18 = [has][17b compact FName]); **CAMERA CONVERTED AT r103** - decomposed law-form (WriteCameraModeValue: has + compact-field 1331), BIT-IDENTICAL to the captured 0x0A67 window (identity test + the chSeq-992 golden test), SetCameraModeHex DELETED (ratchet -18). The 759->1331 index composition = IntrepidNet's compact-FName codec, BANKED as an IDA sub-job for full semantic closure (does not block the conversion - the mode constant Default is written on the narrated frame). DEFAULT-PATH CAPTURED FOR THIS REGION NOW 0. CONVERTED at r63: ClientSetTime 130b (two raw-flagged doubles from the session clock)."),
    ];

    /// <summary>Captured paths NOT on the default route: dead replays + diagnostics kept
    /// gate-OFF. They still count as ledger debt until deleted (completeness scan covers them).</summary>
    public static IReadOnlyList<LedgerEntry> GateOffOrDead { get; } =
    [
        new(
            EmissionProvenance.Regions.Ch77AbilityReply,
            nameof(Ch77ReplyProbe),
            () => Ch77ReplyProbe.Initial.Bits + Ch77ReplyEmitter.LastBlockStartBit,           // 7,598 per press
            LedgerState.DeadPendingDeletion, LedgerPhase.G2_Ch77Generative,
            "DEAD per the 2026-11-08 calibration run (AOC.log): the window completed at 4805 + the stat FastArrays APPLIED, but the "
            + "closer's blocks reference captured components 594/596/598 under captured checksums -> NetChecksumMismatch FATAL "
            + "(the 2026-08-25 law). AOC_SEND_ABILITY_REPLY default flipped OFF at r63; G2 replaces it - never re-default this."),
        // r63 G1a (2026-11-08) DELETED three dead entries with their sources:
        //   ch4-stat-array (StatArrayWriteEmitter+Probe - the r36b RPC-CALL-header dead
        //   route; stats now land via ch77 per the 2026-11-08 calibration),
        //   ch19-appearance-genuine-diagnostic (AppearanceGenuinePayloadProbe - v31/v32
        //   trace route superseded by the appearance chain),
        //   ch3-nameupdate-prefix (NameUpdateBunch V1 + KPrefix - the r50 bunch-content
        //   law; V2 (generative) remains gated behind AOC_SPAWN_MINIMAL pending the
        //   content-block name form).
        new(
            "pawn-template-doc-blobs",
            nameof(PawnSpawnTemplate),
            () => (PawnSpawnTemplate.S0Tail.Length + PawnSpawnTemplate.B1Tail.Length
                + PawnSpawnTemplate.B2Tail.Length + PawnSpawnTemplate.B3Tail.Length
                + PawnSpawnTemplate.B4Pre.Length + PawnSpawnTemplate.B5Payload.Length
                + PawnSpawnTemplate.B6Pre.Length + PawnSpawnTemplate.B6Post.Length
                + PawnSpawnTemplate.B7Payload.Length + PawnSpawnTemplate.B8Tail.Length
                + PawnSpawnTemplate.B9Payload.Length) * 8L,                                       // 2,546
            LedgerState.DeadPendingDeletion, LedgerPhase.G1a_Delete,
            "P1-era documentation blobs; the live pawn is fully synthetic since the P6.2 rework "
            + "(PawnV3BlockGenerator). Referenced only by PawnSpawnTopologyTests (diagnostics) - "
            + "move into the test project or delete; production assembly must not hold capture arrays"),
    ];

    /// <summary>The RATCHET. Set at r63 from the measured default-path debt
    /// (536,875 bits at the r63 audit; 536,745 after the G1b ClientSetTime conversion -
    /// 2026-11-08; 536,727 after the r103 camera law-form - SetCameraModeHex DELETED).
    /// Lowering it is the conversion program's progress bar; raising it
    /// requires an explicit user decision - ConversionLedgerTests fails the build on any
    /// other growth. At G5 this reads 0 and the DefaultPath list is empty.</summary>
    public const long BaselineDefaultPathDebtBits = 536_727;

    /// <summary>Live measurement of the default-path debt, from the sources themselves.</summary>
    public static long DefaultPathDebtBits() => DefaultPath.Sum(e => e.CapturedBits());

    /// <summary>Files that reference a probe but do NOT tag EmissionProvenance directly
    /// because their consumer tags the bytes (or the route is deleted at G1a). The
    /// tag-coverage test asserts each exemption is still needed - stale exemptions fail.</summary>
    public static IReadOnlyList<string> ProxyTagExemptions { get; } =
    [
        nameof(MorphBlockSynthesizer) + ".cs",   // ExtractGenuineStructBits reads the region probe; AppearanceChainEmitter tags the spliced payload
        // (r63 G1a: PawnV3BlockGenerator's exemption retired WITH the AOC_SEND_APPEARANCE_GENUINE route)
    ];
}
