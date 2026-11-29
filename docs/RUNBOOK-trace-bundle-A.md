# RUNBOOK — trace Bundle A (r109c): the content-block record law + the NodeAudio position query

> **Status: CLOSED r110 (2026-11-28) — HYPOTHESIS CONFIRMED, LAW SHIPPED.** The r109c re-run
> (log `ClientLogs/x64dbg_TraceExecLogger_r109c_war_control.txt`) sent BOTH bunches (Seq 783
> control 1678 = 1508+170, Seq 784 generative 270 = 100+170 — gate fix verified; the client died at
> the generative bunch exactly as modeled, back to character select) but EVERY dd64 Pos/N/Err line
> printed `???` — an x64dbg EXPRESSION-STYLE bug (h-suffix hex + `qword:` prefixes unsupported;
> only the CSV-proven `{d:...[reg+0x..]}` / `{d:dword:...}` / `{p:reg}` forms work). No third trace
> was spent: the law was cracked OFFLINE instead — unique tiling of the fixture against the two
> RPC-name string anchors, both anchors agreeing at the same relative offsets:
> `record = [0][1][SIP N][7-bit handle][SIP paramBits][params]`, `N = 7 + sipBytes(paramBits)*8 +
> paramBits` (656 = 7+16+633 h107; 816 = 7+16+793 h106; block tiling 674/1508 exact). The
> `WriteWarRecords` law-form shipped (stamp r110; fixture header constants deleted; pair 84 b);
> the fixture read-back is pinned in `WorldStateLawProbeTests`. Remaining open question moved to
> the r110 live validation run (see Dispositions). The historical r109 run-1 record follows.
>
> The r109 run-1 (2026-11-28, log
> `ClientLogs/x64dbg_TraceExecLogger_r109_war_control_trace.txt` + the DebugString mirror) landed
> three verdicts: **(1) the CONTROL pair parsed CLEAN on our wire** (ch19 Seq 128, `Size 5.8+188.5`,
> the client registered WarDisplayData:WarRecordID / DeclaringOrgScore / TargetOrgScore, ZERO errors,
> session alive 60 s+ — the BUNCH FORM and the genuine record grammar are PROVEN, no partial-window
> context needed, the fixture realm references harmless); **(2) the generative pair never reached
> the wire** — an `wsWar` gate bug (the pawn block read the master flag with r108b's `false`
> default, so `_WAR=1` without the master no-oped) — FIXED at r109c (stamp r109c; master
> default-true, `_WAR=1` stand-alone effective); **(3) the v81-era `sub_4230D50` HDRBEG/HDRENUM
> sites are DEAD BRANCHES** (zero hits, ever — that function is not the actor-channel block loop).
> The GENUINE SERVERS ARE SHUT DOWN (user, 2026-11-28) — the client traced against OUR emulator is
> the only live evidence source; the fixture bytes are the in-session CONTROL (diagnostic-only
> replay — the shipped fix stays a CRACKED law).

## The real protocol (r109c IDA, relocated instrument)

The true content-block path is `UActorChannel::ReceivedBunch` = `sub_3F2A2A0` →
`ReadContentBlockPayload` = **`sub_3F2DA40`** → `ReadContentBlockHeader` = **`sub_3F2C340`** (the
same function that holds the "NewObject with empty name..." string). Reader object = the 2nd arg
(`rbx` inside `sub_3F2DA40`): `[rbx+0x90]` buffer, `[rbx+0xA0]` total bits, `[rbx+0xA8]` bit
position, `[rbx+0x29]` flags/error byte.

**LEADING HYPOTHESIS (from the header decompile — r110: CONFIRMED OFFLINE, see the status header;
the PBITS line never printed due to the expression-style bug, but the fixture tiling + dual string
anchors pinned the same law uniquely):** per block the
reader consumes `[bit v9][bit v15]`; with `v15=1` — which is exactly what our fixture headers start
with (`01` bit0-first) — the header returns EARLY (channel object), and the caller then reads ONE
`[reader_vf+0x198]` SerializeInt = **NumPayloadBits**, then hands the N-bit window to
`sub_14F5CB0`. The law would then be:

```
block = [0][1][SerializeInt N][N-bit RPC payload: function-ref + params]
```

— and our r108 "17-bit header" wrote **15 extra bits before the size int**: the reader parsed the
fixture's hdr bits 2-16 + our copied handle as N → garbage size → overrun → `Bunch.IsError` → the
r108 fatal. Our decoded "SIP export handle 107/106" lives INSIDE the payload (read by `sub_14F5CB0`
as the function ref), not in a header. If the re-run's PBITS line proves this, the emitter fix is
small: `[0][1][N][payload]` with N computed from the payload the writer produces — the fixture hdr
constants get DELETED, never written.

## Host run (fresh console — leftover-env law)

```
AOC_WORLD_STATE_FIDELITY_WAR=1                                  # re-arms the generative pair (this session ONLY; default stays OFF until the law lands)
AOC_TRACE_WAR_CONTROL=D:\DEV\AOC\AOC-ROTP-CS\Debugging\trace\war_control_records.bin
dotnet run --project src/Aoc.Server
```

Server-side confirms (host console):

- `[HOST] BUILD STAMP: r109c` (gate fix — if you see r109 the generative pair WON'T be sent;
  stamp r110+ is current and carries the law-form rewrite — its marker line now reads
  `WAR/ORG=GENERATIVE-LAW r110`);
- `TRACE WAR-CONTROL loaded: 1508b from ...` (a `!! ... NOT LOADED` line = fix the path; control
  file `Debugging/trace/war_control_records.bin`, 201 B, regenerable via `AOC_TRACE_WAR_GEN=1
  dotnet test src/Aoc.GameServer.Tests --filter "FullyQualifiedName~Generate_War_Control_File"`);
- `>> ch19 pawn post-init (2 bunches, ..., WAR/ORG=GENERATIVE r108 [+ CONTROL-REPLAY r109])` —
  **2 bunches is the r109 fix's proof point** (run 1 printed 1 — the gate bug; the r110 stamp
  renames the marker `WAR/ORG=GENERATIVE-LAW r110`).

## x64dbg session

1. **Disable UE4SS mods first** (r107 lesson: TLS-callback breakpoints stall early init), then
   launch the client (`env=PROD`), login → world entry. If the hypothesis holds, the client DIES at
   the generative bunch (Seq+1) — that IS the target: the control triple + the generative triple +
   the death point in one log.
2. Log breakpoints — **import `Debugging/x64_bp_setup_r109c_war_control.dd64`** (r107n/o JSON
   schema; `oldbytes` IDB-verified):

| # | RVA | Function | Fires |
|---|-----|----------|-------|
| HDR | `0x4231CAB` | FObjectReplicator merge (proven r109: every bunch) | bunch anchor — find ch19 Seq pdSeq/pdSeq+1 |
| HDRPOS | `0x3F2DA69` | `sub_3F2DA40`, pre-`ReadContentBlockHeader` call (rbx=reader) | per content block — header START bit |
| HDRRET | `0x3F2DA6E` | post-header (`mov rsi,rax`; rax=resolved object) | per block — pos-AFTER-header + Err byte |
| PBITS | `0x3F2DB60` | post-`SerializeInt` NumPayloadBits (v17 at `[rsp+24h]`) | per block — **THE law line** |
| NA2 | `0x5F9086F` | `UNodeAudioComponent::BeginPlay` helper CALL SITE (rcx=ZOI, rdx=&stack FVector) | every node-audio lookup — stack derefs, no `???` (the r109 `0x5F90874` component-derefs printed `???` once — replaced) |

3. Save the log to `ClientLogs/x64dbg_TraceExecLogger_r109c_war_control.txt` (TraceExecLogger, same
   as run 1) and archive the dd64 with it (trace-capture discipline).

## Reading the log (offline afterward)

- CONTROL bunch (ch19 Seq N): expect TWO HDRPOS→HDRRET→PBITS triples; `HDRRET.Pos - HDRPOS.Pos`
  should be **2** (the hypothesis), `PBITS N + (Pos_after_N - HDRPOS.Pos)` should tile each block
  (block 2 starts 674 bits after block 1's HDRPOS).
- GENERATIVE bunch (Seq N+1): the same triple — its N is what the reader DERIVED from our bits
  (expect garbage/large), then the death (no further lines / the AOC.log fatal).
- Both triples + the fixture's known geometry ⇒ the exact N-encoding (UE SerializeInt bit-wise
  modes vs our byte-wise SIP — decode by SCRIPT against `Ue5BitReader`, never by hand) ⇒ the
  `WriteWarRecords` field law.
- NA2 lines: the quantized position (k0/k1/k2 raw doubles) the AOI registry is queried with —
  tells us WHERE the client expects nodes (fed by world streaming ch14, not ch3 summaries; the r109
  dig settled the mechanism — `sub_5F1F260`→`sub_5F21270`→`sub_5F1BE90`, guid is the grid OUTPUT).
- IF the control bunch now dies (it didn't in run 1 — nothing changed for it): something upstream
  of the war bunch diverged; bisect with `AOC_WORLD_STATE_FIDELITY_WAR=0` (control-only).

## Dispositions (r110)

- Law CONFIRMED offline → `WriteWarRecords` law-form rewrite SHIPPED (stamp r110; the N-relation +
  84-bit pair tiling asserted in `WorldStateFidelityTests`, the fixture read-back pinned in
  `WorldStateLawProbeTests`); RecordHeaderA/B constants DELETED — the control bytes were never
  shipped ([[no-verbatim-replay-no-splicing]]). **VALIDATION RUN PASSED 2026-11-29 (fresh console,
  ONLY `AOC_WORLD_STATE_FIDELITY_WAR=1`, stamp r110: client made world entry in the expected state;
  the WarDisplayData property-cmd family registered, ZERO ReadContentBlockPayload FAILED /
  BunchIsError / ConnectionLost, profile = baseline) → `_WAR` FLIPPED DEFAULT ON at r110b**
  (`=0` restores the no-war-push baseline). The N-field-coding suspect never needed testing — the
  byte-wise SIP form was right.
- Control-only flip already proven safe (run 1).
- NodeAudio → position data tells us if a ch14 streaming-depth task is worth opening (backlog;
  the NA2 line never produced values — the dd64 expression bug hit it too).
- The trace flags stay DIAGNOSTICS: the flag-off default path remains byte-identical
  (test-pinned by `WorldStateTraceControlTests`).
