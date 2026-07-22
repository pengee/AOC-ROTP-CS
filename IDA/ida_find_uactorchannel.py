"""
ida_find_uactorchannel.py  (IDA 9.1 / Python)
==============================================
Stage 1B: Find UActorChannel by locating its class-name string or vtable
in .rdata, then walk xrefs to find ReceivedBunch / ReadContentBlockHeader.

Run: File -> Script file.
Output: written to output/ida_find_uactorchannel_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_find_uactorchannel_output.txt")

_lines = []


def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()


def get_func_name_at(ea):
    f = idaapi.get_func(ea)
    if f:
        return idc.get_func_name(f.start_ea)
    return f"non_func_0x{ea:X}"


def read_qword(ea):
    try:
        return idc.get_qword(ea)
    except Exception:
        return 0


log("=" * 72)
log("Stage 1B: Locating UActorChannel vtable / class descriptor")
log("=" * 72)

class_name = "UActorChannel"
alt_names = [
    "ActorChannel",
    "class UActorChannel",
    "?AUActorChannel",
    "?UActorChannel",
]

hits = []
for s in idautils.Strings():
    try:
        val = str(s)
    except Exception:
        continue
    if val in alt_names or val == class_name:
        hits.append((s.ea, val))
        log(f"\nClass string @ 0x{s.ea:016X}: '{val}'")
        for x in idautils.XrefsTo(s.ea, 0):
            fn = get_func_name_at(x.frm)
            log(f"  xref 0x{x.frm:016X}  {fn}")

log("\n--- Searching for UE5 EName path forms ---")
for path in ["/Script/CoreUObject.ActorChannel", "/Script/Engine.ActorChannel",
             "ActorChannel", "Channel", "UActorChannel"]:
    for s in idautils.Strings():
        try:
            val = str(s)
        except Exception:
            continue
        if path in val and len(val) < 80:
            log(f"  0x{s.ea:016X} -> '{val}'")
            for x in idautils.XrefsTo(s.ea, 0):
                fn = get_func_name_at(x.frm)
                log(f"    xref 0x{x.frm:016X}  {fn}")

log("\n--- Searching for vtable references ---")
for seg_ea in idautils.Segments():
    seg_name = idc.get_segm_name(seg_ea)
    if seg_name not in (".rdata", ".data"):
        continue
    seg_end = idc.get_segm_end(seg_ea)
    ea = seg_ea
    scan = 0
    while ea + 8 <= seg_end:
        q = read_qword(ea)
        if q == 0 or q > 0x7FFFFFFFFFFF:
            ea += 8
            continue
        try:
            seg_of_q = idc.get_segm_name(q)
        except Exception:
            seg_of_q = None
        if seg_of_q not in (".text",):
            ea += 8
            continue
        scan += 1
        ea += 8
    if scan > 0:
        log(f"  Scanned {scan} .text pointers in {seg_name}")

log("\n" + "=" * 72)
log("Stage 1B complete.")

if not hits:
    log("NO UActorChannel string found in this binary.")
    log("This is expected for a shipping build with strings stripped.")
    log("Run Stage 1C (pattern search for 2-bit dispatch) next.")
else:
    log("UActorChannel string found. Decompila the xref'd functions.")

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")
print(f"\nOutput written to {OUTPUT_PATH}")
