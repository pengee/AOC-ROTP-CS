# Plan: Emit Character Appearance on the Pawn Channel

> **Status:** CLOSED-SUPERSEDED (2026-11-27 - appearance shipped 100% generatively: component window r97b + store-driven M1 morph struct r104d + region-955 wrapper r105b, all default-ON live-proven. Historical: was BLOCKED (2026-08-24) · prereq = live PC spawn no-fail (post-SNA desync
> under dynamic confirmation, see `evidence/2026-08-23_postSNA_trace.md`); grammar
> facts below pre-date the 2026-08-24 sub-object-ref re-sync (`ReplicationGrammar.md` §2.1).

## Context / current state
- `RawProfileBytes` (Aoc.Store.Character) is the **creation-time protobuf** `create_character_info_raw` (~4.6–7 KB), sent only over **XClient gRPC** (`GetCharactersReply`/`PlayReply`). `Aoc.GameServer` never reads it — the only store read at spawn (`NativeConnectSequencer.ResolveCharacterName`) returns just `.Name`.
- The live 2026-07-31 capture (`AOC.LogNetPackageMap.log` + `replay_data.bin`) shows the real server replicates appearance as a **stably-named** sub-object **"Character Appearance"** (class `CharacterAppearanceComponent`), the 8th/final content block of the **pawn ActorOpen, channel 19, ChSeq 954**. Payload = bit-packed morph array (~90 entries: `FString` name + floats, ~25k bits).
- Our emulator sends **no appearance** at spawn. `SpawnProfile` = {PcChannel, PcChSequence, CharacterName, ServerId} only.

## Key data-grounded findings (from capture)
- **We have the real bytes.** `src/Aoc.Server/Resources/replay_data.bin` (= Tests/Resources copy). Pawn ActorOpen = 5 partial fragments at file offsets `48274(816B) / 49110(978B) / 50108(978B) / 51106(978B) / 52104(909B)`; reassembled 29350 bits, **CRC 0x3AD26874**, byte-aligned at **3-bit right shift**.
- Appearance sub-object NetGUID: `Obj=10341554 / Srv=60 / Rnd=1860730596`; Outer = pawn (`10341538`); checksum `2253250103` (0x864DDE37); path `"Character Appearance"`.
- **Block header is STABLY-NAMED**, not dynamic: `[bHasRepLayout=1][bIsActor=0][SubObjNetGUID full128][bStablyNamed=1][SIP(payloadBits)][payload]`. `ContentBlockReader.cs:167-246` already implements this (early return on `bStablyNamed` → payload SIP at line 231). Emitting it as dynamic would read a spurious `bDeleted`/`ClassNetGUID` → desync.
- Pre-cut fixture `src/Aoc.Server/Resources/pawn_apprealign_pkt1179.bin` (231 B) holds genuine morph data (`Ears_Lobe`, `Ears_Out`…) — useful small test vector.
- **Distractors to ignore:** `captured_appearance_inner_payload.bin` (7-byte stub, unreferenced) and `captured_pawn_actor_open.bin` (a Goblin NPC, not the pawn).

## Prerequisites (must land before appearance is validated end-to-end)

### Prereq A — PC-spawn ContentBlockFail fix — **RESOLVED (2026-08-16)**
Root cause: the V3 content-block walker did not stop at the channel-actor `[0][1]` root
block, so it re-walked the 492-bit post-V3 RepLayout as a phantom block → overflow
(the inherited walk failures). Fix (Option A — root-cause, per Prereq-A DoA):
`V3PostV3Validator.Validate` now `break`s the block loop when `ContentBlockReader.ReadBlock`
returns an `ActorRoot*` block; `ReadBlock` termination was left untouched (Option B forbidden).
Gate green: `BitDiff.Compare(startBit:0, v3StartBit:4126, maxHandle:31)` → `Passed=true`,
`FirstDiffBit=−1`, `TotalDiffBits=0`, 608 B = 608 B (`PcSpawnFullBunchTests.FullBunch_RemappedVsEmit_Passes`).
Live-client re-test deferred to M6 (per Prereq-A DoA). See `wire/ReplicationGrammar.md` §3.1
and the 2026-08-16 Resolved entry in `docs/STATUS.md`.

> **## Superseded.** The original Prereq-A defect framing below is retired by the
> capture-verified 2-block topology (§3.1 `ReplicationGrammar.md`), which makes both
> defects moot:
> - (a) "Payload truncation: 587 B vs 605 B" referred to the **superseded 6-block**
>   topology; the verified 2-block PC content topology is 608 B (4864 bits) and the
>   emit matches the capture bit-for-bit (no `ToArray`/bit-count mismatch).
> - (b) "GUID width: 96-bit vs 128-bit on blocks 2/3" referred to the **superseded
>   multi-sub-object** topology; the verified PC content blocks are block0 (128-bit
>   delete GUID) + block1 (`[0][1]` actor-root), both using the correct 128-bit
>   `IntrepidNetGuid.Write` / `0xB1 0x00` SIP(88) header.

### Prereq B — Character-selection linkage (NEW, from this question)
The selected character reaches the game server as: XClient `PlayRequest.character_id` → `XClientEmulator.Play` mints a 32-hex token, returns it in `PlayReply.game_connection_token` **and** calls `_store.AddSelection(characterId, token)` (`XClientEmulator.cs:593-606`). The game client carries that token into the **UDP StatelessConnect handshake custom-extension** (`HandshakePacket.cs:142-176`); the server parses it into `session.Token`, and `ResolveCharacterName` does `GetSelectionByToken(session.Token)` → `GetCharacter(...)` (`NativeConnectSequencer.cs:490-508`).

It was **broken and masked** (RESOLVED 2026-08-17 — see note below):
- **Token format mismatch:** store holds `RandomHex(32)` (e.g. `dc2a11ff…`); the handshake parser `GuidToHex(TokenRaw)` byte-swaps each 4-byte group (`ff112adc…`), so exact string compare fails.
- **Silent global fallback:** `selection ??= _store.GetLatestSelection()` — wrong character for concurrent clients, no error.
- **No observability / no discriminating test.**

**Fix (small, bundled):**
1. Normalize the token comparison so `session.Token` matches the stored `RandomHex(32)` (canonicalize byte order in `ClientSession.Init`/`HandshakePacket` parser or in `GetSelectionByToken`/`GetCharacter` — pick the single source of truth). Optionally also try `GetCharacter(session.CharId)` (CharId is also delivered in the handshake) as a more direct key.
2. Add a `{Sequencer} token=… charId=… → selection hit/miss char=<name>` log line in `ResolveCharacter`.
3. Make the `GetLatestSelection()` fallback log a warning so a miss is visible.
4. Populate `Selection.ClientKey`/`CharId` at `AddSelection` time where available (overload already accepts them) for future per-client disambiguation.
5. Unit test: seed two characters, assert token-hit returns the correct one (not the latest), and that a wrong/missing token logs a fallback warning.
**RESOLVED 2026-08-17 (Prereq B):** implemented. `CharacterStore.GetSelectionByToken` now matches the
raw token OR its `GuidToHex`-swapped form, so the live handshake path (`session.Token`, swapped) and
direct `PlayReply.game_connection_token` lookups both hit. The silent `GetLatestSelection()` fallback
already logs a warning and the token / byToken / charId / name hit line is present in
`NativeConnectSequencer.ResolveCharacterName`; two-character token-hit + fallback-warning coverage
exists in `SpawnNameResolutionTests`, and `XClientStoreTests.Play_Writes_Selection_And_Character_To_Store`
(the Services Oracle) is now green. `Selection.ClientKey`/`CharId` remain empty at `AddSelection` time
(the UDP CharId is known only later in the handshake). Prereq B is therefore no longer a gate for
appearance threading (M3).

## Milestones

### M1 — Extract & verify real appearance bytes (data grounding; independent of prereqs)
- Port `load_replay_packets` (`Debugging/diff_v3_blocks.py:197`) into a C# test helper. Reassemble ch19/ChSeq954 from `replay_data.bin` with the 3-bit shift; assert CRC `0x3AD26874` and 29350-bit size.
- Slice the 8 sub-object export entries + trailing appearance content block + payload; save the payload (and full block) as fixture `pawn_appearance_payload.bin`.
- Test asserts CRC/structure.

### M2 — Verbatim pawn-appearance replay (acceptance proof)
- New `PawnV3BlockGenerator` mirroring `PcV3BlockGenerator`. Verbatim mode: emit pawn export section where the appearance sub-object is exported under the **capture's exact GUID (10341554/60/1860730596)** so the verbatim block bytes match; then SNA + verbatim appearance content block + payload (from M1 fixture).
- Wire via `PlayerPawnSplicer.Assemble` (swap `BuildPawnSpawn` when a verbatim path is set, like `PcV3BlockGenerator.verbatimCapturePath`).
- Gate: M7-style smoke vs real client → no `ReceivedBunch` fail on ch19; pawn renders with appearance. Grounded: replays known-good bytes.

### M3 — Synthetic emission + store threading (real bridge)
- `SpawnProfile.AppearanceRaw = byte[]` (default empty), plus optionally `RaceId`/`GenderId`/`ArchetypeId`. `NativeConnectSequencer.ResolveCharacter(session)` returns the `Character` (after Prereq B) and sets `AppearanceRaw = character?.RawProfileBytes ?? []`.
- `PlayerNetGuidBlock` (NetGuidAllocator.cs): add `Appearance` slot (e.g. `base+17`) for the sub-object GUID; extend `AssignPlayerGuids` to register it.
- `BuildPawnExportEntries` (SpawnEmitters.cs): add 3rd entry — "Character Appearance" stably-named sub-object, outer = pawn GUID, checksum `2253250103`, using the new slot's GUID (now synthetic, not the capture's).
- `PawnV3BlockGenerator` synthetic path: export section (pawn + PersistentLevel + appearance sub-object) + `WriteSerializeNewActor` + stably-named block `[1][0] full128 SubGUID [bStablyNamed=1] [WriteSipByte(payloadBits)] payload`.
- Payload source: **initially replay the captured morph array** (M1 fixture); later decode `RawProfileBytes`. Use **byte-aligned `WriteSipByte`** for the length prefix (matches capture; diverges from `ActorBuilder.EmitProperty`'s bit-packed `WriteSip`).
- Tests: `ContentBlockReader` round-trips emitted block at fixture ground truth; regression suite green.

### M4 — RawProfileBytes → morph-array mapping (future research)
- Reverse-engineer the transform from protobuf `create_character_info_raw` to the UE5 morph `ByteArray`. Not yet known; defer until M1–M3 prove the client renders from the captured payload.

## Files touched
- NEW `src/Aoc.GameServer/Protocol/Emit/PawnV3BlockGenerator.cs`
- `src/Aoc.GameServer/Protocol/Emit/PlayerPawnSplicer.cs` (Assemble swap + verbatim gate)
- `src/Aoc.GameServer/Protocol/Emit/SpawnEmitters.cs` (`SpawnProfile.AppearanceRaw`; `BuildPawnExportEntries` 3rd entry; pawn generator call)
- `src/Aoc.GameServer/Net/NativeConnectSequencer.cs` (`ResolveCharacter`; `AssignPlayerGuids` appearance)
- `src/Aoc.GameServer/Net/ClientSession.cs` + `src/Aoc.Protocol/Handshake/HandshakePacket.cs` (Prereq B token normalization)
- `src/Aoc.Store/CharacterStore.cs` + `Selection.cs` (Prereq B: normalized lookup, ClientKey/CharId population, fallback warning)
- `src/Aoc.GameServer/Net/NetGuidAllocator.cs` (`PlayerNetGuidBlock.Appearance` slot)
- `src/Aoc.GameServer/Protocol/Schema/PawnSchema.cs` (optional `ClassNetGuid`/`ClassPath` on `CharacterInformationComponent`)
- NEW fixture `src/Aoc.Server/Resources/pawn_appearance_payload.bin` (+ extractor)
- NEW `src/Aoc.GameServer.Tests/PawnV3BlockGeneratorTests.cs` + Prereq B selection tests

## Risks
- **SIP mismatch:** V3 stream uses byte-aligned `WriteSipByte`; `ActorBuilder.EmitProperty` uses bit-packed `WriteSip`. Use `WriteSipByte`.
- **Bunch size cap (8192 bits):** morph payload ~25k bits (~3 KB) needs **partial-bunch** support — the real capture used a 5-packet partial. Verify our partial-bunch path handles ch19.
- **Selection correctness (Prereq B):** without it, appearance is emitted for the wrong character silently.
- **RawProfileBytes mapping unknown** (M4).
- Distractor fixtures (`captured_appearance_inner_payload.bin`, `captured_pawn_actor_open.bin`) are wrong — do not use.

## Verification
- Prereq B: selection unit test (two chars, token-hit returns correct one; missing token logs fallback).
- M1: extractor test asserts CRC `0x3AD26874`.
- M2/M3: decode-back test (`ContentBlockReader` on emitted pawn payload == fixture ground truth) + real-client smoke (no ch19 `ReceivedBunch` fail; pawn visible).
- Full suite: `dotnet test AOC-ROTP-CS.sln` stays green.