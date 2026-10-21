"""V45 field-space decoder (round 45, 2026-10-14).

Turns the x64dbg v45 trace (x64_bp_setup_v45_field_space_dump.dd64) into the TRUE
handle -> (FProperty|UFunction, name) map for every class whose segment list the client
built. The builder BPs (inside sub_1637460) log one line per entry as it is inserted:

  V45 PROP h={p:[rbx+8]} obj={p:r12} name={p:[r12+8]} hash={p:[rbx+C]} node={p:rdi} nstart={p:[rdi]}
  V45 FN h={p:r12d} fn={p:[r14]} hash={p:r13d} node={p:rdi} nstart={p:[rdi]}
  V45 FNAME fn={p:rbx} fname={p:[rbx+18]}
  V45 LIST actor={p:rdx} head={p:r8} ...

8-byte reads (the x64dbg [x] quirk): the low dword = the field at the offset.
  PROP h   = [rbx+8]  -> handle = low dword, hash = high dword
  PROP name = [r12+8] -> FName: index = low dword, number = high dword
  FN h     = r12d (the handle directly); fn = [r14] = UFunction|1 (tagged)
  FNAME    = the untagged UFunction + its FName at +0x18
  LIST     = actor ptr, head node (start = low dword of [r8], count = low of [r8+28])

Usage:  python -X utf8 v45_decode_field_space.py [trace_path]
Output: Debugging/output/v45_field_space_map.txt
"""
import io
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TRACE = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v45_field_space_dump.txt")
DICT = os.path.join(ROOT, "ClientLogs", "fname_dictionary.json")
OUT = os.path.join(ROOT, "Debugging", "output", "v45_field_space_map.txt")

RE_PROP = re.compile(
    r"V45 PROP h=([0-9A-F]+) obj=([0-9A-F]+) name=([0-9A-F]+) hash=([0-9A-F]+) node=([0-9A-F]+) nstart=([0-9A-F]+)")
RE_FN = re.compile(
    r"V45 FN h=([0-9A-F]+) fn=([0-9A-F]+) hash=([0-9A-F]+) node=([0-9A-F]+) nstart=([0-9A-F]+)")
RE_FNAME = re.compile(r"V45 FNAME fn=([0-9A-F]+) fname=([0-9A-F]+)")
RE_LIST = re.compile(
    r"V45 LIST actor=([0-9A-F]+) head=([0-9A-F]+) start=([0-9A-F]+) cnt=([0-9A-F]+)")


def load_names():
    with io.open(DICT, "r", encoding="utf-8") as f:
        return {int(k): v for k, v in json.load(f).items()}


def main():
    names = load_names()
    props, fns, fnames, lists = [], [], {}, []
    with io.open(TRACE, "r", encoding="utf-8", errors="replace") as f:
        for line in f:
            m = RE_PROP.search(line)
            if m:
                hv, obj, nm, hs, node, nstart = (int(x, 16) for x in m.groups())
                props.append({
                    "handle": hv & 0xFFFFFFFF, "hash": hv >> 32, "obj": obj,
                    "nameidx": nm & 0xFFFFFFFF, "namenum": nm >> 32,
                    "node": node, "nstart": nstart & 0xFFFFFFFF,
                })
                continue
            m = RE_FN.search(line)
            if m:
                h, fn, hs, node, nstart = (int(x, 16) for x in m.groups())
                fns.append({"handle": h, "fn": fn, "hash": hs, "node": node,
                            "nstart": nstart & 0xFFFFFFFF})
                continue
            m = RE_FNAME.search(line)
            if m:
                fn, fname = (int(x, 16) for x in m.groups())
                fnames[fn] = fname & 0xFFFFFFFF
                continue
            m = RE_LIST.search(line)
            if m:
                actor, head, start, cnt = (int(x, 16) for x in m.groups())
                lists.append({"actor": actor, "head": head,
                              "start": start & 0xFFFFFFFF, "count": cnt & 0xFFFFFFFF})

    # resolve names
    for p in props:
        p["name"] = names.get(p["nameidx"], "<<FName %d>>" % p["nameidx"])
    for e in fns:
        e["name"] = names.get(fnames.get(e["fn"] & ~1, -1), None)

    lines = ["=== V45 field-space map (round 45) ===",
             "trace: %s" % os.path.basename(TRACE),
             "props=%d fns=%d fnames=%d lists=%d" % (len(props), len(fns), len(fnames), len(lists)),
             ""]

    lines.append("--- actor -> head (V45 LIST, deduped) ---")
    seen = set()
    for L in lists:
        key = (L["actor"], L["head"])
        if key in seen:
            continue
        seen.add(key)
        lines.append("  actor=%X head=%X headstart=%d headcount=%d" %
                     (L["actor"], L["head"], L["start"], L["count"]))

    # group entries by node, then by nstart (class segment)
    nodes = {}
    for p in props:
        nodes.setdefault(p["node"], {"nstart": p["nstart"], "props": [], "fns": []})
        nodes[p["node"]]["props"].append(p)
    for e in fns:
        nodes.setdefault(e["node"], {"nstart": e["nstart"], "props": [], "fns": []})
        nodes[e["node"]]["fns"].append(e)

    lines.append("")
    lines.append("--- per-node (class segment) handle tables ---")
    for node in sorted(nodes, key=lambda n: nodes[n]["nstart"]):
        seg = nodes[node]
        entries = ([("PROP", p["handle"], p["name"], p) for p in seg["props"]] +
                   [("FN", e["handle"], e["name"] or ("<?UFUNC %X>" % (e["fn"] & ~1)), e)
                    for e in seg["fns"]])
        entries.sort(key=lambda x: x[1])
        lines.append("")
        lines.append("node %X  start=%d  (%d props + %d fns)" %
                     (node, seg["nstart"], len(seg["props"]), len(seg["fns"])))
        for kind, h, nm, raw in entries:
            lines.append("  h=%-5d %-4s %s" % (h, kind, nm))

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with io.open(OUT, "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    print("\n".join(lines[:40]))
    print("...")
    print("full map -> %s" % OUT)


if __name__ == "__main__":
    main()
