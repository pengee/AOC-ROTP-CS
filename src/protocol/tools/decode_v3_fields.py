#!/usr/bin/env python3
"""
decode_v3_fields.py  -- vendored, self-contained V3 field-stream decoder.

Extends the block mapper (map_pc_v3_blocks.py) one level deeper: for each V3
content block that carries a payload, decode the INNER field stream into
individual (handle, size, raw_value) tuples. This is the structural bridge
between the oracle-verified block map and the first-principles generator.

The inner V3 property/RPC field-loop encoding (confirmed from PossessionBunch.cs
and ActorBuilderTests.cs:154) is the AOC-intrepid format:

      SerializeInt(handle, 4096)   # 13-bit adaptive handle width
      1-bit advance                # consumed by the dispatcher
      SIP(field_index)             # e.g. 1 = first param
      SIP(sub_reader_size)         # payload size in bits
      value = sub_reader_size bits
      SIP(0)                       # field-loop terminator

This script extracts the leading 13-bit handle from every PROPERTY-STREAM block
(`is_actor=0`); value sizes are type-determined (no prefix) and require the IDB
property table. Blocks with `is_actor=1` are actor/sub-object channel opens
(SerializeNewActor), not property streams.

It does NOT import phase1_parser.py (vendored, decoupled from the C++ repo).
Output: machine-readable JSON (--json) and a Markdown field map (--markdown).

Usage:
    python decode_v3_fields.py [fixture.bin] --json out.json --markdown out.md
"""

import sys
import os
import json
import argparse

# Vendored bit primitives (mirror map_pc_v3_blocks.py)
def read_bit(data, pos):
    byte_idx = pos >> 3
    if byte_idx >= len(data):
        return 0
    return (data[byte_idx] >> (pos & 7)) & 1

def read_bits_le(data, off, n):
    v = 0
    for i in range(n):
        bp = off + i
        byte_idx = bp >> 3
        if byte_idx < len(data):
            v |= ((data[byte_idx] >> (bp & 7)) & 1) << i
    return v

def serialize_int_packed(data, pos, end_pos=None):
    """SIP: 7 bits/byte, LSB-first, terminator in low bit. Returns (val, new_pos) or (None, pos)."""
    v = 0
    shift = 0
    for _ in range(10):
        if end_pos is not None and pos + 8 > end_pos:
            return None, pos
        byte_val = read_bits_le(data, pos, 8)
        pos += 8
        v |= ((byte_val >> 1) & 0x7F) << shift
        if not (byte_val & 1):
            break
        shift += 7
    return v, pos

def serialize_int(data, pos, max_val, end_pos=None):
    """UE5 SerializeInt: adaptive bit count in [0, max_val)."""
    if max_val <= 1:
        return 0, pos
    v = 0
    mask = 1
    while (v + mask) < max_val and mask != 0:
        if end_pos is not None and pos + 1 > end_pos:
            return None, pos
        if read_bit(data, pos):
            v |= mask
        pos += 1
        mask <<= 1
    return v, pos

def hex_of(data, start_bit, end_bit):
    num_bits = end_bit - start_bit
    out = bytearray((num_bits + 7) // 8)
    for i in range(num_bits):
        sb = start_bit + i
        byte_idx = sb >> 3
        if byte_idx < len(data) and ((data[byte_idx] >> (sb & 7)) & 1):
            out[i >> 3] |= 1 << (i & 7)
    return out.hex()

# The AOC V3 property/RPC field-loop ALWAYS encodes the handle with
# SerializeInt(handle, 4096) — i.e. a 13-bit adaptive width. Confirmed by
# PossessionBunch.cs (HandleMax = 4096) and ActorBuilderTests.cs:154
# (SerializeInt(45, 4096)). The modern field-loop value sizes are type-determined
# (no size prefix), so only the leading handle is recoverable from the fixture.
HANDLE_MAX = 4096

# Candidate MAX values kept for DIAGNOSTIC comparison only (to detect if a block
# was encoded with a different width). The authoritative reading uses HANDLE_MAX.
HANDLE_MAX_CANDIDATES = [256, 1024, 4096]

# Known handles from prior RE (property_update_bunch_builder.cpp / AGENTS.md).
KNOWN_HANDLES = {
    13: "PlayerState link (ClientRestart/APlayerController)",
    45: "ClientRestart RPC (APawn* NewPawn)",
    173: "ClientInitContext",
}

# Empirical structural interpretation for the 17-block PC layout (mirrors
# map_pc_v3_blocks.py BLOCK_INTERP).
BLOCK_INTERP = {
    0:  ("NativeComponent slot 0 (root transform / scene comp)", "HYPOTHESIS"),
    1:  ("NativeComponent slot 1", "HYPOTHESIS"),
    2:  ("NativeComponent slot 2", "HYPOTHESIS"),
    3:  ("NativeComponent slot 3", "HYPOTHESIS"),
    4:  ("NativeComponent slot 4", "HYPOTHESIS"),
    5:  ("NativeComponent slot 5", "HYPOTHESIS"),
    6:  ("NativeComponent slot 6", "HYPOTHESIS"),
    7:  ("NativeComponent slot 7 (8 native components total)", "HYPOTHESIS"),
    8:  ("Replicated sub-object / property group", "UNKNOWN"),
    9:  ("Replicated sub-object / property group", "UNKNOWN"),
    10: ("Nested V3 block group [1][1] -> 6 inner content blocks (sub-object/actor opens)", "KNOWN"),
    11: ("Replicated sub-object / property group", "UNKNOWN"),
    12: ("Replicated sub-object / property group", "UNKNOWN"),
    13: ("PlayerState link (handle 13, ClientRestart)", "HYPOTHESIS"),
    14: ("Replicated sub-object / property group", "UNKNOWN"),
    15: ("Replicated sub-object / property group", "UNKNOWN"),
    16: ("Trailing sub-object / export tail", "UNKNOWN"),
}

# Inner property-value sizes are type-determined by the RepLayout and CANNOT be
# recovered from the fixture alone — they require the IDB property table (Step 3).
# So fixture-only decoding recovers the HANDLE STREAM (leading handle per block),
# and value sizes are marked IDB-dependent.


def my_serialize_int(data, pos, max_val, end):
    """UE5 SerializeInt: adaptive bit count in [0, max_val). Returns (val, new_pos) or (None, pos)."""
    if max_val <= 1:
        return 0, pos
    v = 0
    mask = 1
    while (v + mask) < max_val and mask != 0:
        if pos >= end:
            return None, pos
        if read_bit(data, pos):
            v |= mask
        pos += 1
        mask <<= 1
    return v, pos


def extract_leading_handle(data, payload_start, payload_end):
    """Extract the leading SerializeInt(handle, 4096) from a payload.

    AOC's modern V3 field-loop encodes every handle as SerializeInt(handle, 4096)
    (13-bit adaptive width, confirmed by PossessionBunch.cs:140 +
    ActorBuilderTests.cs:154). We read authoritatively at HANDLE_MAX=4096 and keep
    the other candidate widths only for DIAGNOSTIC comparison (to flag blocks whose
    bits do not match the 13-bit assumption).

    Returns dict with the authoritative handle, the 13-bit value-start bit, remaining
    bits, and the per-candidate diagnostic comparison. Value sizes require the IDB
    (not recoverable here).
    """
    out = {'candidates': [], 'handle_max': HANDLE_MAX, 'handle': None,
           'handle_name': None, 'value_start_bit': None, 'remaining_bits': None}
    for mv in HANDLE_MAX_CANDIDATES:
        pos = payload_start
        h, p = my_serialize_int(data, pos, mv, payload_end)
        if h is None:
            out['candidates'].append({'max': mv, 'handle': None, 'handle_bits': None,
                                      'value_start_bit': None, 'remaining_bits': None})
            continue
        rem = payload_end - p
        out['candidates'].append({
            'max': mv, 'handle': h, 'handle_name': KNOWN_HANDLES.get(h, "UNKNOWN"),
            'handle_bits': p - pos, 'value_start_bit': p, 'remaining_bits': rem,
        })
    # Authoritative reading at HANDLE_MAX (4096).
    auth = next((c for c in out['candidates'] if c['max'] == HANDLE_MAX), None)
    if auth is not None and auth['handle'] is not None:
        out['handle'] = auth['handle']
        out['handle_name'] = auth['handle_name']
        out['value_start_bit'] = auth['value_start_bit']
        out['remaining_bits'] = auth['remaining_bits']
    return out


def main():
    ap = argparse.ArgumentParser()
    default_fixture = os.path.join(
        os.path.dirname(__file__), "..", "..", "Aoc.GameServer.Tests", "Resources",
        "captured_pc_spawn_reassembled.bin")
    ap.add_argument("fixture", nargs="?", default=default_fixture)
    ap.add_argument("--json", default=None)
    ap.add_argument("--markdown", default=None)
    args = ap.parse_args()

    if not os.path.exists(args.fixture):
        print(f"FIXTURE NOT FOUND: {args.fixture}", file=sys.stderr)
        sys.exit(2)

    with open(args.fixture, "rb") as f:
        data = f.read()

    # Reuse the block mapper's boundary + walk
    sys.path.insert(0, os.path.dirname(__file__))
    import map_pc_v3_blocks as mb
    v3_start = mb.find_v3_boundary(data)
    blocks = mb.walk_blocks(data, v3_start, len(data) * 8)
    if len(blocks) != 17:
        print(f"[WARN] block count = {len(blocks)}, expected 17 (oracle)", file=sys.stderr)

    out_blocks = []
    for b in blocks:
        interp, status = BLOCK_INTERP.get(b['index'], ("UNKNOWN", "UNKNOWN"))
        entry = {
            'index': b['index'],
            'start_bit': b['start_bit'],
            'end_bit': b['end_bit'],
            'header': b['header'],
            'payload_bits': b['payload_bits'],
            'interpretation': interp,
            'interpretation_status': status,
        }
        # Classify the block by its channel header.
        is_actor = bool(b['header'].get('is_actor'))
        if is_actor:
            entry['block_kind'] = 'actor_channel_open'
        else:
            entry['block_kind'] = 'property_stream'

        if b['payload_bits'] > 0 and b['index'] != 10:
            if is_actor:
                # Actor/sub-object channel open: payload is SerializeNewActor,
                # NOT a property stream. Capture the leading NetGUID/export bits
                # but do NOT label them as a property handle.
                entry['leading_handle'] = None
                entry['note'] = ('actor channel open (SerializeNewActor); '
                                'leading bits are NetGUID/export index, not a RepIndex')
            else:
                # True property stream: extract the leading SerializeInt(handle).
                # Value size requires the IDB RepLayout type map (Step 3).
                h = extract_leading_handle(data, b['payload_start_bit'], b['payload_end_bit'])
                entry['leading_handle'] = h['handle']
                entry['leading_handle_name'] = h.get('handle_name')
                entry['handle_max'] = h['handle_max']
                entry['value_start_bit'] = h['value_start_bit']
                entry['value_remaining_bits'] = h['remaining_bits']
                entry['handle_candidates'] = h['candidates']
        else:
            entry['leading_handle'] = None
        out_blocks.append(entry)

    # Also decode block 10's inner blocks (nested V3 group). These inner blocks
    # are themselves actor-channel opens (is_actor=1), NOT property streams.
    for b in blocks:
        if b['index'] == 10 and b['payload_bits'] > 0:
            inner = mb.walk_blocks(data, b['payload_start_bit'] + 2, b['payload_end_bit'])
            inner_entries = []
            for ib in inner:
                ie = {'index': ib['index'], 'header': ib['header'],
                      'payload_bits': ib['payload_bits'],
                      'block_kind': 'actor_channel_open' if ib['header'].get('is_actor') else 'property_stream'}
                if ib['payload_bits'] > 0 and not ib['header'].get('is_actor'):
                    h = extract_leading_handle(data, ib['payload_start_bit'], ib['payload_end_bit'])
                    ie['leading_handle'] = h['handle']
                    ie['leading_handle_name'] = h.get('handle_name')
                    ie['handle_max'] = h['recommended_max']
                    ie['value_remaining_bits'] = h['remaining_bits']
                else:
                    ie['leading_handle'] = None
                inner_entries.append(ie)
            entry = next((e for e in out_blocks if e['index'] == 10), None)
            if entry:
                entry['inner_blocks'] = inner_entries

    if args.json:
        with open(args.json, "w") as f:
            json.dump({'fixture': os.path.basename(args.fixture),
                       'v3_start_bit': v3_start, 'blocks': out_blocks}, f, indent=2)
        print(f"wrote {args.json}")

    if args.markdown:
        write_markdown(args.markdown, args.fixture, v3_start, out_blocks)

    # Console summary
    print(f"OK fixture={os.path.basename(args.fixture)} v3_start={v3_start} blocks={len(blocks)}")
    for e in out_blocks:
        if e['payload_bits'] > 0 and e['index'] != 10:
            if e.get('block_kind') == 'property_stream':
                rem = e.get('value_remaining_bits', '?')
                print(f"  block {e['index']:2d} [prop]: handle={e['leading_handle']} "
                       f"({e.get('leading_handle_name')}) value_rem={rem}b")
            else:
                print(f"  block {e['index']:2d} [actor-open]: "
                      f"SerializeNewActor, not a property stream")
    print("  (block 10 = nested container; value sizes require IDB RepLayout type map)")


def write_markdown(path, fixture, v3_start, out_blocks):
    L = []
    L.append("# PC V3 Field Map — `captured_pc_spawn_reassembled.bin`\n")
    L.append("> Auto-generated by `decode_v3_fields.py`. Consumes the oracle-verified 17-block\n"
             "V3 map (`map_pc_v3_blocks.py`) and decodes each block's inner field stream.\n")
    L.append("> **Fixture-only decode limitation:** AoC's modern V3 property stream encodes each\n"
             "field as `SerializeInt(handle, MAX)` followed by a **type-sized value with NO size\n"
             "prefix** (per `property_update_bunch_builder.cpp` MODERN path). The value's bit\n"
             "width is determined by the property's type in the class RepLayout, which is only\n"
             "recoverable from the IDB (`ida_recover_pc_repindex.py`). So this map recovers the\n"
             "**leading property handle** of each PROPERTY-STREAM block (`is_actor=0`); value\n"
             "boundaries are marked IDB-dependent and resolved separately.\n")
    L.append("> **Block kind matters:** blocks with `is_actor=1` in their channel header are\n"
             "ACTOR/SUB-OBJECT channel opens (SerializeNewActor), NOT property streams. Their\n"
             "leading bits are NetGUID/export indices, not RepIndexes. Only `is_actor=0` blocks\n"
             "carry replicated property data.\n")
    L.append("> Leading handles use `SerializeInt(handle, 4096)` (13-bit adaptive width), "
             "confirmed by `PossessionBunch.cs:140` and `ActorBuilderTests.cs:154`.\n")
    for e in out_blocks:
        L.append(f"## Block {e['index']} — {e.get('interpretation_status')}\n")
        L.append(f"- **Bit range:** `{e['start_bit']}..{e['end_bit']}`  "
                 f"payload {e['payload_bits']} bits")
        L.append(f"- **Interpretation:** {e.get('interpretation')}")
        if e['payload_bits'] == 0:
            L.append("- **Payload:** none (component/subobject header only)\n")
            continue
        if e.get('block_kind') == 'actor_channel_open':
            L.append("- **Payload:** ACTOR/SUB-OBJECT channel open (SerializeNewActor). "
                     "Leading bits are NetGUID/export index — NOT a property RepIndex. "
                     "Decoded separately as a nested actor spawn.\n")
            if e.get('note'):
                L.append(f"  - {e['note']}")
            L.append("")
            continue
        if e['index'] == 10:
            L.append("- **Payload:** nested V3 content-block group `[1][1]` containing **6 inner\n"
                     "content blocks** (each an actor/sub-object channel open or header), NOT a flat\n"
                     "property field-loop. The possession commands (handles 45/173/13) live in the\n"
                     "SEPARATE `captured_pc_tail_bytes.bin` bunch, not here. See its `inner_blocks`.\n")
            if 'inner_blocks' in e:
                for ib in e['inner_blocks']:
                    kind = ib.get('block_kind', 'actor_channel_open')
                    if ib['payload_bits'] > 0 and kind == 'property_stream':
                        L.append(f"  - inner {ib['index']} [prop]: handle="
                                 f"{ib.get('leading_handle')} "
                                 f"({ib.get('leading_handle_name','UNKNOWN')}), "
                                 f"{ib.get('value_remaining_bits')}b value (IDB-dependent)")
                    else:
                        L.append(f"  - inner {ib['index']}: actor-channel open "
                                 f"(SerializeNewActor) / header only")
            L.append("")
            continue
        if e['index'] == 11:
            L.append("- **Payload:** 1 bit (`0`) — single-bit flag or property-stream "
                     "terminator; no leading handle.\n")
            continue
        lh = e.get('leading_handle')
        L.append(f"- **Leading property handle:** `{lh}` "
                 f"({e.get('leading_handle_name', 'UNKNOWN')})  "
                 f"[MAX={e.get('handle_max')}, value starts at bit {e.get('value_start_bit')}, "
                 f"{e.get('value_remaining_bits')}b remain — IDB-dependent]")
        L.append("")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(L))
    print(f"wrote {path}")


if __name__ == "__main__":
    main()
