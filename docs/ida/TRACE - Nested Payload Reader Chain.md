> **Status:** CONFIRMED (2026-09-18) · **Evidence:** live IDA decompilation (session bfaa07fa) of
`sub_44E4A40`, `sub_44E5420`, `sub_44E55B0`, `sub_14F3CC0`, `sub_3F2DC60` against
AOCClient-Win64-Shipping.exe.i64 + the ch8 ord2 blk5 byte-exact anchor in
`ReplayPerPropertyDiff` (oracle 873/904, `mirror-pos-missing` = 0).

# TRACE - Nested Payload Reader Chain

## 1. Objective

A StablyNamed sub-object content block can open with a **nested content-block prelude** before its
own property stream. The GT mirror (`ReplayPerPropertyDiff`) decoded the *property stream* but
treated the leading bits as property headers, so the ch8-family windows landed in
`mirror-pos-missing`. This trace establishes, from the client decompilation, (a) exactly which
function reads the nested blocks and field-by-field what it reads, (b) the branch predicate that
makes a sub-object payload a nested block stream versus a plain property stream, and (c) where the
nested walk terminates — verified byte-exact on the ch8 ord2 blk5 fixture (prelude ends at bit
1329, where the client's first property header lands).

## 2. Function map

| RVA | Symbol | Role in the chain |
|-----|--------|-------------------|
| `0x3F2F820` | (property reader/dispatch) | on init, calls PreInit with the bunch; then prepares the property bit reader at the bunch's current position and calls the property header reader |
| `0x44E4A40` | `sub_44E4A40` (ActorRootPreInit) | entry; holds the nested-vs-plain branch predicate |
| `0x44E5420` | `sub_44E5420` | nested path: resolves the descriptor table, invokes the nested reader |
| `0x44E55B0` | `sub_44E55B0` | **the recursive nested reader** — reads the nested blocks (the prelude) |
| `0x14F3CC0` | `sub_14F3CC0` | value-read primitive (reads the counted bits into a buffer) |
| `0x14F5750` | `sub_14F5750` (slot 51) | NumPayloadBits — chunked varint, no Max; the handle/count reader in the nested path |
| `0x14F5520` | `sub_14F5520` (slot 50) | bounded SerializeInt(handle, Max) — the property-stream handle reader |
| `0x3F2DC60` | `sub_3F2DC60` (ReadPropertyChangeHeader) | reads the FIRST property after the prelude; also where slot 50/51 are calibrated |
| `0x44E6B90` | `sub_44E6B90` | deleted-nested block handler (the nested walk's delete branch) |
| `0x44E6570` | `sub_44E6570` (ActorRootMainLoop) | plain-path property loop (contrast, §6) |

The receive/re-entry chain that reaches this code: channel ReceivedBunch → `sub_3F2B210`
(per-channel bunch drain) → `sub_3F2A2A0` (ProcessBunch) → `sub_3F2DA40` (one content-block header
per loop) → `sub_3F2F820` (property reader/dispatch) → `sub_3F2DC60` (property header reader).

## 3. Entry + branch predicate

`sub_44E4A40` (ActorRootPreInit) is the entry. It dereferences its context parameter and tests one
byte bit:

```
v12 = *(_QWORD *)(a2 + 72);                 /* 0x44e4a98 */
if ( (*(_BYTE *)(v12 + 240) & 1) != 0 )      /* 0x44e4aa3 */
    return sub_44E5420(a1, v12, a4, a5, a6, a7, a9 & 1, a8, a5);  /* 0x44e4acc, immediate return */
```

**The branch predicate is `(*(a2 + 72) + 240) & 1`.** When set, PreInit returns immediately from
the nested path (it does not fall through to the plain setup). The nested path consumes the
prelude and hands the bunch reader back at the prelude's end; the caller then prepares the property
bit reader at that position and reads the first property. When clear, PreInit falls through to the
plain setup (§6) and the property stream starts at bit 0 of the payload.

`sub_44E5420` (the nested path) resolves the descriptor table (via `sub_426EF80`) and calls
`sub_44E55B0(a1, a2, descriptor, reader, rangeStart=0, Max, ...)`.

## 4. The nested reader `sub_44E55B0` — field-by-field

`sub_44E55B0` is recursive and descriptor-keyed. Parameters: `v13` = `a4` (bit reader), `v14` =
`a3` (descriptor table), `v15` = `a1` (actor); `a5` = range-start index, `a6` = Max
(`*(a1 + 64) - 1`); `v67` = `a1 + 56` (range-list base). It opens a local sub-reader via
`sub_161FEC0(v69, 0, 0, 0)` (`0x44e571c`) and walks the nested blocks.

**Leaf / no-descriptor case (`a3 == 0`, `0x44e55f0`):** read one slot-51 value
(`(*(a4 + 408))(a4, &v74)`, `0x44e5609`); reader error → return 0; value nonzero → `FlagSetter` +
return 0; value zero → return 1. A zero confirms a clean end of a terminal (no sub-objects).

**Main loop (`0x44e5769`), per iteration:**

1. **Read the handle via slot 51 (NumPayloadBits):** `(*(v13 + 408))(v13, &v52)` (`0x44e5776`).
   Reader error flag `(*(v13 + 41) & 2)` → break (`0x44e5780`).
2. **Handle == 0 → TERMINATOR:** `if (!v52) { v48 = 1; goto LABEL_155; }` (`0x44e578b`). Sets the
   success flag and exits the whole walk. This is where the nested walk ends.
3. **Max post-check (not a read bound):** `v25 = v52 - 1; if (v25 >= *(_DWORD *)(v14 + 32))`
   → error (`0x44e579a`). The Max is `*(v14 + 32)` from the descriptor table header, applied
   *after* the read.
4. **Descriptor entry (40-byte stride):** `v26 = *(_QWORD *)(v14 + 24) + 40 * (int)v25`
   (`0x44e57ab`); child id `v55 = *(_DWORD *)(v26 + 20)` (`0x44e57b2`).
5. **Read the bit count via slot 51 (NumPayloadBits):** `(*(v77 + 408))(v77, &v60)` (`0x44e57d3`).
6. **Read the counted value bits:** `sub_14F3CC0(v69, v13, v60, 0, ...)` (`0x44e57f1`) pulls `v60`
   bits into the buffer.
7. **Simple leaf (`*(_BYTE *)(v28 + 35)` set, `0x44e5810`):** mark the entry simple and continue the
   loop (next iteration).
8. **Complex entry (has children):** range-list lookup over `*v67` (32-byte entries):
   `entry[+24] == v55` is the match; `entry[+28]` (byte) is the nested flag; `entry[+8]` (u16) the
   linked parent; `entry[+10]` (u16) the child stride. Then either:
   - **Simple child count** (`entry[+28]` clear): read the child count `v58` via
     `sub_14F5750(v69, &v58)` (`0x44e58be`, slot 51 direct), loop child indices (each via
     `sub_14F5750`, child == 0 ends the run), and **recurse** `sub_44E55B0(v74, v75, v76, v69,
     v29 + 1, *(u16)(entry + 8) - 1, ...)` (`0x44e5a74`) per child.
   - **Deleted nested** (`entry[+28]` set): dispatch `sub_44E6B90(...)` (`0x44e5bb2`) and continue.

**Return:** `LABEL_155: sub_1620F20(v69); return v48;` — `v48` is 1 on the handle-==-0 terminator,
0 on a break/error.

**Termination, stated for the DoD:** the nested walk terminates when the next slot-51 handle read
is 0; control returns up through `sub_44E5420` to PreInit (immediate return) to `sub_3F2F820`,
which prepares the property reader at the bunch's current position and calls `sub_3F2DC60`.

## 5. The value-read primitive `sub_14F3CC0`

`sub_14F3CC0(v69, reader, bitCount, ...)` reads `bitCount` bits from the reader into the buffer —
the counted payload of one nested entry (step 6 of §4). It is the leaf operation the recursive
walk bottoms out to; it carries no further structure.

## 6. Contrast: the plain property stream (`sub_3F2DC60`)

`sub_3F2DC60` (ReadPropertyChangeHeader) is where the slot 50 / slot 51 calibration is pinned
(machine-verified 2026-09-14), and it has two modes:

- **Mode A (named):** gate `((*(_BYTE *)(*(_QWORD *)(a1 + 72) + 240) & 1) != 0` with `a4 != null`.
  slot 50 bounded SerializeInt(handle, Max = `max(2, *(a4 + 32))`), then a name→FProperty hash
  table lookup.
- **Mode B (legacy):** gate clear (or `a4 == null`). slot 50 = `sub_14F5520` bounded
  SerializeInt, **Max = `*a3 + 1 + a3[10]` = rangeStart + 1 + count** (the range-list nodes:
  start `@a3+0`, count `@a3+0x28`); FProperty = `base + 24 * (handle - rangeStart)`; then
  **slot 51** = `sub_14F5750` NumPayloadBits(payloadBits); then `sub_14F5CB0(a7, reader, payloadBits)`
  (SetData) reads the payload bits.

**Slot calibration (the load-bearing constants):**

| Slot | vtable offset | Function | Grammar |
|------|---------------|----------|---------|
| 50 | 400 (0x190) | `sub_14F5520` | bounded SerializeInt(value, Max) — LSB-first variable width, breaks when `mask*2 + value >= Max` |
| 51 | 408 (0x198) | `sub_14F5750` | NumPayloadBits — 8-bit chunks, 7 value bits per chunk (bits 1..7) + LSB (bit 0) continuation, max 5 bytes (35 bits), **no Max** |

The **prelude is not a property stream**: the nested reader (`sub_44E55B0`) reads its handles and
counts via **slot 51** (NumPayloadBits) and bounds-checks `handle - 1 >= *(descriptor + 32)` as a
*post* read, whereas the property stream (`sub_3F2DC60` Mode B) reads the handle via **slot 50**
(bounded SerializeInt, Max = rangeStart + 1 + count) and the payloadBits via slot 51. Decoding the
prelude as a property stream (the earlier approach) misbinds on the first slot-51 handle — which is
why the GT mirror anchors instead of decoding (§8).

The ch8-family sub-object blocks are **Mode B** in the property stream (the GT mirror models exactly
this grammar and passes 873/904). Note the PreInit nested gate (`a2`-based) and the Mode gate
(`a1`-based) are the *same offset shape* (`+(base)+72 → +240` byte, bit 0) but are not proven to
be the same bit; empirically the prelude is present (nested path taken) while the property stream
stays legacy Mode B.

## 7. ch8 ord2 blk5 — byte-exact mapping

Block total = 2883 bits. The prelude (nested walk) consumes [0, 1329); the first property header
lands exactly at 1329:

| Region | Bits | Content |
|--------|------|---------|
| prelude | 0 .. 1328 | nested reader `sub_44E55B0` walk (slot-51 handles), terminates at handle == 0 |
| handle | 1329 .. 1333 | first property handle **H = 4** via slot 50 SerializeInt, Max = S+1+C = 2+1+28 = 31 (5 bits) |
| payloadBits | 1334 .. 1349 | **P = 1533** via slot 51 NumPayloadBits (16 bits) |
| value | 1350 .. 2882 | 1533 bits of property payload |
| **end** | **2883** | block end (== block total) |

The anchor arithmetic the GT mirror uses: the client-logged `PosH` for the first property is the
position *after* its slot-50 handle read (1334); the handle width is `SerializeIntWidth(4, 31) = 5`;
so `preludeEnd = PosH - SerializeIntWidth(H, Max) = 1334 - 5 = 1329` — the exact bit where the
nested walk terminated. `1350 + 1533 = 2883` closes the block.

## 8. Why the GT mirror anchors (not brute-force)

`ReplayPerPropertyDiff` does **not** decode the prelude and does **not** enumerate grammar
variants. It computes the prelude end as a single deterministic value from the verified slot-50
SerializeInt grammar plus the client-logged first-property handle and its position:

```
preludeEnd = event0.PosH - SerializeIntWidth(event0.H, Max = S + 1 + C)
```

For plain blocks (property stream starts at bit 0) the anchor is absent or out of range and it
fails open to 0, so no window that already agreed changes. Only windows whose event-0 handle is
recovered at `PosH - width` get a nonzero `preludeEnd`, which is then bound the property
decode (`r.Position = preludeEnd`) instead of decoding from bit 0.

## 9. Superseded

- **NestedPreludeReader → anchor (2026-09-18).** The earlier plan to decode the prelude with a
  dedicated `NestedPreludeReader` is retired: the prelude is a slot-51 (NumPayloadBits)
  descriptor-tree walk, not a property stream, so a property-stream decoder misbinds on the first
  handle. The GT mirror instead anchors the prelude end from the first property's logged handle +
  width (this doc §8).
- **`[SIP(cmdPlus1)][SIP(bits)]` characterization of `sub_44E55B0` (2026-09-18).**
  `TRACE - ReadSubObject Registration.md` describes `sub_44E55B0` as
  "recursive `[SIP(cmdPlus1)][SIP(bits)][value]`, terminator `SIP(0)`". Corrected by §4: the
  handle and count are **slot-51 NumPayloadBits** (chunked varint, no Max), the Max
  (`*(descriptor + 32)`) is a *post*-read check, and the value is read by `sub_14F3CC0` — not a
  plain SIP each. (Supersession marker: corrected.)

## 10. Cross-references

- Owner of the replication grammar (V3 → post-V3 property substream): `wire/ReplicationGrammar.md`
  — this doc's §6 Mode B is the post-V3 property header that doc specifies.
- The sub-object registration trace (address table, x64dbg spec): `ida/TRACE - ReadSubObject Registration.md`
  — cross-linked here; its `sub_44E55B0` line is superseded by §4.
- Dynamic client-trace × replay-decode loop (Phases 0–6): `plans/PLAN - Grammar Completion.md`.
- The oracle that consumes this anchor: `ReplayPerPropertyDiff` in `src/Aoc.GameServer.Tests` (untracked;
  output `Debugging/output/client_trace_per_property_diff.txt`).
