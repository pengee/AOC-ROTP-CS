# IDA Trace Spec — Delta Bunch (ActorUpdate) Receive Grammar

> **Status:** TRACE-VERIFIED / IDA-DERIVED (2026-09-19; guard widened 2026-09-20) —
> live IDA decompile of `sub_3F2A2A0` (ProcessBunch) plus the fh-oracle's
> 904/904-verified client grammar (oracle restored to 100% by the widened SNA
> guard + the Overflowed-flag clear) and the v4 capture trace's SNA/
> ApplyContentBlock events.
> **Evidence:** live IDA decompile of `AOCClient-Win64-Shipping.exe` (UE5.6,
> shipping, statically linked engine), session idalib; the per-property oracle
> (`Aoc.GameServer.Tests/ReplayPerPropertyDiff.cs`, 904/904); the raw client trace
> (`ClientLogs/x64dbg_TraceExecLogger.txt`) — ch117 seq955 SNA entry/postVel and
> ch13 ord4 ApplyContentBlock events are quoted below.
> **Supersedes:** the earlier "delta bunches carry a raw post-V3 property stream"
> hypothesis (m7 scan line 4) — the merged content is NOT a raw property stream;
> it is a V3 content-block stream, same as open bunches, per the decompile below.

## 1. Objective

Phase 5 item 1 (M7 core, decode side): the m7 re-baseline (2026-09-19) showed
1072 merged fragment groups — 626 update groups with 240 failing (labeled
"post-V3 property-stream candidates — the V3 block walk is the wrong grammar for
them"). The binary-side questions this trace answers:

> What does the client's ProcessBunch actually do for a non-initial (delta)
> bunch on an existing channel — is the content a raw property stream or a
> content-block stream? Where does the hasInit gate live and what does it gate?
> What reads the handle/payload pairs the v4 FH BPs log?

## 2. The receive chain (sub_3F2B210/sub_3F30430 → sub_3F2A2A0 → content loop)

```
sub_3F2B210 / sub_3F30430        (bunch receive, channel dispatch)
  └─ sub_3F2A2A0(a1=channel, a2=bunch)    ProcessBunch
       ├─ a1+80 & 0x40 → return            (channel closing flag)
       ├─ hasInit gate: bunch+232 bit0     (see §3)
       ├─ pause sync: bunch+232 bit2 vs current pause (vtable slot 992/984)
       └─ content loop: while(!AtEnd)      (see §4)
            ├─ sub_161FEC0(v106, bunch+176, 0, 0)   carve sub-reader from the payload
            ├─ sub_3F2DA40(a1, a2, v106, &outInfo)  read ONE content block
            ├─ bunch+41 & 2 → break                 (bunch error flag)
            ├─ v106[20] gate → resolve-or-create → sub_3F2F820
            └─ sub_1620F20(v106)                    destruct sub-reader
```

## 3. The hasInit gate (field-by-field, sub_3F2A2A0 @0x3f2a30b–0x3f2a871)

The gate is `(*(_BYTE *)(a2 + 232) & 1)` — **bunch+232, bit 0** — and it is
checked ONLY in the actor-missing branch (`a1 + 136 == NULL`, no actor object
on the channel):

| Bunch+232 bit0 | a1+136 (actor) | Client behavior |
|----------------|----------------|-----------------|
| 0 (non-initial)| NULL           | Log `ObjectId: %llu \| ServerId: %u \| Randomizer: %u` (a1+144/152/156) + name via sub_150CFA0(a1+96) and **return** — the bunch content is never read. |
| 1 (initial)    | NULL           | The spawn path: `vtable(driver+856)(driver, bunch, channel, &out)` reads the SNA/spawn info; `sub_3F3E000`; vtable slot 1000; stores a1+160 into actor+376. |
| (any)          | non-NULL       | The init path is SKIPPED entirely — flow goes straight to the pause sync + the content loop. |

**Consequence (the m7 scan's dominant residual, fixed 2026-09-19):** the
client's SNA prelude read fires for EVERY group whose content starts with the
SNA — including re-delivered content on re-established channels (ch117 seq955:
`=== SNA entry === Pos=0 Total=5188` / `=== SNA postVel === Pos=680`, while the
bunch's HDR Total=5350). GtContentPath's SNA gate therefore attempts the SNA
prelude for EVERY merged group; the trial fails harmlessly for groups without
one (GUIDs/transform don't parse → walk starts raw at bit 0).

**Counter-evidence that bounds the gate:** a pure-property-stream group (ch13
ord4: client applies `0/350, 0/1586` — two blocks read from bit 0, NO SNA
entry in the trace) must NOT have the SNA consumed: an unconditional trial
false-positives there (it read 581 bits of block-stream content as an SNA and
broke 16 oracle windows, oracle 904/904 → 888/904). The trial must be
validated, not merely attempted — see §6.

## 4. The content loop (field-by-field, @0x3f2a98c–0x3f2ac46)

```
while (1)
{
  if (!*(a1 + 72) || sub_42361B0() == 1) → post-processing tail    (driver null / state==1)
  sub_161FEC0(v106, *(a2 + 176), 0, 0)     // sub-reader (272 bytes) carved from bunch+176
  LOBYTE(out) = 0
  v36 = sub_3F2DA40(a1, a2, v106, &out)    // ONE content block
  if (*(a2 + 41) & 2) break                // bunch error flag → close path (reason 78)
  if (v106[20])                            // +160: block has content to process
  {
    if (!v36 || (v36[1] & 0x40000000))     // 0x40000000 = EInternalObjectFlags_Ephemeral —
      ... log "NULL" / name; close path    //   reader returned an unreachable object
    v39 = sub_3F226C0(a1, v36)             // resolve sub-object by GUID
    if (!v39) v39 = sub_3F1F550(a1, v37, 1)  // else create it
    if (!sub_3F2F820(v39, v106, &flags, out-entry, &outBool))
      ... close path (reason 77)           // ProcessContentBlock failed
    if (outBool) sub_1361BD0(driver+120+1648, ...)   // record
  }
  sub_1620F20(v106)
  if (AtEnd(a2)) → tail
}
```

**A delta bunch IS parsed as a content-block stream.** The loop is
unconditional after the AtEnd check; both open and delta bunches run it.
`sub_3F2DA40` (ReadContentBlockHeader) consumes the V3 block header
(`[bHasRepLayout][bIsActor]` 2-bit header; actor-root = header + SIP +
payload; sub-object adds sub-guid + stably-named + optional deleted/class/
outer — `Aoc.Protocol/Replication/ContentBlockReader.cs`), and `sub_3F2F820`
(ProcessContentBlock) runs on each block's payload.

**The m7 scan's "raw property stream" hypothesis is REFUTED empirically:** the
fh-grammar property decode of the 626 update groups' merged contents fits
15/521 (2%), 0/N on every channel — the content never starts with a property
entry at bit 0. The update-group "fails" were instead 205× the SNA-gate
suppression (re-delivered content whose content starts with the SNA being
walked as blocks); fixing the gate dropped merged fails 348 → 143, garbage
blocks 6238 → 4134, and fully-clean merged bunches 724 → 929/1072.

## 5. The Mode A / Mode B dispatch (sub_3F2F820; the FH BP coverage)

`sub_3F2F820(actor, subReader, &flags, a4=range-node entry, &outBool)`:

- **a4 != 0 (Mode A):** the block carries a range-node entry — the 24-byte
  runtime entries (sub_3F2DC60 + caller sub_3F2F820) hold tagged `FField*`
  pointers at +0 (bit0 = tag selecting RPC dispatch `sub_3F33E80` vs cmd-reader
  `sub_44E4620`), +8 = a dword copied into RPC records, +16 = deferred/skip
  flag. Name-hash lookup resolves the property; the v4 FH BPs sit on Mode B
  only, so Mode A blocks emit no FH events (absent evidence, not divergence —
  the trace carries 363 handle/payload pairs vs 1303 FieldHeader entries).
- **a4 == 0 (Mode B):** the property loop sub_3F2DC60 — the fh-oracle-verified
  grammar (904/904):
  ```
  repeat:
    handle      = SerializeInt(Max)          // VARIABLE-width (sub_14F5520), NOT full-width
    payloadBits = NumPayloadBits             // chunked varint (sub_14F5750): 8 wire bits/byte,
                                             //   7 value bits (bits 1..7), LSB continuation,
                                             //   max 5 chunks — SIP-shaped, NOT a SIP with Max
    value       = payloadBits bits (sub-reader)
  until reader exhaustion (the BDB boundary — the fh oracle's tail closure:
  the last value-end == the block's payload) or handle >= Max (garbage guard)
  ```
  Max = S+1+C from the captured per-channel range node (first node S/C; 245
  channels carry it in the trace; 11 distinct (S,C) pairs, mostly constant per
  channel — 41 vary). Property streams may start after a nested content-block
  prelude (PreInit sub_44E4A40 consumes it via sub_44E55B0 when hasInit=1).

## 6. Consequences + the named residuals

1. **Delta bunches are content-block streams** — same walk as open bunches
   (§4). The GtContentPath merged walk is the RIGHT grammar for them; the m7
   scan's 240 update-group "fails" were the SNA-gate suppression (fixed).
2. **The SNA gate attempts the SNA for every group and VALIDATES it
   (widened guard, 2026-09-20):** the trial's acceptance requires the
   archetype ∈ the capture's surveyed set (63 nonzero values,
   `SpawnHeaderReader.KnownArchetypeObjectIds` from
   `Debugging/output/actor_archetype_survey.tsv`) OR the level ∈ the surveyed
   level set (`KnownLevelObjectIds`, the dominant 0xE42F6AFE6AC5E219), plus
   all three GUIDs valid (ObjectId != 0). Evidence: ch117 seq955's real SNA
   (the pawn's archetype) accepted; the 16 false-positive SNAs (garbage
   archetypes/levels) rejected. The archetype-only form false-negatived on 85
   merged groups whose real SNAs carry archetypes absent from the survey —
   the level signal recovers them. Trials must also CLEAR the reader's
   Overflowed flag when walking raw: the trial's fixed 384-bit GUID reads
   overflow on short content and a stale flag made the block walk's
   ReadBlock fail immediately (zero blocks recorded — the ch3 ord3
   gt-block-missing signature). Post-fix: fh oracle **904/904 (100%)**, merged
   fails **188** (348 → 143 → 188), fully-clean merged bunches **884/1072**,
   garbage blocks 4214 total (6238 → 4134 → 4214).
3. **Remaining 188 merged fails cluster** (m7_redecode_scan.txt): 75 accepted-group
   fails (the V3 walk's real misparses in the right grammar — the pz=1 DynamicSubObject
   payload=0 families), 113 raw-group fails (the SNA-rejected groups' walks — 50 of them
   "blocks=2 pz=1 bdb=1" and 44 "blocks=2 pz=0 bdb=1" clusters). Both families named;
   the raw-group walks are the pre-fix behavior for content that genuinely does not
   start with an SNA.
4. **ActorPropertyReader reconciled (2026-09-19):** handle read is the
   variable-width `Ue5BitReader.ReadSerializeInt` (sub_14F5520) — the
   ReadSerializeIntFull doc's "sub_3F2DC60 uses full-width" claim is STALE;
   termination is `handle >= maxHandle` + reader exhaustion (the fh oracle's
   mirror decode form); payload = ReadSip ≡ NumPayloadBits (5-chunk cap).
   `maxHandleOverride` pins Max to the client's per-channel range (S+1+C) —
   the schema's root count excludes children and under-reads the width
   (pawn: schema ~13 roots vs the client's Max=31).
5. **PropertyValueDecoder reconciled (2026-09-20, DONE — reader + writer):** the
   handle read is now the variable-width `Ue5BitReader.ReadSerializeInt`
   (sub_14F5520), termination `Overflowed || handle >= maxHandle` + exhaustion
   (matching (4)); the SIP(payloadBits) read moved BEFORE the schema lookup
   (UNCONDITIONAL — the fh-verified sub_3F2DC60 grammar; gating it on a known
   handle would spin on unknown handles); `maxHandleOverride` added. The writer
   side reconciled too (user-approved): `PostV3PropertyStream` writes
   `WriteSerializeInt` handles and NO terminator handle — the earlier
   full-width form + `WriteSerializeIntFull(maxHandle, maxHandle)` terminator
   is superseded (no readable-back terminator exists; the real client would
   read the full-width terminator as a phantom handle-15 entry with Max=31).
   `PostV3ObjectRefTests` round-trips through the same fh-verified read oracle.
   Fresh `PropertyValueDecoderTests` (15 tests: per-type round-trips incl. the
   per-type value-encodings row's previously-dangling oracle, variable-width
   exact-consumption, garbage-not-consumed, maxHandleOverride, sequential).
   `Ue5BitReader.ReadSerializeIntFull` / `Ue5BitWriter.WriteSerializeIntFull`
   doc claims superseded (the functions remain as the inverse pair).

## 7. Verification matrix

| Claim | Status |
|-------|--------|
| hasInit gate = bunch+232 bit0, checked only in the actor-missing branch | IDA-DERIVED (sub_3F2A2A0 decompile) |
| Non-initial + no actor → log + early-out, content never read | IDA-DERIVED |
| Delta bunches parsed as content-block streams (the unconditional loop) | IDA-DERIVED + empirically confirmed (ch117 seq955 SNA entry; the SNA-gate fix's −205) |
| Client reads the SNA on every group whose content starts with one | TRACE-VERIFIED (ch117 seq955 SNA entry/postVel) |
| Property-loop grammar: variable-width handle + NumPayloadBits varint + exhaustion | TRACE-VERIFIED (fh oracle 904/904; sub_14F5520/sub_14F5750) |
| Max = S+1+C from the per-channel range node | IDA-DERIVED (sub_3F2DC60 Mode B slot50) |
| Update-group merged content is NOT a raw property stream | EMPIRICALLY REFUTED the hypothesis (fit 15/521, 0/N per channel) |
| sub_3F2F820 has NO class-conditional gate (the dispatch keys on the range-table lookup + entry tags) | IDA-DERIVED (full decompile, session 5ca11e6d, 2026-09-20) |
| Property loop + resolve loop run unconditionally for both a4 modes; only clean exit = sub_3F2DC60 returning 0 (exhaustion) | IDA-DERIVED + TRACE-VERIFIED (per-class exhaustion-closed 100%) |
| V3→post-V3 boundary rule (exhaustion hand-off + the ReceiveProperties_r dispatch) class-agnostic | TRACE-VERIFIED (PC 98/98, Pawn 89/89, PlayerState 2/2, NPC-other 708/708, no-arch 7/7 — all 100% agree + exhaustion-closed) + IDA-DERIVED — Phase 5 item 2 |

## 8. The post-V3 boundary rule — class-agnostic (Phase 5 item 2, 2026-09-20)

**Claim (PLAN item 2):** `sub_3F2F820`→ReceiveProperties_r + the exhaustion
hand-off proven for Pawn/PlayerState/NPC, not just PC.

**IDA evidence (live decompile, session 5ca11e6d, 2026-09-20):**

1. **No class-conditional gate anywhere in `sub_3F2F820`.** The dispatch keys
   on data, never on the actor's class:
   - the range-table lookup `v79 = sub_1637400(*(v13+528), *(a1+72))` keys on
     the connection + channel and ABORTS (return 0) for ANY class when it
     fails — no class-specific fallback;
   - the a4 branch (PreInit `sub_44E4A40`) is gated on `a4` (the range-node
     entry's tag), not on the class;
   - the property loop (`sub_3F2DC60`) + the resolve loop run UNCONDITIONALLY
     after both a4 paths converge — one code path for every class;
   - the resolved-entry dispatch (`*v73 & 1` bit0: cmd-reader `sub_44E4620` vs
     RPC `sub_3F33E80`) is the entry's tag, not a class check.
   The class only affects the DATA (the per-channel range table, the RepLayout,
   the resolved `FField*` entries), never the control flow.
2. **The property loop's only clean exit = `sub_3F2DC60` returning 0** = reader
   exhaustion (the fh-verified BDB boundary); the other exit is the
   bunch+41 bit2 error flag. No explicit terminator marker exists.
3. **The ReceiveProperties_r linkage CORRECTED (xrefs 2026-09-20):**
   `sub_44E55B0` is reached via the a4 branch → PreInit `sub_44E4A40` →
   `sub_44E5420` → `sub_44E55B0` (also called by the FastArray decoder
   `sub_44D5530`, by `sub_44E4D20`, and recursively). `sub_3F2F820`'s ONLY
   caller is ProcessBunch `sub_3F2A2A0`; `sub_44E55B0` never calls
   `sub_3F2F820` — the earlier "sub_44E55B0 (ActorRootProcess) → sub_3F2F820"
   direction in `ActorRootReader.cs`'s header was wrong (fixed).

**Decode/oracle evidence (`client_trace_per_property_diff.txt`, Phase 5 item 2
section):** the fh windows grouped by the window channel's actor archetype
(`actor_archetype_survey.tsv`): **PC 98/98, Pawn 89/89, PlayerState 2/2,
NPC-other 708/708, no-arch 7/7 — all 100% agree, all 100% exhaustion-closed**
(every matched run's mirror ends exactly at its block payload — no terminator
handle). The exhaustion hand-off + the Mode B grammar are class-agnostic on
the corpus. Coverage note: PlayerState is thin (2 fh windows) — named, not
hidden; NPC-other's 708 windows dominate. fh oracle stays 904/904 (100%).
