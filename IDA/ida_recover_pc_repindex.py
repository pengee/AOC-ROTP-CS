"""
ida_recover_pc_repindex.py  (IDA 9.1 / Python)
==============================================

Recovers the AAoCPlayerController replicated-property -> wire-handle (RepIndex)
mapping from AOCClient-Win64-Shipping.exe.

Method (validated during RE on this IDB):
  * Property metadata lives as FPropertyParamsBase structs in .rdata.
  * Each class has a contiguous qword array (PropPointers[]) whose entries
    point at FPropertyParamsBase structs; entry[i].NameUTF8 (+0x00) is a
    pointer to the property name string.  Array order == RepIndex order.
  * There is NO Z_Construct symbol and NO xref from property name strings to
    code (FName-pool based), so we locate the array by scanning .rdata for a
    run of qwords that all resolve to valid FPropertyParamsBase name strings.
  * The AAoCPlayerController class is identified by a run that contains the
    APlayerController base members PlayerState / Pawn / ControlRotation.

RUN: File -> Script File -> this file.  Output: pc_repindex_map.json
(no IDB modifications; read-only)
"""

import os
import idc
import idaapi
import idautils
import json

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "pc_repindex_map.json")

ANCHOR = {"PlayerState", "Pawn", "ControlRotation"}

# Sub-object classes carried inside the PC bunch (nested RepLayouts).
# Identified by their PropPointers run start addresses (from ida_diag_subobjects.py):
#   0xb73cf20  -> Character class (L=205, contains CharacterName)
#   0xb7b9340  -> BaseCharacterData / PlayerState-ish (L=210, contains bIsDev)
# We dump each run in FULL (no anchor requirement) so any handle index is resolvable.
SUBOBJECT_RUNS = {
    "AoCCharacter": 0xb73cf20,
    "AoCPlayerState": 0xb7b9340,
}


def name_of_fprop(ea):
    """If `ea` points at a FPropertyParamsBase whose +0x00 is a name string,
    return the name; else None."""
    if ea == 0 or idc.get_segm_name(ea) != ".rdata":
        return None
    np = idc.get_qword(ea)
    if np == 0 or idc.get_segm_name(np) != ".rdata":
        return None
    raw = idc.get_bytes(np, 48)
    if not raw or raw[0] == 0 or not (32 <= raw[0] < 127):
        return None
    n = raw.split(b"\x00")[0].decode("ascii", "replace")
    if len(n) > 60 or not any(c.isalnum() for c in n):
        return None
    return n


def find_runs():
    runs = []
    for seg_ea in idautils.Segments():
        if idc.get_segm_name(seg_ea) != ".rdata":
            continue
        end = idc.get_segm_end(seg_ea)
        ea = seg_ea
        run_start = None
        run_len = 0
        while ea + 8 <= end:
            nm = name_of_fprop(idc.get_qword(ea))
            if nm is not None:
                if run_start is None:
                    run_start = ea
                run_len += 1
            else:
                if run_len >= 3:
                    runs.append((run_len, run_start))
                run_start = None
                run_len = 0
            ea += 8
        if run_len >= 3:
            runs.append((run_len, run_start))
    return runs


def main():
    print("[recover] scanning .rdata for PropPointers runs ...")
    runs = find_runs()

    # ---- AAoCPlayerController ----
    candidates = []
    for L, start in runs:
        names = [name_of_fprop(idc.get_qword(start + i * 8)) for i in range(L)]
        if ANCHOR.issubset(set(names)):
            candidates.append((L, start, names))
    if not candidates:
        print("[recover] NO PC run contains all anchors; dumping longest 5 runs:")
        for L, start in sorted(runs, reverse=True)[:5]:
            print(f"   L={L} @{hex(start)} first={name_of_fprop(idc.get_qword(start))}")
    else:
        candidates.sort(reverse=True)
        L, start, names = candidates[0]
        print(f"[recover] PC PropPointers run: L={L} @{hex(start)}")
        props = [{"rep_index": i, "name": names[i], "struct_ea": hex(start + i * 8)}
                 for i in range(L)]
        with open(OUT, "w", encoding="utf-8") as f:
            json.dump({
                "class": "AAoCPlayerController",
                "method": "FPropertyParamsBase PropPointers run scan (.rdata)",
                "array_ea": hex(start),
                "count": len(props),
                "properties": props,
            }, f, indent=2)
        print(f"[recover] wrote {OUT} ({len(props)} props)")
        for p in props:
            print(f"   [{p['rep_index']:3d}] {p['name']}")

    # ---- Sub-objects (PlayerState / Character) ----
    # Dump each known run in FULL so any handle index (e.g. 221) is resolvable.
    for cls, start in SUBOBJECT_RUNS.items():
        out_path = os.path.join(HERE, f"{cls.lower()}_repindex_map.json")
        # walk the contiguous run to its true end
        L = 0
        ea = start
        while name_of_fprop(idc.get_qword(ea)) is not None:
            L += 1
            ea += 8
        names = [name_of_fprop(idc.get_qword(start + i * 8)) or "?" for i in range(L)]
        print(f"[recover] {cls} PropPointers run: L={L} @{hex(start)}")
        props = [{"rep_index": i, "name": names[i], "struct_ea": hex(start + i * 8)}
                 for i in range(L)]
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump({
                "class": cls,
                "method": "FPropertyParamsBase PropPointers run scan (.rdata)",
                "array_ea": hex(start),
                "count": len(props),
                "properties": props,
            }, f, indent=2)
        print(f"[recover] wrote {out_path} ({len(props)} props)")
        for p in props:
            print(f"   [{p['rep_index']:3d}] {p['name']}")


if __name__ == "__main__":
    main()
