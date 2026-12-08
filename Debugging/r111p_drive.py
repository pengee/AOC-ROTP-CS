#!/usr/bin/env python3
"""r111p session driver: capture the cooldown consumer's inputs+output via x64dbg-MCP (HTTP).

SOFTWARE BREAKPOINTS ONLY (the r111o session's DR watchpoints coincided with x64dbg's own
fastfail abort - see docs/RUNBOOK-batch-r111.md crash post-mortem). UE4SS INERT first:
ren dwmapi.dll dwmapi.dll.EU4SS.

VERIFIED 2026-12-03 against AOCClient-Win64-Shipping.exe.i64 (imagebase 0; the OLD banked
anchor 0x6A57481 was WRONG - that address is `mov rsp,r11` epilogue code). Real layout:

  sub_6A56D80 = AoCExpression::get_remaining_ability_cooldown
    0x6A56EE6  call sub_60A31C0      ; RAX = AbilityComponent (RSI after)
    0x6A56EFC  mov  rcx, [rax]       ; vtable
    0x6A56EFF  mov  rdi, [rcx+648h]  ; RDI = virtual fnptr (survives callee-saved regs)
    0x6A56F2C  call rdi              ; CALL SITE 1: rcx=comp rdx=KEY rdi=virtual   <<< HARVEST A
    0x6A56F2E  cvtss2sd xmm0, xmm0   ; right after: XMM0 = REMAINING (float)        <<< HARVEST B
    0x6A56F41  call rdi              ; CALL SITE 2 (cache-hit path)                 <<< HARVEST A'

  sub_6A48520 = AoCExpression::get_initial_ability_cooldown (mirror)
    0x6A4869F  mov  rdi, [rcx+650h]
    0x6A486CC / 0x6A486E1  call rdi  ; rcx=comp rdx=KEY
    0x6A486CE / 0x6A486E3  cvtss2sd  ; XMM0 = INITIAL (float)

THE WHOLE LAW IN ONE PAUSE: at a call-site hit we read RDI (-> RVA = the virtual, whose BODY
is then statically decompilable in IDA: clock source + comparison + lookup), RCX (component),
RDX (the lookup KEY the client queries our Cooldowns array with - 32B dumped below), and at a
post-call hit XMM0 = the number the bar actually received.

Usage:  python -I r111p_drive.py <command>
  hello                 - list plugin tool names (verify TOOLS at attach)
  state                 - debug_get_state
  base                  - module base (ASLR daily - NEVER hardcode)
  arm                   - software BP on ALL 6 anchors (rem+ini), run; then: cast once, hover the icon
  wait                  - poll until paused
  harvest               - dispatch on RIP: call-site -> rdi/rcx/rdx + VIRTUAL RVA + 32B at rdx;
                          post-call -> xmm0-3; THEN CLEARS ALL BPs and runs (no pause storm)
  armvirtual <rva>      - optional: software BP at base+rva (only if IDA of the body leaves questions)
  run / clear / raw <tool> [json]
"""
import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from x64_http import call  # noqa: E402

# module-relative anchors, IDA-verified 2026-12-03 (imagebase 0)
ANCHORS = {
    "rem_call1": 0x6A56F2C,   # call rdi - remaining cooldown, miss path
    "rem_post":  0x6A56F2E,   # cvtss2sd - XMM0 = remaining (float32!)
    "rem_call2": 0x6A56F41,   # call rdi - remaining, cache-hit path
    "ini_call1": 0x6A486CC,   # call rdi - initial cooldown
    "ini_post":  0x6A486CE,   # cvtss2sd - XMM0 = initial (float32)
    "ini_call2": 0x6A486E1,   # call rdi - initial, cache-hit path
}
CALLSITE_NAMES = ("rem_call1", "rem_call2", "ini_call1", "ini_call2")
POST_NAMES = ("rem_post", "ini_post")
SERIALIZER = 0x59D0030        # Cooldowns FastArray delta serializer (fallback anchor, fires per replication)

TOOLS = {
    "state": "debug_get_state", "run": "debug_run", "pause": "debug_pause",
    "main_module": "module_get_main", "bp_set": "breakpoint_set",
    "bp_delete": "breakpoint_delete", "bp_delete_all": "breakpoint_delete_all",
    "bp_list": "breakpoint_list", "regs": "register_get_batch", "reg": "register_get",
    "mem": "memory_read",
}


def out(x):
    print(json.dumps(x, ensure_ascii=False, indent=1) if not isinstance(x, str) else x)


def module_base():
    r = call(TOOLS["main_module"], {})
    for k in ("value", "address", "base", "module_base"):
        if isinstance(r, dict) and k in r:
            return int(str(r[k]), 16)
    if isinstance(r, int):
        return r
    if isinstance(r, str):
        return int(r, 16)
    raise ValueError(f"unparsed module base: {r!r}")


def bp_set_soft(addr):
    last = None
    for shape in ({"address": hex(addr)}, {"addr": hex(addr)}, {"address": hex(addr), "type": "software"}):
        last = call(TOOLS["bp_set"], shape)
        if not (isinstance(last, dict) and (last.get("error") or last.get("success") is False)):
            return last
    return last


def get_regs(names):
    for shape in ({"registers": names}, {"names": names}, {"register_names": names}):
        r = call(TOOLS["regs"], shape)
        if isinstance(r, dict) and r.get("error"):
            continue
        if r:
            return r
    return {n: call(TOOLS["reg"], {"name": n}) for n in names}


def reg_int(regs, name):
    v = regs.get(name.lower(), regs.get(name)) if isinstance(regs, dict) else None
    if isinstance(v, dict):
        v = v.get("value", v)
    try:
        return int(str(v).strip().lower().replace("0x", "").split('"')[0].split("'")[0], 16)
    except Exception:
        return None


def main(argv):
    cmd = argv[0] if argv else "help"

    if cmd == "hello":
        import urllib.request
        req = urllib.request.Request("http://10.10.10.10:3000/mcp", data=json.dumps(
            {"jsonrpc": "2.0", "id": 1, "method": "tools/list", "params": {}}).encode(),
            headers={"Content-Type": "application/json"})
        with urllib.request.urlopen(req, timeout=30) as r:
            d = json.load(r)
        for t in d["result"]["tools"]:
            print(t["name"])
        return

    if cmd == "state":
        out(call(TOOLS["state"], {})); return

    if cmd == "base":
        print(hex(module_base())); return

    if cmd == "arm":
        b = module_base()
        call(TOOLS["bp_delete_all"], {})
        hits = {n: hex(b + a) for n, a in ANCHORS.items()}
        for n, a in ANCHORS.items():
            hits[n] = {"addr": hex(b + a), "set": bp_set_soft(b + a)}
        out(hits)
        out({"run": call(TOOLS["run"], {})})
        print("armed 6 anchors; now: cast QuickWit once and HOVER the icon -> `wait` -> `harvest`")
        return

    if cmd == "wait":
        t0 = time.time()
        while True:
            s = json.dumps(call(TOOLS["state"], {})).lower()
            if "paused" in s or "breakpoint" in s:
                print(f"PAUSED after {time.time()-t0:.1f}s"); return
            time.sleep(2)

    if cmd == "harvest":
        b = module_base()
        names = (["rip", "rsp", "rcx", "rdx", "rsi", "rdi", "r8", "r9"]
                 + [f"xmm{i}" for i in range(4)]
                 + [f"xmm{i}.low" for i in range(4)]
                 + [f"xmm{i}.high" for i in range(4)])
        regs = get_regs(names)
        rd = regs if isinstance(regs, dict) else {}
        rip = reg_int(rd, "rip")
        off = (rip - b) if rip is not None else None
        name = next((n for n, a in ANCHORS.items() if a == off), None)
        out({"base": hex(b), "RIP": hex(rip) if rip is not None else None,
             "RIP_off": hex(off) if off is not None else None, "anchor": name, "regs": regs})
        if name in CALLSITE_NAMES:
            rdi = reg_int(rd, "rdi"); rdx = reg_int(rd, "rdx"); rcx = reg_int(rd, "rcx")
            if rdi is not None and b < rdi < b + 0xE555000:
                print(f">>> VIRTUAL RVA = {rdi - b:#x}  (IDA: decompile base0+{rdi - b:#x} = the clock + lookup law)")
            elif rdi is not None:
                print(f"!!! RDI {rdi:#x} outside module - heap vtable? report raw")
            if rdx:
                print(f">>> KEY ptr rdx={rdx:#x} - first 32 bytes:")
                out({"key@rdx(32B)": call(TOOLS["mem"], {"address": hex(rdx), "size": 32})})
                out({"key-8-before": call(TOOLS["mem"], {"address": hex(rdx - 8), "size": 8})})
            if rcx:
                print(f">>> component rcx={rcx:#x} vtable qword:")
                out({"comp[0]": call(TOOLS["mem"], {"address": hex(rcx), "size": 8})})
        elif name in POST_NAMES:
            print(f"RESULT float capture ({name}): xmm fields above; .low = the float the bar received")
        out({"clearing_all_bps": call(TOOLS["bp_delete_all"], {}), "run": call(TOOLS["run"], {})})
        print("one clean capture done; paste the block above")
        return

    if cmd == "armvirtual":
        rva = int(argv[1], 16) if argv[1].lower().startswith("0x") else int(argv[1])
        b = module_base()
        call(TOOLS["bp_delete_all"], {})
        out({"bp@virtual": hex(b + rva), "set": bp_set_soft(b + rva)})
        out({"run": call(TOOLS["run"], {})})
        return

    if cmd == "run":
        out(call(TOOLS["run"], {})); return

    if cmd == "clear":
        out(call(TOOLS["bp_delete_all"], {})); out(call(TOOLS["run"], {})); return

    if cmd == "raw":
        out(call(argv[1], json.loads(argv[2]) if len(argv) > 2 else {})); return

    print(__doc__)


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(__doc__); sys.exit(1)
    main(sys.argv[1:])
