import json, struct
from collections import Counter

MCP = r"D:/DEV/AOC/AOC-ROTP-CS/.ida-mcp"
OUT = r"D:/DEV/AOC/AOC-ROTP-CS/Debugging"

# +0x18 (u32) type codes. Pinned from the PC's 9 SDK-known types (Object=0x52,
# Delegate=0x1b, Name=0x14, Struct=0x19, Bool=0x0c) and cross-validated on 415 AoC
# structs by name correlation (0xa=floats, 0x3=ints, 0x4=guid/int64, 0x11=soft obj,
# 0x17/0x18=map/set, 0x1d=text, 0x1e=enum/state, 0x4c=bool bitfield).
TYPE_NAMES = {
    0x0c: "Bool", 0x4c: "BoolBitfield", 0x0: "Byte", 0x3: "Int32", 0x4: "Int64OrGuid",
    0xa: "Float", 0x11: "SoftObject", 0x14: "Name", 0x15: "Str",
    0x17: "Map", 0x18: "Set", 0x19: "Struct", 0x1b: "Delegate", 0x1d: "Text",
    0x1e: "Enum", 0x52: "Object",
    # Ambiguous struct-family mixes (name correlation not uniform) — keep the code.
    # 0x12 = weak object refs (all 42 names: components/containers/meshes/cameras,
    # incl. CharacterAppearance); 0x16 = TArray (all 21 names array-like).
    0x12: "WeakObject", 0x16: "Array",
    # Resolved by name (2026-09-19): timestamps = Double; actor/component refs = WeakObject.
    0xb: "Double", 0xe: "WeakObject", 0x10: "ObjectLike?",
}
CPF = {0x00000001: "Edit", 0x00000002: "EditConst", 0x00000004: "Input",
       0x00000008: "ExportObject", 0x00000010: "NoClear", 0x00000020: "Transient",
       0x00000040: "Config", 0x00000080: "Instanced", 0x00000100: "DuplicateTransient",
       0x00000400: "Net", 0x00000800: "RepNotify", 0x00001000: "ManualReadOnly",
       0x00002000: "SaveGame", 0x00004000: "AssetRegistrySearchable",
       0x00008000: "SimpleDisplay", 0x00010000: "AdvancedDisplay",
       0x00020000: "Protected", 0x00040000: "BlueprintCallable"}


def decode_flags(v):
    return [n for bit, n in CPF.items() if v & bit]


def load(path):
    d = json.load(open(path, encoding="utf-8"))
    r = d if isinstance(d, list) else d.get("result", d)
    return {int(x["addr"], 16): bytes(int(t, 16) for t in x["data"].split()) for x in r}


def extract(label, region_addr, arr_addr, count, jpath):
    buf = load(f"{MCP}/fprop_full.json")[region_addr]
    arr_off = arr_addr - region_addr
    arr = struct.unpack_from(f"<{count}Q", buf, arr_off)
    structs = sorted(set(arr))
    ends = structs[1:] + [arr_addr]
    jprops = json.load(open(jpath, encoding="utf-8"))["properties"]
    assert len(jprops) == count, (label, len(jprops), count)
    out = {"class": jprops[0].get("name") and label, "source": "IDA .rdata FPropertyParamsBase extraction (2026-09-19)",
           "array_ea": hex(arr_addr), "count": count, "properties": []}
    unmapped = Counter()
    for idx, (slot, st, en) in enumerate(zip(arr, structs, ends)):
        b = buf[st - region_addr:en - region_addr]
        if len(b) < 0x20:
            out["properties"].append({"handle": idx, "error": "short struct", "size": len(b)})
            continue
        tc = struct.unpack_from("<I", b, 0x18)[0]
        flags = struct.unpack_from("<Q", b, 0x10)[0]
        classref = struct.unpack_from("<Q", b, 0x30)[0] if len(b) > 0x30 else 0
        repfn = struct.unpack_from("<Q", b, 0x38)[0] if len(b) > 0x38 else 0
        prop = {"handle": idx, "name": jprops[idx]["name"], "size": len(b),
                "typeCode": hex(tc), "type": TYPE_NAMES.get(tc),
                "offsetHint": None, "flags": decode_flags(flags),
                "classRef": hex(classref) if classref else None,
                "repNotifyFunc": hex(repfn) if repfn else None}
        if tc not in TYPE_NAMES:
            unmapped[hex(tc)] += 1
        out["properties"].append(prop)
    opath = jpath.replace("_repindex_map.json", "_types_ida.json")
    json.dump(out, open(opath, "w", encoding="utf-8"), indent=1)
    print(f"{label}: {count} props -> {opath}")
    print(f"  mapped: {count - sum(unmapped.values())}/{count}; unmapped codes: {dict(unmapped)}")
    return out


pc_j = r"D:/DEV/AOC/AOC-ROTP-CS/Debugging/pc_repindex_map.json"
# PC: separate region dump (fprop_pc.json)
pcb = load(f"{MCP}/fprop_pc.json")[0xa877a60]
arr = struct.unpack_from("<9Q", pcb, 0xa877ce0 - 0xa877a60)
structs = sorted(set(arr))
ends = structs[1:] + [0xa877ce0]
jprops = json.load(open(pc_j, encoding="utf-8"))["properties"]
assert len(jprops) == 9
out = {"class": "AAoCPlayerController", "source": "IDA .rdata FPropertyParamsBase extraction (2026-09-19)",
       "array_ea": "0xa877ce0", "count": 9, "properties": []}
for idx, (st, en) in enumerate(zip(structs, ends)):
    b = pcb[st - 0xa877a60:en - 0xa877a60]
    tc = struct.unpack_from("<I", b, 0x18)[0]
    out["properties"].append({"handle": idx, "name": jprops[idx]["name"], "size": len(b),
                              "typeCode": hex(tc), "type": TYPE_NAMES.get(tc),
                              "flags": decode_flags(struct.unpack_from("<Q", b, 0x10)[0])})
json.dump(out, open(r"D:/DEV/AOC/AOC-ROTP-CS/Debugging/pc_types_ida.json", "w", encoding="utf-8"), indent=1)
print(f"PC: 9 props -> pc_types_ida.json; types: {[(p['name'], p['type']) for p in out['properties']]}")
print()

extract("AoCCharacter", 0xb739240, 0xb73cf20, 205,
        r"D:/DEV/AOC/AOC-ROTP-CS/Debugging/aoccharacter_repindex_map.json")
extract("AoCPlayerState", 0xb7b5180, 0xb7b9340, 210,
        r"D:/DEV/AOC/AOC-ROTP-CS/Debugging/aocplayerstate_repindex_map.json")
