# Receiving / Acknowledging Client Messages — Implementation Plan

## Current State Assessment

| Component | C++ Status | C# Status | Gap |
|-----------|-----------|-----------|-----|
| NMT state machine (Hello→Join) | ✅ | ✅ | None |
| Sequence tracking (`InAckSeq`, `ClientAckOfServerSeq`) | ✅ | ✅ | None |
| Per-channel `LastOutgoingReliableChSeq` | ✅ | ✅ (exists but unused) | Wiring |
| `MapLoaded` detection | ✅ | ✅ | None |
| `CaptureMachineUniqueId` | ✅ | ✅ | None |
| **ClientAckGoodMove** | ⚠️ disabled | ❌ not implemented | Full |
| **ClientAckUpdateLevelVisibility (SULV ACK)** | ⚠️ disabled | ❌ not implemented | Full |
| **PendingSulvAck queue** | ✅ | ❌ not implemented | Full |
| **reactive ClientRestart** | ⚠️ disabled | ❌ not implemented | Full |
| **Outgoing chSeq scanner** | ✅ | ❌ not implemented | Full |

---

## Architecture Overview

The C++ reference uses a **multi-bunch parsing loop** inside `handle_game_data` → `try_parse_bunch` that:
1. Iterates all bunches in a single game-data packet
2. Extracts NMT opcodes, ServerMove timestamps, and SULV signatures
3. Collects per-bunch metadata for post-processing

The C# `GameServer.HandleGameData` currently:
1. Parses the packet with `GamePacketParser`
2. Creates a bunch reader at `BunchStartBit`
3. Uses `NmtDispatcher.Identify()` to identify the **first** NMT opcode
4. Dispatches to `ProcessNmt()` for state machine advancement

**Key gap:** C# only reads the first NMT opcode and discards the rest. It has no mechanism to scan for ServerMove or SULV bunches.

---

## Implementation Tasks

### Task 0 — Prerequisite: Add `GetBytesAt` to `Ue5BitReader`

**File:** `Aoc.Protocol/Wire/Ue5BitReader.cs` (modify)

**Purpose:** Provide a method to read bits at an arbitrary bit-offset without advancing the reader's position. BunchScanner needs this to extract payload bytes for ServerMove/SULV detection.

```csharp
/// <summary>
/// Read <paramref name="bitCount"/> bits starting at <paramref name="bitOffset"/>
/// and return them as a byte array (LSB-first within each byte). Does NOT advance
/// the reader's Position.
/// </summary>
public byte[] GetBytesAt(int bitOffset, int bitCount)
{
    var result = new byte[(bitCount + 7) / 8];
    for (int i = 0; i < bitCount; i++)
    {
        int byteIdx = (bitOffset + i) >> 3;
        int bitIdx = (bitOffset + i) & 7;
        if (byteIdx < Data.Length)
        {
            result[i >> 3] |= (byte)((Data[byteIdx] >> bitIdx) & 1);
        }
    }
    return result;
}
```

**Tests:** `Ue5BitReaderTests.cs` — round-trip, boundary offsets, bit-counts not aligned to byte.

---

### Task 1 — Bunch Scanner (Foundation)

**File:** `Aoc.GameServer/Wire/BunchScanner.cs` (new)

**Purpose:** Parse all bunches in a game-data packet and extract metadata without consuming the reader.

**What it does:**
```csharp
public sealed class BunchScanResult
{
    public List<NmtOpcode> NmtOpcodes { get; }
    public List<uint> ChIndexes { get; }
    public List<bool> IsReliable { get; }
    public List<int> BunchDataBitsList { get; }
    public List<ulong> ServerMoveTimestamps { get; }  // set if detected
    public List<(string PackageName, uint ChIndex)> SulvAcks { get; }  // set if detected
}

public static class BunchScanner
{
    // Returns scan result without consuming the reader
    public static BunchScanResult Scan(ReadOnlySpan<byte> bunchData, int dataBits);
}
```

**Bunch header parsing** — delegate to `NmtDispatcher.SkipHeader` (or `NmtBunchHeader.Parse`) which already implements the full header layout (control/open/close/paused/reliable/chIndex/exports/guids/partial/chSeq/ChName/BDB). Do NOT reimplement the header layout — BunchScanner should call the existing parser and use the returned `NmtBunchHeader`.

**ServerMove detection** (lines 4633-4651):
- Condition: `!bReliable && !bCtrl && bunchDataBits == 230 && payloadBytes.Length >= 12`
- Extract 36-bit timestamp:
  - `ts_lo = bytes[7] | (bytes[8] << 8) | (bytes[9] << 16) | (bytes[10] << 24)`
  - `ts_hi = bytes[11] & 0x0F`
  - `timestamp = ts_lo | ((ulong)ts_hi << 32)`

**SULV detection** (lines 4459-4469):
- Condition: `payloadBytes.Length >= 32`
- Scan for 12-byte ASCII signature: `_Generated_/`
- Extract package name: read forward until non-printable ASCII (null, <32, or >=127)

**Multi-bunch loop:**
```
while (bunchOff + 20 <= dataBits)
{
    uint prevOff = bunchOff;
    NmtBunchHeader? header = nmtDispatcher.ParseHeader(ref reader, bunchOff);
    if (header == null) break;
    
    // Extract payload bytes for ServerMove/SULV detection
    int payloadBits = header.BunchDataBits;
    byte[] payloadBytes = reader.GetBytesAt(bunchOff, payloadBits);
    
    // Collect NMT opcode (only the first one advances state in HandleGameData)
    if (header.Control && payloadBytes.Length > 0)
    {
        nmtOpcodes.Add((NmtOpcode)payloadBytes[0]);
    }
    
    // Check ServerMove
    if (!header.Reliable && !header.Control && payloadBits == 230 && payloadBytes.Length >= 12)
    {
        // extract 36-bit timestamp
    }
    
    // Check SULV
    if (payloadBytes.Length >= 32)
    {
        // scan for "_Generated_/"
    }
    
    bunchOff += header.BunchDataBits;
    if (bunchOff == prevOff) break; // safety
}
```

**Tests:** `BunchScannerTests.cs` — round-trip parse of captured bunches, ServerMove detection, SULV detection, multi-bunch packet.

---

### Task 1.5 — Extract `WriteReplicationBunchHeader` helper from NmtBuilder

**File:** `Aoc.GameServer/Wire/NmtBuilder.cs` (modify)

**Purpose:** Create a shared helper that writes the common replication bunch header (bControl, bIsRepPaused, bReliable, ChIndex, bExports, bGuids, bPartial, ChSeq, ChName, BDB) without NMT-specific ChName defaults. All three ACK builders (GoodMove, SULV, ClientRestart) should use this instead of 10+ lines of manual `WriteBits`. This also eliminates the risk of header drift between builders.

```csharp
/// <summary>
/// Write a replication-bunch header (non-NMT). Used by all replication ACK
/// builders. Writes bControl, bIsRepPaused, bReliable, ChIndex, bExports,
/// bGuids, bPartial, ChSeq (10 bits, only when reliable), ChName, and BDB.
/// Returns the bit position of the BDB field so the caller can back-fill.
/// </summary>
public static int WriteReplicationBunchHeader(
    Ue5BitWriter writer,
    bool control, bool open, bool close,
    bool reliable, uint chIndex,
    ushort? chSeq, bool chName,
    string? chNameValue = null)
{
    // bControl
    writer.WriteBit(control ? 1u : 0u);
    if (control)
    {
        writer.WriteBit(open ? 1u : 0u);
        writer.WriteBit(close ? 1u : 0u);
    }
    // bIsRepPaused
    writer.WriteBit(0);
    // bReliable
    writer.WriteBit(reliable ? 1u : 0u);
    // ChIndex via SIP
    writer.WriteSip(chIndex);
    // bExports, bGuids, bPartial
    writer.WriteBit(0);
    writer.WriteBit(0);
    writer.WriteBit(0);
    // ChSeq (10 bits, only for reliable bunches on non-control channels)
    if (reliable && chSeq.HasValue)
    {
        writer.WriteBits((uint)(chSeq.Value & 0x3FF), 10);
        // ChName — required after ChSeq on reliable bunches
        if (chName)
        {
            if (!string.IsNullOrEmpty(chNameValue))
            {
                writer.WriteBit(0); // bHardcoded=0 (soft)
                // FString path — caller writes this
            }
            else
            {
                writer.WriteBit(1); // bHardcoded=1
                writer.WriteUInt8(0xFF); // EName index high byte
                writer.WriteUInt8(0x02); // EName index low byte (NAME_Actor = 102)
            }
        }
    }
    // Reserve 13 bits for BunchDataBits
    int bdbBitPos = writer.BitPosition;
    writer.WriteBits(0u, 13);
    return bdbBitPos;
}
```

**Tests:** `NmtBuilderTests.cs` — verify header layout matches captured packets for ch=3 (reliable) and ch=19 (unreliable).

---

### Task 2 — ClientAckGoodMove (funcId encoding)

**File:** `Aoc.GameServer/Wire/ClientAckGoodMoveBuilder.cs` (new)

**Purpose:** Build the S>C `ClientAckGoodMove` packet.

**Encoding type:** 32-bit `funcId` (NOT a dispatch byte — this is an RPC-style funcId).

**Wire format** (from `send_client_ack_good_move` lines 7251-7306):

| Layer | Bits | Details |
|-------|------|---------|
| Packet prefix | variable | `GamePacketBuilder.WriteServerPrefix(session, false)` |
| PacketInfo | 12 | `hasPktInfo=1, jitter=1023, hasFrameTime=0` |
| bControl | 1 | `0` |
| bIsRepPaused | 1 | `0` |
| bReliable | 1 | `0` (unreliable) |
| ChIndex | 8 | `0x26` (ch=19, SIP-encoded: `(19<<1)|0`) |
| bExports | 1 | `0` |
| bGuids | 1 | `0` |
| bPartial | 1 | `0` |
| BunchDataBits | 13 | `68` |
| funcId | 32 | `0x0aa846e9` |
| ts_lo | 32 | low 32 bits of ServerMove timestamp |
| ts_hi | 4 | high 4 bits of ServerMove timestamp |
| sentinel | 1 | `1` |
| termination | variable | zero-pad to byte boundary |

**Implementation:**
```csharp
public static byte[] Build(ClientSession session, ulong serverMoveTimestamp)
{
    var builder = new GamePacketBuilder();
    builder.WriteServerPrefix(session, false);
    builder.WritePacketInfo(true, 1023, false);
    
    // Unreliable bunch on ch=19
    builder.Writer.WriteBits(0u, 1);  // bControl
    builder.Writer.WriteBits(0u, 1);  // bIsRepPaused
    builder.Writer.WriteBits(0u, 1);  // bReliable
    builder.Writer.WriteBits(0x26u, 8); // ChIndex=19
    builder.Writer.WriteBits(0u, 1);  // bExports
    builder.Writer.WriteBits(0u, 1);  // bGuids
    builder.Writer.WriteBits(0u, 1);  // bPartial
    builder.Writer.WriteBits(68u, 13); // BunchDataBits=68
    
    // Payload — funcId encoding (32-bit RPC-style, NOT dispatch byte)
    builder.Writer.WriteBits(0x0aa846e9u, 32); // funcId
    uint tsLo = (uint)(serverMoveTimestamp & 0xFFFFFFFFul);
    byte tsHi = (byte)((serverMoveTimestamp >> 32) & 0x0F);
    builder.Writer.WriteBits(tsLo, 32);
    builder.Writer.WriteBits(tsHi, 4);
    
    return builder.Finish();
}
```

**Integration point:** `GameServer.HandleGameData` — after processing all bunches, if `CollectedServerMoveTimestamps` list is non-empty and `nmtState >= 4`, send one ACK per timestamp.

**Gates:**
- `session.NmtState >= 4` (NMT handshake complete)
- `session.CustomFieldCaptured` (custom field must be captured for packet prefix)
- `Environment.GetEnvironmentVariable("AOC_SEND_ACK_GOODMOVE") == "1"` (opt-in)

**Tests:** `ClientAckGoodMoveTests.cs` — verify packet parses correctly, timestamp round-trip, ch=19 unreliable.

---

### Task 3 — PendingSulvAck Queue

**File:** `Aoc.GameServer/Net/PendingSulvAck.cs` (new)

**Purpose:** Queue SULV ACKs until world bootstrap is complete, then drain.

**Data structure:**
```csharp
public sealed class PendingSulvAck
{
    public string PackageName { get; }
    public uint TriggeringChIndex { get; }
    
    public PendingSulvAck(string packageName, uint triggeringChIndex)
    {
        PackageName = packageName;
        TriggeringChIndex = triggeringChIndex;
    }
}
```

**Integration in `ClientSession`:**
```csharp
// Add to ClientSession.cs
public readonly List<PendingSulvAck> PendingSulvAcks = new();
public readonly List<(string PackageName, uint ChIndex)> SulvAcksAfterBootstrap = new();
public bool WorldBootstrapComplete { get; set; }
```

**Queue lifecycle:**
1. **ENQUEUE** — When `BunchScanner` detects a SULV signature, the caller adds to `session.PendingSulvAcks`. Cap at 50 entries.
2. **DEFERRED DRAIN** — When `NativeConnectSequencer` (or equivalent) signals bootstrap completion, drain the queue.
3. **POST-BOOTSTRAP ENQUEUE** — If SULV detection happens after bootstrap (during level streaming), the SULV is added to `SulvAcksAfterBootstrap` which drains inline immediately in `HandleGameData` (not via `NativeConnectSequencer`).

**Tests:** `PendingSulvAckTests.cs` — enqueue, deferred drain, post-bootstrap drain, queue cap.

---

### Task 4 — ClientAckUpdateLevelVisibility (SULV ACK, dispatch encoding)

**File:** `Aoc.GameServer/Wire/ClientAckUpdateLevelVisibilityBuilder.cs` (new)

**Purpose:** Build the S>C `ClientAckUpdateLevelVisibility` packet.

**Encoding type:** 8-bit `dispatch` byte (NOT a 32-bit funcId). `dispatch = (wire_idx << 1) | 0`. For SULV ACK: wire_idx=7 → dispatch=0x0E.

**Wire format** (from `send_client_ack_update_level_visibility` lines 7349-7538):

| Layer | Bits | Details |
|-------|------|---------|
| Packet prefix | variable | `GamePacketBuilder.WriteServerPrefix(session, false)` |
| PacketInfo | 12 | `hasPktInfo=1, jitter=1023, hasFrameTime=0` |
| bControl | 1 | `0` |
| bIsRepPaused | 1 | `0` |
| bReliable | 1 | **`1`** (required) |
| ChIndex | 8 | `0x06` (ch=3, SIP-encoded: `(3<<1)|0`) |
| bExports | 1 | `0` |
| bGuids | 1 | `0` |
| bPartial | 1 | `0` |
| ChSequence | **10** | `lastOutgoingReliableChSeq[3] + 1`, masked `0x3FF` |
| ChName.bIsHardcoded | 1 | `1` |
| ChName.EName | SIP | `102` (NAME_Actor) |
| BunchDataBits | 13 | `115 + 8 * packageName.Length` ⚠️ **verify against capture** |
| dispatchByte | 8 | `0x0E` (wire_idx=7 = alphabetical pos 2 + 5 reserved) |
| Param1.bHardcoded | 1 | `0` (soft FName) |
| Param1.length | 32 | `packageName.Length + 1` (includes NUL) |
| Param1.name | 8N | ASCII bytes of package name |
| Param1.nul | 8 | `0` |
| Param1.number | 32 | `0` |
| Param2.transactionId | 32 | `0` (placeholder) |
| Param3.canMakeVisible | 1 | **`1`** (TRUE) |
| sentinel | 1 | `1` |
| termination | variable | zero-pad |

**BunchDataBits note:** Manual bit count of the SULV ACK payload gives 115 (not 114):
- dispatchByte: 8
- Param1 (soft FName): 1 + 32 + N*8 + 8 + 32 = 73 + N*8
- Param2 (transactionId): 32
- Param3 (canMakeVisible): 1
- sentinel: 1
- Total: 115 + N*8

**Verify this against a captured SULV ACK packet before implementation.** If the captured packet shows 114, the difference is a 1-bit field I'm missing (possibly the dispatch byte is counted differently).

**ChSeq determination** (critical — must be contiguous with last ch=3 bunch):
```csharp
// From session.LastOutgoingReliableChSeq
if (session.LastOutgoingReliableChSeq.TryGetValue(3, out ushort lastCh3))
{
    chSeq = (lastCh3 + 1) & 0x3FF;
    if (chSeq == 0) chSeq = 1;
    session.LastOutgoingReliableChSeq[3] = chSeq;
}
else
{
    // Fallback: use session.ReliableSeq (less accurate)
    chSeq = session.ReliableSeq & 0x3FF;
    if (chSeq == 0) chSeq = 1;
    session.ReliableSeq = (ushort)((session.ReliableSeq + 1) & 0x3FF);
}
```

**Param 1 (FName) soft form** — package names are dynamic, not in EName table:
```
bHardcoded=0 → [32-bit length][N ASCII bytes][8-bit NUL][32-bit Number]
```

**Tests:** `ClientAckUpdateLevelVisibilityTests.cs` — verify dispatch byte 0x0E, correct param layout, ChName hardcoded, reliable flag.

---

### Task 5 — Reactive ClientRestart (dispatch encoding)

**File:** `Aoc.GameServer/Wire/ClientRestartBuilder.cs` (new)

**Purpose:** Build the S>C `ClientRestart` RPC after spawn completion.

**Wire format** (from `send_client_restart_native` lines 2455+):

**Bunch header** (ch=3, reliable):
| Layer | Bits | Details |
|-------|------|---------|
| bControl | 1 | `0` |
| bIsRepPaused | 1 | `0` |
| bReliable | 1 | `1` |
| ChIndex | 8 | `0x06` (ch=3) |
| bExports | 1 | `0` |
| bGuids | 1 | `0` |
| bPartial | 1 | `0` |
| ChSequence | 10 | `lastOutgoingReliableChSeq[3] + 1` |
| ChName.bIsHardcoded | 1 | `1` |
| ChName.EName | SIP | `102` (NAME_Actor) |
| BunchDataBits | 13 | computed from payload |

**Content block** (actor-root format):
| Layer | Bits | Details |
|-------|------|---------|
| bHasRepLayout | 1 | `0` |
| bIsActor | 1 | `1` |
| SIP outerPayloadBits | variable | size of outer payload |
| header | 1 | `0` (skipped by ActorRootAoc) |
| SIP wire_handle | variable | handle index (fuzz candidates) |
| SIP fieldPayloadBits | variable | `128` (full NetGUID) |
| Pawn NetGUID | 128 | `{ObjectId, ServerId, Randomizer}` |
| SIP terminator | 8 | `0` |

**Trigger condition:**
1. `pkt78Emitted` — set when Pawn ActorOpen (pkt#78, 4725 bits) ships
2. `!reactiveClientRestartSent` — idempotency guard
3. `worldBootstrapComplete` — bootstrap finished

**Implementation:**
```csharp
public static byte[] Build(ClientSession session, ulong pawnObjectId, 
                           uint pawnServerId, uint pawnRandomizer)
{
    var builder = new GamePacketBuilder();
    builder.WriteServerPrefix(session, false);
    builder.WritePacketInfo(true, 1023, false);
    
    // Reliable bunch on ch=3
    builder.Writer.WriteBits(0u, 1);  // bControl
    builder.Writer.WriteBits(0u, 1);  // bIsRepPaused
    builder.Writer.WriteBits(1u, 1);  // bReliable
    builder.Writer.WriteBits(0x06u, 8); // ChIndex=3
    builder.Writer.WriteBits(0u, 1);  // bExports
    builder.Writer.WriteBits(0u, 1);  // bGuids
    builder.Writer.WriteBits(0u, 1);  // bPartial
    
    // ChSeq from tracker
    ushort chSeq = GetNextCh3Seq(session);
    builder.Writer.WriteBits(chSeq, 10);
    
    // ChName
    builder.Writer.WriteBits(1u, 1);  // bHardcoded
    builder.Writer.WriteSip(102);     // NAME_Actor
    
    // Content block
    builder.Writer.WriteBits(0u, 1);  // bHasRepLayout=0
    builder.Writer.WriteBits(1u, 1);  // bIsActor=1
    
    // Outer payload: header(1) + handle(SIP) + fieldBits(SIP) + NetGUID(128) + term(SIP)
    // ... build payload ...
    
    return builder.Finish();
}
```

**Pawn NetGUID candidates** — the C++ fuzzes through 6 candidates. For C#, start with the most likely:
- ObjectId from captured pkt62 ch=14: `0xF47BBB2E0000000E`
- ServerId: `0xDAB716DC`
- Randomizer: `0`

**Validation procedure (required before shipping):**
1. Build the ClientRestart packet with the primary candidate
2. Emit it with `AOC_SEND_REACTIVE_CR=1`
3. Check `AOC.log` for `ContentBlockFail` or `SubObj: Null`
4. If present, fuzz through remaining candidates until one succeeds
5. Document the winning candidate and the expected success signature (no crash, client continues to load)

**Tests:** `ClientRestartBuilderTests.cs` — verify content block format, 128-bit NetGUID, reliable ch=3.

---

### Task 6 — Build-time chSeq tracking (replaces OutgoingChSeqScanner)

**Purpose:** Update `LastOutgoingReliableChSeq` per channel at packet-build time instead of scanning outgoing packets after sending.

**Why:** The previous plan proposed `OutgoingChSeqScanner` which double-parses every outgoing S>C packet after sending via `GamePacketParser.TryParse`. But the builders already know the chSeq and channel at build time — scanning is wasteful and redundant.

**Approach:** Each builder that emits a reliable bunch returns a small struct with `(uint chIndex, ushort chSeq)` metadata. The caller (HandleGameData or NativeConnectSequencer) updates `session.LastOutgoingReliableChSeq[chIndex] = chSeq` immediately after building.

```csharp
/// <summary>
/// Metadata returned by builders that emit reliable bunches.
/// Callers update session.LastOutgoingReliableChSeq with this data.
/// </summary>
public readonly struct ReliableBunchInfo
{
    public ReliableBunchInfo(uint chIndex, ushort chSeq)
    {
        ChIndex = chIndex;
        ChSeq = chSeq;
    }
    public uint ChIndex { get; }
    public ushort ChSeq { get; }
}
```

**Integration:**
- `ClientAckUpdateLevelVisibilityBuilder.Build` returns `(byte[] packet, ReliableBunchInfo? info)`
- `ClientRestartBuilder.Build` returns `(byte[] packet, ReliableBunchInfo? info)`
- `NmtBuilder` methods already return `Ue5BitWriter` — callers track chSeq from context

**Tests:** No separate test needed — covered by unit tests of the builders that verify the returned chSeq matches the built packet.

---

### Task 7 — Integrate into GameServer.HandleGameData

**File:** `Aoc.GameServer/Net/GameServer.cs` (modify)

**Changes:**

1. **Replace single-opcode NMT identification with BunchScanner, first-opcode-only advancement:**
```csharp
// OLD:
NmtOpcode? opcode = _nmt.Identify(ref bunchReader);

// NEW:
BunchScanResult scan = BunchScanner.Scan(parsed.Data, parsed.EffectiveBits);

// Process NMT opcodes — ONLY the FIRST advances state machine
// Subsequent NMT opcodes in the same packet are keep-alive/duplicates
// and must NOT be fed to ProcessNmt (state machine is strictly sequential)
if (scan.NmtOpcodes.Count > 0 && clientSession.NmtState < 4)
{
    ProcessNmt(clientSession, scan.NmtOpcodes[0]);
}
// Log additional NMT opcodes for diagnostics only
for (int i = 1; i < scan.NmtOpcodes.Count; i++)
{
    Console.Error.WriteLine($"[GameServer] << extra NMT opcode {scan.NmtOpcodes[i]} in packet (skipped)");
}

// Collect ServerMove timestamps
foreach (ulong ts in scan.ServerMoveTimestamps)
{
    clientSession.CollectedServerMoveTimestamps.Add(ts);
}

// Queue SULV ACKs
foreach (var sulv in scan.SulvAcks)
{
    if (clientSession.PendingSulvAcks.Count < 50)
    {
        clientSession.PendingSulvAcks.Add(new PendingSulvAck(sulv.PackageName, sulv.ChIndex));
    }
}

// Drain any SULV ACKs that arrived after bootstrap (level streaming)
if (clientSession.WorldBootstrapComplete && clientSession.SulvAcksAfterBootstrap.Count > 0)
{
    DrainSulvAcks(clientSession);
}
```

2. **Post-bunch-loop ACK emission** (after NMT processing):
```csharp
// Send ClientAckGoodMove for each ServerMove timestamp
// Gated by env var AOC_SEND_ACK_GOODMOVE=1 to avoid breaking spawn path
if (Environment.GetEnvironmentVariable("AOC_SEND_ACK_GOODMOVE") == "1"
    && clientSession.NmtState >= 4 && clientSession.CustomFieldCaptured)
{
    foreach (ulong ts in clientSession.CollectedServerMoveTimestamps)
    {
        byte[] ackPacket = ClientAckGoodMoveBuilder.Build(clientSession, ts);
        SendPacket?.Invoke(clientSession, ackPacket);
    }
}
clientSession.CollectedServerMoveTimestamps.Clear();
```

3. **Remove OutgoingChSeqScanner call** — chSeq tracking is now done at build-time (Task 6).

---

### Task 8 — NativeConnectSequencer Integration

**File:** `Aoc.GameServer/Net/NativeConnectSequencer.cs` (modify)

**Changes:**

1. **Add reactive ClientRestart trigger:**
```csharp
// After spawning the PC (pkt#78 equivalent):
session.Pkt78Emitted = true;

// In OnWorldBootstrapComplete:
if (session.Pkt78Emitted && !session.ReactiveClientRestartSent)
{
    session.ReactiveClientRestartSent = true;
    FireReactiveClientRestart(session);
    DrainSulvAcks(session);
}
```

2. **SULV drain on bootstrap complete:**
```csharp
private void DrainSulvAcks(ClientSession session)
{
    session.WorldBootstrapComplete = true;
    var queue = session.PendingSulvAcks.ToList();
    session.PendingSulvAcks.Clear();
    
    foreach (var ack in queue)
    {
        byte[] packet = ClientAckUpdateLevelVisibilityBuilder.Build(session, ack.PackageName);
        SendPacket?.Invoke(session, packet);
    }
}
```

3. **Reactive ClientRestart emission:**
```csharp
private void FireReactiveClientRestart(ClientSession session)
{
    // Gated by env var AOC_SEND_REACTIVE_CR=1
    if (Environment.GetEnvironmentVariable("AOC_SEND_REACTIVE_CR") != "1")
    {
        return;
    }
    
    // Use the most likely Pawn NetGUID from captured data
    // ObjectId = 0x0000000E00000058 (example — needs capture validation)
    // Fuzz through candidates if needed
    byte[] packet = ClientRestartBuilder.Build(session, pawnObjectId, pawnServerId, pawnRandomizer);
    SendPacket?.Invoke(session, packet);
}
```

4. **Handle SulvAcksAfterBootstrap** — during `HandleGameData`, if `WorldBootstrapComplete` is already true, add new SULV detections to `SulvAcksAfterBootstrap` instead of `PendingSulvAcks`. These drain immediately in the same `HandleGameData` call.

---

## File Summary

| File | Action | Purpose |
|------|--------|---------|
| `Aoc.Protocol/Wire/Ue5BitReader.cs` | **MODIFY** | Add `GetBytesAt(int, int)` method |
| `Aoc.GameServer/Wire/BunchScanner.cs` | **NEW** | Multi-bunch parser with ServerMove/SULV detection |
| `Aoc.GameServer/Wire/NmtBuilder.cs` | **MODIFY** | Add `WriteReplicationBunchHeader` helper |
| `Aoc.GameServer/Wire/ClientAckGoodMoveBuilder.cs` | **NEW** | Build ClientAckGoodMove ACK packet (funcId) |
| `Aoc.GameServer/Wire/ClientAckUpdateLevelVisibilityBuilder.cs` | **NEW** | Build SULV ACK packet (dispatch byte) |
| `Aoc.GameServer/Wire/ClientRestartBuilder.cs` | **NEW** | Build reactive ClientRestart RPC packet |
| `Aoc.GameServer/Net/PendingSulvAck.cs` | **NEW** | SULV ACK queue entry |
| `Aoc.GameServer/Net/ClientSession.cs` | **MODIFY** | Add `PendingSulvAcks`, `SulvAcksAfterBootstrap`, `WorldBootstrapComplete`, `Pkt78Emitted`, `ReactiveClientRestartSent`, `CollectedServerMoveTimestamps` fields |
| `Aoc.GameServer/Net/GameServer.cs` | **MODIFY** | Replace single-opcode NMT dispatch with BunchScanner; add ACK emission; first-opcode-only advancement; env var gates |
| `Aoc.GameServer/Net/NativeConnectSequencer.cs` | **MODIFY** | Add reactive ClientRestart trigger; add SULV drain; handle SulvAcksAfterBootstrap |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/Ue5BitReaderTests.cs` | **NEW** | Tests for GetBytesAt |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/BunchScannerTests.cs` | **NEW** | Tests for BunchScanner |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/NmtBuilderTests.cs` | **MODIFY** | Add tests for WriteReplicationBunchHeader |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/ClientAckGoodMoveTests.cs` | **NEW** | Tests for ClientAckGoodMoveBuilder |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/ClientAckUpdateLevelVisibilityTests.cs` | **NEW** | Tests for SULV ACK builder |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/ClientRestartBuilderTests.cs` | **NEW** | Tests for ClientRestart builder |
| `AOC-ROTP-CS/src/Aoc.GameServer.Tests/PendingSulvAckTests.cs` | **NEW** | Tests for SULV queue |

---

## Implementation Order

### Phase 1 — Foundation
1. **Task 0** — Add `GetBytesAt` to `Ue5BitReader` (prerequisite for BunchScanner)
2. **Task 1.5** — Extract `WriteReplicationBunchHeader` from NmtBuilder (shared helper)
3. **Task 1** — BunchScanner (multi-bunch parser with ServerMove/SULV detection)

### Phase 2 — ACK Builders
4. **Task 2** — ClientAckGoodMoveBuilder (simplest ACK, validates detection→ACK pipeline)
5. **Task 3** — PendingSulvAck (data structure + queue logic)
6. **Task 4** — ClientAckUpdateLevelVisibilityBuilder (uses build-time chSeq tracking)
7. **Task 5** — ClientRestartBuilder (most complex, needs validation/fuzzing step)

### Phase 3 — Integration
8. **Task 6** — Build-time chSeq tracking (replaces OutgoingChSeqScanner)
9. **Task 7** — Integrate BunchScanner into HandleGameData (first-opcode-only NMT, env var gates, rename fields)
10. **Task 8** — Wire SULV drain and reactive CR into NativeConnectSequencer

### Phase 4 — Verification
11. Unit tests for each builder
12. Live client tests with env var toggles
13. Hex comparison against captured reference packets

---

## Key Wire-Format Gotchas (from C++ lessons)

1. **ChSequence is 10 bits** (not 12) for S>C reliable bunches on non-control channels. Using 12 bits causes 2-bit overshoot → ChName misparse → `CNSF` (BunchChannelNameFail).

2. **ChName is REQUIRED** on reliable bunches after ChSeq. Format: `bHardcoded=1` + SIP(EName=102). Missing this causes the client to read garbage as ChName.

3. **SULV ACK must be reliable** (`bReliable=1`). The C++ had this wrong initially (tried unreliable), which caused the client to silently drop the ACK.

4. **Dispatch byte, not funcId.** AOC uses a single-byte dispatch scheme: `dispatch = (wire_idx << 1) | 0`. For `ClientAckUpdateLevelVisibility`: wire_idx=7 → dispatch=0x0E. NOT a 32-bit funcId like `0x0aa846e9` (which is only used for ClientAckGoodMove).

5. **Param 3 of SULV ACK is 1 bit** (not 8). `FBoolProperty::NetSerializeItem` reads exactly 1 bit. Writing 8 bits (byte=1) adds 7 extra bits that corrupt the packet.

6. **BunchDataBits is dynamic** for SULV ACK: `115 + 8 * packageName.Length` ⚠️ **verify against captured packet** — manual count gives 115, not 114.

7. **Sentinel bit before termination.** Every S>C game packet needs `WriteBits(1, 1)` then `AddTermination()`. Missing it → "0's in last byte" → client drops the packet.

8. **Jitter=1023** (max) on all synthesized S>C packets. Jitter=0 deviates from client expectation.

9. **NMT state machine advances on first opcode only.** Multiple NMT opcodes in one packet: only the first advances state. Subsequent ones are keep-alive/duplicates.

---

## Verification Strategy

1. **Unit tests first** — each builder produces a parseable packet that round-trips through `GamePacketParser` + bunch header parser
2. **Hex comparison** — compare built packets against captured reference packets (if available) for ClientAckGoodMove and SULV ACK
3. **Live client test** — enable with env vars (`AOC_SEND_ACK_GOODMOVE=1`, `AOC_SEND_SULV_ACK=1`, `AOC_SEND_REACTIVE_CR=1`) to avoid breaking the spawn path
4. **Monitor client logs** — look for `AOC.log` entries confirming ACK receipt (no `ContentBlockFail`, no `NMT_Close`)
5. **ClientRestart validation** — fuzz through NetGUID candidates, check for `ContentBlockFail` or `SubObj: Null` in logs, document the winning candidate
