# RUNBOOK — batch r108: world-state fidelity F2 (generative node summaries + zero-war/zero-org answers, A/B)

> **Status:** **CLOSED FOR THE NODES HALF 2026-11-28 (r108c: nodes FLIPPED DEFAULT ON).** The r108b
> nodes-only run (war off) LIVE PASSED — world entered + stable, 5 ability casts, error profile =
> baseline on EVERY metric (0 fatals, corrupt/corrupted + PVP + NodeAudio counts identical to
> `AOC-r107p-tag-fix.log`), and the ONE good delta: `AddPropertyCmd AoCNodeSummary*` registrations
> 0 → 11 = the client CONSUMES our node data. The request loops did NOT drop (49 vs 49) → the
> "unsolicited summaries silence the loops" hypothesis is CLOSED AS REFUTED (refresh cadence).
> **WAR HALF STILL OPEN** — the record-header live-trace dig (below) is unblocked from the nodes
> result. The original 2026-11-27 PARTIAL run + full bisect are kept below for the trail.
>
> _Original PARTIAL record (2026-11-27):_ The client failed back to
> character select (`ConnectionLost`) WITH the culprit pinned in the log: the ch3 NODE bunch was
> **dispatched clean** (the client fired the `AoCNodeSummary`/`AoCNodeSummaryPlot`/`RelicInstance`
> AddPropertyCmd family, zero ch3 errors — the node push is LIVE-GOOD); the ch19 WAR bunch
> (chSeq 970) hit `UActorChannel::ReceivedBunch: ReadContentBlockPayload FAILED. Bunch.IsError()==TRUE
> ... Channel: 19` — the replicated 17-bit record headers do not frame our 17-bit empty windows
> (the fixture's windows were 633/793b; the header bits are content-dependent — leading hypothesis,
> the banked live-trace dig decides). **r108b: `_WAR` DEFAULT FLIPPED OFF** (`_NODES` stays ON under
> the master). The corrupt-partial (BitsLeft 513/521/545) + PVP + NodeAudio lines in the failed run
> are the BASELINE family (identical counts in `AOC-r107p-tag-fix.log`).
> The r108b re-run below: same master gate, war now off → nodes-only fidelity + the MEASURED deltas.
> Program owner: `docs/archive/PLAN - World-State Fidelity.md` (model B-MINIMAL, signed off 2026-11-27).

## What this run arbitrates

The r100b sparse-omit of the ch3 post-init registry continuation left the client with an EMPTY
world registry (symptoms on the r107p baseline: ~100 siege/node request-loop RPCs per run,
3x `UNodeAudioComponent::BeginPlay: Couldn't find node guid ... ZOI`, 1 PVP line, minimap
requesting the full icon catalogue). r108 pushes OUR OWN state, fully generative:

- `AOC_WORLD_STATE_FIDELITY_NODES` — ONE plain ch3 bunch after the actionbar trailer (the genuine
  plain17 position): 3 x `ClientRecieveNodeSummary` (handle 232), each a 429-bit EMPTY summary
  (unowned/unplotted/unmaintained — the client's own 17-field law) for the three real spawn-region
  Verra nodes (Befallen Forge cluster, dbc-resolved design ids, culture 9).
- `AOC_WORLD_STATE_FIDELITY_WAR` — ONE plain ch19 bunch at the genuine pd986 position: the
  zero-wars + zero-org-stats answer records (17-bit record headers, function exports 107/106,
  empty array params).

Whether an UNSOLICITED world-entry node summary SILENCES the request loops is UNTESTED — measure,
don't assume (PLAN §3). Siege loops have no answer by design (zero sieges = zero pushes): their
volume should stay at baseline; only the NODE loops + the NodeAudio lines can plausibly move.

## Run (r108b — nodes-only; war now DEFAULT OFF)

1. `dotnet build AOC-ROTP-CS.sln`, restart the host, verify
   `[HOST] BUILD STAMP: r108 ...` before login (standing rebuild law).
2. FRESH console (leftover-env law), start the host with the ONE master flag:
   `AOC_WORLD_STATE_FIDELITY=1` — `_NODES` defaults ON under it, `_WAR` defaults **OFF** (the r108
   run proved the war records fatal; re-arm ONLY `AOC_WORLD_STATE_FIDELITY_WAR=1` once the header
   dig lands). Everything else default.
3. Login → enter world → exercise as usual (bar, Quick Wit, move, minimap glance, nameplate, ~60 s).
4. If anything breaks at/below the world-entry wall (it should NOT — the r108 log cleared the node
   path on ch3 before the ch19 fatal): bisect with `AOC_WORLD_STATE_FIDELITY_NODES=0` (master still 1)
   — one restart.

## Server-side confirms (host console)

- `[Sequencer] >> ch3 post-init storage windows (13 bunches, ..., NODES=GENERATIVE r108)` —
  13 = trio (11 fragments, unchanged) + actionbar trailer + the NEW node bunch. Master OFF = 12 +
  `NODES=omit` (the byte-identical baseline; test-pinned by `WorldStateFidelityTests.GateOff_*`).
- `[Sequencer] >> ch19 pawn post-init deltas SPARSE-OMIT (r101) - 0 bunches` — EXPECTED with war
  off (unchanged from baseline). ONLY with an explicit `AOC_WORLD_STATE_FIDELITY_WAR=1` does it
  become `WAR/ORG=GENERATIVE r108` — and per r108 that path currently DISCONNECTS the client.
- NO `Queuing bunch with unreceived dependency` on ch3; NO new `ReceivePropertiesForRPC` /
  `Mismatch read` / `ReadContentBlockPayload FAILED` lines.

## PASS = world alive (r107p checklist) + MEASURED deltas + no NEW error family

Baseline = `ClientLogs/AOC-r107p-tag-fix.log` (same checklist: in-world stable, correct model, live
stat bar, action bar + Quick Wit, tag shows the character name). MEASURE AND REPORT (counts, not
vibes):

| Metric | r107p baseline | gate-ON reading |
|---|---|---|
| `ServerRequestCurrentSiegeSummary` + `ServerRequestNodeSummary` loop volume | ~100/run | ? (node loops should DROP if unsolicited summaries satisfy; siege loops expected unchanged — no siege answer exists) |
| `UNodeAudioComponent ... Couldn't find node guid ... ZOI` | x3/section | ? |
| PVP-flag line | 1 | ? |
| New error families | 0 | must stay 0 |
| Minimap node/war icon catalogue requests | present | ? |

**Hard fails to report verbatim (tail of AOC.log):** any `ReadContentBlockPayload FAILED` /
ConnectionLost on ch3 right after the post-init marker (indicts the node bunch's RPC envelope);
any ch19 desync / `Mismatch read` after the pawn post-init marker (indicts the 17-bit record
headers — the 9 flag bits are replicated-per-position from the fixture shape, their semantics are
the banked IDA sub-job; bisect = `AOC_WORLD_STATE_FIDELITY_WAR=0`, this is the EXPECTED-most
suspect); spell bar dead (would indict bunch ORDER — the node bunch must ride AFTER the actionbar
trailer, never before).

## Dispositions

**r108 run result (2026-11-27): NODES healthy, WAR FATAL → PARTIAL.** `_WAR` default-flipped OFF
(r108b); the node path stays under the master. NEVER re-ship capture bytes as the fix — the header
law gets CRACKED, not replayed.

- **r108b re-run (nodes-only):** if the node deltas land + zero new error families → the FIDELITY
  decision for `_NODES` (the flip means: the master's nodes sub-path effectively ships; master
  itself stays OFF until the war half is fixed so the default path stays 100% baseline).
- **WAR half (banked IDA/live-trace sub-job):** crack the 17-bit record header field order. Reader
  = `sub_4230D50` (UE5 `FObjectReplicator` content-block dispatcher); HDR-ENUM log site `0x423189D`,
  HDR log site `0x4231CAB` (`Debugging/x64_breakpoints.csv`). Three offline samples (dead-exact tiling
  by the law probe): hdr `10374` (export 107, window 633b), `12678` (export 106, window 793b),
  `82022` (export 108, window 5109b) — shared wire bits {1,2}, the rest content/size-dependent. The
  branch is EngineNetVer≥6-gated → needs a LIVE v81d-style register trace to correlate the header bit
  to our empty-window (17b) case, not blind static reading. Then fix `WriteWarRecords` per the law,
  re-arm `_WAR`, one more run.
- NodeAudio/ZOI unchanged in the r108b run → the lookup wants something beyond node summaries
  (banked; not a blocker).
