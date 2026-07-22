#!/usr/bin/env python3
"""
map_pc_v3_blocks.py  -- vendored, self-contained V3 PC content-block mapper.

Purpose
-------
Take the captured PC actor-open payload (`captured_pc_spawn_reassembled.bin`, 608 bytes)
and produce an annotated, deterministic map of every V3 content block:
  * bit range + byte offset + raw hex
  * decoded header / sub-GUID / payload size
  * KNOWN / HYPOTHESIS / UNKNOWN interpretation tags
  * per-block 128-bit FIntrepidNetGUID window scan (localized to the block)

This is the structural reverse-engineering front-end for the first-principles V3
generator. It mirrors (byte-for-byte) the C# `V3BlockSplicer` block walk and the
C++ `decode_content_block` field semantics, so it can be trusted as the oracle.

It does NOT import phase1_parser.py (vendored copy, decoupled from the C++ repo).

Usage
-----
    python map_pc_v3_blocks.py [path/to/captured_pc_spawn_reassembled.bin]
        --markdown out.md        write annotated doc
        --json out.json          write machine-readable map
        --verbose

The decode is driven entirely by reproducing the known C# oracle boundary
(tail_v3_decode.txt: V3 content starts at bit 4011, 17 top-level blocks).
If this script disagrees on the boundary or block count, it prints a hard FAIL.
"""

import sys
import os
import json
import struct
import argparse

# ───────────────────────────────────────────────────────────────────────────
# Bit primitives (LSB-first, UE5 FBitReader semantics)
# ───────────────────────────────────────────────────────────────────────────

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

def read_uint32(data, pos):
    return read_bits_le(data, pos, 32)

def read_fstring(data, pos):
    """Read UE5 FString at bit pos. Returns (str, new_pos) or (None, pos)."""
    raw = read_bits_le(data, pos, 32)
    strlen = raw if raw < 0x80000000 else raw - 0x100000000
    pos += 32
    if strlen == 0:
        return "", pos
    if strlen < 0:
        count = min(-strlen, 4096)
        chars = []
        for _ in range(count):
            c = read_bits_le(data, pos, 16)
            pos += 16
            if c == 0:
                break
            chars.append(chr(c) if c < 128 else '?')
        return ''.join(chars), pos
    elif 0 < strlen <= 4096:
        chars = []
        for _ in range(strlen):
            c = read_bits_le(data, pos, 8)
            pos += 8
            if c == 0:
                break
            chars.append(chr(c & 0x7F))
        return ''.join(chars).rstrip('\x00'), pos
    return None, pos

def serialize_int(data, pos, max_val):
    """UE5 SerializeInt: variable-length encoding in [0, max_val)."""
    if max_val <= 1:
        return 0, pos
    v = 0
    mask = 1
    while (v + mask) < max_val and mask != 0:
        if read_bit(data, pos):
            v |= mask
        pos += 1
        mask <<= 1
    return v, pos

def serialize_int_packed(data, pos, end_pos=None):
    """UE5 SerializeIntPacked (uint64, 7 bits/byte, LSB first).
    Returns (value, new_pos) or (None, pos) on overflow."""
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

def read_guid_128(data, off):
    """Read FIntrepidNetworkGUID: ObjectIdLo(32)+ObjectIdHi(32)+ServerId(32)+Randomizer(32)."""
    obj_lo = read_bits_le(data, off, 32)
    obj_hi = read_bits_le(data, off + 32, 32)
    srv = read_bits_le(data, off + 64, 32)
    rnd = read_bits_le(data, off + 96, 32)
    obj = obj_lo | (obj_hi << 32)
    return obj, srv, rnd

# Captured session GUID window range (from V3BlockSplicer)
CAPTURED_OBJ_MIN = 10341500
CAPTURED_OBJ_MAX = 10341600
CAPTURED_SERVER_ID = 60
GM_COMMAND_LEAF = 485698175673737329  # 0x6BB4F2A1C0C6E511
GM_COMMAND_EXPORT_OBJ = 12928

# ───────────────────────────────────────────────────────────────────────────
# Export-section + SNA skip  (mirrors V3BlockSplicer.FindV3Boundary)
# ───────────────────────────────────────────────────────────────────────────

def skip_export(data, pos, end_pos):
    """Mirror V3BlockSplicer.SkipExport: read IntrepidNetGUID, then flags/outer/name."""
    obj, srv, rnd = read_guid_128(data, pos)
    pos += 128
    if obj == 0:
        return pos
    flags = read_bits_le(data, pos, 8)
    pos += 8
    if flags & 1:
        # has_path: recursive outer GUID
        pos = skip_export(data, pos, end_pos)
        name, pos = read_fstring(data, pos)
        if name is None:
            return pos
        if flags & 4:
            # has_checksum
            pos += 32
    return pos

def find_v3_boundary(data):
    """Reproduce V3BlockSplicer.FindV3Boundary exactly. Returns V3 start bit."""
    pos = 0
    total_bits = len(data) * 8

    # export section
    pos += 1  # bHasRepLayoutExport
    num_guids = read_uint32(data, pos)
    pos += 32
    for i in range(num_guids):
        pos = skip_export(data, pos, total_bits)

    # SNA: 3 x 128-bit GUIDs
    pos += 128 * 3

    # location
    has_loc = read_bit(data, pos); pos += 1
    if has_loc:
        quant = read_bit(data, pos); pos += 1
        if quant:
            bits, pos = serialize_int(data, pos, 25)
            pos += int(bits) * 3

    # rot/scale/vel flags
    pos += 3
    return pos

# ───────────────────────────────────────────────────────────────────────────
# Single content-block decoder  (mirrors V3BlockSplicer block walk + decode_content_block)
# ───────────────────────────────────────────────────────────────────────────

def decode_content_block(data, pos, end_pos):
    """Decode one content block. Returns (header_dict, payload_start, payload_bits, next_pos).

    Header bits:
      bHasRepLayout (1) + bIsChannelActor (1)
      if bIsChannelActor:
          payload size via SIP (if bHasRepLayout) else to end
      else (sub-object):
          subGuid SIP(64)
          if subGuid == 0: payload size via SIP if bHasRepLayout else to end
          else:
              if S>C: bStablyNamed(1); if not stably: classGuid SIP(64)
              payload size via SIP if bHasRepLayout else to end
    """
    start = pos
    b_has_rep = read_bit(data, pos); pos += 1
    b_is_actor = read_bit(data, pos); pos += 1
    hdr = {'has_rep': b_has_rep, 'is_actor': b_is_actor}

    if b_is_actor:
        # actor-root / end-marker: ALWAYS read SIP payload size (even if has_rep=0)
        n, p = serialize_int_packed(data, pos, end_pos)
        if n is None:
            return hdr, pos, 0, pos, 'BLOCK_TRUNCATED'
        pos = p
        payload_bits = int(n)
        next_pos = pos + payload_bits
        return hdr, pos, payload_bits, next_pos, None

    # sub-object
    sub_guid, p = serialize_int_packed(data, pos, end_pos)
    if sub_guid is None:
        return hdr, pos, 0, pos, 'BLOCK_TRUNCATED'
    pos = p
    sub_value = sub_guid >> 1 if sub_guid else 0
    hdr['sub_guid'] = sub_guid
    hdr['sub_value'] = sub_value
    hdr['dynamic'] = bool(sub_guid & 1)

    b_stably = read_bit(data, pos); pos += 1
    hdr['stably_named'] = bool(b_stably)

    if b_has_rep:
        # WriteV3SubObjectStablyNamed: subGuid + bStablyNamed, NO payload field.
        # The RepLayout payload is implicit / referenced elsewhere; the next block
        # follows immediately (confirmed by tail_v3_decode.txt block[9]).
        payload_bits = 0
        next_pos = pos
        return hdr, pos, payload_bits, next_pos, None

    # WriteV3SubObjectCreationDynamic: bIsDynamic + optional classObjId + bHasPayload + SIP payload
    b_dyn = read_bit(data, pos); pos += 1
    hdr['is_dynamic'] = bool(b_dyn)
    if b_dyn:
        class_guid, p = serialize_int_packed(data, pos, end_pos)
        if class_guid is None:
            return hdr, pos, 0, pos, 'BLOCK_TRUNCATED'
        pos = p
        hdr['class_guid'] = class_guid
        hdr['class_value'] = class_guid >> 1 if class_guid else 0

    b_has_payload = read_bit(data, pos); pos += 1
    hdr['has_payload'] = bool(b_has_payload)
    if b_has_payload:
        n, p = serialize_int_packed(data, pos, end_pos)
        if n is None:
            return hdr, pos, 0, pos, 'BLOCK_TRUNCATED'
        pos = p
        payload_bits = int(n)
        next_pos = pos + payload_bits
    else:
        payload_bits = 0
        next_pos = pos
    return hdr, pos, payload_bits, next_pos, None

def walk_blocks(data, start_bit, end_bit):
    """Walk top-level V3 content blocks. Returns list of block dicts."""
    pos = start_bit
    blocks = []
    idx = 0
    while pos < end_bit:
        # need at least 2 header bits + room
        if end_bit - pos < 3:
            break
        hdr, payload_start, payload_bits, next_pos, err = decode_content_block(data, pos, end_bit)
        if err == 'BLOCK_TRUNCATED':
            blocks.append({
                'index': idx, 'start_bit': pos, 'end_bit': pos,
                'payload_start_bit': pos, 'payload_end_bit': pos,
                'header': hdr, 'payload_bits': 0, 'error': 'truncated',
            })
            break
        blk = {
            'index': idx,
            'start_bit': pos,
            'payload_start_bit': payload_start,
            'payload_end_bit': next_pos,
            'end_bit': next_pos,
            'header': hdr,
            'payload_bits': payload_bits,
        }
        blocks.append(blk)
        if next_pos <= pos:
            break
        pos = next_pos
        idx += 1

    # Drop a trailing degenerate fragment (< 3 bits, no payload) produced when the
    # walk reaches end-of-buffer exactly on a block boundary.
    while blocks and ((blocks[-1]['end_bit'] - blocks[-1]['start_bit'] < 3
            and blocks[-1].get('payload_bits', 0) == 0) or blocks[-1].get('error') == 'truncated'):
        blocks.pop()
    return blocks

# ───────────────────────────────────────────────────────────────────────────
# GUID window scan within a bit range
# ───────────────────────────────────────────────────────────────────────────

def scan_guids(data, start_bit, end_bit):
    """Scan [start_bit, end_bit) for 128-bit FIntrepidNetworkGUID windows of interest."""
    found = []
    total = len(data) * 8
    off = start_bit
    while off + 128 <= end_bit and off + 128 <= total:
        obj, srv, rnd = read_guid_128(data, off)
        tag = None
        if srv == CAPTURED_SERVER_ID and CAPTURED_OBJ_MIN <= obj <= CAPTURED_OBJ_MAX:
            tag = 'CAPTURED_SESSION_GUID'
        elif obj == GM_COMMAND_LEAF and srv == 0:
            tag = 'GM_COMMAND_LEAF'
        if tag:
            found.append({'bit': off, 'object_id': obj, 'server_id': srv,
                          'randomizer': rnd, 'tag': tag})
        off += 1
    return found

# ───────────────────────────────────────────────────────────────────────────
# Interpretation (KNOWN / HYPOTHESIS / UNKNOWN) for the 17-block PC layout
# ───────────────────────────────────────────────────────────────────────────

# Empirical structural tags derived from prior decode + AssetRegistry NativeComponents=8.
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
    10: ("Nested V3 block group [1][1] -> recurses to inner blocks", "KNOWN"),
    11: ("Replicated sub-object / property group", "UNKNOWN"),
    12: ("Replicated sub-object / property group", "UNKNOWN"),
    13: ("PlayerState link (handle 13, ClientRestart)", "HYPOTHESIS"),
    14: ("Replicated sub-object / property group", "UNKNOWN"),
    15: ("Replicated sub-object / property group", "UNKNOWN"),
    16: ("Trailing sub-object / export tail", "UNKNOWN"),
}

def hex_of(data, start_bit, end_bit):
    """Return hex string for the bit range, realigned to byte 0."""
    num_bits = end_bit - start_bit
    out = bytearray((num_bits + 7) // 8)
    for i in range(num_bits):
        sb = start_bit + i
        byte_idx = sb >> 3
        if byte_idx < len(data) and ((data[byte_idx] >> (sb & 7)) & 1):
            out[i >> 3] |= 1 << (i & 7)
    return out.hex()

# ───────────────────────────────────────────────────────────────────────────
# Main
# ───────────────────────────────────────────────────────────────────────────

def main():
    ap = argparse.ArgumentParser()
    default_fixture = os.path.join(
        os.path.dirname(__file__), "..", "..", "Aoc.GameServer.Tests", "Resources",
        "captured_pc_spawn_reassembled.bin")
    ap.add_argument("fixture", nargs="?", default=default_fixture)
    ap.add_argument("--markdown", default=None)
    ap.add_argument("--json", default=None)
    ap.add_argument("--verbose", action="store_true")
    args = ap.parse_args()

    if not os.path.exists(args.fixture):
        print(f"FIXTURE NOT FOUND: {args.fixture}", file=sys.stderr)
        sys.exit(2)

    with open(args.fixture, "rb") as f:
        data = f.read()

    total_bits = len(data) * 8

    # Boundary
    v3_start = find_v3_boundary(data)
    v3_end = total_bits

    # Oracle check: tail_v3_decode.txt says V3 starts at bit 4011
    ORACLE_V3_START = 4011
    if v3_start != ORACLE_V3_START:
        print(f"[FAIL] V3 boundary = {v3_start}, expected oracle {ORACLE_V3_START}")
        sys.exit(3)

    blocks = walk_blocks(data, v3_start, v3_end)

    # Oracle check: 17 top-level blocks
    ORACLE_BLOCK_COUNT = 17
    # Count non-truncated; if last is end-marker it still counts as a block
    if len(blocks) != ORACLE_BLOCK_COUNT:
        print(f"[FAIL] block count = {len(blocks)}, expected oracle {ORACLE_BLOCK_COUNT}")
        sys.exit(4)

    print(f"OK  fixture={os.path.basename(args.fixture)} size={len(data)}B "
          f"v3_start={v3_start} blocks={len(blocks)}")

    # Annotate + GUID scan
    for blk in blocks:
        interp, status = BLOCK_INTERP.get(blk['index'], ("(unmapped)", "UNKNOWN"))
        blk['interpretation'] = interp
        blk['interpretation_status'] = status
        blk['byte_range'] = (blk['start_bit'] >> 3, (blk['end_bit'] + 7) >> 3)
        blk['payload_hex'] = hex_of(data, blk['payload_start_bit'], blk['payload_end_bit'])
        blk['guids'] = scan_guids(data, blk['start_bit'], blk['end_bit'])

        # Recurse into block 10 ([1][1]) — actor-root WITH layout containing inner V3 blocks.
        # The inner block stream starts 2 bits into the payload (the outer content
        # block carries a 2-bit prefix before the nested stream — confirmed against
        # tail_v3_decode.txt inner_block offsets).
        if blk['index'] == 10 and blk['header'].get('is_actor') and blk['header'].get('has_rep') and blk['payload_bits'] > 0:
            inner = walk_blocks(data, blk['payload_start_bit'] + 2, blk['payload_end_bit'])
            for ib in inner:
                ib['interpretation'] = "(nested [1][1] inner block)"
                ib['interpretation_status'] = "UNKNOWN"
                ib['byte_range'] = (ib['start_bit'] >> 3, (ib['end_bit'] + 7) >> 3)
                ib['payload_hex'] = hex_of(data, ib.get('payload_start_bit', ib['start_bit']), ib['payload_end_bit'])
                ib['guids'] = scan_guids(data, ib['start_bit'], ib['end_bit'])
            blk['inner_blocks'] = inner

        if args.verbose:
            print(f"  block {blk['index']:2d}: bits [{blk['start_bit']:5d}..{blk['end_bit']:5d}] "
                  f"payload={blk['payload_bits']:5d}b  {status:9s} {interp}")

    # JSON output
    if args.json:
        with open(args.json, "w") as f:
            json.dump({
                'fixture': os.path.basename(args.fixture),
                'size_bytes': len(data),
                'v3_start_bit': v3_start,
                'block_count': len(blocks),
                'blocks': blocks,
            }, f, indent=2)
        print(f"wrote {args.json}")

    # Markdown output
    if args.markdown:
        write_markdown(args.markdown, data, v3_start, blocks)

    return blocks

def write_markdown(path, data, v3_start, blocks):
    L = []
    L.append("# PC V3 Block Map — `captured_pc_spawn_reassembled.bin`\n")
    L.append("> Auto-generated by `map_pc_v3_blocks.py`. Oracle-verified: V3 stream "
             "starts at **bit %d**, **%d** top-level content blocks.\n" % (v3_start, len(blocks)))
    L.append("> This file is the structural front-end for the first-principles V3 "
             "generator (no captured-tail replay). Each block is a unit the generator "
             "must emit independently.\n")

    L.append("## Block table\n")
    L.append("| # | bits [start..end] | bytes | payload bits | header "
             "(has_rep/is_actor/sub_guid) | status | interpretation |")
    L.append("|---|-------------------|-------|--------------|------------------------|--------|----------------|")
    for b in blocks:
        h = b['header']
        if h.get('is_actor'):
            head = f"rep={int(h['has_rep'])} actor=1"
        else:
            head = f"rep={int(h['has_rep'])} actor=0 sub={h.get('sub_value', 0)}"
        br = b['byte_range']
        L.append(f"| {b['index']} | {b['start_bit']}..{b['end_bit']} | "
                 f"{br[0]}..{br[1]} | {b['payload_bits']} | {head} | "
                 f"{b['interpretation_status']} | {b['interpretation']} |")
    L.append("")

    # Per-block detail
    L.append("## Block detail\n")
    for b in blocks:
        L.append(f"### Block {b['index']} — {b['interpretation_status']}\n")
        L.append(f"- **Bit range:** `{b['start_bit']}..{b['end_bit']}` "
                 f"(payload `{b['payload_start_bit']}..{b['payload_end_bit']}`, "
                 f"{b['payload_bits']} bits)")
        L.append(f"- **Byte range:** `{b['byte_range'][0]}..{b['byte_range'][1]}`")
        L.append(f"- **Header:** `{b['header']}`")
        L.append(f"- **Interpretation:** {b['interpretation']}")
        if b['payload_hex']:
            L.append(f"- **Payload hex:** `{b['payload_hex'][:256]}`"
                     f"{'…' if len(b['payload_hex']) > 256 else ''}")
        if b['guids']:
            L.append("- **GUID windows:**")
            for g in b['guids']:
                L.append(f"  - bit {g['bit']}: obj={g['object_id']} srv={g['server_id']} "
                         f"rnd={g['randomizer']} → `{g['tag']}`")
        if 'inner_blocks' in b:
            L.append(f"- **Nested inner blocks ({len(b['inner_blocks'])}):**")
            for ib in b['inner_blocks']:
                L.append(f"  - inner {ib['index']}: bits {ib['start_bit']}..{ib['end_bit']} "
                         f"payload {ib['payload_bits']}b, header `{ib['header']}`, "
                         f"guids={len(ib['guids'])}")
        L.append("")

    # Open questions
    L.append("## Open questions\n")
    L.append("- Blocks 8, 9, 11–16 are UNKNOWN / HYPOTHESIS: their RepLayout field "
             "handles must be recovered from live-client `NetTraffic` logs to generate "
             "them from scratch (the generator's end goal). See the actor-channel "
             "payload model in `AOC-GAME-PACKET-STRUCTURE.md` (Category A: property "
             "replication, B: RPC, C: content-block subobjects).")
    L.append("- Block 10 is a nested V3 group (`[1][1]`); it recurses to inner blocks. "
             "The inner block count/role is TBD.")
    L.append("- Block 13 carries the PlayerState link (handle 13, `ClientRestart` RPC, "
             "Category B). The generator must mint a fresh PlayerState GUID and rewrite "
             "this window.")
    L.append("- The 8 leading blocks (0–7) align with `AoCPlayerControllerBP` "
             "`NativeComponents: 8` in `AssetRegistry.json`. This is corroborated by the "
             "UE actor-channel subobject model: a replicated actor's component subobjects "
             "are written as Content Blocks (Category C) — each leading block is a "
             "`WriteV3SubObjectCreationDynamic` component header with no payload. "
             "Hypothesis, not yet confirmed by property names.\n")

    L.append("## Change log\n")
    L.append("- Generated by `map_pc_v3_blocks.py` (vendored, oracle-verified at "
             "V3 start bit 4011 / 17 blocks).\n")

    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(L))
    print(f"wrote {path}")

if __name__ == "__main__":
    main()
