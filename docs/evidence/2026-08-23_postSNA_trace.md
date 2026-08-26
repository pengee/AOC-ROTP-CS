# Post-SNA Reader Trace — Static IDA Session 2026-08-23

> **Status:** CONFIRMED (2026-08-23) · **Evidence:** IDA decompiles of
> `AOCClient-Win64-Shipping.exe` (IDA session `92f772bb`, .i64 2026-08-20);
> live-run artifacts `ClientLogs/AOC.log` + `ClientLogs/aoc_spawn_dump.txt`
> (2026-08-24T00:07:27Z session); offline bit-sims in this file.
> **Owner links:** grammar facts land in `wire/ReplicationGrammar.md` §3 (P5b re-sync).

## What failed (live, 2026-08-23 run)

Exports parse, `SerializeNewActor END` succeeds (`AoCPlayerControllerBP_C_2147479046`,
GUID `16777216|60|1471507811`), then during the SAME bunch (ch3 seq662, pkt 16041):

```
LogRep   ReceiveProperties: Invalid property terminator handle - Handle=54384
LogRep   RepLayout->ReceiveProperties FAILED: AoCPlayerControllerBP_C ...
LogNet   UActorChannel::ProcessBunch: Replicator.ReceivedBunch failed. Closing connection.
```

## Settled fact F1 — the content-block loop owns ALL post-SNA bits

`UActorChannel::ProcessBunch` = `sub_3F2A2A0`. Order (decompile):

1. On open bunch (`(a2+232)&1`) with null channel actor:
   `UPackageMapClient::SerializeNewActor` via packagemap vtable **+856**
   (= the log's SerializeNewActor START/END).
2. Then a `while(1)` loop calling `sub_3F2DA40`
   (`ReadContentBlockPayload`, sole call site `0x3f2a9aa`) → header reader
   `sub_3F2C340` → dispatcher `sub_3F2F820`.
3. Loop exits on bunch AtEnd or bunch error. **There is no separate stock
   ReceiveProperties pass over remaining bunch bits.**

The literal string `"ReceiveProperties: Invalid property terminator handle - Handle=%d"`
(0xaa7c000) has exactly ONE code xref: **`sub_44E4A40` (ActorRootPreInit) at
0x44e4c9d**. The failing "ReceiveProperties" IS the AOC-custom channel-actor inline
handler. Consequence: when that message prints, the client *did* run the V3 block
walk and reached a `[x][1]` channel-actor block.

## Settled fact F2 — sub-object refs are raw 128-bit GUIDs

`sub_42740F0` (UPackageMapClient::InternalLoadObject / SerializeObject callee):

- Opens with **unconditional** `sub_141E960` = 4×uint32 LSB-first
  (ObjectIdLo/Hi + ServerId + Randomizer). No SIP prefix, no index packing.
- ObjectId==0 → null. ObjectId!=1 → resolve by value (vtable+952 / global cache
  `sub_4288D60`). Flags byte (+ optional outer/path/checksum recursion) is read
  ONLY when ObjectId==1 OR the export-mode flag `*(packagemap+336)` is set.
- That flag is set to 1 ONLY inside `ReceiveNetGUIDBunch` (`sub_427E810`) around
  the export-entry loop and RESTORED immediately after — it is NOT active during
  content blocks.
- Triple confirmation: SNA (`sub_4285F10`) reads its three GUIDs through the SAME
  vtable+832 and resolved perfectly in the live run from raw-128 bytes.

The genuine-capture "SIP index `(idx<<1)|1`" readings (STATUS.md 2026-08-19 entries)
are a reassembly-framing artifact — same family as the known 3-bit-shift fixture bugs
(`pawn-appearance` memory). The small-SIP "final" STATUS claim is WRONG; the current
raw-128 emitter direction is CORRECT.

## Settled fact F3 — actor-root tail shape and success condition

`sub_44E4A40` (ActorRootPreInit) consumes INLINE bits after the `[x][1]` header:

```
[magicFlagBit]                      → v30
[SIP commandCount]                  (vtable+408 ReadIntPacked)
[if magicFlagBit: uint32 0xABADBE0D] (vtable+384 raw)
[command tree: sub_44E6570]          uint16 handles + SIP counts, recursive
```

Success requires `commandCount == 0`: if the tree walk returns true but count≠0,
the function logs `"ReceiveProperties: Invalid property terminator handle -
Handle=<count>"` and returns FAILURE. So **Handle=54384 is the SIP value the client
read as commandCount** inside what it believed was the channel-actor block.
Our emitter's current tail `[0][1] + bit(0) + SIP(0)` is the correct success shape.

## Handle=54384 is out-of-bounds memory — not our bytes

Bit-scans over ALL sections of `aoc_spawn_dump.txt` (5 bunches, RAW + WRAPPED),
at every bit offset, found NO encoding of 54384 via: early-exit SerializeInt,
fixed-width LSB/MSB (8..17b), byte-grouped packed int ((v<<7)|(b&0x7F)), or
LSB-SIP. All five bunches also fit their declared `bunchDataBits`
(slack 1–7 bits each; `Received N = wrapped − 5` uniformly ⇒ client counter strips
a 5-byte shim; no truncation).

⇒ The client's cursor desynced BEFORE the terminator and its final SIP read crossed
the datagram into stale heap memory.

## Dual-cursor archive (new structural finding)

This AOC archive has TWO cursors:

- `+168` bit position (what all BitPos logs print); manual bit reads use it.
- `*(a3+8)` → `{BYTE* cur, BYTE* end}` byte fast-path cursor;
  `sub_141E960` (GUID reads), FString reads, CloseReason/magic reads advance THIS,
  never `+168`.

Live-run evidence of the lag: writer-side layout puts exports end at bit **6025**
(SNA GUIDs decoded at 6025 match the logged values byte-perfectly), while the client
prints `ReceiveNetGUIDBunch end. BitPos: 5977` — exactly 48 behind. Benign only if a
sync routine realigns `+168` from the byte cursor before every bit-based consumer
(block headers, PreInit). **Open question (needs dynamic confirmation): whether any
boundary misses that sync**, letting the block walk restart from a stale position
(simulation shows stale-start parses produce garbage ACTOR/SUB sequences consistent
with the observed failure mode).

## Emitter-side offline verdict (current PcV3BlockGenerator bytes)

Walking bunch #0 post-SNA (start 6493) with the settled grammar
(`ContentBlockReader.ReadBlock(forceUnconditionalGuid:true)` semantics +
PreInit tail): **clean parse** — 4 DynamicSubObject blocks (raw-128 instance+class
refs, bOuterIsActor=1, empty payload) then `[0][1] magic=0 count=0` ending at bit
7580 (declared end 7585). Our emitted SHAPE is correct per the traced grammar; the
live desync trigger is therefore runtime state (cursor sync boundary or NetGUID-cache
interaction), not the static byte layout.

## Next step (P1.2)

x64dbg MCP logging-breakpoint session on the live client:
break-and-log entries of `sub_3F2C340` / `sub_3F2DA40` / `sub_44E4A40`
(log reader `+168` AND byte-cursor `*(a3+8)` per hit), one-shot break on the
LogRep callsite 0x…4c9d dumping both cursors; correlate against the bit-offset map
of `aoc_spawn_dump.txt` bunch #0. This decides WHERE the two cursors diverge.

## Dynamic session results (2026-08-24, x64dbg MCP)

Client base `0x7FF7DCA20000`. Failure reproduced deterministically ×3
(`Handle=54384` in r8 at trap 0x…4CAB; RepObj AoCPlayerControllerBP_C, ch3).

**Cursor profile of the failing bunch (client coords; client-buffer = our dump −48 b
because the 48-b bunch header is consumed before payload-reader creation):**

| Probe | RVA | client bit | interval | our emission |
|---|---|---|---|---|
| SNA entry (`sub_4285F10`) | 0x4285F10 | 5977 | — | — |
| transform start | 0x428675C | 6361 | GUIDs = **384** | 384 ✓ |
| post-velocity | 0x4286B57 | 6445 | loc/rot/scale/vel = **84** | 84 ✓ |
| first block-loop call | 0x3F2A9AA | 6485 | **SNA tail = +40** | **0 ← DEFECT** |

**Conclusions:**
1. Our SNA emission parses perfectly through the transform. The client then reads
   **40 more bits before the first content-block header**, swallowing the first 40
   bits of our component block `[0][0]+GUID…`; the header lands on `[1][1]` garbage →
   PreInit inline path → SIP cmdCount = 54384 from stale heap → death.
2. The +40 reader is NOT inside the scanned body of `sub_4285F10`: velocity→END
   (creation, NetGUID registration, path building, error tails) contains zero archive
   reads. It executes after SNA returns — prime suspects: the dormancy toggle
   (`packagemap vtable+968` when bunch-flag `(a2+232)&4` flips channel state) or
   `ProcessBunch`'s `sub_161FEC0` context init.
3. All prior grammar facts stand: refs raw-128 (live-proven again), export section
   stock grammar, PreInit tail `[magicBit][SIP cmdCount]` needing cmdCount==0.
4. Earlier "48-bit BitPos lag" was fully explained: ReceiveNetGUIDBunch/SNA print
   positions from different reader views — no parser divergence in exports.

~~**Definitive next measurement:** while paused at the post-velocity probe, take the
archive pointer (r12), set a hardware WRITE watchpoint on `r12+0xA8`, resume, and log
each advancing RIP until 6485 — the writer instruction names the +40-bit reader.~~
**Superseded 2026-08-24 evening** — the genuine-capture cross-check below answered it
without the watchpoint: the +40 bits are a real wire field (PC-only, all-zero).

## Genuine-capture cross-check — RESOLVED (2026-08-24)

User insight: the same gap must exist in `replay_data.bin`'s real PC open
(pkt#22, ChSeq 954) — decode it to see the actual server bytes. Confirmed.

Method: `GenuinePostTransformProbe` (GameServer.Tests) reassembles the ChSeq-954
chain via a fresh `PartialReassembler` (contentBits=1314, exportBits=3545,
14 exports), parses the SNA from bit 0, and decodes the post-transform region.
Output: `Debugging/output/genuine_posttransform_probe.txt`.

### Result

1. **The genuine PC open carries a 40-bit ALL-ZERO tail between the transform
   and the first content block.** Transform ends at bit 468 (SNA-relative;
   loc MAIN + rot/scale/vel has=0 — identical shape to our emitter); bits
   468..507 are zero (byte-aligned `00 00 00 00 00`), and the first block
   header starts at **bit 508** — exactly the +40 the live client consumed
   between its post-velocity trap (6445) and the block-loop call site (6485)
   on our emitted bunch.
2. Walk from 508 under forceUnconditionalGuid:true consumes the region
   EXACTLY: `[1][1]` ActorRootRepLayout with SIP(519)+519-bit payload
   (ends 1045), then one `[0][0]` DynamicSubObject — instance GUID
   `10341532|60|…` (= actor ObjectId + 2, the known component-GUID pattern),
   class GUID = export10 (`485698175673737329`, independently confirmed by a
   raw 128-bit scan hit @1177) — ending at exactly 1314 with zero slack.
3. The 40 zeros decode as five packed-zero fields under AOC's 8-bit SIP; the
   exact client-side decomposition is unattributed (SNA tail and
   SetChannelActor/sub_3F3E000 ruled out by decompile; prime suspect is the
   PC channel class's vtable slot +1000 override, which receives the bunch in
   ProcessBunch's pre-loop section at 0x3F2A666).

### Generalization sweep (genuine_tail_sweep.txt)

`AllGenuineOpens_MeasurePostTransformTail` measures EVERY open chain in the
replay (~150 channels): **only ch3 (the PC) has a non-zero tail (40 bits)**.
Pawn (ch78/94/111…), PlayerState (ch129/130), NPC/service-building and world
opens all have tail = 0 — their content blocks start immediately at the
transform end and walk exactly to contentBits. The tail is PC-channel-specific.

### Structural corrections forced by the genuine decode

- **No terminal marker exists.** The genuine stream simply ends after its last
  block; ProcessBunch's block loop (`while(1)` exiting on reader exhaustion)
  needs no terminator. The previously emitted `[0][1]`+SIP(0) "actor-root
  terminator" is retired from the PC emitter.
- **Genuine opens are root-first.** Every measured open starts with the
  channel-actor's own `[1][1]` ActorRootRepLayout block carrying a REAL
  RepLayout payload (PC: 519 bits), followed by sub-object blocks. Our
  synthetic component-only topology is an accepted P3 subset divergence;
  restructuring to root-first requires deriving the root payload
  first-principles (P4 follow-up).
- Earlier "walker v3Start=468" values were the transform-end anchor, not the
  block start — all genuine-topology claims derived from that anchor carry a
  +40 bias on the PC channel (other channels unaffected, tail = 0).

Emitter fix shipped with this evidence: `PcV3BlockGenerator.PostTransformTailBits`
(=40) written between SNA and first block; terminator removed.

## Live re-test #1 (2026-08-24 night) — tail fix CONFIRMED, failure advanced

Client (AOC.log frame 581): `SerializeNewActor BitPos: 5977` → archetype + level
resolve from inline exports → `RegisterNetGUID_Client … AoCPlayerControllerBP_C_…`
→ `SerializeNewActor END: Finished Serializing` → `SetChannelActor (ChIndex: 3)` →
replicator created. **The desync that produced `Handle=54384` is gone.**

New failure, fully decoded:
`ReadContentBlockHeader: Unable to read sub-object class` — SubObj/ClassObj read back
as our exact minted component GUIDs (`11800157610407417151` / `17937117859874999333`,
ActionResponseComponent), so header framing is correct; both resolve NULL.

IDA attribution (`sub_42740F0` InternalLoadObject, export mode — flags byte only when
`*(pm+336)==1` or ObjectId==1, confirming F2 again):
- flags bit0=hasPath. UNPATHED entries are cache lookups ONLY — they can never yield
  an object. Our standalone unpathed INSTANCE exports were dead weight → retired
  (the genuine carries no instance exports; the client StaticConstructObjects each
  component FROM ITS CLASS in ReadContentBlockHeader and binds the SubObj GUID itself,
  exactly like it did for the channel actor).
- flags bit1=bNoLoad is passed twice into the resolver `sub_427EF30`; NoLoad=true
  registers the path WITHOUT loading → class GUID stayed path-without-object
  ("loaded NULL ... ignore (2)"). Class exports now carry NoLoad=false.
- The archetype CDO resolved because its entry was already pathed + NoLoad=false —
  the working shape the class chains now mirror (outer = bare module-GUID stub,
  genuine GMCommands-chain pattern).

Budget discovery: BunchDataBits is SerializeInt(8192). First cut of the class chains
pushed the PC payload to 8489 bits → wrapped to 297 → header underflow; stub outers
brought it to 7017 bits; `BuildBunch` now throws >8191.

Also this run: the 11 NMT-18 `NetGuidAssign` control bunches registered NOTHING
(zero RegisterNetGUID_Client lines for them) and their packet was flagged
"Received corrupted packet data with SequenceId: 6762" — unvalidated construct,
now disabled by default (`AOC_SEND_NETGUID_ASSIGN=1` to re-enable).

## Live re-test #2 (2026-08-24 night) — export grammar fully consumed; resolution semantics pinned

Wire changes confirmed on air (bunch #0 = 884 B = the 7017-bit stub-outer emit; assigns
skipped). The client then processed the ENTIRE export section with correct framing — the
four class chains reached the resolver, reading our module stub GUID
(`5139539887107604481` = GameSystemsPluginModuleObj) as each outer — and failed one step
later: `InternalLoadObject: Unable to resolve object from path. Path:
/Script/GameSystemsPlugin.ActionResponseComponent, Outer: NULL` (×4), then the same
ContentBlockHeaderNoSubObjectClass teardown.

IDA pin (warning site `0xA9E8010`, reached only in `sub_42740F0`'s pathed branch when
BOTH the immediate bind `sub_426F890` returns null AND the global-cache lookup
`sub_4288D60` misses ⇒ the GUID never got REGISTERED). `sub_427EF30` is the registrar
(path/outer/netguid consistency + queue-new-record via `sub_42804D0`). Shape comparison
against what demonstrably binds synchronously:

| chain | outer | checksum flag | result |
|---|---|---|---|
| arch (pathed /Game package outer, cksum, NoLoad=false) | resolved | "has network checksum" logs | BINDS |
| level (2 pathed outers, cksums=0, NoLoad=true) | resolved | same | BINDS |
| class attempt #1 (stub unpathed outer, NO cksums, NoLoad=true) | — | none | not even registered |
| class attempt #2 (stub outer, no cksums, NoLoad=false) | queued only | none | registered-but-unbound → warning |

Fix for round 3: class chains now mirror the PROVEN PersistentLevel-chain shape byte for
byte — PATHED `/Script/GameSystemsPlugin` module outer (NoLoad=true, resident-object
precedent from level), leaf NoLoad=false, HasChecksum=true on every node.

Budget consequence: four full chains measured **8745 bits** > the SerializeInt(8192)
cap (BuildBunch guard throws). Emitted component count reduced to THREE (IntrepidSocial
omitted; genuine itself carries ONE dynamic sub-object) → payload **7340 bits**, margin
851. Tests reconciled to the array length instead of hardcoded 4.

## Live re-test #3 (2026-08-24 late night) — PC open SUCCEEDS end-to-end

AOC.log frame 541: `/Script/GameSystemsPlugin` + all three component paths log
"has network checksum" (registered), `SerializeNewActor` spawns the actor, and
**all three component blocks instantiate**: `ReadContentBlockHeader: Instantiating
sub-object. Class: ActionResponseComponent/LevelingComponent/CombatProfileComponent`
each followed by `RegisterNetGUID_Client` binding our minted instance GUID. The whole
PC bunch is now client-clean. The disconnect moved PAST it, with two new decoded defects:

1. **Pawn (ch4) / PlayerState (ch5) opens queued, never processed.**
   Log: exports registered (six pawn sub-object paths), then
   `Queuing bunch with unreceived dependency: 254 / 253` / `255 / 253`.
   IDA (`sub_3F34BA0` = UChannel::ReceivedNextBunch, queue site 0x3f34e57): a reliable
   bunch is processed only if
   `bunch.ChSequence == *(conn+5232)[chIdx] + 1`
   else it goes to the dependency queue. Fresh channels initialize InSeq[ch] to the same
   connection-level base ⇒ **every new Actor channel's FIRST reliable bunch must carry
   the identical value `InReliableBase+1`** (this session: 253 — matching the accepted ch3
   open). Our +1/+2 per-channel offsets were fiction. Fix: pawn/PS use
   `profile.PcChSequence` directly.

2. **Possession bunch misparsed as delta content.** After the PC open, channel 3 is in
   DELTA mode; the possession bunch's raw ClientRestart RPC bytes were parsed as V3
   content blocks → garbage GUID pair (`ServerId: 134480410 | Randomizer: 131072`) →
   ContentBlockHeaderNoSubObjectClass → disconnect. Genuine delivers possession inside
   the RepLayout RPC stream (P4). Fix: gated off by default (`AOC_SEND_POSSESSION=1`).

Also observed (benign so far): `Bunch header overflowed` lines on Channel[0] after each
spawn packet — control-channel tail-parse noise, present in every run; watch if it ever
correlates with a failure.

## Live re-test #4 (2026-08-24 late night) — sequence rule CONFIRMED; PS open succeeds; crash decoded

With pawn/PS on the base sequence, both opens were PROCESSED for the first time:

1. **Pawn (ch4)**: six component exports registered ✓, then
   `SerializeNewActor. Unresolved Archetype GUID: 7880045279628352919`
   (= `SpawnEmitters.PawnClassArchetypeObj`) → `Actor: NULL … NOT_IN_CACHE`. The SNA's
   archetype/level GUIDs must be identities the bunch's OWN export section registers —
   ours weren't. Fixed: SNA writes `PawnArchetypeObj` + `PcLevelObj` (both bound by
   `BuildPawnExportEntries` leaf0/leaf1 chains).
2. **PlayerState (ch5): open SUCCEEDED** (`RegisterNetGUID_Client … AoCPlayerStateBP_C_…`,
   SetChannelActor, replicator created) — then the stub stably-named block referencing the
   hypothesized "DefaultSceneRoot" instance failed:
   `ReadContentBlockHeader: Stably named sub-object not found` → ProcessBunch failure →
   `FPlatformMisc::RequestExit(1)` = the reported hard crash. A stably-named block requires
   the channel actor to actually HAVE that named subobject; the PS stub names were guesses.
   Fixed: PS emitter reduced to exports(arch+level)+SNA only.

Client-exit note: unlike ContentBlockFail (graceful disconnect), the stably-named failure
path drives the engine to RequestExit — hence "hard crash" instead of clean teardown.

## Live re-test #5 (2026-08-24 late night) — no bunch failures; starvation timeout decoded

First run with zero bunch-level errors. PC and PS opens stable; pawn open processed but
`Unresolved Archetype GUID: 9327572450991073355` (= PawnArchetypeObj). Decoding OUR OWN
sent pawn bunch from the spawn dump showed the export section carried ONLY the six
component chains — `BuildPawnExportEntries` is capture-derived and deliberately exports no
arch/level (the genuine server resolves them via global-cache assigns, a mechanism we
don't have). The client then sat with everything processed but zero inbound traffic until
`UNetConnection::Tick: Connection TIMED OUT … Threshold: 60.00` closed the session — the
"waiting for async loading → back to character select" symptom.

Fixes:
1. Pawn export section now PREPENDS arch+level chains (PC-shaped) binding exactly the SNA's
   identities. Path ground truth confirmed by the user from the UNPACKED game exports at
   the unpacked export Extracted/Exports/AOC/Content/ThirdPersonCPP/Blueprints/PlayerPawn.json (outside this repo): the BP exists
   at `/Game/ThirdPersonCPP/Blueprints/PlayerPawn`, CDO `Default__PlayerPawn_C`, and its
   132 exported objects include all six sub-object names our chains use
   (AlignmentComponent / InteractInfo / BaseCharacterInfo? / CombatInfo / AbilityComponent /
   StatsComponent). NOTE: keep the unpacked-export tree Extracted/Exports/AOC/ (outside this repo) in mind as the authoritative
   unpacked-content reference for class/subobject questions.
2. En-route catch: the pawn generator's hand-written transform was 296 bits of non-client
   grammar (SpawnHeaderReader reads 84). Pawn SNA now goes through
   `ActorBuilder.WriteSerializeNewActor` (identical to the live-proven PC/PS path), and the
   legacy residual+S0+9-block stream is retired as pre-recalibration.
3. Continuous post-spawn keepalive (1 s) so both sides' ack clocks stay fed for the life
   of the session.

## Live re-test #6 (2026-08-25) — ALL THREE OPENS SUCCEED; client sent gameplay RPCs

`PlayerPawn_C_2147479114` spawned and got SetChannelActor on ch4 — the archetype/level
chains closed the last open-gap. The client then entered game code: `Sent RPC:
AoCPlayerControllerBP_C …` on ch3 (28-bit, 241-bit, 834-bit bunches back to the server).

New failure, fully decoded: while serializing those RPC references the client resolved
pawn children via `GetObjectFromNetGUID` →
`Network checksum mismatch … [pawn]InteractInfo, 3806965137(stored), 3257521646(computed)`
→ `NetChecksumMismatch` → disconnect. Our six pawn component chains replayed CAPTURED
checksum constants; those hash the runtime object identity, which differs for our freshly
instantiated components. Fix: omit the checksum field entirely (flags 0x03 hasPath|noLoad)
— binding without checksums is proven by the PS archetype/level chains.

Also confirmed working this run: continuous post-spawn keepalive (no starvation), base-
sequence opens on all three channels.

## Live re-test #7 prep (2026-08-25)

Run #6 follow-up: the client sat in a stable "waiting for async loading (100%)" loop —
connection healthy (acks advancing past the spawn seqs for the first time, keepalive
working), but the world-load handshake incomplete. The client's three ch3 RPCs are
identified by name: `ServerUpdateLevelVisibility` (= SULV, already decoded +
BitDiff-proven ACK builder exists), `ServerShortTimeout`, `ServerSetSpectatorLocation`.
Changes shipped: SULV ACK path flipped DEFAULT-ON (both drain sites;
`AOC_SEND_SULV_ACK=0` disables) and post-bootstrap C→S reliable-bunch hex logging added
(first 60 bunches) so `ServerShortTimeout`/`SetSpectatorLocation` payloads can be decoded
offline. Remaining frontier after that: the server must drive POSSESSION
(ClientRestart-inside-ReplayLayout, P4) to actually finish the loading screen.

### Live re-test #7 results — detector gap found and fixed

The new hex logging worked first try and exposed why no ACKs fired: the client's SULV
cells arrived as 834-bit reliable ch3 bunches whose _Generated_/ signature sits at
**bit 489 — not byte-aligned** (the original detector byte-scanned; the old fixtures were
accidentally aligned). Live decode: package name `BURBC5ANRLKIH8TQFZSRH1NC8` per cell,
one cell per bunch, plus two composite bunches (2502b / 1668b = SULV + appended RPCs).
Fix: bit-shift-tolerant fallback detector in `BunchScanner` (scans the payload bitstream,
reads names bit-wise, dedupes per bunch) with a regression test built from the live bytes
(`BunchScannerLiveSulvTests.Scan_BitShiftedSulvCell_ExtractsPackageName`). With the ACK
path now default-on AND detection fixed, run #8 should show
`>> ClientAckUpdateLevelVisibility` lines for every `_Generated_` sublevel the client
reports. `ServerShortTimeout` (28 b: `24 B9 02 00`) decoded offline when needed; it is a
void server RPC (no response expected).

## Address table (RVA, PE base 0x140000000)

| Symbol | RVA | Role |
|---|---|---|
| ProcessBunch | 0x3F2A2A0 | post-SNA block loop owner |
| ReadContentBlockPayload | 0x3F2DA40 | per-block payload/subreader |
| ReadSingleContentBlockHeader | 0x3F2C340 | 2-bit header + refs (vtable+832/+352) |
| ProcessContentBlock dispatcher | 0x3F2F820 | actor-root vs property-loop split |
| ActorRootPreInit | 0x44E4A40 | channel-actor inline consumer; LOG SITE 0x44E4C9D |
| ActorRootMainLoop | 0x44E6570 | recursive command tree |
| InternalLoadObject | 0x42740F0 | SerializeObject callee (raw-128 first) |
| IntrepidNetGuid read | 0x141E960 | 4×u32 via BYTE cursor only |
| ReceiveNetGUIDBunch | 0x427E810 | sets/restores *(pm+336)=1 around export loop |
| SetChannelActor | 0x3F3E000 | post-SNA bookkeeping — reads NO bunch bits (ruled out) |
| SNA dispatch site | 0x3F2A475 | ProcessBunch vtable+856 indirect call → sub_4285F10 |
| PC-tail suspect site | 0x3F2A666 | ProcessBunch vtable+1000 call (a1, conn, BUNCH) — prime suspect for the +40-bit read |
| Block-loop exit check | 0x3F2A975 | sub_42361B0()==1 → loop exits on reader exhaustion (no terminal marker) |
| Global cache lookup | 0x4288D60 | no-path GUID resolution |
| Log string | data 0xAA7C000 | "ReceiveProperties: Invalid property terminator handle - Handle=%d" |
