"""
ida_find_content_block_strings.py  (IDA 9.1 / Python)
======================================================
Stage 1A: Locate content-block parsing functions by finding error/status
string xrefs in AOCClient-Win64-Shipping.exe.

Shipping builds may have debug strings STRIPPED — in that case this script
will find nothing, and we fall back to Stage 1B (vtbl / pattern search).

Run: File -> Script file -> this file, or paste into IDA Python console.
Output: written to output/ida_find_content_block_strings_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)
OUTPUT_PATH = os.path.join(OUTPUT_DIR, "ida_find_content_block_strings_output.txt")

TARGET_STRINGS = [
    "ReadContentBlockHeader",
    "ReadContentBlockPayload",
    "ReadFieldHeaderAndPayload",
    "Unable to read sub-object class",
    "SubObj == NULL",
    "ContentBlockFail",
    "ContentBlockHeaderObjFail",
    "SerializeNewActor failed",
    "Unresolved Archetype GUID",
    "failed to find/spawn actor",
    "Bunch.IsError",
    "bunch header overflowed",
    "0's in last byte",
    "ReadFieldHeaderAndPayload: Error reading RepIndex",
    "SetChannelActor",
    "ReceivedBunch",
    "Queuing bunch with unreceived dependency",
]

_lines = []


def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()


def get_func_name_at(ea):
    f = idaapi.get_func(ea)
    if f:
        return idc.get_func_name(f.start_ea)
    return f"sub_na_0x{ea:X}"


log("=" * 72)
log("Stage 1A: Finding content-block parsing strings in IDB")
log(f"IDA version: {idaapi.get_kernel_version()}")
log(f"Database: {idc.get_idb_path()}")
log(f"Target strings: {len(TARGET_STRINGS)}")
log("=" * 72)

found_any = False
for s in idautils.Strings():
    try:
        val = str(s)
    except Exception:
        continue
    for target in TARGET_STRINGS:
        if target in val:
            found_any = True
            xrefs = list(idautils.XrefsTo(s.ea, 0))
            log(f"\n--- String @ 0x{s.ea:016X} ---")
            log(f"    \"{val[:100]}\"")
            if xrefs:
                log(f"    Xrefs ({len(xrefs)}):")
                for x in xrefs[:10]:
                    fn = get_func_name_at(x.frm)
                    log(f"      0x{x.frm:016X}  {fn}")
            else:
                log("    (no xrefs — data-only or never referenced)")
            break

if not found_any:
    log("\n!!! NO TARGET STRINGS FOUND — debug strings are stripped in this build.")
    log("    Run Stage 1B (vtbl / pattern search) instead.")

log("\n" + "=" * 72)
log("Done.")

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")
print(f"\nOutput written to {OUTPUT_PATH}")
