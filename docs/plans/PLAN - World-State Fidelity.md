# Plan: World-State Fidelity (node / siege / war registry)

> **Status:** **COMPLETE (r110b, 2026-11-29): BOTH HALVES DEFAULT ON.** The r108 run proved the ch3
> **NODES LIVE-GOOD** and the ch19 **WAR/ORG records FATAL** (`ReadContentBlockPayload FAILED`); the
> r109/r109c trace sessions + an offline tiling crack then landed the TRUE record law (§2b):
> `[0][1][SIP N][7-bit handle][SIP paramBits][params]`, N computed — the old 17-bit headers were a
> reinterpretation artifact (they read fixtures fine, re-encodes fatal). `WriteWarRecords` shipped
> the law form (fixture constants DELETED; pair 84 b); the **r110 VALIDATION RUN LIVE PASSED**
> (user 2026-11-29: world entry in the expected state, the client's `WarDisplayData` property-cmd
> family registered = it consumed our records, zero `ReadContentBlockPayload FAILED`/`BunchIsError`/
> `ConnectionLost`, profile = baseline) → **r110b FLIPPED `_WAR` DEFAULT ON** (`=0` restores the
> no-war-push baseline). The r108b nodes-only run **LIVE PASSED** (world entry
> stable, 5 ability casts, error profile = baseline, `AddPropertyCmd AoCNodeSummary*` 0 → 11), so
> **r108c flipped `AOC_WORLD_STATE_FIDELITY` default ON** (`=0` restores the sparse baseline).
> MEASURED NEGATIVE: the request loops did NOT drop (49 vs 49) — the "unsolicited summaries silence
> the loops" hypothesis (§3) is CLOSED AS REFUTED (refresh cadence). Emission:
> `World/WorldStateRegistry.cs` + `WorldStateRpcEmitter.cs` + gates, WorldState suite 24/24.
> Runbooks: `docs/RUNBOOK-batch-r108.md` (nodes), `docs/RUNBOOK-trace-bundle-A.md` (trace, CLOSED). ·
> **CONTENT MODEL (b) B-MINIMAL SIGNED OFF by the user 2026-11-27.**
> **Mandate:** make Verra feel inhabited on OUR server — replace the r100b sparse-omit (the world registry the genuine pushes at world entry) with OUR OWN state, emitted 100% generatively. This is the fidelity milestone the conversion program explicitly parked: "seed OUR node/quest/war state — a gameplay milestone, a SEPARATE kickoff" (conversion plan P5 note, line ~543).
> **NOT ledger debt** — emitted-captured remains ZERO throughout (G5 invariant holds; the fixtures are read-only oracles).

## 1. Context

The r100b/r102b registry decision sparse-OMITTED the ch3 post-init continuation (17 plains + 2
wrapped windows, 105,145 captured bits): "per-session world state a fresh character has none of".
The live A/B passed and the omission stands — but the client notices. Observed on the r107p
baseline (`ClientLogs/AOC-r107p-tag-fix.log`):

- `UNodeAudioComponent::BeginPlay: Couldn't find node guid for node audio component's ZOI` (x3/section);
- the minimap requests the FULL node/war icon catalogue (`TUI_Icon_Node_LVL0..4`, war-camp, siege-gate,
  banner icons) against an empty registry;
- the client re-fires `ServerRequestCurrentSiegeSummary` / `ServerRequestNodeSummary` request loops
  (volume ~100/run, logged as "expected benign" since r100b — `docs/RUNBOOK-batch-r100.md:44`,
  `docs/RUNBOOK-batch-r102.md:42`);
- PVP-flag log delta (1 line, r99 checklist note).

## 2. What the genuine pushes (oracle inventory — `Debugging/output/v81c_ch3_registry_tables.md`)

All registry content blocks are **S->C RPC-CALL blocks** (zero walker events inside — the v81c trace
proved it; the canonical `[0][1]` RPC envelope, same form as our live-proven actionbar trailer):

| RPC (fn FName) | calls | ParamSize | param field space (v81c/v81d AddPropertyCmd narration) | notes |
|---|---|---|---|---|
| `ClientReceiveSiegeSummary` | **38** (plains 3-16) | 392 b | per-siege struct: WarDisplayData: WarRecordID / DeclaringOrgScore / TargetOrgScore, SiegeParticipantDisplayData: CharacterCitizenNodeId, SiegeParticipantJoinRequestCooldown: RealTimeCooldownExpiration | ONE call per ACTIVE SIEGE (the fixture char's realm had 38) |
| `ClientReceiveNodeSummary` | **5** (plain17 x3 + WRAP1/2 x1 each) | 144 b | AoCNodeSummary: Node / Layout / AvailableWars / TimeUntilNextMaintenance / NextMayorMessageEditTime, AoCNodeSummaryPlot: Plot / Building / BuildingTimeEnd / InProgressExpansionId / ExpansionProjectTimeEnd, AoCNodeResourceContribution: Resource, RelicInstance fields | p0/p1 = design-object ids (0x5429E5xx family — the dbc domain). Nodes the client tracks for the character |
| `ClientReceiveRequestedActiveWars` | 1 (pd986 tail) | 16 b | war-record array | ANSWER to the client's active-wars request |
| `ClientReceiveOrgWarStats` | 1 (pd986 tail) | 16 b | org-war stats | same family |
| `ClientUpdateGroup` | 1 (plain1) | 104 b | group state (all-zero for a groupless char) | the fixture char was in NO group (p-regs all 0) |

Host on our side: `PcPostInitWindowEmitter.Build()` (ch3, after the storage trio + the actionbar
trailer) — the continuation's native position; `ActionbarRpcEmitter`/`PcPostOpenPropertyEmitter.WriteRpcBlock`
is the envelope (FunctionIndex = packed FName index; ours 213 was extracted from the oracle bytes +
runtime-named — the same read-only extraction works per new RPC at the v81c bracket offsets).

## 2b. WIRE LAW (F1a cracked 2026-11-27; pd986 RECORD LAW CONFIRMED r110 2026-11-28 — `WorldStateLawProbeTests` fixture read-back + `WorldStateFidelityTests`)

**Envelopes.** ch3 registry blocks = the `[0][1]` RPC-CALL content block (the r102 actionbar
envelope; `PcPostOpenPropertyEmitter.WriteRpcBlock`): value region begins after a 44 b header on the
fixture blocks. THIS envelope is LIVE-PROVEN by the r108 nodes push (the client dispatched the node
RPCs with the WriteRpcBlock form, zero ch3 errors). Pawn-channel (pd986) blocks use the DIFFERENT
RECORD grammar — **CRACKED AT r110 (2026-11-28), CONFIRMED against both fixture anchors by unique
tiling + the r109c relocated-instrument geometry**:

```
record = [bit 0][bit 1][SIP N][handle: SerializeInt max 128 = fixed 7 bits][SIP paramBits][paramBits params]
N      = 7 + sipBytes(paramBits)*8 + paramBits
```

Fixture: block1@0 N=656 = 7+16+633 (h107), block2@674 N=816 = 7+16+793 (h106); empty records
([has 1][count u16 0] params) = N 32, 42 b each. Reader path (IDA): `sub_3F2DA40` reads the TWO
header bits (bit1=1 -> early channel-object return), then the N size, then `sub_14F5CB0` consumes
the payload. **The old "17-bit type+flags header" (10374/12678, "constant type byte 01100001") was
a REINTERPRETATION ARTIFACT**: bits 0..16 = [0][1] + the N-SIP's leading bits, and 17+8 == 2+16+7
puts the handle/paramBits at identical offsets — the artifact reads fixtures fine but a re-encode
that COPIED the header over different params wrote a garbage N -> overrun -> the r108 FATAL. The
r109 trace (control pair, bunch form PROVEN) + the r109c re-run fed the crack; the law shipped in
`WorldStateRpcEmitter.WriteWarRecords` (N computed, never copied; fixture constants deleted;
fixture read-back pinned in `WorldStateLawProbeTests`). Trace instrument retired (its dd64 log
expressions hit the x64dbg style bug — see STATUS r110). **CLOSED: the r110 live validation run
PASSED 2026-11-29 (world entry good, the client consumed the law-form records — STATUS r110b);
`_WAR` FLIPPED DEFAULT ON at r110b (`=0` restores the no-war-push baseline).**

**Wire handles** (the fixed-11-bit field ≫1, ch3): NodeSummary=**232**, SiegeSummary=**233**,
UpdateGroup=**300**, EAC-nudge=**369**, Actionbar=213 (existing). Pawn export-table handles (r39 base
55): RequestedActiveWars=**107**, OrgWarStats=**106** (adjacent to StoragePayload=108, r31 anchor-2).

**NodeSummary value = 429 b DEAD-EXACT (both fixture plain17 blocks).** THE CLIENT'S LIVE STRUCT IS
17 FIELDS — the SDK dump (10) IS STALE (the six scalars @+213 do not appear in it):
`[has 1][Node i64][Layout i64][NodeLevel i32][Culture u4][PlotOverview cnt16][AvailableWars cnt16]
[NodeSkillPoints cnt16][A i64][I i32][B i64][b0 u8][b1 u8][b2 u8][EvalBuildingCost cnt16]
[EvalExpansionCost cnt16]`. Unowned/unmaintained constants (both blocks agree): Layout=0, Level=0,
all counts=0, A=0, I=0, **B=MAX_int64**, b0=b1=b2=0. Culture=9 for these fixture nodes. This is the
B-MINIMAL emission form (empty summaries).

**Array-param value law** (both pd986 windows, dead-exact): `[has 1][count u16][elements…]`, NO
trailing bit. `FWarDisplayData=[i64 WarRecordID][u8 phase][3×i64 dates][FString x2][u16 scores x2]
[FGuid 4×u32]`; `FOrgWarStatsDisplayData=[FString OrgName][i32 W][i32 L][i32 T]`. FString = [i32 len
incl NUL][len ASCII bytes incl NUL]. Fixture readable data: 1 war 'Vhalgadim' vs 'Joeva' (scores
4-0), 4 orgs (Miraleth 0/2/0, Joeva 1/1/0, Wildport 1/0/0, Winstead 1/0/0).

**UpdateGroup parked.** Its groupless fixture value is 483 b but NOT all-zero — marker bits at
rel +404/+412/+415/+418/+421/+424 and +460/+467/+470/+473/+476/+479/+482 — semantics unknown. The
group RPC has no observed refresh-loop symptom, so F1 does NOT emit it; the pin stands for a future
law-forming.

## 3. Request-loop anatomy (epistemic status stated honestly)

- The loops are periodic REFRESH requests; whether an UNSOLICITED world-entry summary silences them
  is **ARBITRATED BY F2 = REFUTED (r108b, 2026-11-28)**: with the node push live in the client's
  registry (property-cmd tree registered 0 → 11), `ServerRequestNodeSummary` stays 49 vs 49 baseline
  and `ServerRequestCurrentSiegeSummary` 49 vs 49. The loop is a REFRESH CADENCE, not an
  unsatisfied-request retry — do not re-hope the summaries drop it.
- The NodeAudio/ZOI warning is about a node-GUID lookup for a ZOI component — **r108b measured it
  UNCHANGED (2 vs 2)** with the own-region summaries seeded: the lookup wants something beyond the
  node-summary struct (banked; not a node-push blocker).
- `RequestedActiveWars`/`OrgWarStats` are REQUEST-ANSWER shapes (the client asked; the genuine
  answered) — these we can answer with confidence regardless of the content model.

## 4. Content model — DECIDED: (b) B-MINIMAL (user sign-off 2026-11-27)

Data availability note: the real Verra design data DOES ship (the dbc catalogue,
`Debugging/dbc_dump.py`, 294,627 records; the node design-id family `0x5429E4/E5xx` is the same one
r53-E found 27,249 times). So "our own state" can reference REAL node design ids — the fabrication
line is not crossed by naming actual Verra nodes; it is only crossed by inventing dynamic outcomes.

- **(a) ZERO-PUSH answers only.** Emit `ClientReceiveRequestedActiveWars` (empty array) +
  `ClientReceiveOrgWarStats` (zero orgs) + `ClientUpdateGroup` (zero group) on the pd986 tail;
  siege = zero calls (none exist), node = zero summaries.
  Cost: lowest; zero fabrication. Expected effect: answers the war-request half; the siege/node
  refresh loops and the NodeAudio/ZOI warning PROBABLY persist (no summary ever arrives).
- **(b) B-MINIMAL — RECOMMENDED.** (a) PLUS: `ClientReceiveNodeSummary` for a small set of REAL
  Verra nodes near the spawn point (design ids resolved from the dbc catalogue; static ownership =
  no-org, empty plots/buildings, maintenance-clock fields = now-based), ZERO sieges.
  Rationale: it is the genuine's own world-entry behavior shape (unsolicited node summaries);
  it uses only shipped design data + constants (no invented outcomes — an uninhabited node IS
  state, not fiction); it gives the minimap/node-audio/war-declaration UI real anchors.
  Cost: the 144-b NodeSummary interior layout must be cracked F1-first (the ELEM narration gives
  the field list; the widths come from the v81d trace region around plain17/WRAP1 — same parse
  tooling as r102, `Debugging/v81b_parse_ch3.py` family).
- **(c) FULL authored realm.** 38-siege-style authored wars + populated plots/buildings/relics.
  REJECTED as a first move: fabricates dynamic gameplay state, huge surface, zero offline oracle
  for correctness beyond the wire form. Becomes an append-only data task on the same emitters IF
  ever wanted.

**Recommendation: (b)**, staged: F1 ships (a)+(b) behind ONE gate with per-RPC sub-flags so the
live A/B can bisect exactly which push silences which symptom (the r70 flip-policy cycle).

## 5. Architecture (F1)

- WorldStateRegistry.cs (World/) — our state model: the node set (design ids + static summary
  fields; same standing as `World/ActionbarSlotTable.cs` / `LevelingDesignMaps.cs`), the
  zero-war/zero-group constants. Resolved from the dbc catalogue OFFLINE and committed as source.
- WorldStateRpcEmitter.cs (Protocol/Emit/) — per-RPC writers over
  `PcPostOpenPropertyEmitter.WriteRpcBlock` (the canonical [0][1] form; per-RPC FunctionIndex
  extracted read-only from the oracle bytes at the v81c bracket offsets, then runtime-verified by
  the client's own RPC FName logs — the 213 precedent).
- Emission points (per the F1a host evidence): the NODE summaries ride ch3 after the actionbar
  trailer (their native position — the genuine pushed them as the continuation's closing plains,
  plain17); the WAR/ORG answers ride a PAWN-channel (ch19) follow-up bunch using the pinned 17-bit
  record-header grammar (handles 106/107) — NOT the ch3 envelope. (Channel note: the oracle comment
  pins pd986 at "the genuine fixture's ch=19 (the PAWN's channel)"; v81c's "last RECV before bracket"
  column shows only the PRECEDING ch3 bunch — an early read that misattributed pd986 to ch3 was
  corrected pre-wiring. The record grammar on a plain ch19 bunch is live-proven via the pre-r101
  pd985 dispatch.) Host: `PawnPostInitDeltaEmitter.Build(baseSeq, worldStateWar)` — the r101 track
  that currently returns zero bunches. UpdateGroup parked (§2b).
  Gate `AOC_WORLD_STATE_FIDELITY` (DEFAULT OFF = today's byte-identical sparse path; sub-flags
  (AOC_WORLD_STATE_FIDELITY_NODES / _WAR) for the bisect), sequencer marker, stamp r108. chSeqs stay
  contiguous (omission just allocates less — the r100 mechanics hold).
- Fragment budget: +5 node summaries x 144 b + params << the 7616-b cap; rides plain reliaables.

## 6. Increments

- **F1 (offline, gate-OFF ship):** FunctionIndex extraction (4 RPCs) + NodeSummary interior layout
  (v81d ELEM parse, plain17 @5879-5897 + WRAP1 @5909) + `WorldStateRegistry` + `WorldStateRpcEmitter`
  + `WorldStateFidelityTests` (exact-consumption walk of the extended post-init stream, per-RPC
  read-back incl. the fname-identity of each block, gate-OFF byte-parity vs today's stream,
  fragment-cap accounting). Full suite green.
- **F2 (LIVE, user run — RUNBOOK-batch-r108.md (lands with F2)):** stamp check → `AOC_WORLD_STATE_FIDELITY=1`
  → world entry. PASS = r107p checklist + (measured, not assumed): siege/node request-loop volume,
  the NodeAudio line count, the PVP delta, zero new error families. VERDICT TABLE per sub-flag
  decides what flips default-ON (partial flip allowed: each push earns its own keep).
- **F3 (banked, conditional):** the ch6 war/quest container track (r99b sparse containers) as the
  host for richer registry surfaces IF F2 shows the ch3 window alone doesn't feed everything;
  quests stay OMITTED for a fresh character (zero quests is truthful).

## 7. Constraints (binding)

No verbatim replay / no splicing (user directive; oracles are reader-side only); every content
block on an open actor channel is a content-block stream (r50 law); 7616-b S->C fragment cap;
INVALID-FIELD law doesn't apply (RPC blocks, not property writes) but a bad RPC call block IS fatal
(r30-31 law: RPC-CALL block type errors = ConnectionLost) — hence the gate-OFF ship + bisect;
user runs all live tests; build-stamp + fresh-host laws.

## 8. Out of scope

War/siege SIMULATION (dynamic outcomes), quest content, chat, NPC classes, movement replication,
the item DB. This program seeds STATIC world state only.
