# Runbook — x64dbg client trace capture (v3 identity BPs, 2026-09-06)

> **2026-09-13 CORRECTION (Phase 1 closure) — the interleaving theory above is SUPERSEDED.** With the outer-header fix (ServerFrame bit gated on PacketInfo; client packet reader = [38, TotalBits−1)) and the confirmed partial-reassembly model (`sub_3F32E00`), every anomalous 2026-09-12 observation is explained by REPLAYED traffic: the 1965-bit ch3 bunches ARE in the corpus (521-bit export-only initial + 1965-bit final fragment pairs), the 25833/123841-bit PB totals are reassembled spans, and the client's ch3 958+ stream decodes bit-exact from the fixture (pkt23+). The (channel, ordinal) join is now sound across the whole capture window (0 windows without a GT bunch). The env-hygiene step below STAYS mandatory (good hygiene regardless). See `docs/wire/GrammarCoverageMatrix.md` and the plan Change Log.
>
> **2026-09-12 finding (Phase 0, Grammar Completion plan) — live-traffic interleaving.**
> Analysis of the 2026-09-07 capture with the reworked per-bunch BDB oracle
> (`plans/PLAN - Grammar Completion.md` Phase 0.1) proved the capture is contaminated by
> **live emulator bunches interleaved DURING the replay window**, not only after it:
> the client's ch3 reliable sequence continues past the replayed spawn bunches
> (CheckSeq 954–957) into live bunches (958+: 3550/263/1965-bit), and 1965-bit ch3
> bunches — which appear **nowhere in the replay corpus** — repeat every other bunch
> from client ordinal ~15 (GT pkt ~40) through pkt 1819. The client's ch4/ch5 windows
> (7094/4950 bits at seq 955) are likewise live-emulator bunches, not the replay's
> ch4/ch5 streams. Consequence: the (channel, ordinal) join is only sound for the first
> few bunches per channel; per-bunch BDB matches concentrate there (24/863 windows,
> every clean early pair matching).
>
> **2026-09-12 Phase 1 update — host emission surface RULED OUT.** A controlled
> reproduction (`ReplayLiveEmissionScan`: real host in SPAWN_REPLAY mode + fake UDP
> client driving the full handshake incl. Join(9) **and** WorldReady(18) + captured
> C→S SULV datagrams, every S→C datagram captured and parsed) proves the current host
> sends **only verbatim replay bunches + ch0 NMT keepalives** during replay — zero
> non-replay ch3 bunches, zero 1965-bit bunches, zero duplicate outer seqs. Also
> disproven: a double `NmtComplete` firing double-starts the ReplayLoop (the NMT state
> machine only processes opcodes below state 4, so Join+WorldReady fire it once);
> and the SULV-ACK path cannot produce the anomalous sizes (its BDB is 114+8N ≡ 2 mod 8;
> every anomalous client total is ≢ 2). **Conclusion: the 2026-09-07 contamination came
> from that session's host state, not the current code** — prime suspect: env vars left
> in the console from earlier sessions became active for the first time on 2026-09-06
> (the env-var fallback fix landed the same day; before it, stale vars like
> `AOC_SPAWN_NPC` / `AOC_CIC_SWEEP` / `AOC_RPC_HUNT` were silently inert). Before the
> next capture (step 2 below), run `set` in the host console and confirm ONLY the
> documented gates are armed; ideally start from a fresh console.

Captures the client's per-bunch / per-block parse decisions while it ingests the
recorded `replay_data.bin`, with the **v3 breakpoint set** that adds per-bunch
identity (the missing piece of the v2 capture).

- v2 capture (2026-09-05, `ClientLogs/x64dbg_TraceExecLogger_v2_20260905.txt`):
  91.4% block-seq exact at population level, but 43.9% of GT bunches "not
  observed" — the trace had no per-bunch identity (its HDR breakpoint was dead:
  mid-instruction inside an unrelated AVX-512 function, 0 hits) and no
  SNA/export/channel-actor events.
- v3 set (this runbook): 14 log-only BPs — the header-dispatch merge point
  `0x4231CAB` (reached by every parsed bunch; logs Ch/Seq/flags/Total/Pos),
  ProcessBunch entry, SNA entry/return/post-velocity, per-block loop top,
  export-section entry/exit, SetChannelActor, plus the 5 original content-block
  BPs. Defined in `Debugging/x64_breakpoints.csv` (source of truth, with the
  IDA-verified register/offset argument map in the header comments).

Once `ClientLogs/x64dbg_TraceExecLogger.txt` holds the v3 trace,
`dotnet test --filter ClientTraceDiffTests` produces the per-bunch oracle
report (identity join on (channel, ordinal); Total==BDB, export-span, SNA-span,
block-start, and CheckSeq oracles per bunch) in `Debugging/output/`.

## Capture log + archive convention (mandatory since 2026-09-28)

A trace is only interpretable together with the breakpoint database that
produced it (which BPs fired, which log fields exist). The 2026-09-16 v4
full-corpus capture — the ground truth behind the fh oracle 904/904 — was
destroyed on 2026-09-28 when a live-client session overwrote the fixed redirect
path, and no archive existed. From now on, BEFORE arming any capture or
live-client session:

1. Move the existing `ClientLogs/x64dbg_TraceExecLogger.txt` aside to
   `ClientLogs/x64dbg_TraceExecLogger_<bpset>_<YYYYMMDD>.txt`
   (`<bpset>` = v2/v3/v4/…, or `liveclient` for a DebugString-only
   live-client session log that ran with no BP set).
2. Archive the exact `.dd64` that produced that trace alongside it — copy
   `Debugging/x64_bp_setup_<bpset>.dd64` to
   `Debugging/x64_bp_setup_<bpset>_<YYYYMMDD>.dd64` (or record the
   capture↔dd64 pair in the table below when the .dd64 is already unique to
   the capture).
3. When the new capture lands, add its row here and archive its `.dd64` the
   same way.

The working path `ClientLogs/x64dbg_TraceExecLogger.txt` stays the fixed
redirect target — the diagnostic tests read that path and fall back gracefully
when it is absent.

| Date | BP set | Trace file (ClientLogs/) | BP database (Debugging/) | Outcome |
|------|--------|--------------------------|--------------------------|---------|
| 2026-09-05 | v2 | `x64dbg_TraceExecLogger_v2_20260905.txt` | (manual 6-BP sample-era set, not retained) | 91.4% block-seq population-level; no per-bunch identity |
| 2026-09-07 | v2 | `x64dbg_TraceExecLogger_v2_20260907.txt` | (same) | the Phase-0.1 per-bunch BDB oracle proof capture |
| 2026-09-12 | v3 (18 BPs) | (not retained — overwritten by the next capture) | `x64_bp_setup_v3.dd64` | clean-env reproduction; Phase-1 closure evidence |
| 2026-09-13 | v4 (20 BPs) | (not retained — overwritten 2026-09-16) | `x64_bp_setup_v4.dd64` | short run, 363 FH events; first P2.3 run (0/152 → root-caused) |
| 2026-09-16 | v4 (20 BPs) | **LOST 2026-09-28** (overwritten by the live-client session below, before this convention) | `x64_bp_setup_v4.dd64` | full corpus, 1,829 FH events; the fh oracle 904/904 + P2.1 9874/10169 ground truth; re-capture scheduled (Phase 6 P6.3) |
| 2026-09-28 | v4 (20 BPs) | `x64dbg_TraceExecLogger_v4_20260928.txt` (copy at the working path) | `x64_bp_setup_v4_20260928.dd64` | **P6.3 re-capture DONE** — full corpus, 242k lines: 1,700 FH pairs + 9,001 FieldHeader + 6,824 HDR/BDB pairs + 13,020 RepLayoutWalk; the oracles re-grounded on it |
| 2026-09-27/28 | v9–v16 (FA series) | (not retained — sequential overwrites) | `x64_bp_setup_v9.dd64` … `x64_bp_setup_v16.dd64` | the FastArray receive-architecture rounds; correlation-wall verdict |
| 2026-09-28 | none (live-client DebugString session) | `x64dbg_TraceExecLogger_liveclient_20260928.txt` | — | the live RPC hunt session log |

## Prerequisites

- `dotnet build AOC-ROTP-CS.sln -c Debug` green.
- `src/Aoc.Server/Resources/replay_data.bin` present (it is; the csproj copies
  it to the output dir).
- x64dbg with the TraceExecLogger plugin configured to redirect its log to
  `ClientLogs\x64dbg_TraceExecLogger.txt` (fixed target; same as the v2 capture —
  the first line of that file says "Log will be redirected to …"; keep it, or
  the diagnostic test won't find the trace).
- Client credentials `test222:test` (emulator).

## Procedure

### 1. Move the old trace aside (archive it WITH its BP database)

The redirect target is a fixed path; the previous trace must not mix into the
new capture. Follow the capture log + archive convention above: rename the old
trace to its dated `ClientLogs/x64dbg_TraceExecLogger_<bpset>_<YYYYMMDD>.txt`
name AND copy the `.dd64` that produced it to
`Debugging/x64_bp_setup_<bpset>_<YYYYMMDD>.dd64`, then add the new capture's
row to the table.

```bat
move ClientLogs\x64dbg_TraceExecLogger.txt ClientLogs\x64dbg_TraceExecLogger_v2_20260905.txt
copy Debugging\x64_bp_setup_v2.dd64 Debugging\x64_bp_setup_v2_20260905.dd64
```

(skip if already done — the capture log table above records what has been
archived so far)

### 2. Start the emulator host in replay mode

```bat
:: MANDATORY (2026-09-12): verify the console is clean FIRST. Leftover env vars from
:: earlier sessions became live on 2026-09-06 (env-var fallback fix) and are the prime
:: suspect for the live-traffic contamination of the 2026-09-07 capture.
set
:: Expect NOTHING matching AOC_* / SPAWN_REPLAY except the gates set below.
:: Prefer a fresh console.

set AOC_SEND_ACK_GOODMOVE=1
set AOC_SEND_SULV_ACK=1
dotnet run --project src/Aoc.Server -- SPAWN_REPLAY 1
```

Notes:

- `SPAWN_REPLAY` **must be a command-line argument** (after `--`): the
  sequencer's replay gate checks the bare token in
  `Environment.GetCommandLineArgs()` (`NativeConnectSequencer.cs:101`), it does
  not go through the env-var fallback.
- Wait for `[Host] SPAWN_REPLAY armed: 29007 packets, initial_seq=…` on the
  console.
- The ACK gates (now honored as env vars as well as CLI args) keep the client's
  reliable window moving during the long ingest; without them the level-load
  stall can freeze the stream (see `RUNBOOK-live-client.md`).
- For a short calibration run instead of the full corpus, add
  `set AOC_SPAWN_REPLAY_MAX_PACKETS=2000`.

### 3. Launch the client

```bat
dotnet run --project src/Aoc.Launcher -- launch --auto test222:test
```

### 4. Attach x64dbg immediately

Attach to `AOCClient.exe` as soon as it appears (Task Manager → PID, or
`x64dbg.exe -p <pid>`). Attaching suspends the process, so the replay stream
will queue on the server's window (200-packet ceiling) until you resume — no
replay packets are lost.

### 5. Load the v3 breakpoints (no rebasing needed)

> **Phase-6 P6.3 re-capture (2026-09-28): load `Debugging/x64_bp_setup_v4.dd64` instead** —
> 20 BPs: the 18 v3 entries below + the two per-property BPs (`V4 FH-handle` @0x3F2E0A6 =
> `H={d:[rbp+0x77]}` + the S/C range-list fields; `V4 FH-payload` @0x3F2E2DF = the NumPayloadBits
> + the resolved FProperty*). The FH events (1,829 pairs in the full corpus) are the
> per-property oracle's primary source (Max = S+1+C, first range node). The archived capture
> log table above records what was lost and what this re-capture restores.

`Debugging\x64_bp_setup_v3.dd64` is an x64dbg breakpoint **database** file
(JSON; x64dbg wiki "Database format"). It holds all 14 v3 BPs **plus the 3 grammar BPs added 2026-09-12** (`V3 HDR-ENUM` @0x423189D — Max=8 enum result; `V3 BDB-MAX` @0x42319BF — BDB SerializeInt Max + reader Pos; `V3 BDB-VAL` @0x42319C5 — BDB value + Pos after) — 18 total. The addresses
are stored RELATIVE to `aocclient-win64-shipping.exe`, so the file loads
against whatever image base this session got — no rebasing, no console
commands. Load it with the same breakpoint-database dialog you use to SAVE a
`.dd64` file (the one that produced your earlier 6-BP sample). Every entry is
log-only via the user-standard pair `"breakCondition": "0"` + `"silent": false`
(2026-09-12; all future `.dd64` files carry this — the break condition never
fires and the BP stays visible/editable in the BP window), so the client runs
uninterrupted.

Note: the `hash`/`hashAlgorithm` fields that x64dbg writes on save are not
present in the generated file (the murmurhash input/variant is undocumented
and could not be reproduced from a saved sample); the loader tolerates
missing keys, the same way it tolerates the absent `functions`/`comments`
arrays. If a build ever rejects the file for the missing hash, save it once
through x64dbg (the hash is then written) or port the algorithm.

Regeneration (only after an edit to `Debugging/x64_breakpoints.csv`), on the
HOST with Python 3 — never in the x64dbg console:

```bat
python Tools\x64dbg\gen_bp_setup.py
```

Sanity check: the breakpoint window should list 14 enabled code breakpoints
(named `V3 HDR`, `V3 PB entry`, … `V3 RepLayoutWalk`) on
`aocclient-win64-shipping.exe`.

### 6. Run and let it ingest

Press Run. Watch both consoles:

- Host: `[Replay] >> #N …` progress lines (first 100, then every 500).
- x64dbg: the TraceExecLogger file grows; the first `HDR Ch=` line confirms the
  identity BP is live (if you see zero `HDR` lines after many `[REPLAY] >>`
  lines, the import failed — stop and check step 5).

Let it run until the host prints `[Replay] REPLAY COMPLETE` (full corpus:
29,007 packets; wall time is set by the client's ingest speed), then wait a
few seconds for the final events to flush.

### 7. Stop

Close the client (or `F9`-out / close x64dbg after detaching). The trace file
is final when x64dbg detaches.

## Verify

```bat
cd D:\DEV\AOC\AOC-ROTP-CS
dotnet test AOC-ROTP-CS.sln --filter ClientTraceDiffTests
```

Artifacts (both under `Debugging\output\`):

- `client_trace_diff.txt` — real-trace report. With a v3 trace it contains the
  "Stage 6 v3 identity join" section: window counts, Total==BDB matches,
  export-span / SNA-span matches, CheckSeq cross-check, and the tail-shift
  histogram (per-bunch client-vs-GT block-start offset; a constant positive
  delta = prelude residual, reported not tuned).
- `client_trace_per_bunch_diff.csv` — one row per GT bunch (21 columns incl.
  `window`, `total_match`, `tail_shift`, `seq_xcheck`, `agree`).
- `client_trace_diff_sample.txt` / `…_sample.csv` — sample-fixture run (exercises
  the v3 window path; 0% agreement is expected there by construction).

Expected health signals on the real v3 trace:

- `bunch headers` event count ≈ number of parsed bunches (was 0 in v2).
- `trace windows (HDR)` close to the GT bunch count; `windows w/o GT bunch`
  small (client parsed something the GT pass-1 didn't, or partial fragments).
- Per-channel ordinal drift would show up as growing `UnmatchedWindows` /
  `BunchAgree` gaps — that is the honest signal of a header-grammar divergence,
  not a bug to paper over.

## What the v3 trace answers (and the v2 capture could not)

| Question | v2 (population) | v3 (per-bunch) |
|---|---|---|
| Does the client's TotalBits match our declared BDB for THIS bunch? | no | `total_match` |
| Where does THIS bunch's first content block start vs GT? | no (region-level) | `tail_shift` |
| Did the client consume the export section on THIS bunch? | no | `client_export` vs `gt_export` |
| How many bits did SNA (SerializeNewActor) consume on actor-opens? | no | `client_sna` vs `gt_sna`, plus `sna_tail` |
| Does CheckSequence (reliable) agree with our parse? | no | `seq_xcheck` |
| Per-channel ordinal alignment (header-grammar desync detector) | no | window/GT counts |

## If the client never reaches the replay

Same diagnosis path as `RUNBOOK-live-client.md` (stall at map load → ACK
gates; `AOC_DUMP_CS=1` + `Debugging/output/walk_cs_packets.py` for C→S header
misparse). The trace capture is only useful once `[Replay] Map load complete —
starting replay now` appears on the host console.
