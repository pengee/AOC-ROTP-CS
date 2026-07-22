"""
ida_decompile_push_context.py  (IDA 9.1 / Python)
==================================================
Decompiles sub_14F60D0 (175B) — the "push bunch context" function
called by sub_14F5CB0 (the property deserializer) before reading payload bits.

Also decompiles sub_14E5890 (the initialization function called before push).

Output: output/ida_decompile_push_context_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_decompile_push_context_output.txt")

TARGETS = [
    (0x14F60D0, "sub_14F60D0 (push context, 175B)"),
    (0x14E5890, "sub_14E5890 (init, ?B)"),
]

_lines = []
def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()

log("=" * 72)
log("Decompiling context-push functions")
log("=" * 72)

for ea, label in TARGETS:
    func = idaapi.get_func(ea)
    if not func:
        log(f"[NO FUNCTION at 0x{ea:X}]")
        continue
    name = idc.get_func_name(ea)
    size = func.end_ea - func.start_ea
    log(f"\n{'─' * 72}")
    log(f"Target: {label}")
    log(f"  Address = 0x{ea:016X},  Name = {name},  Size = {size}B")
    log(f"{'─' * 72}")
    try:
        cfunc = idaapi.decompile(ea)
        log(str(cfunc))
    except Exception as e:
        log(f"[DECOMPILE FAILED: {e}]")
        # Try assembly dump
        log(f"  Assembly ({size}B):")
        for head in idautils.Heads(func.start_ea, func.end_ea):
            disasm = idc.GetDisasm(head)
            log(f"  0x{head:X}: {disasm}")

log(f"\n{'=' * 72}")
log("Done.")

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")

print(f"\nOutput written to {OUTPUT_PATH}")
