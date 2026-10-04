# ACK Wire Format — ServerMove GoodMove + SULV (M4)

> **Status:** RUN 6 FAILED at dispatch (2026-10-02) · **Evidence:** C++ RE `AOC-ROTP/src/net/game_server.h`
> `send_client_ack_good_move` ~7251-7306 and `send_client_ack_update_level_visibility`
> ~7349-7538. PROVENANCE CORRECTION (2026-10-02): the old "SULV dispatch byte confirmed by
> binary RE (dispatch table base `0x14AA557D0`, entry `[7]`)" claim is RETIRED - that table is
> the static RPC-name table (the DEAD Mode-A path), and the C++-RE's wire_idx 7 itself derives
> from PM23 "CALV alphabetical pos 2 + 5 reserved offset" with an explicit `kHandleFuzzList`
> (game_server.h ~2540-2565) - a GUESS, never binary-confirmed. The LIVE handle read is
> Mode-B's field-table idx (v20: 45 = ClientRetryClientRestart).
> **Owner:** this doc is the canonical wire reference for the M4 ACK subsystem.
> See `STATUS.md` for current-state (env-var gates, live re-test status).

## Scope

Two S→C ACK bunches the emulator emits in response to client traffic:

- **ClientAckGoodMove** — replies to a client `ServerMove` (unreliable bunch, ch=19).
- **ClientAckUpdateLevelVisibility (SULV)** — replies to a client
  `ServerUpdateLevelVisibility` (reliable bunch, ch=3).

Both are gated behind env vars (`AOC_SEND_ACK_GOODMOVE`, `AOC_SEND_SULV_ACK`). Detection
lives in `BunchScanner` (`ServerMoveTimestamps`, `SULVacks`); emission in
`ClientAckGoodMoveBuilder` / `ClientAckUpdateLevelVisibilityBuilder`; wiring in
`GameServer.HandleGameData` + `DrainSulvAcks` + `NativeConnectSequencer.MarkWorldBootstrapComplete`.

> **Inbound (C→S) counterpart:** this doc covers the *server→client* ACK replies. The reverse
> direction — the client's own `ServerUpdateLevelVisibility` (SULV) and `ServerMove` *requests*
> that trigger them — is documented in `wire/CS_Gameplay_Wire_Format.md` (SULV decode +
> first-principles BitDiff over 11 captures, 2026-08-17; ServerMove emitter deferred). The
> `BunchScanner` detection heuristics cited here are the shared ground truth for both directions.

## Common prefix (both bunches)

`GamePacketBuilder.WriteServerPrefix(session, false)` + `WritePacketInfo(true, 1023, false)`
→ outer(38) + pktNotify(32) + history(32) + custom(48) + pktInfo(12) = **162 bits** before the
bunch header. Jitter = **1023** (max). Sentinel = single AoC `1` bit written by `Finish()`
OUTSIDE `BunchDataBits`, followed by the UE5 termination bit and zero-pad.

## ClientAckGoodMove (ch=19, unreliable)

| Layer | Bits | Value |
|-------|------|-------|
| bControl / bIsRepPaused / bReliable | 1 each | `0 / 0 / 0` |
| ChIndex | SIP | `19` (serialized as `0x26`) |
| bExports / bGuids / bPartial | 1 each | `0 / 0 / 0` |
| BunchDataBits | 13 | `68` |
| funcId | 32 | `0x0aa846e9` |
| ts_lo | 32 | low 32 bits of the echoed ServerMove timestamp |
| ts_hi | 4 | high 4 bits of the echoed ServerMove timestamp |
| sentinel + termination | variable | `Finish()` → `1` + `1` + zero-pad |

Payload = funcId(32) + ts_lo(32) + ts_hi(4) = **68 bits** = BunchDataBits. No ChSequence
(unreliable). The 36-bit timestamp is echoed verbatim from the client's `ServerMove`
(`ts = ts_lo | (ts_hi << 32)`).

### ⚠️ funcId `0x0aa846e9` is UNVALIDATED

The C++ RE source itself disclaims this 32-bit constant: *"previous 32-bit placeholder
funcId 0x0aa846e9 was speculative for ClientAckGoodMove — IDA binary search for those bytes
FAILED, so the value was likely never validated. AOC's true dispatch is the single byte form
documented above."* The C# builder copies the C++ literal, so C++ and C# **agree** — but
neither is confirmed against the real server. The first-principles BitDiff oracle
(`AckBitDiffTests`) proves C# == C++ RE; the **live-client no-fail re-test** (deferred, see
`STATUS.md`) is the only true confirmation of this value.

## ClientAckUpdateLevelVisibility / SULV (ch=3, reliable) - S2 FINAL FORM (2026-10-01)

> **RUN 6 + v21 TRACE RESOLVED the pre-dispatch failure (2026-10-02): the envelope SIP is
> UNTAGGED.** Run 6: the ack bunch framed client-side "Size 5.8+43.9" = 351 bits = the
> builder's BDB exactly, yet failed SILENTLY (no "Error reading RepIndex"). The v21 trace
> (the v20 RFH sites) showed the ack NEVER reached the Mode-B field read (zero RFH hits with
> our npb) while the possession (identical shape) sailed through (handle=45, npb=129).
> Root cause = the "(payloadBits<<1)|1 TAGGED count" model was a MISDECODE of the possession:
> the possession byte-decodes as [0][1][SIP(155)][handle 45][SIP(129)][129-bit value] where
> 155 = 10 + 16 + 129 EXACTLY - the envelope SIP is the UNTAGGED NumPayloadBits (the exact
> bit count after the SIP). The tagged form wrote SIP(667) for a 351-bit bunch (same bit
> COUNT, double the VALUE - why every BitDiff stayed green); the client read NumPayloadBits
> = 667, the payload-bounds check overflowed before the field read, and the bunch failed
> silently. FIXED (builder + AckReferenceAssembler + tests): envelope = SIP(numPayloadBits),
> numPayloadBits = handleBits + varintBits(paramBits) + paramBits. BDB unchanged at 351.
> RUN 7 (2026-10-02): the untagged envelope fix VERIFIED - the ack (ch3 seq 262, "5.8+43.9")
> parsed cleanly through the envelope and the client logged "ReceivedBunch: Invalid
> replicated field 7" -> ObjectReplicatorReceivedBunchFail -> ConnectionLost. The envelope +
> param form is PROVEN; the sole remaining unknown = the dispatch target. Idx 7 exists in the
> PC's field table but its slot holds a null/non-replicated field (the handle space has
> holes - the dispatcher (sub_3F2F820, decompiled 2026-10-02) routes cmd->field&1 == 1 to
> ReceivedRPC (sub_3F33E80), else through a CPF-flag check to the property reader
> (sub_44E4620), else logs "Invalid replicated field [cmd+8]" at 0x3F3039B. The v22 rig
> (x64_bp_setup_v22_field_table.dd64) captures (handle, cmd) pairs from BOTH the successful
> reads and the invalid site; cmd(45) (the possession) + cmd(7) (the invalid hit) solve the
> 24B-stride cmd-array base, and one memory dump of that array decodes the full
> handle->field->FName map offline (names via fname_dictionary.json) -> the TRUE ack handle.
>
> **CAPTURE ABSENCE (2026-10-02 sweep):** the S->C capture stream contains NO small
> path-carrying bunch anywhere - the real server never sends a ClientAckUpdateLevelVisibility
> whose PackageName echoes the requested "_Generated_/" path (39 datagram-level signature
> hits, all inside large export/content bunches: pkt#222 ch71 Gravehide NPC chain, pkt#680
> ch114 LandscapeStreamingProxy terrain cell, pkt#346 ch140). The real server's answer to the
> client's SULV requests = streaming the sub-level content itself. If the v21 trace shows
> field 7 is not the ack, pivot S2 to per-sub-level content streaming (the ch71/ch114 shapes).

> **SUPERSEDED (2026-10-01, three times):** the 8-bit dispatch byte; the bare 10/11-bit
> handle; and the constant-envelope (possession-mirror) form ALL failed live (runs 3/4/5).
> The v20 trace (the masked field-name read WORKS: handle 45 resolves to
> ClientRetryClientRestart!) + the possession-bits decomposition gave the final form: the
> bunch content = a content-block stream whose envelope is LENGTH-DEPENDENT. The
> possession's "17-bit structural envelope" = [0][1][SIP((payloadBits<<1)|1)] with the
> length frozen at ITS 155-bit payload - for a different payload the SIP differs, which is
> why every constant-envelope attempt desynced (the client read NumPayloadBits=311 ->
> payload=155 bits -> read 155 of our 333 -> desynced into the next block).

| Layer | Bits | Value |
|-------|------|-------|
| bControl / bIsRepPaused | 1 each | `0 / 0` |
| bReliable | 1 | `1` |
| ChIndex | SIP | `3` |
| bExports / bGuids / bPartial | 1 each | `0 / 0 / 0` |
| ChSequence | 10 | the session tracker's next ch3 chSeq |
| ChName.bIsHardcoded + EName | 1 + SIP | `1`, `102` (NAME_Actor) |
| BunchDataBits | 13 | see formula below |
| hasRepLayout / bIsActor | 1 each | `0 / 1` (the 2-bit content-block header) |
| NumPayloadBits | varint | `SIP((payloadBits << 1) | 1)` - the TAGGED COUNT form (verified vs the possession: its 311 = (155<<1)|1) |
| handle idx | 10 | `SerializeInt(19, 1032)` = the field-table idx, CAPTURE-GROUNDED (v24 field-table dump: the Client-RPC block is alphabetical, ack = 19; SI(19,1032) = 10 bits since 19 >= 8) |
| the value length | varint | `SIP(paramBits)` (sub_14F5750 form) |
| Param1 PackageName (FName) | 1+32+8L+32 | `bHardcoded=0`, len32 (`L` = chars+1), ASCII, NUL(8), number32=0 |
| Param2 TransactionId | 32 | `FNetLevelVisibilityTransactionId.Data` u32 (echo 0) |
| Param3 bClientAckCanMakeVisible | 1 | `1` |

paramBits = `98+8L`; numPayloadBits = `10 (handle idx 19 = SI(19,1032): 19 >= 8 -> 10 bits)
+ varintBits(paramBits) + paramBits`; BunchDataBits = `2 + varintBits(numPayloadBits) + numPayloadBits`
(= 350 bits for the 25-char package name). The handle-read bound = the PC's range-list head [1025..1031) -> 1032
(TRACE-GROUNDED, v18/v19).

> **SOLVED (2026-10-02, v24 field-table dump): the ack's TRUE HANDLE = 19.** The dump
> (v24_cmds_v2.bin + v24_funcs_v2.bin around the possession's cmd, taken via the v24 rig
> with AOC_SEND_SULV_ACK OFF so the possession is the only fprop hit) decoded as 24B cmds
> with each entry self-labeling its handle at +8 and the tagged field at +0x18. The anchor
> verified (handle 45 = ClientRetryClientRestart), and the resolved window is a perfect
> alphabetical run of 40 consecutive Client RPCs (ClientGotoState=31 .. ClientWasKicked=70).
> Counting back from 31 through the SDK's alphabetical Client-RPC list (no gaps):
> 18 = ClientAckTimeDilation, **19 = ClientAckUpdateLevelVisibility**, 20 =
> ClientAddTextureStreamingLoc ... 30 = ClientGameEnded. The table lists replicated
> Client RPCs alphabetically; non-replicated functions occupy no slots. Shipped:
> WireHandle = 19 (SI(19,1032) = 10 bits); BDB = 350 bits for the 25-char package.
> Full map: Debugging/output/s2_field_table.txt; decoder: s2_decode_field_table.py.

## Oracle

- Emit-side: `ClientAckGoodMoveBuilder.Build` / `ClientAckUpdateLevelVisibilityBuilder.Build`.
- Capture-side (first-principles, **no runtime capture**): `AckReferenceAssembler` in
  `src/Aoc.GameServer.Tests/` — an independent re-derivation of the C++ RE field widths.
- Gate: `BitDiff.Compare(reference, emit, …, startBit:0, v3StartBit:4140)` →
  `Passed == true`, `FirstDiffBit == -1`, `TotalDiffBits == 0`, equal byte length, over the
  **full** packet. (No S→C ACK capture exists in the repo, so the reference is derived from
  the C++ RE rather than a live capture — see "funcId unvalidated" caveat above.)
