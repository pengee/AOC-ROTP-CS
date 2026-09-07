# Runbook — x64dbg client trace capture (v3 identity BPs, 2026-09-06)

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

## Prerequisites

- `dotnet build AOC-ROTP-CS.sln -c Debug` green.
- `src/Aoc.Server/Resources/replay_data.bin` present (it is; the csproj copies
  it to the output dir).
- x64dbg with the TraceExecLogger plugin configured to redirect its log to
  `D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\x64dbg_TraceExecLogger.txt` (same target
  as the v2 capture — the first line of that file says "Log will be redirected
  to …"; keep it, or the diagnostic test won't find the trace).
- Client credentials `test222:test` (emulator).

## Procedure

### 1. Move the old trace aside

The redirect target is a fixed path; the v2 trace must not mix into the new
capture.

```bat
move ClientLogs\x64dbg_TraceExecLogger.txt ClientLogs\x64dbg_TraceExecLogger_v2_20260905.txt
```

(skip if already done)

### 2. Start the emulator host in replay mode

```bat
cd D:\DEV\AOC\AOC-ROTP-CS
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

Everything runs INSIDE x64dbg — the built-in Python plugin (Python 2.7) runs
the generator, and the script uses module-relative addresses, so it works
against whatever image base this session got. In the x64dbg command bar:

```
python execfile(r"D:\DEV\AOC\AOC-ROTP-CS\tools\x64dbg\gen_bp_setup.py")
scriptcmd 0 D:\DEV\AOC\AOC-ROTP-CS\Debugging\x64_bp_setup_v3.txt
```

The generator writes `Debugging\x64_bp_setup_v3.txt` (already generated and
committed — the `execfile` step is only needed if you edited
`Debugging/x64_breakpoints.csv` since; it also works on the host via
`python Tools\x64dbg\gen_bp_setup.py`). The script is deliberately
ASCII-only and Python 2.7/3 compatible because x64dbg's built-in plugin is
2.7 (f-strings / `pathlib` / non-ASCII will raise SyntaxError there).

Sanity check: `bp` in the command bar should list 14 enabled code breakpoints
on `aocclient-win64-shipping.exe`.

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
