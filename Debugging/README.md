# Debugging/ — registry

Long-lived analysis tools and captured artifacts for the wire-grammar work. All
gen/test dumps go to `Debugging/output/` (regenerable, gitignored — never `%TEMP%`);
one-shot scripts land in `Debugging/archive/` (tracked, byte-identical). See
`Debugging/DOX_AGENTS.md` for the rules.

## Long-lived tools (top level; run from the repo root unless noted)

| Script | Purpose |
|--------|---------|
| `m7_smoke_gate.py` | M7 live-client smoke gate over the real client `AOC.log`: NPC spawn marker (`ObjectId ∈ [0x03000000, 0x03000000+256)`, channel ≠ 3), frame > 950, zero `ContentBlockFail`, zero `SubObj: Null`. Exit 0/1/2. Invoked by `docs/RUNBOOK-live-client.md` |
| `log_analyzer.py` | AOC client-log analyzer (phases 1–15): channel lifecycle, NetGUID timeline, sub-object map, FastArray array map |
| `correlate.py` | Joins client-log analysis with the fixture decode to produce `channel_open_schema.json` |
| `diff_v3_blocks.py` | Diffs the emulator's V3 content-block dump against the x64dbg client capture |
| `trace_oracle.py` | Phase-0A: extracts the per-packet bunch inventory from the x64dbg trace into `Debugging/output/trace_oracle_table.txt` |
| `chain_locate.py` | Phase-0B grammar-free chain-location scan (client ch3 seq 954–957 in packet 14289) |
| `decode_14289.py` | Grammar-space search for the client ch3/seq954 open bunch (packet 14289) |
| `sna_tail_sweep.py` | Phase 0.4: IDA-grounded sweep of the 197-bit spawn-info tail (3929..4126) — closed |
| `a1_enginenetver.py` / `a1_enginenetver_ida.py` | A1: pin `EngineNetVer` via IDA (vtable slot 9 = custom-version lookup) — resolved |
| `analyze_chat_bunches.py` | Wire format of chat bunches in `replay_data.bin` (ch3 FString layout) |
| `scan_all_chat.py` | Scans all ch3 bunches for the chat pattern; builds the SIP/message/sender inventory |
| `decode_chat_prefix.py` | Per-field bit layout preceding the chat FString (all 9 chat packets) |
| `dump_chat_payload.py` | Byte structure of the chat payload region across all 9 chat packets |
| `extract_chat_fixtures.py` | Extracts the 9 chat bunch payloads from `replay_data.bin` into `chat_p*.bin` fixtures |
| `decode_block10.py` / `decode_block10_14.py` / `decode_block10_formats.py` | PC-spawn block 10 (110-bit RepLayout stream) + block 14 decode attempts |
| `dump_block10.py` / `dump_block10_full.py` | Block 10 payload bit dumps (legacy + exhaustive decode) |
| `verify_schema.py` | Re-derives the ch3 PC open from the correlated schema and asserts ground truth |
| `fixture_ch_survey.py` / `investigate_join_gap.py` | Fixture/channel-join coverage checks (88 of 362 channels fixture-backed) |
| `sig_resolve_check.py` | IDA script: verify UE-Dumper GObjects/GNames signature resolution (run inside IDA) |
| `ida_*.py` | IDA/IDAPython helpers: decompile targets, recover RepIndex maps, find vtable/channel functions (run inside IDA or headless) |
| `extract_props.py` / `vtable_search.py` | IDA-side extraction helpers (property maps, vtable search) |

## C# analysis projects (not in the sln)

| Project | Purpose |
|---------|---------|
| `ChatAnalyzer/` | Walks `replay_data.bin` chat packets with the C# reader stack (`ReplayData` + `PacketParser`) |

(`ChatReplay/` was a broken duplicate of ChatAnalyzer — moved to `archive/` as
`ChatReplay_Program.cs`.)

## Tracked artifacts (evidence)

| File | What it is |
|------|------------|
| `pc_repindex_map.json` / `aocplayerstate_repindex_map.json` / `aoccharacter_repindex_map.json` | IDA-recovered RepIndex → property maps |
| `pc_v3_block_content.json` | PC V3 block content dump |
| `analysis_v3_blocks.md` | V3 block analysis notes |
| `x64_breakpoints.csv` | x64dbg breakpoint list for the spawn trace |

## Archive

`archive/` — 35 byte-identical one-shots (31 Python investigation scripts +
`test_debug.cs`, `temp_bitdiff_test.cs`, `temp_emit_gen.cs`,
`ChatReplay_Program.cs`), moved 2026-08-14. The archive is not edited afterward.
