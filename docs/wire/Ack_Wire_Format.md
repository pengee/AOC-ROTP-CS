# ACK Wire Format — ServerMove GoodMove + SULV (M4)

> **Status:** RESOLVED (2026-08-16) · **Evidence:** C++ RE `AOC-ROTP/src/net/game_server.h`
> `send_client_ack_good_move` ~7251-7306 and `send_client_ack_update_level_visibility`
> ~7349-7538; SULV dispatch byte confirmed by binary RE (dispatch table base
> `0x14AA557D0`, entry `[7]` → string `ClientAckUpdateLevelVisibility`).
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

## ClientAckUpdateLevelVisibility / SULV (ch=3, reliable)

| Layer | Bits | Value |
|-------|------|-------|
| bControl / bIsRepPaused | 1 each | `0 / 0` |
| bReliable | 1 | `1` (required — unreliable drops the ACK silently) |
| ChIndex | SIP | `3` (serialized as `0x06`) |
| bExports / bGuids / bPartial | 1 each | `0 / 0 / 0` |
| ChSequence | 10 | `lastOutgoingReliableChSeq[3] + 1` (masked `0x3FF`, never 0) |
| ChName.bIsHardcoded | 1 | `1` |
| ChName.EName | SIP | `102` (NAME_Actor) |
| BunchDataBits | 13 | `114 + 8 * packageName.Length` |
| dispatch | 8 | `0x0E` = `(wire_idx 7 << 1) | 0` |
| Param1 soft FName | 1+32+N*8+8+32 | `bHardcoded=0`, len(`packageName.Length+1`, 32-bit), ASCII, NUL(8), number(32)=0 |
| Param2 transactionId | 32 | `0` (placeholder) |
| Param3 canMakeVisible | 1 | `1` (TRUE — **1 bit**, not 8) |
| sentinel + termination | variable | `Finish()` → single `1` + `1` + zero-pad |

BunchDataBits derivation: dispatch(8) + softFName(1+32+N·8+8+32=73+8N) + txnId(32) +
canMakeVisible(1) = **114 + 8N**. The sentinel is **outside** BunchDataBits (one bit, after
the payload), supplied by `Finish()`.

### SULV builder fix (2026-08-16)

The C# builder previously had two wire bugs vs the C++ RE:
- `BunchDataBits = 115 + 8*len` (off-by-one; now `114 + 8*len`).
- A **manual in-bunch sentinel** (`WriteBit(1)`) *plus* `Finish()`'s sentinel → double
  sentinel (now removed; `Finish()` supplies the single sentinel, matching `ClientAckGoodMoveBuilder`).

The first-principles BitDiff oracle (`AckBitDiffTests.Sulv_AckBitDiff_Passed`) fails against
the buggy builder and passes after the fix — it is the regression guard.

## Oracle

- Emit-side: `ClientAckGoodMoveBuilder.Build` / `ClientAckUpdateLevelVisibilityBuilder.Build`.
- Capture-side (first-principles, **no runtime capture**): `AckReferenceAssembler` in
  `src/Aoc.GameServer.Tests/` — an independent re-derivation of the C++ RE field widths.
- Gate: `BitDiff.Compare(reference, emit, …, startBit:0, v3StartBit:4140)` →
  `Passed == true`, `FirstDiffBit == -1`, `TotalDiffBits == 0`, equal byte length, over the
  **full** packet. (No S→C ACK capture exists in the repo, so the reference is derived from
  the C++ RE rather than a live capture — see "funcId unvalidated" caveat above.)
