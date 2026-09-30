import json, struct
from collections import Counter

MCP = r"D:/DEV/AOC/AOC-ROTP-CS/.ida-mcp"
PC_TYPES = {
    "PlayerState": "Object", "Pawn": "Object", "Character": "Object",
    "TransformComponent": "Object", "OnInstigatedAnyDamage": "Delegate",
    "OnPossessedPawnChanged": "Delegate", "StateName": "Name",
    "ControlRotation": "Struct", "bAttachToPawn": "Bool",
}


def load(path):
    d = json.load(open(path, encoding="utf-8"))
    r = d if isinstance(d, list) else d.get("result", d)
    return {int(x["addr"], 16): bytes(int(t, 16) for t in x["data"].split()) for x in r}


def decode_structs(buf, bounds, names):
    for i in range(len(bounds) - 1):
        b = buf[bounds[i]:bounds[i + 1]]
        nameptr = struct.unpack_from("<Q", b, 0)[0] if len(b) >= 8 else 0
        qwords = [struct.unpack_from("<Q", b, o)[0] for o in range(0, len(b) - 7, 8)]
        tail = b[len(qwords) * 8:]
        yield names[i], nameptr, qwords, tail


def show(label, gen):
    print(f"== {label} ==")
    for name, nameptr, qwords, tail in gen:
        print(f"  {name}: nameptr=0x{nameptr:x} size=0x{len(qwords)*8+len(tail):x}")
        for i, q in enumerate(qwords):
            print(f"    +0x{i*8:02x}: {q:#018x}")
        if tail:
            print(f"    tail {len(tail)}B: {tail.hex()}")
    print()


pc = load(f"{MCP}/fprop_pc.json")
pcbuf = pc[0xa877a60]
# PropPointers array at 0xa877ce0 (offset 0x280); structs packed below.
arr_off = 0xa877ce0 - 0xa877a60
arr = struct.unpack_from("<9Q", pcbuf, arr_off)
structs = sorted(set(arr))
print(f"PC: array@0x{0xa877ce0:x} first9={[hex(p) for p in arr[:9]]}")
sizes = [structs[i+1] - structs[i] for i in range(len(structs)-1)]
print(f"  struct strides: {[hex(s) for s in sizes]}")
bounds = [s - 0xa877a60 for s in structs] + [arr_off]
names = ["PlayerState", "OnInstigatedAnyDamage", "OnPossessedPawnChanged",
         "StateName", "Pawn", "Character", "TransformComponent", "ControlRotation",
         "bAttachToPawn"]
show("PC structs (SDK-known types)", decode_structs(pcbuf, bounds, names))

full = load(f"{MCP}/fprop_full.json")
for label, region_addr, arr_addr, count in [
    ("AoCCharacter", 0xb739240, 0xb73cf20, 205),
    ("AoCPlayerState", 0xb7b5180, 0xb7b9340, 210),
]:
    buf = full[region_addr]
    arr_off = arr_addr - region_addr
    arr = struct.unpack_from(f"<{count}Q", buf, arr_off)
    structs = sorted(set(arr))
    sizes = [structs[i+1] - structs[i] for i in range(len(structs)-1)] + [arr_off - (structs[-1] - region_addr)]
    print(f"== {label}: array@0x{arr_addr:x} slots={len(arr)} distinct={len(structs)} "
          f"first=0x{structs[0]:x} last=0x{structs[-1]:x}")
    print(f"  first 12 strides: {[hex(s) for s in sizes[:12]]}")
    print(f"  size histogram: {dict(sorted(Counter(sizes).items()))}")
    # Type-code field candidates: histogram u32 at +0x10/+0x14/+0x18/+0x1C per struct.
    for fo in (0x10, 0x14, 0x18, 0x1C):
        vals = Counter()
        for a in structs:
            rel = a - region_addr
            vals[struct.unpack_from("<I", buf, rel + fo)[0]] += 1
        top = vals.most_common(8)
        print(f"  +0x{fo:02x} u32 histogram: {[(hex(v), c) for v, c in top]}")
    # Name -> type-code correlation (sanity check on the encoding; names from the
    # scaffold repindex JSONs, in rep_index order = PropPointers run order).
    import os
    jf = {"AoCCharacter": "aoccharacter_repindex_map.json",
          "AoCPlayerState": "aocplayerstate_repindex_map.json"}[label]
    jpath = os.path.join(r"D:/DEV/AOC/AOC-ROTP-CS/Debugging", jf)
    jd = json.load(open(jpath, encoding="utf-8"))
    jprops = jd["properties"]
    if len(jprops) == count:
        pairs = Counter()
        for p, a in zip(jprops, arr):
            tc = struct.unpack_from("<I", buf, (a - region_addr) + 0x18)[0]
            pairs[(hex(tc), p["name"])] += 1
        print("  name->+0x18 (grouped by code):")
        by_code = {}
        for (tc, nm), c in pairs.items():
            by_code.setdefault(tc, []).append(nm)
        for tc in sorted(by_code, key=lambda t: int(t, 16)):
            nms = by_code[tc]
            sample = ", ".join(nms[:6]) + (f", … (+{len(nms)-6})" if len(nms) > 6 else "")
            print(f"    {tc} ({len(nms)}): {sample}")
    print()
