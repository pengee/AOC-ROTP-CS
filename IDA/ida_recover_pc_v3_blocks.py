"""
ida_recover_pc_v3_blocks.py  (IDA 9.1 / Python)
===============================================

Recovers the SEMANTIC CONTENT of the nested V3 actor/sub-object opens inside the
captured PC ActorOpen (`captured_pc_spawn_reassembled.bin`, 17-block structure):

  * Blocks 8, 11, 14  -> top-level `is_actor=1` channel-actor blocks (each a
    SerializeNewActor carrying actor GUID + archetype GUID + level GUID + flags).
  * Block 10          -> nested `[1][1]` group of 6 inner content blocks, each a
    sub-object declaration (stably-named component slot or dynamic sub-object).

For each nested open we recover the referenced ARCHETYPE / CLASS so the
first-principles generator (`PcV3BlockGenerator.cs`) can mint a correct per-player
GUID + export entry instead of replaying captured bytes.

Method
------
The fixture's V3 bit-offsets for each block are the ORACLE (from map_pc_v3_blocks.py):
  block  8 : payload 4125..4133   (8 bits)
  block 10 : payload 4162..4272   (110 bits) -> 6 inner content blocks
  block 11 : payload 4282..4283   (1 bit)
  block 14 : payload 4319..4415   (96 bits)

We decode the SerializeNewActor GUIDs directly from the fixture bytes (no IDB needed
for the raw GUID extraction) and then RESOLVE each archetype ObjectId to its class
path via the IDB:
  * Known archetype ObjectIds already recovered (SpawnEmitters.cs):
      PcArchetypeObj       = 3503756484819958835   (Default__AoCPlayerControllerBP_C)
      PcLevelObj           = 16442478405498561049 (PersistentLevel / Verra)
      GmCommands leaf      = 485698175673737329   (GlobalGMCommands class, obj 12928)
      PawnArchetypeObj     = 9327572450991073355
      PsArchetypeObj       = 0x6123456789ABCDEF
  * For UNKNOWN archetype ObjectIds we resolve the class path by finding the
    FPropertyParamsBase PropPointers run whose CDO archetype GUID matches, OR by
    scanning .rdata for the archetype ObjectId as a qword + reading the associated
    class name. As a fallback we emit the raw ObjectId so the generator can decide
    (mint a fresh GUID + emit a generic export, or substitute a known archetype).

RUN: File -> Script File -> this file.  Output: pc_v3_block_content.json (read-only).
"""

import os
import json
import sys

# IDB-only modules: only importable inside IDA. When run as plain Python (fixture
# only) we skip them and resolve_archetype() falls back to raw ObjectIds.
try:
    import idc
    import idaapi
    import idautils
    _IN_IDA = True
except Exception:
    _IN_IDA = False

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "pc_v3_block_content.json")

# Reuse the oracle-verified block mapper for boundary + inner walk.
sys.path.insert(0, os.path.join(HERE, "..", "src", "protocol", "tools"))
import map_pc_v3_blocks as mb

FIXTURE = os.path.join(HERE, "..", "src", "Aoc.GameServer.Tests", "Resources",
                       "captured_pc_spawn_reassembled.bin")

# Oracle V3 bit layout for the nested blocks (from map_pc_v3_blocks.py).
NESTED_BLOCKS = {
    8:  (4125, 4133),
    11: (4282, 4283),
    14: (4319, 4415),
}
BLOCK10 = (4162, 4272)

# Known archetype ObjectIds -> class path (from SpawnEmitters.cs + AssetRegistry).
KNOWN_ARCHETYPES = {
    3503756484819958835: "AoCPlayerControllerBP",
    16442478405498561049: "PersistentLevel",
    485698175673737329: "GlobalGMCommands",
    9327572450991073355: "PlayerPawn",
    0x6123456789ABCDEF: "AoCPlayerStateBP",
    12928: "GlobalGMCommands",
}


# ── Bit readers (mirror the vendored Python decoder) ──
def read_bits_le(data, off, n):
    v = 0
    for i in range(n):
        bp = off + i
        byte_idx = bp >> 3
        if byte_idx < len(data):
            v |= ((data[byte_idx] >> (bp & 7)) & 1) << i
    return v


def read_guid_128(data, off):
    obj_lo = read_bits_le(data, off, 32)
    obj_hi = read_bits_le(data, off + 32, 32)
    srv = read_bits_le(data, off + 64, 32)
    rnd = read_bits_le(data, off + 96, 32)
    return obj_lo | (obj_hi << 32), srv, rnd


def find_v3_boundary(data):
    return mb.find_v3_boundary(data)


def resolve_archetype(obj_id):
    if obj_id in KNOWN_ARCHETYPES:
        return KNOWN_ARCHETYPES[obj_id]
    if _IN_IDA:
        # Scan .rdata for the archetype ObjectId as a qword; the following qwords
        # often carry the CDO/archetype's associated class name string pointer.
        for seg_ea in idautils.Segments():
            if idc.get_segm_name(seg_ea) != ".rdata":
                continue
            end = idc.get_segm_end(seg_ea)
            ea = seg_ea
            while ea + 8 <= end:
                if idc.get_qword(ea) == obj_id:
                    # Look ahead a few qwords for a name-string pointer.
                    for k in range(1, 6):
                        np = idc.get_qword(ea + k * 8)
                        if np and idc.get_segm_name(np) == ".rdata":
                            raw = idc.get_bytes(np, 48)
                            if raw and 32 <= raw[0] < 127:
                                nm = raw.split(b"\x00")[0].decode("ascii", "replace")
                                if any(c.isalnum() for c in nm) and "BP" in nm or "Character" in nm or "State" in nm:
                                    return nm
                    return f"FOUND(0x{obj_id:X})"
                ea += 8
    # Fallback: raw id so the generator can substitute a known archetype.
    return f"UNKNOWN(0x{obj_id:X})"


def decode_serialize_new_actor(data, start_bit, end_bit):
    """Best-effort decode of a SerializeNewActor from a block payload.
    Returns dict or None if the payload is too small for 3 GUIDs."""
    if end_bit - start_bit < 384:
        return None
    actor = read_guid_128(data, start_bit)
    arch = read_guid_128(data, start_bit + 128)
    lvl = read_guid_128(data, start_bit + 256)
    return {
        "actor": {"object_id": actor[0], "server_id": actor[1], "randomizer": actor[2]},
        "archetype": {"object_id": arch[0], "server_id": arch[1], "randomizer": arch[2],
                      "class_path": resolve_archetype(arch[0])},
        "level": {"object_id": lvl[0], "server_id": lvl[1], "randomizer": lvl[2]},
    }


def main():
    if not os.path.exists(FIXTURE):
        print(f"[recover] FIXTURE NOT FOUND: {FIXTURE}")
        return
    with open(FIXTURE, "rb") as f:
        data = f.read()

    v3 = find_v3_boundary(data)
    print(f"[recover] V3 boundary = bit {v3}")

    result = {"v3_start_bit": v3, "blocks": {}}

    for idx, (s, e) in NESTED_BLOCKS.items():
        print(f"[recover] block {idx}: payload bits {s}..{e}")
        sna = decode_serialize_new_actor(data, s, e)
        if sna is not None:
            print(f"   actor={sna['actor']['object_id']} "
                  f"archetype={sna['archetype']['object_id']} "
                  f"({sna['archetype']['class_path']}) "
                  f"level={sna['level']['object_id']}")
            result["blocks"][str(idx)] = {
                "kind": "channel_actor_open",
                "payload_bits": e - s,
                "serialize_new_actor": sna,
            }
        else:
            print(f"   (payload {e - s} bits too small for full SNA; header-only open)")
            result["blocks"][str(idx)] = {
                "kind": "channel_actor_open_header_only",
                "payload_bits": e - s,
            }

    # Block 10 inner walk (6 inner content blocks) via the oracle mapper.
    print(f"[recover] block 10: payload bits {BLOCK10[0]}..{BLOCK10[1]}")
    inner = mb.walk_blocks(data, BLOCK10[0] + 2, BLOCK10[1])
    inners = []
    for ib in inner:
        entry = {"index": ib["index"], "header": ib["header"],
                 "payload_bits": ib["payload_bits"],
                 "range": [ib["payload_start_bit"], ib["payload_end_bit"]]}
        if "sub_guid" in ib["header"]:
            entry["sub_guid_value"] = ib["header"].get("sub_value")
            entry["stably_named"] = ib["header"].get("stably_named")
            entry["dynamic"] = ib["header"].get("dynamic")
        inners.append(entry)
    result["blocks"]["10"] = {"kind": "nested_v3_group", "inner_blocks": inners}
    print(f"   decoded {len(inners)} inner blocks")

    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(result, f, indent=2)
    print(f"[recover] wrote {OUT}")


if __name__ == "__main__":
    main()
