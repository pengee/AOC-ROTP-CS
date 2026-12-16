# x64dbg capture: the ULevelingComponent (XPTracker) map-node walk ordinal

> **COMPLETED 2026-11-09 (round 69)** — capture ran clean (all 4 BPs, no oldbytes rejects;
> `ClientLogs/x64dbg_TraceExecLogger_v55_leveling_ordinal.txt`). **VERDICT: the map-node ordinal = 6**
> (`SkillTreePurchasesFastMap`). Builder node == wire `head=` per component; ULevelingComponent built
> exactly its five Net `*FastMap` members at handles 2..6 in SDK order (Experience=2, SkillPoint=3,
> ExperienceDebt=4, LevelingCertifications=5, SkillTreePurchases=6). The stream grammar =
> `PostV3PropertyStream` (`[SerializeInt(handle,13)][SIP(payloadBits)][payload]`, no terminator, flush);
> the FFMap delta header = `[u32 AllocCount][u64 0][u32 NumChanged][1b][u32]` (h6: 25/0/12/0/1 → chain
> @8751). h2 = 3/0/0/1b cleared-experience, h5 = 89/0/44/0 + 22×233b Certifications records. QuestConsumer
> likewise (7 handles 2..8; window A = [2:5643][3:11905][4:6753], window B = [3:11905]). Full write-up:
> plan G4 V55 CAPTURE VERDICT + STATUS round 69; pinned by `PlayerConfigWindowWalkTests`.

**Goal (G4 window-B generative emitter):** read the `FRepLayout` field-space **handle** (the
walk ordinal the client routes a property write to) for `ULevelingComponent::SkillPointFastMap`
and `SkillTreePurchasesFastMap` — the two `TFastMap<FDesignDataObjectId, …>` properties whose
element chain (`MapEntryWriter`, [objectId u64][tableTypeId u64][value]) is the design-map chain
at window-B bits 8751..11199. Once both ordinals are known, the sparse generative XPTracker
write `[0][SIP(ordinal)]<our chain>[SIP(0)]` is fully determined (the encoding is already
bit-exact; only the ordinal was runtime-unknown).

**BP set:** `Debugging/x64_bp_setup_v55_leveling_ordinal.dd64` (module-relative addresses —
loads against whatever ASLR base the running client has; `oldbytes` guard against a stale-RVA
mis-hit — if x64dbg rejects a BP on an oldbytes mismatch, the build moved and the RVA needs a
re-locate before trusting it). Log-only (`breakCondition: "0"`, non-silent), so nothing halts.

| BP | RVA | what it logs | why |
|----|-----|--------------|-----|
| MAP-A | `0x3F2DC60` | actor, field-space head, node start/cnt | names the object whose field space is being read (the XPTracker when its block parses) |
| MAP-B1 | `0x1637813` | per-property: `h` (assigned handle), `name` (FName idx), `hash`, `node`, `nstart` | the builder that assigns each ULevelingComponent property its ordinal (fires ONCE when the component first replicates) |
| MAP-H | `0x3F2E0A6` | `h` (the wire handle just read), reader pos/total | the ordinal AS CONSUMED off the wire, in order |
| MAP-P | `0x3F2E2D4` | `P` (payloadBits), `prop` (resolved `FProperty*`), pos/total | pairs with MAP-H; the `FProperty` names the handle |

## How to capture
1. Attach x64dbg to `AOCClient-Win64-Shipping.exe` (fresh client, via the launcher / tether).
2. File → Database → Import breakpoints → `x64_bp_setup_v55_leveling_ordinal.dd64`. Confirm all
   4 are Enabled and NONE show an oldbytes/breakpoint-integrity error (a red one = the build
   moved off these RVAs → re-locate before proceeding; do not trust partial output).
3. Trace/Log capture ON (TraceExecLogger). Then **drive a session into the world** (the normal
   run to in-world is enough — the PC + its ULevelingComponent replicate at entry, which runs
   the builder). A replay of the genuine window-B bunch is NOT required; world entry suffices.
4. Save the trace shortly after in-world (MAP-A/H/P keep firing on all world traffic).

## How to read the ordinal (no name dictionary needed)
Two independent cross-checks, they must agree:

- **Builder (MAP-B1):** among the lines for the `ULevelingComponent` field-space node (its
  `node`/`nstart`), the two properties `SkillPointFastMap` / `SkillTreePurchasesFastMap` carry
  `h=<ordinal>` — those are the map-node handles to emit. (To confirm which line is which map
  without the FName table: their `nstart` is contiguous with the ULevelingComponent build that
  MAP-A names right before it, and only 5 properties in that node are `*FastMap`.)
- **Wire (MAP-H + MAP-P, the name-free proof):** during the XPTracker block the design-map chain
  is **2,448 bits** and terminates flush with the block payload. The MAP-H handle immediately
  followed by a MAP-P whose `P` spans that 2,448-bit chain (the largest `P` in the block, at the
  chain's `pos`) IS the map-node ordinal. MAP-P's `prop` (`FProperty*`) is a bonus — deref it in
  x64dbg (`[prop+0x18]` FName) or leave it; the numeric ordinal is the deliverable.

Record the two ordinals in `docs/archive/PLAN - Generative Emission Conversion.md` G4 item 3 and in
`docs/STATUS.md`; then the sparse emit is fully pinned and the emitter can be authored + validated
offline (our reader walks our emitted window-B) before a confirming live run.

## Notes / provenance
- RVAs + oldbytes lifted from the round-45 proven field-space dump (`x64_bp_setup_v45_field_space_dump.dd64`)
  and the `Debugging/x64_breakpoints.csv` FH-handle/FH-payload rows — same build era, verified firing.
- The on-disk `ClientLogs/fname_dictionary.json` is a sparse subset (no `*FastMap` entries), so
  offline name→index resolution is not possible — hence the name-free MAP-H/P read above.
- The earlier WALK-MATCH `sub_44E65EC` plan (r34) is NOT used: that walker path never fired
  (STATUS r34 "WVAL/WNEXT = 0 in EVERY round"); the `sub_3F2DC60` property-stream path is the one
  that works (904/904 oracle).
