# Fixture manifest — captured wire fixtures (.bin)

> **Status:** ACTIVE (2026-08-14) · **Owner:** this file
>
> **Rule:** fixture bytes are ground truth — never edit a fixture in place; new
> captures become new files. These `.bin` files are tracked in git despite the
> global `*.bin` ignore (negations in `.gitignore` → "AOC specific").

All fixtures come from live S2C captures of `AOCClient.exe` sessions against the
real game server, or from byte-exact slices/synthesized variants of them.
`replay_data.bin` is the full-capture root source; the slice fixtures are
byte ranges of it placed where the consuming test project needs them (the same
slice may exist in more than one `Resources/` dir at an identical size).

## `src/Aoc.GameServer.Tests/Resources` — 11 files

| File | Size (B) | Provenance |
|------|---------:|------------|
| `replay_data.bin` | 7,774,313 | Full S2C replay capture (all packets) |
| `captured_pc_spawn_reassembled.bin` | 608 | Reassembled PC spawn bunch — EmitGen bit-diff oracle |
| `captured_pc_tail_bytes.bin` | 106 | PC RepLayout property tail, spliced verbatim by the emitter |
| `captured_pc_pkt127_b0_initial_props.bin` | 155 | Replay pkt 127, block 0 (initial props) |
| `captured_pc_pkt22_b3_partial_cont.bin` | 22 | Replay pkt 22, block 3 (partial continuation) |
| `captured_pc_pkt597_b0_guidexport.bin` | 65 | Replay pkt 597, block 0 (NetGUID export) |
| `captured_pc_replayout_tail.bin` | 107 | Replay-out tail slice |
| `captured_appearance_inner_payload.bin` | 7 | Inner payload of the "Character Appearance" stably-named sub-object (replay record 48274..52104) |
| `captured_pawn_actor_open.bin` | 917 | Pawn actor-open bunch |
| `captured_player_pawn_bunches_raw.bin` | 323 | Player pawn bunches, raw |
| `captured_subobject_506.bin` | 579 | Sub-object 506 payload |

## `src/Aoc.Protocol.Tests/Resources` — 17 files

| File | Size (B) | Provenance |
|------|---------:|------------|
| `captured_pawn_actor_open.bin` | 917 | Pawn actor-open bunch |
| `captured_pc_spawn_reassembled.bin` | 608 | Reassembled PC spawn bunch |
| `captured_pc_pkt127_b0_initial_props.bin` | 155 | Replay pkt 127, block 0 (initial props) |
| `captured_pc_pkt127_b1_smallprop.bin` | 4 | Replay pkt 127, block 1 (small prop) |
| `captured_pc_pkt1443_b0_smallprop.bin` | 4 | Replay pkt 1443, block 0 (small prop) |
| `captured_pkt22_b0_init.bin` | 444 | Replay pkt 22, block 0 (initial) |
| `captured_pkt22_b1_final.bin` | 165 | Replay pkt 22, block 1 (final) |
| `captured_subobject_506.bin` | 579 | Sub-object 506 payload |
| `chat_p3649.bin` | 52 | Chat bunch from replay pkt 3649 (ch3, byte-aligned at dataStart=208) |
| `chat_p4052.bin` | 35 | Chat bunch from replay pkt 4052 |
| `chat_p15298.bin` | 45 | Chat bunch from replay pkt 15298 |
| `chat_p17216.bin` | 37 | Chat bunch from replay pkt 17216 |
| `chat_p17923.bin` | 46 | Chat bunch from replay pkt 17923 |
| `chat_p18361.bin` | 48 | Chat bunch from replay pkt 18361 |
| `chat_p18967.bin` | 50 | Chat bunch from replay pkt 18967 |
| `chat_p23888.bin` | 100 | Chat bunch from replay pkt 23888 |
| `chat_p24399.bin` | 93 | Chat bunch from replay pkt 24399 |

## `src/Aoc.Server/Resources` — 28 files

| File | Size (B) | Provenance |
|------|---------:|------------|
| `replay_data.bin` | 7,774,313 | Full S2C replay capture (deploy copy) |
| `captured_pc_spawn_reassembled.bin` | 608 | Reassembled PC spawn bunch |
| `captured_pc_actoropen_full.bin` | 608 | PC actor-open, full |
| `captured_pc_tail_bytes.bin` | 106 | PC RepLayout property tail |
| `captured_pc_pkt127_b0_initial_props.bin` | 155 | Replay pkt 127, block 0 |
| `captured_pc_pkt127_b1_smallprop.bin` | 4 | Replay pkt 127, block 1 |
| `captured_pc_pkt1443_b0_smallprop.bin` | 4 | Replay pkt 1443, block 0 |
| `captured_pc_pkt22_b3_partial_cont.bin` | 22 | Replay pkt 22, block 3 |
| `captured_pc_pkt597_b0_guidexport.bin` | 65 | Replay pkt 597, block 0 |
| `captured_pc_replayout_tail.bin` | 107 | Replay-out tail slice |
| `captured_pkt22_b0_init.bin` | 444 | Replay pkt 22, block 0 |
| `captured_pkt22_b1_final.bin` | 165 | Replay pkt 22, block 1 |
| `captured_appearance_inner_payload.bin` | 7 | Inner payload of the "Character Appearance" sub-object |
| `captured_pawn_actor_open.bin` | 917 | Pawn actor-open bunch |
| `captured_pawn_open_frag0.bin` | 917 | Pawn open, fragment 0 |
| `captured_player_pawn_bunches_raw.bin` | 323 | Player pawn bunches, raw |
| `captured_subobject_506.bin` | 579 | Sub-object 506 payload |
| `captured_pkt_78.bin` | 816 | Whole-packet capture, S2C pkt 78 |
| `captured_pkt_79.bin` | 978 | Whole-packet capture, S2C pkt 79 |
| `captured_pkt_80.bin` | 978 | Whole-packet capture, S2C pkt 80 |
| `captured_pkt_104.bin` | 978 | Whole-packet capture, S2C pkt 104 |
| `captured_pkt_78_substituted.bin` | 819 | Substituted variant of pkt 78 (A/B test) |
| `captured_pkt78_bunches_raw.bin` | 386 | Pkt 78 bunch bytes, raw |
| `pawn_actor_open_pkt1053.bin` | 103 | Pawn actor-open at replay pkt 1053 |
| `pawn_open_pkt1152_ch167.bin` | 915 | Pawn open at replay pkt 1152, channel-167 slice |
| `pawn_open_pkt1152_full.bin` | 942 | Pawn open at replay pkt 1152, full |
| `pawn_apprealign_pkt1179.bin` | 231 | Pawn appearance re-align at replay pkt 1179 |
| `synthesized_pkt_104.bin` | 988 | Synthesized (emulator-built) variant of pkt 104 |

## Verification

```
git ls-files src/Aoc.GameServer.Tests/Resources/*.bin | wc -l   # 11
git ls-files src/Aoc.Protocol.Tests/Resources/*.bin | wc -l    # 17
git ls-files src/Aoc.Server/Resources/*.bin | wc -l            # 28
```
