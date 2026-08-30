# FNamePool Dictionary Dump (AOC client, UE5.6)

> **Status:** COMPLETE (2026-08-27) — full pool dumped: **851,279 unique FNames** → `ClientLogs/fname_dictionary.tsv` / `.json`. The x64dbg Python plugin is **NOT installed** in this environment (no `Plugins > Python`, and it is also unreachable via the MCP), so the actual capture path is **per-block memory dumps + the offline parser**. The Python script (`dump_fname_pool.py`) remains as a reference for plugin-enabled setups. This is the prerequisite artifact for decoding ALL inbound client messages (see `docs/ida/TRACE - ch3 Command Dispatch.md`).
>
> **Consumed by:** `Aoc.Protocol.Wire.FNameResolver` (in `src/Aoc.Protocol/Wire/FNameResolver.cs`) loads `docs/reference/fname_dictionary.json` and resolves FName ComparisonIndex ↔ name for both the READ (decode) and WRITE (emit) pipelines. Path is configurable via `AOC_FNAME_DICTIONARY`, a local `fname_dictionary.json` beside the exe, or a walk-up to `docs/reference/`. Hardcoded engine `EName` indices (≤ `0x2BF`) not present in the pool resolve through a curated table (`Actor` = 102, the property types, etc.).

## 1. Why

To decode any inbound message we must turn an `FName` (ComparisonIndex + Number) into a human-readable name. The pool holds every base name; dumping it once gives a global `index -> name` map usable offline for RPC names (all channels) and property names (per RepLayout). RTTI is disabled, so FName strings are the only naming source.

## 2. Layout (IDA-verified, 2026-08-26)

Decompiled `sub_150CFA0` (`FName::ToString`), `sub_1505BE0` (entry→string), `sub_14FB4C0` (`FName::Compare`). All three load `stru_D5EDEC0`.

| Field | Value |
|-------|-------|
| Pool base RVA | `0xD5EDEC0` (`stru_D5EDEC0`) — **NOT** `0x5FEDC0` (that lies in `.text`, cannot be the pool) |
| `Blocks[]` | `pool + 0x10`, 8-byte pointers; `Blocks[i]` = base of block `i` |
| block size | `0x20000` (128 KB) — offset `2*(index & 0xFFFF)` spans this exactly |
| entry | `Blocks[block] + 2 * (index & 0xFFFF)` where `block = index >> 16` |
| header (2 bytes at entry) | `len = header >> 6`; **wide = `(header & 1) != 0`** (bit 0, not high bit) |
| name | at `entry + 2`, `len * (2 if wide else 1)` bytes (ANSI = utf-8, WIDE = utf-16-le) |
| index | `(block << 16) | (offset_within_block >> 1)` |

Block walk terminates on a zero header (heap blocks are zero-initialized past the last entry). The dump script also guards against desync (breaks on non-printable / decode error / `len > 1023`).

## 3. Prerequisites

- `AOCClient-Win64-Shipping.exe` loaded AND attached in x64dbg (any state — pool is fully populated at engine init, so character-select works, not just in-world).
- **No Python plugin needed.** This environment has no `Plugins > Python`, and the plugin is also unreachable through the x64dbg MCP (`script_execute` runs only native x64dbg scripting; a `py` prefix is swallowed with no side effects, and native `memcpy`/`scriptload` memory-write commands do not execute against the debuggee through the MCP). Capture is therefore done by dumping each pool block's raw 128 KB to a file, then parsing offline.
- Note the client's module base (ASLR). Re-derive the 229 block base pointers each session by reading the `Blocks[]` array at `pool_base + 0x10` (see `new_block_addrs.txt` for the last captured session; `block_addrs.txt` is a stale prior session and must not be reused).

## 4. Run

**Working method (this environment): dump each block, then parse offline.**

1. Compute `pool_base = module_base + 0xD5EDEC0`. Read the `Blocks[]` array at `pool_base + 0x10` — 229 × 8-byte pointers (trailing zero after index 228). `new_block_addrs.txt` is produced this way.
2. For each block `i` (0..228), dump `0x20000` (128 KB) starting at `Blocks[i]` to `ClientLogs/block_<i>.bin` (zero-padded 3 digits). Via the x64dbg MCP this is `dump_memory_region` (≤ ~13 concurrent calls per message — calls past that return "Tool not found"); via the GUI, use Memory → Dump / right-click a region → Save to file.
3. Offline assemble: `python ClientLogs/build_dict_from_blocks.py` → `fname_dictionary.tsv` + `fname_dictionary.json`.

**Notes**
- The pool is **deterministic across restarts** (block 0 is byte-identical after a client restart), so captured `block_*.bin` files are reusable; only the block base addresses (ASLR) change per session.
- `ClientLogs/dump_fname_pool.py` is the original x64dbg-Python-plugin script (one-shot full dump). It works only where the Python plugin is installed; it cannot be launched from this MCP.
- Do **not** rely on `parse_fname_dict.py`'s old KNOWN-name cross-checks (`0xA26C` → `ClientMoveResponsePacket`, etc.) — those indices were derived under a wrong assumption (`block = index >> 16`, not block 0) and are invalid for this build. Validation is now done by confirming canonical engine names (`None`, `ByteProperty`, …) and known gameplay names (`Location`, `Health`, `ClientMoveResponsePacked`, `bReplicateMovement`, …) are present.

## 5. Output format

`fname_dictionary.tsv`: one line per FName — `<ComparisonIndex>\t<base name>\n`.
`fname_dictionary.json`: `{ "<index>": "<name>", … }` (sorted). The FName `Number` suffix (e.g. `Foo_2`) is NOT stored; the decoder appends `_N` when `Number != 0`.

## 6. Gotchas

- **ASLR**: pool VA = `module_base + 0xD5EDEC0`; rebases every launch. Never hardcode the VA.
- **Attach, don't launch**: the client starts only via the launcher (per repo constraints); attach x64dbg to the running process.
- **Don't read post-disconnect-only memory**: the pool is a global, valid whenever the process is alive — safe from char-select or in-world. (Earlier runs failed only because the wrong RVA/`[rsp+0x50]` slot was read, not because the pool was torn down.)
- **Wide names**: Hangul/Unicode FNames are UTF-16LE; the wide bit (bit 0) selects the decoder.
