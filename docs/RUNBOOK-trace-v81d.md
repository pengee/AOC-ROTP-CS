# RUNBOOK — trace v81d: property-narration BPs on the client's RPC param deserializer

> **Purpose:** one instrumented live run against OUR server cracks the wire framing that
> offline decode could not: (1) the `ClientReceiveActionbarSlotPayload` TArray element
> stream (the spell-bar blocker — elements 1-4 use an integer/packing form that every
> offline model refuted), (2) the `ClientSetCameraMode` FName param (the 18-bit camera
> debt), and (3) opportunistically the ch19 morph interior (if the appearance struct
> rides the same cache-walk machinery the ELEM lines will bracket it; if none appear
> during the ch19 window, the morph G3 IDA pass stands unchanged).
>
> **Instrument:** `Debugging/x64_bp_setup_v81d_prop_narration.dd64` = the full v81c set
> (BEGINPLAY/HDR/PAY/WALK/LEAF/WTYPE/CNTA/CNTB/RPC/RPCRET, log prefix renamed `V81D`)
> **plus four new pins** on the RPC param deserializer (IDA 2026-11-19):
>
> | Pin | Address | What it narrates |
> |-----|---------|------------------|
> | `ARRBEG` | `0x44E514A` | container param START inside `sub_44E4D20`: prop FName idx (`[[r15]+18]`), cache-entry idx, reader bitpos `[r12+A8]`, archive total `[r12+A0]` |
> | `SIMP` | `0x44E5223` | every SCALAR param the client actually reads (has-bit=1) at the `FProperty::SerializeItem` vtable+0C8 call: prop FName idx `[rcx+18]`, frame offset, bitpos |
> | `ARRCNT` | `0x44EF3CB` | inside `sub_44EF330` at the count-validation feed: `ecx` = the element count, prop FName, bitpos `[r14+A8]` (cmd-pop / bit-read / default-Num branches all converge here; a pos delta vs `ARRBEG` = the count's bit width) |
> | `ELEM` | `0x44EF700` | every STRUCT/ELEMENT FIELD read inside `sub_44EF550`: prop FName `[rcx+18]`, field offset `[rbp+C]`, bitpos `[r15+A8]` |
>
> The reader object is the bit archive (bitpos @ +0xA8, total bits @ +0xA0 — same layout
> the v81b HDR/WALK pins use). **Consecutive bitpos deltas per RPC = each field's exact
> wire width.** `{d:}` reads are 8 bytes — the parser masks (v81c law).

## Run (same rig as the v81c run)

1. Server: build + host at the CURRENT stamp (the r101b flip — `AOC_PAWN_DELTAS_GENERATIVE`
   now default ON — is irrelevant to this trace). **Do NOT set any gate flags**: the
   registry replay must stay ON so the client consumes the CAPTURED actionbar blob —
   that is what we are narrating (the default path ships it today).
2. x64dbg attached (or crash-debug launch) exactly as `docs/RUNBOOK-trace-p4b.md` /
   the v81c run: import `x64_bp_setup_v81d_prop_narration.dd64` via the breakpoint-database
   dialog, run to entry, enable TraceExecLogger, let the client login + enter world.
3. Exercise ~60 s as usual (bar, Quick Wit press, camera, movement), then close.
4. Save into `ClientLogs/`: `AOC.log`, `aoc_spawn_dump.txt`, AND the trace
   (`x64dbg_TraceExecLogger_v81d_prop_narration.txt`).

## Collection sanity (before saving)

- `V81D BEGINPLAY` appears once (session anchor).
- Around the actionbar RPC (fn=119250, `V81D RPC` line): expect one `ARRBEG` +
  one `ARRCNT` (cnt=5 — the RPCRET p1 low-32 already proved 5) + a burst of `ELEM`
  lines (~10 per element: BankIndex/SlotIndex/UseType/Instigator/AbilityId/SkillRankId/
  PetCommandId?/ItemRecordId/FGuid/Rarity/Quality/ComboButton). **If the ELEM burst is
  absent, say so in the report — it is itself the answer** (the blob would then be read
  by a non-cache path).
- Camera `ClientSetCameraMode`: `SIMP` line with bitpos delta = the param width.
- Log volume: a few thousand `ELEM` lines across the session (all RPCs) — expected.

## After the run — RUN PASSED (2026-11-19, stamp r101b, no flags)

Ran exactly as specified: BEGINPLAY anchored once, and around fn=119250 the expected
`ARRBEG` + `ARRCNT cnt=5` + a full `ELEM` burst appeared — the blob IS read by the
cache-walk path, and the burst gave the widths directly. The ELEM burst also fired on
every other content-block RPC param (storage trio 13297/15611/18637, wrapped 18953/17537,
siege x38) but NOT on the ch19 walk-chain streams — so the morph interior stays
walker-only and the **G3 IDA job is unaffected** (the opportunistic morph read did not
materialise; that was always the long shot).

Parser: `Debugging/v81d_parse_params.py` (extends the v81b/v81c conventions — RPC fn lines
bracket param events; per-RPC event sequence + pos deltas → field widths). It prints
per-RPC param tables and re-encodes the actionbar value region from
`PcPostInitWindowProbe.PlainContent` @ 571, asserting BIT-EXACT (exit-code gate).

RESULT (fed into r102, shipped same day): the TArray element is a FIXED-WIDTH 495-bit
struct (the presence-bit/terminator models were all wrong); value region
`[has][u16 Num=5][5 x 495b][ReturnValue]`; camera `ClientSetCameraMode` valueBits = 18 =
`[has][17b FName]`. Law-form = `World/ActionbarSlotTable.cs` + `Protocol/Emit/ActionbarRpcEmitter.cs`
(canonical `WriteRpcBlock`, handle 213). Live A/B owed: `docs/RUNBOOK-batch-r102.md`.

Rollback: none — the run changed nothing (server unmodified by the instrument).
