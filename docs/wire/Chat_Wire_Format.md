# Chat Wire Format (Phase 4 — localize chat read-side)

> **Status: RESOLVED (M3, 2026-08-15) — byte-faithful writer implemented.** Ground truth is
> 9 real chat messages captured from a live session in `replay_data.bin` (packets 3649, 4052,
> 15298, 17216, 17923, 18361, 18967, 23888, 24399). The payload fixtures live in
> `src/Aoc.Protocol.Tests/Resources/chat_p{idx}.bin`, are validated by `ChatWireFormatReader`,
> and are now **re-emitted byte-for-byte** by `ChatWireFormatWriter`
> (`src/Aoc.Protocol/Replication/`). The M3 oracle `BitDiff.Compare(capture, emit).Passed ==
> true` passes for all 9 fixtures (full envelope region, `FirstDiffBit == -1`,
> `TotalDiffBits == 0`).
>
> The header fields (`field0`/`field1`/`field2`), the inter-field **gap**, and the 26-bit
> tail remain **semantically unmapped** — the writer reproduces them verbatim from the
> decoded envelope (round-trip of the capture's unmapped framing). Emitting a *novel*
> (non-captured) chat message and the live-client render gate are therefore deferred (see
> `## Superseded`).

## 1. Where chat bunches live

- Chat is delivered on **channel 3** (PlayerController), `EName[102]`, reliable, not
  partial, not control, not paused. In the packet outer header this surfaces as
  `Channel = 3`.
- Every captured chat bunch has an identical **`dataStart = packet bit 208`**, i.e.
  byte-aligned at byte 26. The analysis tooling relies on this alignment but the format
  itself does not require it.
- `PacketParser.ParsePacket` / `ParseBunchHeader` (in `Aoc.Protocol.Wire`) isolate the
  bunch and report `BunchDataBits` + `DataStartBit`. The chat payload is the `BunchDataBits`
  bits beginning at `DataStartBit`.

## 2. Not an actor-root command stream

`ActorRootReader.Decode` (the `ReceiveProperties_r` command tree) **fails** on chat
payloads: the leading SIP fields decode to `cmd ≈ 10092`, `valueBits ≈ 777` and the walk
overflows. Chat is therefore a **fixed envelope**, not a rep-command tree. Do not run
`ActorRootReader` on chat bunches.

## 3. Envelope layout (LSB-first, bit offsets relative to bunch data start)

```
rel   0    [0] bIsChannelActor = 0
rel   1    [1] bHasRep         = 1              -> actor-root (no RepLayout)
rel   2    SIP(size)                          ; == content bits after the 2-bit header
rel  18    SIP(field0)                        ; 2 bytes; low byte ALWAYS 0x6D
                                              ; captured values:
                                              ;   0x076D=1901, 0x176D=5997,
                                              ;   0x276D=10093, 0x376D=14189
rel   ?    SIP(field1)                         ; 2 bytes when >= 0x100 (measured
                                              ;   0x0305, 0x0308, 0x0309, 0x0314, 0x0315)
                                              ;   1 byte otherwise (measured 0x09)
rel   ?    SIP(field2)                         ; 0x00 (7/9) or 6 (2/9)
rel   ?    [gap]                               ; 3 bits when field1 is the 2-byte form,
                                              ;   11 bits when field1 is the 1-byte 0x09 form
                                              ;   (measured across the 9 fixtures); unmapped
rel 61    FString(message)                     ; FIXED at rel 61 in all 9 captures
rel  ?    FString(sender)                      ; immediately after message
tail      26 bits, constant value 0x32          ; LSB-first, identical in all 9 captures
```

### The `size` field

`SIP(size)` at rel 2 spans the *rest of the bunch content*: the true content length is
`2 + size` bits. The fixture slices are extended to a byte boundary (up to 7 trailing
pad bits), so a validator must re-bind its read window to `2 + size` rather than the
padded byte count.

### FString encoding

Standard UE5 string: int32 signed length. Positive = ASCII (length includes the trailing
NUL); negative = UTF-16. Then the characters. Both `message` and `sender` decode UTF-8 /
ASCII in all 9 captures.

## 4. Measured facts (from the 9 fixtures)

| Packet | size | Message | Sender |
|--------|------|---------|--------|
| 3649 | 397 | hairless KITTY lol | GladIateher |
| 4052 | 261 | facts | Sumchad |
| 15298 | 341 | how goes today? | Cartaen |
| 17216 | 277 | it goes | Sumchad |
| 17923 | 349 | that good eh heh | Cartaen |
| 18361 | 365 | as good as it gets | Sumchad |
| 18967 | 381 | just ask GladIateher | Sumchad |
| 23888 | 781 | any JM carpenters, do you have the recipe for Glassveil Sunshard Shortbow | MrDe |
| 24399 | 725 | get to play my favorite game and eat some well you know lol | GladIateher |

Every message decodes at **rel 61** and every tail is **26 bits == 0x32**.

## 5. Structural invariants (asserted by `ChatWireFormatReader.IsValidChatEnvelope`)

1. Block header bits `[0][1]`.
2. `size == contentBits - 2`.
3. `message` at `rel 61` (`MessageBitOffset`).
4. Trailing 26 bits == `0x32` (`TailMatchesConstant`).
5. `field0 & 0xFF == 0x6D`.

## 6. Writer (`ChatWireFormatWriter`)

`src/Aoc.Protocol/Replication/ChatWireFormatWriter.cs` is the exact inverse of
`ChatWireFormatReader`. Given a decoded `ChatEnvelope` it re-emits the bunch payload
(byte buffer starting at the `[0][1]` header) that `decode(emit)` reproduces bit-for-bit.

Emission order (all LSB-first, via the verified `Ue5BitWriter` primitives):

```
[0][1]                                   ; bIsChannelActor=0, bHasRep=1
SIP(Size)  SIP(Field0) SIP(Field1) SIP(Field2)
Bits(GapBits, GapBitLength)              ; 3 or 11 bits, copied verbatim (unmapped)
FString(message)  FString(sender)       ; UE5 form: int32 length INCLUDES the NUL, then bytes + NUL
Bits(tail, 26)                          ; constant 0x32, LSB-first
```

Notes that make the writer byte-faithful:

- **SIPs / FString / tail** are the exact inverses of the reader's `ReadSip` / `ReadFString`
  / tail read, so the envelope region `[0, 2 + Size)` is reproduced identically.
- **The gap** between `field2` and the fixed message start (rel 61) is *not* a modeled field
  in the reader — its width varies (3 bits for the 2-byte `field1` form, 11 bits for the
  1-byte `0x09` form, confirmed across all 9 fixtures). The reader now surfaces it as
  `GapBits` / `GapBitLength`; the writer emits those bits verbatim. This is why a naïve
  "write the three SIPs" approach would misplace the message by 3–11 bits.
- **FString NUL convention:** the fixtures (and `ReadFString`) store the count *including* the
  trailing NUL (`"facts"` → length `6`, bytes `"facts\0"`). `Ue5BitWriter.WriteFString`
  omits the NUL, so the writer writes the NUL-inclusive form locally rather than call it.
- **Output length** is `ceil((2 + Size) / 8)` bytes, zero-padded to the byte boundary.

### M3 oracle

`src/Aoc.Protocol.Tests/ChatWireFormatWriterTests.cs` loops the 9 fixtures: decode →
`WriteChatEnvelope` → `BitDiff.Compare(captureRegion, emit)` with `v3StartBit = 4140`
(the default). Because every chat payload is far shorter than 4140 bits, the V3 block/handle
walk is a no-op, so the gate reduces to *byte-length match + full bitwise XOR* of the chat
envelope region — which must be `FirstDiffBit == -1`, `TotalDiffBits == 0`, `Passed == true`.

**Envelope-region scoping:** every `chat_p*.bin` fixture carries exactly **2 trailing bytes
(16 bits) of packet residue** beyond `contentEnd = 2 + Size` (the next bunch in the packet,
not chat payload), and all `contentEnd ≡ 7 (mod 8)` so the residue's boundary bit is the MSB
of the envelope's last byte. The oracle therefore compares only the envelope region
`[0, contentEnd)`: the capture side is truncated to the byte ceiling of contentEnd/8 and its trailing
residue bit(s) are cleared; the emit is the envelope as written. This is the honest "full chat
payload" comparison for M3.

### What is still deferred

Emitting a *novel* chat message (deriving `field0`/`field1`/`field2` + gap + tail for an
arbitrary message) and the live-client render gate both require mapping those unmapped fields
(e.g. against the GameSystemsPlugin SDK header `FClientSendChatData` or an IDA trace of the
chat send path). See `## Superseded`.

## 7. Superseded

The prior "emission deferred" conclusion (the doc previously stated no emitter would be built
because `field0`/`field1` were unmapped) is **superseded as of 2026-08-15 (M3)**.

- **Reason:** M3 does not require mapping the header fields. The writer is the exact inverse of
  the reader and reproduces the envelope from the decoded (round-tripped) capture values, so
  `BitDiff` passes against all 9 fixtures. The earlier "cannot reproduce renderable chat
  byte-for-byte" claim remains *true only* for novel-message emission and the live-render gate,
  which stay deferred — not for the byte-fidelity oracle.
- The unmapped-field facts below are preserved for the future mapping work:
  - **`field0`** varies `0x07` / `0x17` / `0x27` / `0x37` in the top byte across the 9 samples;
    constant low byte `0x6D` suggests a packed type/index field.
  - **`field1`** is a SIP whose width depends on magnitude (2 bytes for `0x03xx`, 1 byte for
    `0x09`); meaning unknown.
  - **`field2`** = 0 (7/9) or 6 (2/9); unknown.
  - The 26-bit `0x32` tail constant — unknown meaning (likely a channel payload terminator).



## 8. Tooling

- `tools/WireFormatAnalyzer/` — loads `replay_data.bin` (fixture:
  `src/Aoc.GameServer.Tests/Resources/replay_data.bin`), locates channel-3 bunches, dumps
  the envelope, scans FStrings at every bit offset, runs `ActorRootReader.Decode` to prove
  (by failure) chat is not a command tree.
- `Debugging/extract_chat_fixtures.py` — generates the 9 `chat_p{idx}.bin` fixtures from
  `dataStart=208`.
- `ChatWireFormatReader` (`src/Aoc.Protocol/Replication/`) — the .NET validator.
- `ChatWireFormatReaderTests` (`src/Aoc.Protocol.Tests/`) — 18 assertions (9 message/sender +
  9 structural).

## 9. References

- Packet framing / bunch parsing: `Game_Packet_Wire_Format.md` (§ outer header, bunch
  layout).
- V3 actor-root block topology: `V3_Spawn_Wire_Format.md` (blocks 0–10; `[0][1]` =
  actor-root).
- SIP / FString encoding: `src/Aoc.Protocol/Wire/Ue5BitReader.cs`.