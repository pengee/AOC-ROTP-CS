import json, re

DBG = r"D:/DEV/AOC/AOC-ROTP-CS/Debugging"
SRC = r"D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer/Protocol/Schema"

# IDA typeCode -> PropType (wire). Object-ref families map to the fixed-width 128-bit
# NetGUID (object-ref wire format: bare 128-bit FIntrepidNetworkGUID); structs/arrays/
# delegates/text keep the self-length-describing ByteArray fallback (the struct FLAVOR
# needs the +0x30 ref, which points into .text — not resolvable offline).
TYPE_TO_PROPTYPE = {
    "Bool": "PropType.Bool", "BoolBitfield": "PropType.Bool",
    "Byte": "PropType.UInt8", "Int32": "PropType.Int32",
    "Float": "PropType.Float", "Double": "PropType.Double",
    "Name": "PropType.FName", "Str": "PropType.FString",
    "Object": "PropType.NetGUID", "WeakObject": "PropType.NetGUID",
    "SoftObject": "PropType.NetGUID", "ObjectLike?": "PropType.NetGUID",
    "Text": "PropType.ByteArray", "Struct": "PropType.ByteArray",
    "StructFamily?": "PropType.ByteArray", "Map": "PropType.ByteArray",
    "Set": "PropType.ByteArray", "Delegate": "PropType.ByteArray",
}

FOLD = [
    ("NpcSchema.cs", "aoccharacter_types_ida.json", 32),
    ("PlayerStateSchema.cs", "aocplayerstate_types_ida.json", 25),
]

prop_re = re.compile(r'Prop\((\d+), "([^"]+)", (PropType\.\w+), (true|false)\)')

for fname, types_json, leaf_start in FOLD:
    types = json.load(open(f"{DBG}/{types_json}", encoding="utf-8"))["properties"]
    by_handle = {p["handle"]: p for p in types}
    path = f"{SRC}/{fname}"
    lines = open(path, encoding="utf-8", newline="").read().split("\n")
    changed = 0
    per_type = {}
    for i, line in enumerate(lines):
        m = prop_re.search(line)
        if not m:
            continue
        handle = int(m.group(1))
        if handle < leaf_start:
            continue  # engine-base props keep their real SDK types
        idx = handle - leaf_start
        p = by_handle.get(idx)
        if p is None or p.get("type") is None:
            continue
        pt = TYPE_TO_PROPTYPE.get(p["type"])
        if pt is None or pt == m.group(3):
            continue
        lines[i] = line[:m.start(3)] + pt + line[m.end(3):]
        changed += 1
        key = (m.group(3), pt)
        per_type[key] = per_type.get(key, 0) + 1
    open(path, "w", encoding="utf-8", newline="").write("\n".join(lines))
    print(f"{fname}: {changed} leaf props retyped; {dict((f'{a}->{b}', c) for (a, b), c in per_type.items())}")
