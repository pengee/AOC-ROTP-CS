"""
ida_decompile_targets.py  (IDA 9.1 / Python)
=============================================
Decompiles the 4 content-block parsing functions found by the code-xref scan.

Targets:
  1. sub_3F2DA40 (530B)  — ReadContentBlockPayload
  2. sub_3F2DC60 (1917B) — ReadFieldHeaderAndPayload
  3. sub_3F2C340 (5873B) — ReadContentBlockHeader
  4. sub_3F2A2A0 (3952B) — ReceivedBunch

Run: File -> Script file.  Each function decompiled in full.
Output: output/ida_decompile_targets_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_decompile_targets_output.txt")

_lines = []

def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()

# Targets: (label, address, expected_identity)
TARGETS = [
    ("ReadContentBlockPayload", 0x3F2DA40, "small dispatcher, 530B"),
    ("ReadFieldHeaderAndPayload", 0x3F2DC60, "property stream reader, 1917B"),
    ("ReadContentBlockHeader", 0x3F2C340, "block header parser, 5873B"),
    ("ReceivedBunch", 0x3F2A2A0, "main actor channel dispatch, 3952B"),
]

def decompile_func(ea, max_lines=500):
    """Decompila a function, return text or error."""
    func = idaapi.get_func(ea)
    if not func:
        return f"[NO FUNCTION at 0x{ea:X}]"
    try:
        cfunc = idaapi.decompile(ea)
        text = str(cfunc)
        lines = text.split("\n")
        # Truncate if too large
        if len(lines) > max_lines:
            return text + f"\n\n// TRUNCATED: {len(lines)} total lines (showing {max_lines})"
        return text
    except Exception as e:
        return f"[DECOMPILE FAILED: {e}]"

log("=" * 72)
log("Decompiling target content-block parsing functions")
log("=" * 72)

for label, ea, desc in TARGETS:
    func = idaapi.get_func(ea)
    size = func.end_ea - func.start_ea if func else 0
    name = idc.get_func_name(ea)

    log(f"\n{'─' * 72}")
    log(f"Target: {label}")
    log(f"  Address = 0x{ea:016X},  Name = {name},  Size = {size}B")
    log(f"  Expected identity: {desc}")
    log(f"{'─' * 72}")

    # Get full decompilation (limit lines per function)
    max_show = 300 if size < 3000 else 150
    decomp = decompile_func(ea, max_lines=max_show)
    log(decomp)

    # Also dump the call graph (callees in address order)
    log(f"\n--- Call graph (callees in address order) ---")
    call_ea = ea
    func_obj = idaapi.get_func(ea)
    if func_obj:
        for head in idautils.Heads(func_obj.start_ea, func_obj.end_ea):
            mnem = idc.print_insn_mnem(head)
            if mnem in ("call",):
                for x in idautils.CodeRefsFrom(head, 0):
                    callee_name = idc.get_func_name(x)
                    callee_func = idaapi.get_func(x)
                    callee_size = callee_func.end_ea - callee_func.start_ea if callee_func else 0
                    log(f"  0x{head:X}: call 0x{x:016X}  {callee_name}  [{callee_size}B]")

log(f"\n{'=' * 72}")
log("All targets decompiled. Done.")

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")

print(f"\nOutput written to {OUTPUT_PATH}")
