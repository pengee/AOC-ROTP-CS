# Replay<->client PacketId alignment — verified (provenance T2)

**Provenance:** T2 — x64dbg client trace (`ClientLogs/x64dbg_TraceExecLogger.txt`,
2026-08-03/04 run) cross-checked against the T0 fixture
(`AOC-ROTP/fixtures/replay_data.bin`, 29,010 packets, initSeq=14265, initAck=1171) and
the emulator's send logic (T1/C#: `ReplayLoop.cs`, `GamePacketBuilder.cs`,
`StatelessConnect.cs`, `ClientSession.InitSequences`).
Date: 2026-08-07 · Analyzed by ZCode.

## The closed-form rule

```
clientPacketId = InitialSeq(14265) + 4 + nonKeepaliveIndex(pkt)
```

- The **+4** is the NMT handshake consuming OutSeq 14265-14268 BEFORE the ReplayLoop:
  - 14265 = NMT Challenge bunch (ch0/954)
  - 14266 = NMT Welcome bunch (ch0/955)
  - 14267, 14268 = 2 empty keepalives (no "Received" log lines)
- The replay therefore starts at **OutSeq 14269**.
- `nonKeepaliveIndex(pkt)` = the number of fixture packets with `bunch_bits > 0`
  strictly before this packet. Keepalives (`bunch_bits == 0`) do NOT advance OutSeq
  (ReplayLoop advances only on successful build; NMT packets DO advance via
  `BuildGamePacket`/`BuildKeepAlive`).
- Client PacketId = the emulator's OutSeq at send time, i.e. the value the client's
  "Received: ... PacketId: %d" line prints.

## Verified anchors (all exact)

| Fixture pkt | Wire content (C++ decode) | Client PacketId | Client log |
|---|---|---|---|
| #0 | ch0/954 ActorReliable 112b name '#255' | **14269** | Channel[0] Seq 954 |
| #2 | ch0/955 ActorReliable 984b (Verra map + AoCGameModeBaseBP) | **14270** | Channel[0] Seq 955 |
| #4-21 | 18 "1-bit FAIL" packets | 14271-14288 | **zero log lines** (client consumes PacketIds, drops content) |
| #22 | ch3 ActorOpen 3545b seq954 '#102' + PartialCont 955 + GUIDExport 956 + PartialCont 957 | **14289** | Channel[3] Seq 954/955/956/957 (4 bunches) |
| #23 | (C++ says BAD 3942; client reads 2 bunches) | **14290** | Channel[3] Seq 958/959 |
| #81 | ch15753 GUIDExport + ch7220 Control | **14348** | Channel[19] Seq 957 |

## Drift vs fixture oseq (supersedes the old "+2" claim)

The fixture `original_seq` is NOT a valid alignment key — 3,494 fixture packets span
only 2,141 distinct oseq values (oseqs repeat and gap, because the ORIGINAL session's
seq space differs from the emulator's compressed OutSeq). Measured drift
(client PacketId - fixture oseq) is **+4 at pkt#0, +3 at pkt#2, +2 thereafter** — the
"+2" recorded in `docs/wire/Correlated_NetGUID_Export_Schema.md` §2.2 is only
the asymptotic value for packets after the early keepalives.

## Three interpretation caveats

1. **Missing client log line != missing packet.** The client consumes PacketIds for
   packets whose content it drops (pkt#4-21 -> 14271-14288 logged nothing). Do not
   treat an absent "Received" line as evidence the fixture packet was not sent.
2. **The client's `Received: Channel[%d]` prints the LOCAL remapped channel index, not
   the wire channel.** Confirmed: wire ch85->local ch4, wire ch15753->local ch19.
   The client maintains a name-keyed wire->local hash table (IDA `a1+6656`, string
   "Adding channel mapping %d to %d" @0xA9D16C8, log gate `byte_D838458 >= 6`).
3. **Replay feed overruns the client during level load.** Both runs show a ~1.7-1.8s
   game-thread stall immediately after fixture pkt#2 (the `/Game/Levels/Verra_World_Master`
   map-load): AOC.log frame 937->938 (31.658->33.488s), x64dbg frame 457->458
   (29.207->30.880s). During the stall the emulator keeps sending (ACK-window pacing,
   MaxWindow=200 > 64KB UDP receive buffer) and drops ~40% of packets in the logged
   range (2,092 distinct PacketIds for ~3,490 sent). Client-log-derived statistics are
   therefore lossy.

## Cross-reference

- T2.5 IDA bunch-read loop ground truth: `Debugging/output/client_bunch_read_loop_T2.5.md`
- Fixture/decoder provenance: `AOC-ROTP/tools/replay_decoder.py` (T1 oracle generator)
- Prior drift claim being superseded: `docs/wire/Correlated_NetGUID_Export_Schema.md` §2.2
