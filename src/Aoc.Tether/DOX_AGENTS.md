# DOX — Aoc.Tether

## Purpose

UDP tether ARQ (Automatic Repeat reQuest) transport. Implements the canonical ARQ protocol from the C++ `tether_service.h` — reliable delivery over UDP with sequence numbers, acknowledgment windows, and a retransmit ring buffer. Runs on UDP port 19021.

## Ownership

- `UdpTetherServer.cs` — UDP socket: blocking recv loop, feeds `TetherProtocol`
- `TetherProtocol.cs` — Pure ARQ state machine: Connect, Data(seq/ack/retransmit), AskWindow, TellWindow, Close
- `TetherSession.cs` — Single-client ARQ session state (seq, window, retransmit ring buffer)
- `ITetherSender.cs` — Interface for outbound datagram sink (enables mock testing without real UDP)
- `Wire/TetherHeader.cs` — 40-byte big-endian ARQ header (magic, session, window, seq, ts)
- `Wire/TetherMessage.cs` — Application-level message (hand-rolled protobuf: tags, data_string, data_bytes)
- `Wire/TetherMsgId.cs` — ARQ message ID enum (Data, Ack, AskWindow, TellWindow, Connect)
- `Wire/Varint.cs` — Protobuf base-128 varint codec (Encode/Decode)

## Local Contracts

- **ARQ protocol is pure.** `TetherProtocol` has no I/O — it operates on `ITetherSender`. Testing uses `FakeSender`. Keep it this way.
- **40-byte big-endian header.** `TetherHeader` reads/writes network byte order. Little-endian breaks wire compatibility.
- **Hand-rolled protobuf** for `TetherMessage` (tags dict, data_string, data_bytes). Varint + wire-type-2 only. Tolerant decoder skips fixed64/fixed32/unknown.
- **Retransmit ring buffer.** `TetherSession` maintains a ring of unacknowledged packets. Do not replace with a simple list — the ring structure matches the C++ ARQ window behavior.
- **The legacy `udp_tether_server.h`** (single-packet open_session, no retransmit) is deliberately not ported. It makes the real client hang.

## Work Guidance

- This is the CANONICAL UDP tether implementation from the C++ `tether_service.h`. The legacy single-packet version does not work with the real client — do not "simplify" to it.
- Wire-level test coverage is in `TetherProtocolTests` (572 lines) — Connect/Data/Ack/AskWindow/TellWindow/Close round-trips.

## Verification

```
dotnet test src/Aoc.Tether.Tests
```

## Child DOX Index

None. One `Wire/` subdirectory is straightforward given the contracts above.
