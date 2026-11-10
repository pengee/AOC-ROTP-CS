# x64dbg capture v56: the PC-root WALK-CHAIN visit table (G4 head conversion finale)

> **RUN + VERDICT 2026-11-10 (r72)** — capture clean (ClientLogs/x64dbg_TraceExecLogger_v56_pcroot_chain.txt):
> 18 walk-chain preludes fired; **CH-W fires ONCE per chain at the walker entry**, and the wB window-root
> chain's first Key = **9** — confirming the fixture anchor. The hoped-for per-entry visit table did NOT
> come from this BP placement (CH-A's `{d:[[rsp+0x28]+0xA0]}` reader read = garbage Total=2 in this
> function's frame — v32's proven form uses **`{p:[rsp+0x30]}`**; CH-S `{d:[rsp+0x48]}` CmdIdx printed
> pointer-family values = stale v3-era offsets). Static tiling of the chains was then PROVEN IMPOSSIBLE
> (`TmpPcRootChainSolver`: the values are per-type `SerializeItem` outputs — TArrays/structs are
> self-describing, everything else is layout-sized — so no size-candidate DFS closes without the runtime
> table, and the WVAL/WNEXT position levers never fire, the r34 law). **Resolution shipped instead:**
> MINIMAL generative chains over the two bits the FIXTURE itself proves (ord 9 = pawn ref @1476;
> ord 53 = design-name FString @2873; `SIP(0)` terminator) + empty `[flag0][SIP(0)]` chains for wA root
> and FTUE — the r47 sparse-chain precedent (the live-proven open root skips ordinals 1/24/52). Gate
> `AOC_PC_ROOTS_GENERATIVE` default OFF pending the confirming run. IF that run shows a property the
> windows must deliver that no other route covers: re-run with the v32 prelude form
> (`Ar={p:[rsp+0x30]} Total={d:[[rsp+0x30]+0xA0]}`) plus a reader-Pos trace inside `sub_44E4A40`'s entry
> loop (find the loop body via the walker's [rcx+0x90] key-compare) for the per-entry table.

**Goal (G4 window head, final spliced region — r71, 2026-11-09):** the two config windows'
`[1][1]` ActorRootRepLayout blocks are the ONLY substantial captured regions left in the ch3
config windows (wB 1,552b payload, wA 841b; the FTUE 329b payload is the other remainder).
Everything around them went generative in r71 (exports with minted ids + client-log-verified
class checksums, XPTracker, sparse QuestConsumer, FTUE header).

The root payload is NOT the length-framed property stream (proven offline r71:
`TmpQuestConsumerHeadDecode` — no `SerializeInt` bound 13..8192 tiles the 1,534b payload, and
v55 MAP-H never fires on it; the same walker logs `total=24361/11925/8051` for the sub-object
streams in the very same frames). It is the **r47 walk-chain** decoded for the PC actor-open:
`[flag0][SIP visit-ord][layout-sized value][SIP visit-ord][value]...[SIP 0]` — values sized by
the client's FRepLayout table, no per-entry lengths (driver `sub_44E4A40`, walker
`sub_44E6570`, leaf `sub_44E6B90`; the open-root decode `Debugging/output/p2_root_chain_decode.txt`
is the template).

**Known anchors inside the wB chain (fixture-scan r71, merged window-B bits):**

| bit | content | note |
|-----|---------|------|
| 1467 | `[flag0][SIP 9]` | first visit = ordinal **9** |
| 1476 | pawn guid (128b) | visit 9's value = the PAWN reference (remapped live) |
| 1651 | CollisionCylinder guid (128b) | r71 remaps it to the minted id in-swap |
| 2865 | `SIP 53` | the LAST value entry's ordinal |
| 2873 | FString `[i32 11]['RandomChar\0']` | the design-data NAME (r49 UI tag) — 120b |
| 2993 | `SIP 0` | chain terminator, flush with the block end @3001 |

Entries between 1604 and 2865 are unreadable offline (need the visit→size table). Window A's
chain (823b) is fully opaque by the same reason.

**BP set:** `x64_bp_setup_v56_pcroot_chain.dd64` (module-relative, oldbytes from the v28–v34
proven rows of `x64_breakpoints.csv`). Log-only (`breakCondition: "0"`, non-silent).

| BP | RVA | what it logs | why |
|----|-----|--------------|-----|
| CH-A | `0x44E4A40` | L/Ctx + reader `Pos/Total` at the prelude | identifies each chain (Total = 1534 / 823 = the two window roots; 519/345/9 = our open root) |
| CH-W | `0x44E6570` | `Key` (the current visit key u16 @state+0x90) + `Cnt` | the visit-ordinal SEQUENCE per chain |
| CH-S | `0x44E6B90` | A1 + `CmdIdx` | per-entry leaf apply — pairs with CH-W for value sizes |
| MAP-A | `0x3F2DC60` | actor/head/start/cnt | the sub-object streams (correlation — should NOT be active during chain steps) |
| MAP-H | `0x3F2E0A6` | wire handle + pos/total | discriminator: fires for XPTracker/QC streams, must stay SILENT for total=1534/823 |

**How to capture:** identical to v55 (`README-v55-leveling-ordinal-capture.md`): attach to a
fresh client, import the dd64, verify NONE show oldbytes rejects (the v28-v34 era rows — same
build era as v55, should load clean), TraceExecLogger ON, drive a session into the world on the
current host (**verify `BUILD STAMP r71`** first — the stale-host law), save the trace shortly
after in-world.

**How to read (deliverable = the visit table):** for the CH-A line whose `Total` = 1534, take
the following CH-W/CH-S sequence until the CH-A with the next Total:
- per visited entry: `Key`/`CmdIdx` = the visit ordinal (expect first = 9, last before
  terminator = 53),
- value size = delta of consecutive entry start positions — obtainable from CH-A/CH-W reader
  positions if logged, else derive: the sizes must sum so that `[flag][ord9][128][..][SIP53]
  [FString 120][SIP0]` tiles 1467..3001 with the anchors above (cross-check the Cylinder
  reference at 1651 = visit value containing a 128b guid),
- name each property by its ordinal position in the client's own `AddPropertyCmd` build-order
  lines (AOC.log, LogRep VeryVerbose — they fire in table order when the class builds) +
  the SDK property declaration order + value shape (guid/FString/float/…).

**Then:** the generative root becomes our chain over the needed visits only (the r47 sparse
precedent: the open root skipped ordinals 1/24/52 with default-able values): minimum
`[flag0][SIP 9][session pawn guid][SIP cylVisit][minted cylinder guid]...[SIP 53][FString
name+spacepad][SIP 0]` — the window then closes fully generative (the FTUE payload is the last
329b remainder, its conversion independent).

**Fallback reading (if CH-W's Key offsets moved):** correlate CH-A `Pos` deltas + MAP-H silence
window + the fixture anchors; any per-entry `CmdIdx` sequence is already gold.
