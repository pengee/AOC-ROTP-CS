"""
ida_find_code_xrefs.py  (IDA 9.1 / Python)
===========================================
Finds functions that USE the content-block error strings, by locating
REFERENCES to the FText data structures that contain them.

In UE5 shipping builds, format strings live in .rdata as FText/FMsg data
blocks. Code that uses them loads the DATA STRUCTURE address, not the raw
string pointer, so searching for string xrefs finds nothing.

Strategy:
  1. Target FText data structure addresses near each known error string
     (the string container is usually a few bytes before the string itself)
  2. Search .text for references to those container addresses
  3. Decompile any containing function found

Run: File -> Script file.
Output: output/ida_find_code_xrefs_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_find_code_xrefs_output.txt")

_lines = []

def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()

# Known error strings (from Stage 1A)
# Each entry: (label, string_address, guessed_container_address_before_string)
# The container is typically a FText/FMsg struct that holds a pointer to the string.
# Containers usually start at a 8-byte aligned address near the string.
TARGETS = [
    # ReadContentBlockPayload FAILED at 0xA8A6790 — container likely at 0xA8A6768
    ("ReadContentBlockPayload_FAILED",      0xA8A6790, 0xA8A6768),
    # ReadContentBlockPayload FAILED (internal) at 0xA8A68B0
    ("ReadContentBlockPayload_FAILED_int",  0xA8A68B0, 0xA8A6888),
    # Read NumPayloadBits FAILED at 0xA8A8960
    ("ReadNumPayloadBits_FAILED",           0xA8A8960, 0xA8A8938),
    # ReadContentBlockPayload: ReadContentBlockHeader FAILED at 0xA8A8820
    ("ReadContentBlockHeader_FAILED",       0xA8A8820, 0xA8A87F8),
    # SerializeNewActor failed at 0xA8A6440
    ("SerializeNewActor_FAILED",            0xA8A6440, 0xA8A6420),
    # ReadContentBlockHeader: after bOutHasRepLayout at 0xA8A76C0
    ("ReadContentBlockHeader_after_rep",    0xA8A76C0, 0xA8A76A0),
    # ReadContentBlockHeader: after actor bit at 0xA8A77D0
    ("ReadContentBlockHeader_after_actor",  0xA8A77D0, 0xA8A77A8),
    # ReadContentBlockHeader: after SerializeObject at 0xA8A78C0
    ("ReadContentBlockHeader_after_so",     0xA8A78C0, 0xA8A7898),
    # Bunch.IsError after bOutHasRepLayout at 0xA8A76C0 (same as above)
    ("Bunch_IsError_after_bOutHasRepLayout", 0xA8A76C0, 0xA8A76A0),
    # ContentBlockHeaderObjFail at 0x9F5C3C8
    ("ContentBlockHeaderObjFail",           0x9F5C3C8, 0x9F5C3A0),
    # ContentBlockFail at 0x9F609F0
    ("ContentBlockFail",                    0x9F609F0, 0x9F609D0),
    # ReadFieldHeaderAndPayload: various at 0xA8A8B30 etc.
    ("ReadFieldHeader_ErrorReadHandle",     0xA8A8B30, 0xA8A8B08),
    ("ReadFieldHeader_HandleTooLarge",      0xA8A8BF0, 0xA8A8BC8),
    ("ReadFieldHeader_ErrorReadRepIndex",   0xA8A8ED0, 0xA8A8EB0),
    ("ReadFieldHeader_ErrorReadNumBits",    0xA8A90B0, 0xA8A9088),
]

log("=" * 72)
log("Finding code xrefs to content-block FText data structures")
log(f"Targets: {len(TARGETS)}")
log("=" * 72)

def get_func_name_at(ea):
    f = idaapi.get_func(ea)
    if f:
        return idc.get_func_name(f.start_ea)
    return f"(no_func_0x{ea:X})"

def get_section_name(ea):
    try:
        name = idc.get_segm_name(ea)
        return name if name else "???"
    except Exception:
        return "???"

found_any = False

for label, str_addr, container_addr in TARGETS:
    log(f"\n--- {label} ---")
    log(f"  String @ 0x{str_addr:016X}")
    log(f"  Container @ 0x{container_addr:016X}  [{get_section_name(container_addr)}]")

    all_xrefs = list(idautils.XrefsTo(container_addr, 0))
    code_xrefs = []
    data_xrefs = []

    for x in all_xrefs:
        sec = get_section_name(x.frm)
        if sec == ".text":
            code_xrefs.append(x.frm)
        else:
            data_xrefs.append(x.frm)

    log(f"  Total xrefs: {len(all_xrefs)}  (code: {len(code_xrefs)}, data: {len(data_xrefs)})")

    if code_xrefs:
        found_any = True
        for ea in code_xrefs:
            fn = get_func_name_at(ea)
            log(f"    CODE 0x{ea:016X}  {fn}")
            # Decompila if the function is reasonable size
            func = idaapi.get_func(ea)
            if func:
                size = func.end_ea - func.start_ea
                if size < 10000:  # only decompile reasonable functions
                    log(f"    Decompiling function at 0x{func.start_ea:X} [{size}B]...")
                    try:
                        cfunc = idaapi.decompile(func.start_ea)
                        text = str(cfunc)
                        lines = text.split("\n")
                        for i, line in enumerate(lines[:100]):
                            log(f"      {line}")
                        if len(lines) > 100:
                            log(f"      ... ({len(lines) - 100} more lines)")
                    except Exception as e:
                        log(f"      [decompile failed: {e}]")
                else:
                    log(f"    (function too large: {size}B, skipping decompile)")
    if data_xrefs:
        for ea in data_xrefs[:3]:
            sec = get_section_name(ea)
            log(f"    DATA 0x{ea:016X}  [{sec}]")

if not found_any:
    log("\nNO CODE XREFS FOUND to any target container address.")
    log("The FText data structures are referenced indirectly.")
    log("Trying backup: search for xrefs TO sub_1D411A0 (ENetCloseResult::ToString)...")
    log("")
    # Find callers of ENetCloseResult::ToString (sub_1D411A0)
    tostring_ea = 0x1D411A0
    xrefs = list(idautils.XrefsTo(tostring_ea, 0))
    code_callers = set()
    for x in xrefs:
        sec = get_section_name(x.frm)
        if sec == ".text":
            f = idaapi.get_func(x.frm)
            if f:
                code_callers.add(f.start_ea)
    log(f"  ENetCloseResult::ToString callers (unique functions): {len(code_callers)}")
    for ea in sorted(code_callers):
        name = idc.get_func_name(ea)
        func = idaapi.get_func(ea)
        size = func.end_ea - func.start_ea if func else 0
        log(f"    0x{ea:016X}  {name}  [{size}B]")
        # Decompila
        if size < 10000:
            try:
                cfunc = idaapi.decompile(ea)
                text = str(cfunc)
                lines = text.split("\n")
                log(f"    Decompiled ({len(lines)} lines):")
                for i, line in enumerate(lines[:80]):
                    log(f"      {line}")
                if len(lines) > 80:
                    log(f"      ... ({len(lines) - 80} more lines)")
            except Exception as e:
                log(f"      [decompile failed: {e}]")
        log("")

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")

print(f"\nOutput written to {OUTPUT_PATH}")
print("Done.")
