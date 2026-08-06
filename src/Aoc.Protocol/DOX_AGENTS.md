# DOX — Aoc.Protocol

## Purpose

Fundamental UE5 wire protocol layer. LSB-first bit reader/writer, StatelessConnect handshake parsing/building, Intrepid handshake extension data, and full game packet parsing. Zero dependencies (no gRPC, no ASP.NET).

## Ownership

- `Wire/Ue5BitReader.cs` — LSB-first `ref struct` bit reader (FBitReader semantics)
- `Wire/Ue5BitWriter.cs` — LSB-first bit writer (grows on demand)
- `Wire/Ue5Primitives.cs` — Termination bit stripping, GUID-to-hex, hex dump helpers
- `Wire/PacketParser.cs` — Full UE5 game packet parser: outer header, custom field, bunches
- `Wire/ParsedBunch.cs` — Single bunch model (control, open, close, reliable, channel, content)
- `Wire/BunchType.cs` — Bunch-kind classifier (Control/ActorOpen/ActorClose/GUIDExport/PartialCont/ActorReliable/ActorUpdate)
- `Wire/ParsedPacket.cs` — Outer packet model (seq, ack, history, PacketInfo, bunch list)
- `Crypto/HandshakeCrypto.cs` — HMAC-SHA1 cookie generation/verification
- `Handshake/HandshakeBuilder.cs` — Builds Challenge/Ack handshake packet bytes
- `Handshake/HandshakePacket.cs` — Parse/classify UE5 StatelessConnect handshake (5 protocol versions)
- `Handshake/IntrepidHandshakeData.cs` — 94-byte Intrepid custom extension block (CharID, token, coords)
- `Replication/ActorRootReader.cs` — Actor-root SIP command-tree decoder (sub_1444E55B0) + property-change reader (sub_143F2DC60)
- `Replication/ContentBlockReader.cs` — V3 content-block walker with sub-GUID / export tracking
- `Replication/NetGuidExportTracker.cs` — per-channel NetGUID export index

## Local Contracts

- **`ref struct` for bit readers.** Functions that advance a `Ue5BitReader` MUST take `ref Ue5BitReader r` — otherwise positional changes are lost on return (known bug source).
- **LSB-first bit order.** Matches UE5 `FBitReader`/`FBitWriter`. MSB-first breaks wire compatibility.
- **No external dependencies.** `Aoc.Protocol.csproj` has zero package references. Bit-level code must remain self-contained.
- **Termination bit stripping** (`Ue5Primitives.RemoveTerminatorBits`) — the UE5 bunch terminator is a run of bits ending with a 1 bit; the reader removes it after each bunch. The `AddTermination` counterpart writes it.
- **Handshake parsing handles 5 protocol versions** (Initial, Challenge, Response, Ack, Close). Unknown versions are classified as Unknown — do not reject.

## Work Guidance

- Every wire codec should have a round-trip test (build with the writer, parse with the reader, assert).
- `PacketParserRoundTripTests.cs` is the model — replicate its pattern for new codecs.

## Verification

```
dotnet test src/Aoc.Protocol.Tests
```

## Child DOX Index

None. Four subdirectories (Wire/, Crypto/, Handshake/, Replication/) are straightforward given the contracts above.
