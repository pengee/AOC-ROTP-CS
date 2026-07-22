"""
ida_find_channel_functions.py  (IDA 9.1 / Python)
==================================================
Stage 2: Given a function address (e.g., from Stage 1A or manually found),
decompila it and extract the relevant parsing logic.

Usage:
  1. Set TARGET_EA to the address of the function you want to decompile
  2. File -> Script file -> this file
  3. OR: paste the decompile section into the IDA Python console

Run: Set TARGET_EA then execute. Leave TARGET_EA = 0 to do the broad scan.
Output: written to output/ida_find_channel_functions_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_find_channel_functions_output.txt")

TARGET_EA: int = 0x0

_lines = []


def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()


def decompile_at(ea: int) -> str:
    func = idaapi.get_func(ea)
    if not func:
        return f"[no function at 0x{ea:X}]"
    try:
        cfunc = idaapi.decompile(func.start_ea)
        return str(cfunc)
    except Exception as e:
        return f"[decompile failed at 0x{ea:X}: {e}]"


def function_calls_serialize_int_packed(func_ea: int) -> bool:
    func = idaapi.get_func(func_ea)
    if not func:
        return False
    for head in idautils.Heads(func.start_ea, func.end_ea):
        if idc.get_operand_type(head, 0) == idc.o_near:
            for x in idautils.CodeRefsFrom(head, 0):
                callee = idaapi.get_func(x)
                if callee:
                    size = callee.end_ea - callee.start_ea
                    if 10 < size < 200:
                        return True
    return False


log("=" * 72)
log("Stage 2: Function analysis")
log("=" * 72)

if TARGET_EA != 0:
    log(f"\n--- Decompiling function at 0x{TARGET_EA:X} ---")
    log(decompile_at(TARGET_EA))
    log("\n--- Assembly at function start (first 100 insns) ---")
    func = idaapi.get_func(TARGET_EA)
    if func:
        count = 0
        for head in idautils.Heads(func.start_ea, func.end_ea):
            if count >= 100:
                break
            log(f"  0x{head:X}: {idc.GetDisasm(head)}")
            count += 1
    else:
        log("  (no function)")
else:
    log("\n--- Broad scan for channel-related functions ---")
    candidates = set()
    for s in idautils.Strings():
        try:
            val = str(s)
        except Exception:
            continue
        if not any(kw in val for kw in ["Channel", "Bunch", "ContentBlock", "ActorChannel"]):
            continue
        if len(val) < 4 or len(val) > 60:
            continue
        for x in idautils.XrefsTo(s.ea, 0):
            f = idaapi.get_func(x.frm)
            if f:
                candidates.add(f.start_ea)

    log(f"  Found {len(candidates)} candidate functions referencing channel/bunch strings")
    if candidates:
        sized = []
        for ea in candidates:
            f = idaapi.get_func(ea)
            if f:
                sized.append((f.end_ea - f.start_ea, ea,
                              idc.get_func_name(ea)))
        sized.sort(reverse=True)
        log("\n  Top 20 largest candidates:")
        for size, ea, name in sized[:20]:
            has_sip = function_calls_serialize_int_packed(ea)
            log(f"    [{size:6d}B] 0x{ea:016X}  {name}  SIP={has_sip}")

log("\n" + "=" * 72)
log("Done.")

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")
print(f"\nOutput written to {OUTPUT_PATH}")
