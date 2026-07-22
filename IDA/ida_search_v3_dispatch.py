"""
ida_search_v3_dispatch.py  (IDA 9.1 / Python)
==============================================
Stage 1C: Search for the V3 content-block header dispatch pattern
using binary-level heuristics (for when strings are stripped).

Run: File -> Script file (takes <30 seconds on a 157MB .text section)
Output: written to output/ida_search_v3_dispatch_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_search_v3_dispatch_output.txt")

MIN_FUNC_SIZE = 200
MAX_FUNC_SIZE = 5000

_lines = []


def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()


log("=" * 72)
log("Stage 1C: V3 dispatch pattern search")
log("=" * 72)

log("\n--- Scanning .text section for function sizes ---")
large_funcs = []
for seg_ea in idautils.Segments():
    if idc.get_segm_name(seg_ea) != ".text":
        continue
    for func_ea in idautils.Functions(seg_ea, idc.get_segm_end(seg_ea)):
        func = idaapi.get_func(func_ea)
        if not func:
            continue
        size = func.end_ea - func.start_ea
        if MIN_FUNC_SIZE <= size <= MAX_FUNC_SIZE:
            name = idc.get_func_name(func_ea)
            large_funcs.append((size, func_ea, name))

large_funcs.sort(reverse=True)
log(f"  Functions between {MIN_FUNC_SIZE} and {MAX_FUNC_SIZE} bytes:")
for size, ea, name in large_funcs[:40]:
    log(f"    [{size:6d}B] 0x{ea:016X}  {name}")

log("\n--- Finding functions with many callees (potential dispatchers) ---")
for size, ea, name in large_funcs:
    callees = set()
    for head in idautils.Heads(ea, ea + size):
        if idc.print_insn_mnem(head) in ("call",):
            for x in idautils.CodeRefsFrom(head, 0):
                callees.add(x)
    if len(callees) >= 5:
        log(f"  0x{ea:016X}  {name}  calls {len(callees)} functions")

log("\n--- Functions with few callers (leaf handlers) ---")
for size, ea, name in large_funcs:
    callers = set()
    for x in idautils.XrefsTo(ea, 0):
        f = idaapi.get_func(x.frm)
        if f:
            callers.add(f.start_ea)
    if 1 <= len(callers) <= 5 and size >= 300:
        log(f"  0x{ea:016X}  {name}  [{size}B]  callers={len(callers)}")

log("\n--- Functions referencing stack variables with 'bunch' in name ---")
try:
    for size, ea, name in large_funcs:
        lvars = idaapi.get_frame(ea)
        if not lvars:
            continue
        for member in idautils.Members(lvars.id, 0, lvars.size):
            mname = idc.get_member_name(member)
            if mname and "bunch" in mname.lower():
                log(f"  0x{ea:016X}  {name}  lvar='{mname}'")
                break
except Exception:
    pass

log("\n" + "=" * 72)
log("Stage 1C complete.  Examine candidates with ida_find_channel_functions.py")
log("=" * 72)

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")
print(f"\nOutput written to {OUTPUT_PATH}")
