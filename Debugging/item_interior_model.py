# -*- coding: ascii -*-
# r133: the FItemInstance interior re-encode test (the storage window's 1095-bit item records).
#
# WHY: the v81d property narration (Debugging/v81d_parse_params.py) pinned the NODE law from the
# client's own deserializer:
#   window value = [1b flag][TargetStorage 128b][header 562b][u16 Storage count][nodes][1b][128b][u16]
#   node         = [1b has-item]([1095b FItemInstance]) [i32 Slot][FGuid 128][1b loot-perm][u16 count]
#                  -> 178 bits empty, 1273 bits occupied (all four captured windows tile dead-exact)
# The 1095-bit item interior was OPAQUE to the narration (a native SerializeItem - no property walk),
# so THIS script is the arbiter for its field map: model the fields, re-encode all 13 captured
# occupied nodes of Debugging/output/storage-value-ch19-962.bin and diff against the capture.
# Any unmodelled bit shows up as a mismatch offset -> that is the next field to identify.
import struct
import sys

BIN = sys.argv[1] if len(sys.argv) > 1 else "storage-value-ch19-962.bin"
data = open(BIN, "rb").read()
NBIT = len(data) * 8


def bit(n):
    return (data[n >> 3] >> (n & 7)) & 1


def rd(p, n):
    v = 0
    for k in range(n):
        v |= bit(p + k) << k
    return v


HDR_BITS = 692          # flag+guid+header+u16 count  (narration: nodes at value bit 692)
TAIL_BITS = 145         # [1b bClientRetrieveOnly][FVector2D 128][u16 OverrideMatrix count]
NODE_EMPTY = 178
ITEM_BITS = 1095

# ---- walk the captured nodes --------------------------------------------------------------
p = HDR_BITS
count = rd(676, 16)
nodes = []
for i in range(count):
    st = p
    pres = rd(p, 1)
    p += 1
    item = None
    if pres:
        item = p
        p += ITEM_BITS
    slot = rd(p, 32)
    p += 32
    tx = tuple(rd(p + 32 * j, 32) for j in range(4))
    p += 128
    lk = rd(p, 1)
    p += 1
    ac = rd(p, 16)
    p += 16
    assert ac == 0
    nodes.append(dict(i=i, st=st, pres=pres, item=item, slot=slot, tx=tx, lk=lk))
# the bin is byte-padded past the declared valueBits (29,846 of 29,848 here): the node walk must
# land within TAIL_BITS (+padding) of the end - the tail decodes as [1b][128b][u16] = 145 bits.
assert NBIT - TAIL_BITS - 8 <= p <= NBIT - TAIL_BITS + 8, (p, NBIT)
occ = [n for n in nodes if n["pres"]]

# ---- the field model (item-interior-relative bit offsets) --------------------------------
# name, offset, width, kind
MODEL = [
    ("RecordId",        0,   64, "u64"),
    ("F_64",            64,  32, "u32"),
    ("F_96",            96,  32, "u32"),
    ("F_128",           128, 32, "f32"),
    ("F_160",           160, 32, "u32"),
    ("Guid",            192, 128, "guid"),
    ("CreationTime",    320, 64,  "u64"),
    ("F_384",           384, 64,  "u64"),
    ("F_448",           448, 64,  "u64"),
    ("F_512",           512, 1,   "bit"),
    ("Guid2",           513, 128, "guid"),
    ("LockExpiration",  641, 64,  "u64"),
]
END = 705


def read_fields(it):
    vals = {}
    for name, off, wid, kind in MODEL:
        vals[name] = rd(it + off, wid)
    return vals


def fmt(name, v, kind):
    if kind == "f32":
        return "%r" % struct.unpack("<f", struct.pack("<I", v))[0]
    if kind == "guid":
        return "%08X-%08X-%08X-%08X" % (v & 0xFFFFFFFF, (v >> 32) & 0xFFFFFFFF,
                                        (v >> 64) & 0xFFFFFFFF, (v >> 96) & 0xFFFFFFFF)
    if kind == "bit":
        return str(v)
    return "0x%X (%d)" % (v, v)


print("nodes:", count, "occupied:", len(occ), "  value bits:", NBIT)
print()
print("== captured item-interior field values")
for n in occ:
    v = read_fields(n["item"])
    print(" slot %2d (node %2d):" % (n["slot"], n["i"]))
    for name, off, wid, kind in MODEL:
        print("    %-14s @%-5d %-5s %s" % (name, off, kind, fmt(name, v[name], kind)))
    # the tail beyond the model must be zero
    nz = [(o, bit(n["item"] + o)) for o in range(END, ITEM_BITS) if bit(n["item"] + o)]
    print("    non-zero beyond model:", nz[:12], "(count %d)" % len(nz))

# ---- re-encode + diff --------------------------------------------------------------------
print()
print("== re-encode diff (model bits vs capture bits) for each occupied item")
allok = True
for n in occ:
    it = n["item"]
    vals = read_fields(it)
    bad = []
    # region 0..END must be exactly the modelled fields; region END..1095 must be zero
    modelled = [False] * ITEM_BITS
    for name, off, wid, kind in MODEL:
        for k in range(wid):
            modelled[off + k] = True
    for o in range(ITEM_BITS):
        want = bit(it + o)
        if o < END and modelled[o]:
            got = (vals[[m[0] for m in MODEL if m[1] <= o < m[1] + m[2]][0]] >> (o - [m[1] for m in MODEL if m[1] <= o < m[1] + m[2]][0])) & 1
            if got != want:
                bad.append(("MODEL", o, want, got))
        elif not modelled[o] and want:
            bad.append(("UNMODELLED-1", o, want, 0))
    if bad:
        allok = False
        print(" slot %2d: %d mismatches: %s" % (n["slot"], len(bad), bad[:10]))
    else:
        print(" slot %2d: model tiles + no unmodelled 1-bits  OK" % n["slot"])
print()
print("ALL OK" if allok else "MODEL INCOMPLETE - see unmodelled offsets")
print()
# ---- where are the unmodelled 1-bits (aggregate) -----------------------------------------
holes = {}
for n in occ:
    for o in range(ITEM_BITS):
        if bit(n["item"] + o):
            covered = any(m[1] <= o < m[1] + m[2] for m in MODEL)
            if not covered:
                holes[o] = holes.get(o, 0) + 1
print("unmodelled set-bit offsets (offset: #items):", dict(sorted(holes.items())))
