"""
ida_extract_content_block_grammar.py  (IDA 9.1 / Python)
=========================================================
Stage 3: RE the Content Block Header grammar from a decompiled function.

Only useful AFTER Stage 1A/1B/C identifies the target functions.

How to use:
  1. Run Stage 1A (string scan) or 1B (vtbl) or 1C (size scan)
  2. Pick a candidate function address
  3. Set TARGET_EA below to the function address
  4. File -> Script file -> this file

The script will dump: full pseudocode, call graph, assembly preamble.
Output: written to output/ida_extract_content_block_grammar_output.txt
"""

import os
import sys
import idaapi
import idautils
import idc

OUTPUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
os.makedirs(OUTPUT_DIR, exist_ok=True)

TARGET_EA: int = 0x1D411A0

OUTPUT_PATH = os.path.join(OUTPUT_DIR, f"ida_extract_content_block_grammar_output{str(TARGET_EA)}.txt")

_lines = []


def log(msg):
    _lines.append(str(msg))
    print(msg)
    sys.stdout.flush()


def find_call_targets(func_ea: int):
    calls = {}
    func = idaapi.get_func(func_ea)
    if not func:
        return calls
    for head in idautils.Heads(func.start_ea, func.end_ea):
        mnem = idc.print_insn_mnem(head)
        if mnem in ("call", "jmp"):
            for x in idautils.CodeRefsFrom(head, 0):
                calls[head] = x
    return calls


def describe_function_name(ea):
    name = idc.get_func_name(ea)
    if name and name.startswith("sub_"):
        for s in idautils.Strings():
            try:
                val = str(s)
            except Exception:
                continue
            if len(val) < 4 or len(val) > 60:
                continue
            for x in idautils.XrefsTo(s.ea, 0):
                f = idaapi.get_func(x.frm)
                if f and f.start_ea == ea:
                    return f"{name} (refs '{val[:40]}')"
        return f"{name} (no string hint)"
    return name or "???"


def extract_read_sequence(func_ea: int):
    calls = find_call_targets(func_ea)
    if not calls:
        return []
    results = []
    for call_ea, target in sorted(calls.items()):
        callee_size = 0
        callee_func = idaapi.get_func(target)
        if callee_func:
            callee_size = callee_func.end_ea - callee_func.start_ea
        desc = describe_function_name(target)
        if callee_size < 50:
            classification = "small helper"
        elif callee_size < 200:
            classification = "medium function"
        else:
            classification = "large function"
        results.append({
            "call_ea": call_ea,
            "target": target,
            "size": callee_size,
            "desc": desc,
            "classification": classification,
        })
    return results


if TARGET_EA == 0:
    log("ERROR: Set TARGET_EA to the function address to analyze.")
    log("e.g. TARGET_EA = 0x7FF65C19CFA0")
else:
    func = idaapi.get_func(TARGET_EA)
    if not func:
        log(f"ERROR: No function found at 0x{TARGET_EA:X}")
    else:
        name = idc.get_func_name(TARGET_EA)
        size = func.end_ea - func.start_ea
        log(f"Analyzing: 0x{TARGET_EA:X}  {name}  [{size}B]\n")

        log("─" * 60)
        log("Call targets (in address order, revealing read sequence):")
        log("─" * 60)
        seq = extract_read_sequence(TARGET_EA)
        for s in seq:
            hint = ""
            if s["size"] < 50:
                hint = " [SMALL — maybe bit reader/writer]"
            elif s["size"] < 200:
                hint = " [MEDIUM — maybe int serializer / guid reader]"
            else:
                hint = " [LARGE — maybe block/actor handler]"
            log(f"  0x{s['call_ea']:X}: call 0x{s['target']:016X}  {s['desc']}{hint}")

        log("\n" + "─" * 60)
        log("Decompiled pseudocode:")
        log("─" * 60)
        try:
            cfunc = idaapi.decompile(TARGET_EA)
            text = str(cfunc)
            lines = text.split("\n")
            for i, line in enumerate(lines[:300]):
                log(line)
            if len(lines) > 300:
                log(f"... ({len(lines) - 300} more lines)")
        except Exception as e:
            log(f"[decompile failed: {e}]")

        log("\n" + "─" * 60)
        log("Assembly (first 100 instructions):")
        log("─" * 60)
        count = 0
        for head in idautils.Heads(func.start_ea, func.end_ea):
            if count >= 100:
                break
            log(f"  0x{head:X}: {idc.GetDisasm(head)}")
            count += 1

with open(OUTPUT_PATH, "w", encoding="utf-8") as o:
    o.write("\n".join(_lines))
    o.write("\n")
print(f"\nOutput written to {OUTPUT_PATH}")
