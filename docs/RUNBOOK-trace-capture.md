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


## 2026-10-01: the SULV-ack handle trace (v17 - the PC field-map capture)

Purpose: the S2 ack bunch's framing is proven (run 3: BDB matched to the bit) but the
client rejects the CONTENT - the wire handle index (C++-RE "wire_idx 7" -> handle 14) is a
RUNTIME per-class value and is unverified. One log hit pins the client's true handle-space
bound AND the descriptor FName (its index resolves offline against
docs/reference/fname_dictionary.json) for EVERY field the client reads - including the
true occupant of PC index 14.

Setup file: `Debugging/x64_bp_setup_v17_sulv_ack.dd64` (2 log bps, breakCondition=0,
silent=false per the standard):

| RVA | What it logs |
|-----|--------------|
| 0x3F2DDC2 | `=== RFH handle === handle={r15} bound={[r14+0x20]} entry={r14}` (after the bounded SerializeInt handle read in sub_3F2DC60; r14 = the per-class map entry) |
| 0x3F2DE33 | `=== RFH desc === handle={r15} descName={[r14+0x18]} descNum={[r14+0x1C]} flag14={[r14+0x14]} desc={r14}` (r14 = the descriptor, entry+0x18+handle*40; descName = the FName comparison index -> the dictionary resolves the field NAME) |

Procedure:
1. Launch the server with `AOC_SEND_SULV_ACK 1` (the ack must be on the wire) and attach
   x64dbg to AOCClient-Win64-Shipping.exe; load the v17 file; run.
2. Enter the game world; the ack fires within ~1-2 s (server console logs
   `ClientAckUpdateLevelVisibility (pkg=...)`), then the client disconnects (expected -
   the form is still wrong until this capture lands). Let the disconnect happen, then stop
   the trace/log before quitting x64dbg.
3. Deliver: the x64dbg log + the server console output.
4. Offline analysis: grep `handle=14` (the ack's read) for bound + descName; resolve
   descName through the dictionary (also grab the neighboring indices 13/15 to confirm the
   alphabetical neighborhood: ClientAckTimeDilation=48733 < ClientAckUpdateLevelVisibility=48745
   < ClientCapBandwidth=48751).


### v18 CORRECTION (same day): the client runs MODE B - the v17 bps are on the dead branch

The v17 run produced ZERO hits in both generative and replay modes (while the replay's UE
log shows 6,306 content-parse lines) - the two v17 sites sit on sub_3F2DC60's **Mode A**
(named) branch, and the live client takes **Mode B** (the legacy range-walk). Mode B mapped
(2026-10-01, IDA):

- handle read: slot 50 (sub_14F5520) at 0x3F2E010, bound = `firstRange.start + 1 + count`
  (the FIRST range node only - `mov ecx,[r8]; mov r8d,[r8+28h]; inc ecx; add r8d,ecx`);
- range walk (0x3F2E146..): node = `[node+0] start, [node+8] next, [node+0x28] count`;
- result = a REAL FProperty*: `[foundNode+0x20] + (handle - foundNode.start) * 24`
  (24-byte stride), stored at 0x3F2E174;
- then slot 51 (sub_14F5750, the chunked varint) at 0x3F2E1EB = NumPayloadBits;
- error strings on this path: "RepIndex too BIG" (0x3F2E0E2), "GetFromCheck"/"GetFromIndex".

Setup file: `Debugging/x64_bp_setup_v18_sulv_ack.dd64` (2 log bps on the Mode-B path):

| RVA | Logs |
|-----|------|
| 0x3F2E0B1 | `=== RFH-B handle === handle={r8d} firstStart={[rbx]} firstCount={[rbx+0x28]} node={rbx}` - the handle the client decoded + the read bound's range |
| 0x3F2E174 | `=== RFH-B fprop === name={[rdx+0x18]} num={[rdx+0x1C]} fprop={rdx} rstart={[rbx]} rcount={[rbx+0x28]}` - the resolved FProperty's FName (Field NamePrivate) = the field's true NAME per handle |

Procedure: same as v17 (server `AOC_SEND_SULV_ACK 1`, attach, load v18, enter the world,
let the disconnect happen, stop the trace). The v17 caveat about the log destination
applies: these `log` commands write to x64dbg's Log tab (File -> Log to file if needed) -
the TraceExecLogger_*.txt files are the plugin's UE DebugString hook and will NOT contain
the bp output.
Analysis: resolve `name` via docs/reference/fname_dictionary.json -> the TRUE index->name
map of the client's handle space in the mode it actually runs; the `handle=14` (or whatever
the ack decodes to) row names the field the client resolves for our ack bunch.


### v19 (same day): the field-NAME deref fixed + NumPayloadBits - the decisive capture

The v18 replay (12,362 hits, the FULL real session: 888 SerializeNewActor ENDs, 2 possession
acks) gives the real server's true handle population: 4 (x2811), 35 (x1638), 10 (x548),
6 (x277), 9 (x273), 372 (x258), 232 (x105), 233 (x92), 11 (x74), 32 (x28), 236, 3, 108,
260, 237, 2, 13, 29, 28, 213, 5, 214, 209, 219, 53, 70, 27, 69... with per-class first-range
bounds 6/14/16/20/23/31/36/198/1032. **Handle 14 = ZERO hits; handle 90 = ZERO; handle 520 =
ZERO** - the real server never sent them, and the possession/174-bit forms do NOT parse
through Mode B (the content parse has multiple paths: PreInit sub_44E4A40 / cmd-reader
sub_44E4620 / ReceivedRPC sub_3F33E80 / sub_3F2DC60 A+B).

v18's `fprop name` field read a POINTER, not an FName: the 24-byte element at
`[foundNode+0x20] + (handle-start)*24` = an FRepLayoutCmd whose **Field (FField*) is at
+0x18**; the field's NamePrivate FName = `[Field+0x18]` - ONE MORE DEREF. The logged
`name=140688928129105` (= 0x7FF8... = the Field pointer) confirms it.

Setup file: `Debugging/x64_bp_setup_v19_sulv_ack.dd64` (3 log bps):

| RVA | Logs |
|-----|------|
| 0x3F2E0B1 | `=== RFH-B handle === handle={r8d}` (the decoded handle, register-only - unambiguous) |
| 0x3F2E174 | `=== RFH-B fprop === name={[[rdx+0x18]+0x18]} num={[[rdx+0x18]+0x1C]} field={[rdx+0x18]} cmd={rdx}` - the FIELD's NamePrivate FName = the true field NAME per handle |
| 0x3F2E1F1 | `=== RFH-B npb === npb={[rbp-0x41]}` - the NumPayloadBits chunked-varint value (slot 51, sub_14F5750) |

Procedure: same as v17/v18 (server `AOC_SEND_SULV_ACK 1`; BOTH modes valuable - replay =
the full real-server handle->name map, generative = our own bunches' reads). Log to file
(x64dbg Log tab; the TraceExecLogger redirect caught it in v18 - either works).
Analysis: pair each handle with its field NAME (same-order correlation within the log) ->
the TRUE index->name map per class -> identify the PC's fields (Pawn/PlayerState/...) ->
the ack's true wire handle + the PC's range bound; the npb values verify the
[handle][NumPayloadBits][payload] param framing per real property.


### v19 OUTCOME (same day): the PC's read bound = 1032 - the ack fix

The v19 replay (6,114 handle reads, 2,038 complete handle/field/npb groups) attributed to
channels via the interleaved UE logs: the PC's (ch3) distinctive handles (53/70/27/69/29/
260/232/233/209) all read under the v18 range head [1025..1031) -> **the PC's read bound =
1025+1+6 = 1032 -> a 10-bit handle read** (all PC handles < 520). That explains run 3
exactly: our 11-bit SI(14,2048) write; the client's 10-bit read got the right value 14,
then the NumPayloadBits varint started one bit late -> garbage -> ReadContentBlockPayload
FAILED. FIX SHIPPED: HandleMax 2048 -> 1032 in ClientAckUpdateLevelVisibilityBuilder +
AckReferenceAssembler (AckBitDiff + builder tests green).

Bonus trace findings: the PC's possession = handle=53 npb=129 (a 129-bit GUID property on
ch3, read via Mode B - NOT the [17-bit header][SI(90,2048)] form, which parses through the
V3 block path); the odd Field pointers (308/2038) = the tagged FUNCTION descriptors
(bit0=1 -> ReceivedRPC); the pawn's A1 = handle=4 npb=1565/1533 (ch94); the same-class
handle/npb patterns repeat across many channels; per-class range heads: [2..30) bound 31
(the pawn, x2582), [193..197) bound 198, [1025..1031) bound 1032 (the PC), [2..22) bound
23, [2..19) bound 20, [2..5) bound 6, [35..35) bound 36, [2..13) bound 14, [13..15) bound
16, [17..38) bound 39.


### v20 (same day): the masked field-name read - the map capture

RUN 5 (the possession-mirror ack, live): the framing was exact AGAIN ("Size 5.8+43.8" =
350 bits = our exact content) and the content parsed THROUGH - no desync at all - but
failed DEEPER, at the field lookup: "ReadFieldHeaderAndPayload: GetFromIndex failed" ->
"ReceivedBunch: FieldCache == nullptr" -> "ReceivedBunch: Invalid replicated field 0" ->
"ProcessBunch: Replicator.ReceivedBunch failed. Closing connection"
(Result=ObjectReplicatorReceivedBunchFail). So the envelope + handle + npb + params all
READ SUCCESSFULLY - the handle's FIELD LOOKUP failed: the handle (14, or 45 under the
envelope-shift reading) is NOT in the PC's range list ("GetFromIndex failed" = the range
walk exhausted; confirmed: handle 14 has zero reads in the whole real session).

The v19 data gives the FUNCTION handles: odd (tagged bit0=1) fields on 35 (x132), 232,
233, 372, 236, 108, 237, 213 + the singletons (53, 70, 27, 69, 29, 24, 260, 45, 50, 6,
183, 257...). Handle 45 = a tagged function field (consistent with ClientRestart). The
field pointers = 0x7FF4C103xxxx/0x7FF4C105xxxx (tagged |1) - the FField objects; their
NamePrivate FName at [field&~1 + 0x18] = the field NAME (the v19 read hit the odd
address -> garbage; the mask is the fix).

Setup file: `Debugging/x64_bp_setup_v20_sulv_ack.dd64` (3 log bps):

| RVA | Logs |
|-----|------|
| 0x3F2E0B1 | `=== RFH handle === handle={r8d}` |
| 0x3F2E174 | `=== RFH fprop === name={[(field&~1)+0x18]} num={[(field&~1)+0x1C]} field={[rdx+0x18]} cmd={rdx}` - the MASKED field-name read |
| 0x3F2E1F1 | `=== RFH npb === npb={[rbp-0x41]}` |

Procedure: server `AOC_SEND_SULV_ACK 1` + x64dbg live (replay alone CANNOT show the ack's
reads - the real server never sends the ack; run LIVE so our ack's handle read appears,
then let it sit in-world 20-30 s for the full field-name map). Analysis: the ack's read =
`handle=14` (or whatever) + the ABSENCE of the fprop hit = the lookup failure confirmed;
the fprop names from the real traffic = the true index->name map -> the entry named
"ClientAckUpdateLevelVisibility" = THE ACK'S TRUE WIRE HANDLE -> fix WireHandle -> run 6.

## v21 - SULV ack dispatch probe (2026-10-02)

**File:** `Debugging/x64_bp_setup_v21_sulv_ack.dd64` - the SAME three sites as v20 (they are
RVA-stable for this binary):

| Site | RVA | Logs |
|------|-----|------|
| RFH handle | `0x3F2E0B1` | `handle={d:r8d}` |
| RFH fprop | `0x3F2E174` | masked field-name read: `name={d:[([rdx+0x18]&0xFFFFFFFFFFFFFFFE)+0x18]}` + `num` + `field` + `cmd` |
| RFH npb | `0x3F2E1F1` | `npb={d:[rbp-0x41]}` |

**Purpose (run 6 follow-up):** the final-form ack bunch (ch3 seq 519, 351 bits, client-framed
"5.8+43.9") failed SILENTLY after the handle read - no "Error reading RepIndex". v21 answers
two questions in one run:

1. Does the client's Mode-B field read process the ack bunch at all? Look for an
   `RFH handle` hit with `handle=7` followed by `RFH npb` `npb=306` (our paramBits).
2. WHAT is field 7? The masked `name=` read gives the field's FName index - resolve it
   through `docs/reference/fname_dictionary.json`. If it is NOT
   ClientAckUpdateLevelVisibility (48745 = 0xBE69), the idx is wrong and the trace's
   (handle, name) pairs re-anchor the field table.

**Procedure:** load the client under x64dbg, apply the .dd64, run the server with
`AOC_SEND_SULV_ACK 1`, connect. Save the log as
`ClientLogs/x64dbg_TraceExecLogger_v21_sulv_ack.txt`. The in-session control = the possession
bunch (expected handle=45 -> ClientRetryClientRestart, npb=129).

**Interpretation:** NO npb=306 RFH hit at all = the ack fails BEFORE the field read
(ReadContentBlockHeader or the ReceivedRPC gating) - then the next BPs go on sub_3F33E80's
entry/error paths.

## v22 - field-table base solver (2026-10-02)

**File:** `Debugging/x64_bp_setup_v22_field_table.dd64` - the v21 RFH sites PLUS the
invalid-field site:

| Site | RVA | Logs |
|------|-----|------|
| RFH-B handle+node | `0x3F2E0B1` | `handle={d:r8d} firstStart={d:[rbx]} firstCount={d:[rbx+0x28]} node={p:rbx}` |
| RFH-B fprop | `0x3F2E174` | masked name + `field` + `cmd={p:rdx}` |
| RFH npb | `0x3F2E1F1` | `npb={d:[rbp-0x41]}` |
| INVALID field | `0x3F3039B` | `handle={d:[rbx+8]} cmd={p:rbx}` (inside sub_3F2F820's invalid-replicated-field path, right at `mov r8d,[rbx+8]`) |

**Purpose:** run 7 proved the ack envelope and showed the client rejecting handle 7 with
"Invalid replicated field 7". The dispatcher (sub_3F2F820) resolves each handle to a
24-byte cmd in a per-range array (`cmd = node+0x20 + (handle - node.start)*24`). One
generative run with `AOC_SEND_SULV_ACK 1` under v22 yields:

- cmd(45) from the possession bunch (a successful fprop hit),
- cmd(7) from the INVALID hit (our ack bunch),
- every other successful read's (handle, cmd).

Both anchors solve the cmd-array base: `base = cmd(7) - 24*7` must equal
`cmd(45) - 24*45` (cross-check). Dump ~30KB from that base with the live memory reader and
the whole table decodes offline: cmd[i] field pointer at +0x18 (tagged bit0 = function),
NamePrivate at ([field & ~1] + 0x18) resolved through `docs/reference/fname_dictionary.json`
-> the true ClientAckUpdateLevelVisibility (48745 = 0xBE69) handle.

### v22 run results (2026-10-02) and the dump request

Anchors captured (x64dbg_TraceExecLogger_v22_field_table.txt):

- Possession (handle 45): cmd = `0x23D2088A360`, field = `0x7FF451C4C051` (tagged function,
  NamePrivate = 49046 = ClientRetryClientRestart), npb = 129.
- Our ack (handle 7): cmd = `0x23CC305F6A8`, field = `0x23AD6CD8F00` (EVEN = a hole),
  npb = 306 (the untagged envelope verified again), then the INVALID hit
  (`[rbx+8]` low dword = 7 - the 8-byte-read quirk).
- The two cmds live in different allocations: the handle space is segmented into per-range
  cmd arrays; the ack function lives in the possession's (functions) segment.

Memory-reader dump request (raw LE binaries under `Debugging/output/PC/`):

| File | Start | Length | Contents |
|------|-------|--------|----------|
| `v22_cmds.bin` | `0x23D20889460` | `0x1E00` | the functions-segment cmd array; cmd45 sits at offset 0xF00 |
| `v22_funcs.bin` | `0x7FF451C4B000` | `0x4000` | the static UFunction cluster; field45&~1 = `0x7FF451C4C050` at offset 0x1050 |
| `v22_node.bin` (optional) | `0x23AE84E8F00` | `0x300` | the head range node |
| `v22_hole.bin` (optional) | `0x23CC305F5A8` | `0x400` | the hole segment around handle 7 |

Decoder: `Debugging/s2_decode_field_table.py` -> `Debugging/output/s2_field_table.txt`;
it self-checks the cmd45 anchor, walks the 24B entries (handle at +8, field at +0x18),
resolves each tagged field's NamePrivate (+0x18) through the dictionary, and reports the
ClientAckUpdateLevelVisibility (48745) handle. Decoder math validated on synthetic dumps.

### v23 - the same run also writes the dumps (2026-10-02)

**File:** `Debugging/x64_bp_setup_v23_field_dump.dd64` - the v22 BPs with the dumps folded
in, so ONE x64dbg run produces the trace AND the memory files (no separate memory reader;
the heap addresses are session-specific so the dump must happen in the same run):

| BP | Change |
|----|--------|
| handle+node `0x3F2E0B1` | also `savedata v22_node.bin` (rbx-0xE0, 0x300) on every hit |
| fprop `0x3F2E174` | breakCondition `[rdx+8]==45` (fires only on the possession read), fastResume=true; command chain appends `savedata v22_cmds.bin` (rdx-0xF00, 0x1E00) + `savedata v22_funcs.bin` (([rdx+0x18]&~1)-0x1050, 0x4000) |
| npb `0x3F2E1F1` | unchanged (log only) |
| INVALID `0x3F3039B` | also `savedata v22_hole.bin` (rbx-0x100, 0x400) |

**Procedure:** create `Debugging/output/PC/` first if it does not exist (x64dbg will not
mkdir), load the client under x64dbg, apply the v23 .dd64, run the server with
`AOC_SEND_SULV_ACK 1`, connect. The trace = `x64dbg_TraceExecLogger_v23_field_dump.txt`; the
dump files land in `Debugging/output/PC/` (if x64dbg appends an extension, keep whatever it
wrote and say so). Then: `python Debugging/s2_decode_field_table.py`.

### v28 - the A1 read discriminator (2026-10-03)

**File:** `Debugging/x64_bp_setup_v28_a1_read.dd64`. Purpose: resolve the last two unknowns of the
A1 root-payload grammar in ONE run - (a) the **reader scope** for the A1's property processing
(carved to NumPayloadBits vs bunch-level End), and (b) the **Mode-B handle Max** per class
(`headRange.start + 1 + headRange.count`, logged directly at both field-call sites). Also shows
whether PreInit runs on the A1 and where the `Error reading RepIndex` read dies.

| BP | Site | Logs |
|----|------|------|
| PREINIT | `0x44E4A40` (entry) | reader ptr, End/Pos (scope + pre-consume position), mode flag `*(*(conn+72)+240)&1` |
| FIELD1 | `0x3F2FB8C` (first field-read call) | End/Pos (scope), mode flag, `rstart`/`rcount` (Max = rstart+1+rcount), a4 |
| FIELDN | `0x3F30152` (loop field-read call) | End/Pos, `rstart`/`rcount` |
| SI50 | `0x3F2E016` (post slot-50 in `sub_3F2DC60`) | End/Pos after each handle read + the reader error byte |

**Procedure:** server GENERATIVE mode (the current failing bytes are the specimen; a replay-mode
run of the same rig afterwards also yields the genuine A1's numbers for the docs). Apply the v28
.dd64 under x64dbg, connect, let the client reach the disconnect. Trace =
`x64dbg_TraceExecLogger_v28_a1_read.txt` in `ClientLogs/`. Read-out: compare FIELD1 `End` against
the A1 NumPayloadBits (14/15 today) - small = carved, ~1500 = bunch-level; PREINIT hit vs not =
whether PreInit runs; `rstart`/`rcount` per class = the emitter's Max; the SI50 line where
`errb` bit1 first sets = the overrun site.
