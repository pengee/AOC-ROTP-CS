"""
ida_decompile_prop_deserializer.py  (IDA 9.1 / Python)
=======================================================
Decompiles sub_14F5CB0 (216B) — the property deserializer called by BOTH
ReadContentBlockPayload (sub_3F2DA40) and ReadFieldHeaderAndPayload (sub_3F2DC60).

Parameters (inferred): (__int64 replicator_or_target, _BYTE *bunch, unsigned int numPayloadBits)
When numPayloadBits == 0, it may behave differently (content-block recursion vs property read).

Output: output/ida_decompile_prop_deserializer_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_decompile_prop_deserializer_output.txt")

TARGET_EA = 0x14F5CB0

_lines = []
def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()

log("=" * 72)
log("Decompiling sub_14F5CB0 (property deserializer, 216B)")
log("=" * 72)

ea = TARGET_EA
func = idaapi.get_func(ea)
if not func:
    log(f"[ERROR] No function at 0x{ea:X}")
else:
    name = idc.get_func_name(ea)
    size = func.end_ea - func.start_ea
    log(f"Address: 0x{ea:016X}")
    log(f"Name: {name}")
    log(f"Size: {size}B")
    log(f"─" * 72)

    try:
        cfunc = idaapi.decompile(ea)
        text = str(cfunc)
        log(text)
    except Exception as e:
        log(f"[DECOMPILE FAILED: {e}]")

    # Callers (xrefs to this function)
    log(f"\n─" * 36)
    log("Callers (xrefs from code):")
    seen = set()
    for ref in idautils.CodeRefsTo(ea, 0):
        caller_func = idaapi.get_func(ref)
        caller_name = idc.get_func_name(ref)
        caller_size = (caller_func.end_ea - caller_func.start_ea) if caller_func else 0
        if caller_name not in seen:
            seen.add(caller_name)
            log(f"  0x{ref:X} in {caller_name} [{caller_size}B]")

    # Also try data xrefs
    for ref in idautils.DataRefsTo(ea):
        log(f"  (data ref) 0x{ref:X}")

log(f"\n{'=' * 72}")
log("Done.")

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")

print(f"\nOutput written to {OUTPUT_PATH}")
