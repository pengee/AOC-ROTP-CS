# Chat Wire Format (Phase 4 — localize chat read-side)

> **Status: VERIFIED — packet fixtures.** Ground truth is 9 real chat messages captured
> from a live session in `replay_data.bin` (packets 3649, 4052, 15298, 17216, 17923,
> 18361, 18967, 23888, 24399). The payload fixtures live in
> `src/Aoc.Protocol.Tests/Resources/chat_p{idx}.bin` and are validated by
> `ChatWireFormatReader` (see the .NET XML doc in that file for the same grammar).
>
> This is a **read-side / validator spec**. Per the approved decision ("Document, don't
> emit"), no generator or emitter is produced here — emitting a client-renderable message
> requires byte-faithful preservation of `field0`/`field1`, which are not yet mapped, so
> emission is deferred (see the "Not yet mapped" section).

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

## 5. Not yet mapped (why no emitter)

- **`field0`** top byte / combined meaning: varies `0x07` / `0x17` / `0x27` / `0x37` across
  the 9 samples. Constant low byte `0x6D` suggests a packed type/index field, but there
  is no second capture to correlate against (9 independent, non-overlapping messages).
- **`field1`** differs in bit count (mostly 2-byte, one 1-byte) — consistent with a SIP
  whose width depends on magnitude, but its meaning is unknown.
- `field2` = 0 or 6 unknown.
- The 26-bit `0x32` tail constant — unknown meaning (likely a channel payload terminator).

Until those three leading fields are mapped against a second capture (or the client render
path is traced), the emitter cannot reproduce renderable chat byte-for-byte. That is the
deferred part of Phase 5 emission parity.

## 6. Tooling

- `tools/WireFormatAnalyzer/` — loads `replay_data.bin` (fixture:
  `src/Aoc.GameServer.Tests/Resources/replay_data.bin`), locates channel-3 bunches, dumps
  the envelope, scans FStrings at every bit offset, runs `ActorRootReader.Decode` to prove
  (by failure) chat is not a command tree.
- `Debugging/extract_chat_fixtures.py` — generates the 9 `chat_p{idx}.bin` fixtures from
  `dataStart=208`.
- `ChatWireFormatReader` (`src/Aoc.Protocol/Replication/`) — the .NET validator.
- `ChatWireFormatReaderTests` (`src/Aoc.Protocol.Tests/`) — 18 assertions (9 message/sender +
  9 structural).

## 7. References

- Packet framing / bunch parsing: `Game_Packet_Wire_Format.md` (§ outer header, bunch
  layout).
- V3 actor-root block topology: `V3_Spawn_Wire_Format.md` (blocks 0–10; `[0][1]` =
  actor-root).
- SIP / FString encoding: `src/Aoc.Protocol/Wire/Ue5BitReader.cs`.