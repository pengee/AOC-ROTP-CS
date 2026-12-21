#!/usr/bin/env python3
"""r144 hotbar dig - C->S/S->C RPC-name census across genuine + emulator client logs.

Purpose: settle, per log, whether ServerSetActionbarSlotUseData uplinks exist, how many
bar/ability/FTUE-related RPCs fire, and (genuine) which RPC NAMES the client actually
RECEIVED (LogNetTraffic names received RPCs in the "  RPC <outer>::<name>" /
"Actor <Class> <path>::<name>" narration; we harvest any '::'-bearing message).

Usage:  python -I -X utf8 Debugging\\r144_hotbar_rpc_census.py
Writes: Debugging/output/r144-rpc-census.md + r144-rpc-census.tsv
"""
from __future__ import annotations
import os, re, json
from collections import Counter, defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Debugging", "output")

LOGS = [  # (label, kind, relpath)
    ("genuine-replay-2026-10-09", "genuine", r"ClientLogs\AOC_replay.log"),
    ("r106-2026-11-23",           "emu",     r"ClientLogs\AOC-prev-r106.log"),
    ("r107p-2026-11-27",          "emu",     r"ClientLogs\AOC-r107p-tag-fix.log"),
    ("run1-2026-12-11",           "emu",     r"ClientLogs\AOC-run1.log"),
    ("r131-2026-12-15",           "emu",     r"ClientLogs\AOC_5429E4D3D50D0000.log"),
    ("r143-2026-12-21",           "emu",     r"ClientLogs\AOC-r143-2026-12-21.log"),
]

RE_MSG = re.compile(r'"message":"(.*?)"(?:,"[a-z_]+)?"\}\s*$')
# "Sent RPC: <Class> <path>::<Name> [<x> bytes]"
RE_SENT = re.compile(r"Sent RPC: (\S+) .*?::([A-Za-z_0-9]+)(?:\s*\[([\d.]+)\s*(\w+)\])?")
# received-RPC narration candidates: any message with "RPC" + "::name" that is NOT Sent
RE_RECV = re.compile(r"(?:Received|Process[a-z]* ?)RPC[^\n]*?::([A-Za-z_0-9]+)")
RE_ANY_QUAL = re.compile(r"::([A-Z][A-Za-z_0-9]+)")
# HUD / widget lifecycle
RE_HUD = re.compile(r"(?i)(AOCHUD|InitializeHUD|HUDMode|CreateWidget|PushWidget|SetViewportClient|ActivateWidget)")
RE_FTIME = re.compile(r"(?i)FTUE")
RE_ABIL = re.compile(r"(?i)abilit")
RE_BAR  = re.compile(r"(?i)action.?bar|hotbar")

def census(path: str):
    sent = Counter(); sent_bytes = defaultdict(list)
    recv = Counter()
    hud = Counter(); ftue = Counter(); abil = Counter(); bar = Counter()
    n_lines = 0
    with open(path, encoding="utf-8", errors="replace") as f:
        for raw in f:
            n_lines += 1
            m = RE_MSG.search(raw)
            msg = m.group(1) if m else raw
            ms = RE_SENT.search(msg)
            if ms:
                sent[ms.group(2)] += 1
                if ms.group(3):
                    sent_bytes[ms.group(2)].append((ms.group(3), ms.group(4)))
                continue
            mr = RE_RECV.search(msg)
            if mr:
                recv[mr.group(1)] += 1
            elif "::" in msg and "RPC" in msg:
                for x in RE_ANY_QUAL.findall(msg):
                    recv[x] += 1
            if RE_BAR.search(msg):
                bar[msg[:120]] += 1
            if RE_HUD.search(msg):
                hud[RE_HUD.search(msg).group(1).lower()] += 1
            if RE_FTIME.search(msg):
                ftue[msg[:100]] += 1
            if RE_ABIL.search(msg):
                abil[msg[:100]] += 1
    return dict(lines=n_lines, sent=sent, sent_bytes=dict(sent_bytes), recv=recv,
                hud=hud, ftue=ftue, abil=abil, bar=bar)

def main():
    os.makedirs(OUT, exist_ok=True)
    all_rows = {}
    for label, kind, rel in LOGS:
        p = os.path.join(ROOT, rel)
        if not os.path.exists(p):
            print(f"skip {label}: missing"); continue
        print(f"census {label} ({os.path.getsize(p)/1e6:.1f} MB)...", flush=True)
        all_rows[label] = census(p)
        print(f"  lines={all_rows[label]['lines']}  sentRPC-types={len(all_rows[label]['sent'])}", flush=True)

    tsv = os.path.join(OUT, "r144-rpc-census.tsv")
    names = sorted({n for r in all_rows.values() for n in r["sent"]})
    with open(tsv, "w", encoding="utf-8", newline="") as f:
        f.write("rpc\t" + "\t".join(all_rows) + "\n")
        for n in names:
            f.write(n + "\t" + "\t".join(str(r["sent"].get(n, 0)) for r in all_rows.values()) + "\n")

    md = os.path.join(OUT, "r144-rpc-census.md")
    with open(md, "w", encoding="utf-8") as f:
        f.write("# r144 hotbar dig - C->S 'Sent RPC' name census per client log\n\n")
        f.write("Counts are whole-log (genuine log holds 4 connection attempts; r143 holds 1 session + teardown).\n\n")
        f.write("| rpc | " + " | ".join(all_rows) + " |\n|---|" + "---|" * len(all_rows) + "\n")
        for n in names:
            row = [str(r["sent"].get(n, 0)) for r in all_rows.values()]
            f.write(f"| {n} | " + " | ".join(row) + " |\n")
        f.write("\n## ServerSetActionbarSlotUseData payload-size notes\n\n")
        for label, r in all_rows.items():
            sizes = r["sent_bytes"].get("ServerSetActionbarSlotUseData", [])
            f.write(f"- {label}: {len(sizes)} calls" + (f", sizes={sorted(set(s+b for s,b in sizes))}" if sizes else "") + "\n")
    print("wrote", tsv); print("wrote", md)

    # focused tables
    for label, r in all_rows.items():
        if label.startswith("genuine"):
            g = r
            fq = os.path.join(OUT, "r144-genuine-bar-hud-lines.md")
            with open(fq, "w", encoding="utf-8") as f:
                f.write("# r144 - genuine log: bar/HUD/FTUE-related line inventory\n\n")
                f.write(f"- lines total: {g['lines']}\n")
                f.write(f"- 'ctionbar' variants: {sum(g['bar'].values())}\n")
                f.write(f"- HUD keyword lines: {dict(g['hud'])}\n")
                f.write(f"- FTUE lines: {sum(g['ftue'].values())}\n")
                f.write(f"- ability lines: {sum(g['abil'].values())}\n\n")
                f.write("## top FTUE message heads\n\n")
                for msg, c in g["ftue"].most_common(15):
                    f.write(f"- {c:>6}  {msg}\n")
                f.write("\n## top ability message heads\n\n")
                for msg, c in g["abil"].most_common(20):
                    f.write(f"- {c:>6}  {msg}\n")
            print("wrote", fq)

if __name__ == "__main__":
    main()
