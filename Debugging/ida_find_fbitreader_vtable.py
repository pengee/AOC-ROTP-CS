# RESOLVED (2026-08-08): FInBunch vtable = off_A8A13A8, installed by ctor sub_3F176F0
# (base ctor sub_161FEC0 -> off_9E604D0).  Slot 69 (+0x228) = sub_14E8CA0 — an in-memory
# custom-version cache lookup that consumes ZERO wire bits (reads the 16-byte key at a2,
# SRWLock map op sub_14F64E0, gated (a1[40]&1)==0).  xmmword_D5E3168 is a constant GUID key
# (16x0xFF), not an output scratch and not <<FSoftObjectPath.  Slot 9 (+0x48) = sub_3F20F00
# = custom-version lookup (sub_4236CB0(conn+208, &key)), NOT GetBitsLeft; the SMALL/MAIN
# and force-quantize branches are EngineNetworkVersion gates (13/23/26).
#
# This script (GetArchiveName string -> code xref -> vtable slot -> base walk) was the
# ORIGINAL approach; superseded by the ctor route but kept for provenance.  See
# Debugging/output/T2.5_content_block_region.md §4 and the spawn-tail memory for the
# authoritative slot map.
#
# Why (historical): sub_42618D0 (vector reader used by SerializeNewActor's location/scale
# reads) does
#   (*(vtable + 552))(bunch, &xmmword_D5E3168)
# right between the quantize-bit and the SMALL/MAIN branch select.  Slot 552 = 0x228.
# With FArchive vtable slots 48..51 confirmed as Serialize/SerializeBits/SerializeInt/SIP,
# slot 69 was hypothesized operator<<(FSoftObjectPath&) — the call passes a 16-byte all-0xFF
# global, and a stock FSoftObjectPath is 32 bytes — hence the hunt.  Now resolved: it is
# sub_14E8CA0, the custom-version lookup.
#
# Approach (historical): GetArchiveName() returns a literal string ("FInBunch" /
# "FBitReader") and is virtual (slot 64 = +0x200).  String -> code xref -> GetArchiveName
# impl -> data xref (vtable slot) -> walk back to vtable base -> dump slots incl. slot 69.
#
# Fast operations only: chunked get_bytes byte-scan + XrefsTo.  No decompile in here.
# Run from IDA with the AOCClient.exe idb open.  Base should be 0x0 (RVA addressing).
#
# Output: vtable address(es), slot map, and the slot-69 function address.  Then run:
#   ida_get_function_decompiled_by_address on that slot-69 address.

import idaapi, idc, ida_bytes

def seg_bounds(ea):
    s = idaapi.getseg(ea)
    if s is None:
        return None
    return (s.start_ea, s.end_ea, idc.get_segm_name(s.start_ea))

def scan_bytes(start, end, targets):
    """byte scan a segment for the given byte strings (ASCII + UTF-16LE variants)."""
    hits = {k: [] for k in targets}
    CHUNK = 0x40000
    pos = start
    while pos < end:
        n = min(CHUNK, end - pos)
        data = ida_bytes.get_bytes(pos, n)
        if data:
            for k, t in targets.items():
                i = 0
                while True:
                    i = data.find(t, i)
                    if i < 0:
                        break
                    hits[k].append(pos + i)
                    i += 1
        pos += n
    return hits

def is_text(ea):
    s = idaapi.getseg(ea)
    return s is not None and (s.type & idaapi.SEG_CODE) != 0

# 1. locate the string segment via a known string anchor (SerializeNewActor region)
bounds = seg_bounds(0xA8A6440)
print("anchor seg: %s @ %s..%s (size %s)" % (bounds[2], hex(bounds[0]), hex(bounds[1]), hex(bounds[1]-bounds[0])))

targets = {
    "FInBunch":      (b"FInBunch", b"F\x00I\x00n\x00B\x00u\x00n\x00c\x00h\x00"),
    "FBitReader":    (b"FBitReader", b"F\x00B\x00i\x00t\x00R\x00e\x00a\x00d\x00e\x00r\x00"),
    "FNetBitReader": (b"FNetBitReader", b"F\x00N\x00e\x00t\x00B\x00i\x00t\x00R\x00e\x00a\x00d\x00e\x00r\x00"),
    "FInBunch::FInBunch": (b"FInBunch::FInBunch", None),
}
# flatten to (label, pattern) pairs
flat = []
for k, (a, u) in targets.items():
    flat.append((k + "-asc", a))
    if u:
        flat.append(k + "-u16", u)

found = {}
for label, pat in flat:
    grp = label.rsplit("-", 1)[0]
    hits = scan_bytes(bounds[0], bounds[1], {label: pat})[label]
    found.setdefault(grp, []).extend(hits)
    print("'%s': %d hits" % (label, len(hits)))
    for h in hits[:6]:
        print("   @ %s" % hex(h))

# 2. for each found string, code-xref to find GetArchiveName impl
def find_getarchname_funcs(str_eas):
    funcs = set()
    for ea in str_eas:
        for x in idautils.XrefsTo(ea):
            f = idaapi.get_func(x.frm)
            if f:
                funcs.add(f.start_ea)
    return funcs

# 3. from GetArchiveName impl, data-xref to find vtable slot @ +0x200, walk back to vtable base
def vtables_for_func(f_ea):
    bases = set()
    for d in idautils.XrefsTo(f_ea, 0):
        if d.type in (idc.dr_O, idc.dr_W):
            base = d.frm - 0x200
            while True:
                prev = idc.get_qword(base - 8)
                if prev != 0 and is_text(prev) and idaapi.get_func(prev) is not None:
                    base -= 8
                else:
                    break
            bases.add(base)
    return bases

def dump_slots(base):
    print("--- vtable @ %s" % hex(base))
    for sl in (9, 47, 48, 49, 50, 51, 63, 64, 65, 66, 67, 68, 69, 70):
        ea = base + sl * 8
        q = idc.get_qword(ea)
        n = idc.get_func_name(q) if (is_text(q) and idaapi.get_func(q)) else ""
        print("  slot %2d +%03X: %s %s" % (sl, sl * 8, hex(q), n))

import idautils
all_vtables = set()
for grp, eas in found.items():
    if not eas:
        continue
    funcs = find_getarchname_funcs(eas)
    print("## '%s' GetArchiveName candidates: %s" % (grp, [hex(f) for f in funcs]))
    for f in funcs:
        for base in vtables_for_func(f):
            all_vtables.add(base)

for base in sorted(all_vtables):
    dump_slots(base)

if not all_vtables:
    print("NO vtable found via GetArchiveName; try scanning more strings or check FArchive::GetArchiveName fallback")
