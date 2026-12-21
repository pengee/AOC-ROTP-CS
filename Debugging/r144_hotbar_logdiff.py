#!/usr/bin/env python3
"""r144 hotbar dig - THE line-presence diff table (genuine vs emulator client logs).

Single streaming pass per log. For each probe pattern we record: count, up to 3 sample
lines (timestamp/category/verbosity + message head), and we ALSO record the per-log
category histogram so a zero-count line can be read against channel availability
(e.g. LogRep VeryVerbose is OFF in the genuine log -> AddPropertyCmd=0 there is a
VERBOSITY fact, not an event fact; LogNetTraffic 'Sent RPC' is ON on both sides ->
ServerSetActionbarSlotUseData 0-vs-4 IS an event fact).

Usage:  python -I -X utf8 Debugging\\r144_hotbar_logdiff.py
Writes: Debugging/output/r144-hotbar-logdiff.md
"""
from __future__ import annotations
import json, os, re
from collections import Counter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Debugging", "output")

LOGS = [
    ("GENUINE (AOC_replay.log, 2026-10-09, 4 attempts)", r"ClientLogs\AOC_replay.log"),
    ("EMU r106 (AOC-prev-r106.log, Bard era)",           r"ClientLogs\AOC-prev-r106.log"),
    ("EMU r131 (AOC_5429E4D3D50D0000.log, Bard era)",    r"ClientLogs\AOC_5429E4D3D50D0000.log"),
    ("EMU r143 (AOC-r143-2026-12-21.log, Mage curated)", r"ClientLogs\AOC-r143-2026-12-21.log"),
]

# (probe-name, regex on the decoded MESSAGE (+ optional Function field, joined))
PROBES = [
    ("bar: RPC-name 'ActionbarSlot' anywhere", re.compile(r"ActionbarSlot")),
    ("bar: C->S ServerSetActionbarSlotUseData", re.compile(r"Sent RPC:.*ServerSetActionbarSlotUseData")),
    ("bar: any 'ctionbar' line",               re.compile(r"ctionbar")),
    ("bar: 'Hotbar'/'HotBar' anywhere",        re.compile(r"(?i)hotbar")),
    ("bar: AddPropertyCmd ActionbarSlotUseData", re.compile(r"AddPropertyCmd.*Actionbar")),
    ("hud: BP_AOCHUD",                          re.compile(r"AOCHUD")),
    ("hud: InitializeHUDModeForInGame",         re.compile(r"InitializeHUD")),
    ("hud: IntrepidInitialize",                 re.compile(r"IntrepidInitialize")),
    ("hud: RequestInitializeCharacter",         re.compile(r"RequestInitializeCharacter")),
    ("ftue: any 'FTUE' line",                   re.compile(r"FTUE")),
    ("ftue: Server_RemoveLocaleFTUEs (C->S)",   re.compile(r"Sent RPC:.*Server_RemoveLocaleFTUEs")),
    ("ftue: CompletedFTUEs property",           re.compile(r"CompletedFTUEs")),
    ("abil: 'AbilityComponent' line",           re.compile(r"AbilityComponent")),
    ("abil: GetSkillPurchased",                 re.compile(r"GetSkillPurchased")),
    ("abil: TriggerAbility",                    re.compile(r"TriggerAbility")),
    ("abil: 'Ability Not Loaded'",              re.compile(r"Ability Not Loaded")),
    ("wire: storage race (ClientReceiveStorage)", re.compile(r"ClientReceiveStoragePayload")),
]
# category-level probe (the LogAoC_Ability row above is filled by category count)
CAT_PROBES = {"abil: LogAoC_Ability category": "LogAoC_Ability",
              "chan: LogRep lines (availability)": "LogRep",
              "chan: LogNetTraffic lines (availability)": "LogNetTraffic",
              "chan: LogAoC_Controllers lines": "LogAoC_Controllers"}

RE_HEAD = re.compile(r'"timestamp":"([^"]*)","frame":\s*(\d+),"category":"([^"]*)","verbosity":"([^"]*)"[^}]*?"message":"(.*?)"\}\s*$')
RE_FUNC = re.compile(r'"Function":"([^"]*)"')

RE_CATQ = re.compile(r'"category":"([^"]*)"')
RE_MSGQ = re.compile(r'"message":"(.*)"\}\s*$')

# literal prefilter: a probe is tested only when one of its candidate literals occurs
PROBE_SUBS = {
    "bar: RPC-name 'ActionbarSlot' anywhere": ["ActionbarSlot"],
    "bar: C->S ServerSetActionbarSlotUseData": ["ServerSetActionbarSlotUseData"],
    "bar: any 'ctionbar' line": ["ctionbar", "ctionBar"],
    "bar: 'Hotbar'/'HotBar' anywhere": ["otbar", "otBar"],
    "bar: AddPropertyCmd ActionbarSlotUseData": ["AddPropertyCmd"],
    "hud: BP_AOCHUD": ["AOCHUD"],
    "hud: InitializeHUDModeForInGame": ["InitializeHUD"],
    "hud: IntrepidInitialize": ["IntrepidInitialize"],
    "hud: RequestInitializeCharacter": ["RequestInitializeCharacter"],
    "ftue: any 'FTUE' line": ["FTUE"],
    "ftue: Server_RemoveLocaleFTUEs (C->S)": ["Server_RemoveLocaleFTUEs"],
    "ftue: CompletedFTUEs property": ["CompletedFTUEs"],
    "abil: 'AbilityComponent' line": ["AbilityComponent"],
    "abil: LogAoC_Ability category": [],
    "abil: GetSkillPurchased": ["GetSkillPurchased"],
    "abil: TriggerAbility": ["TriggerAbility"],
    "abil: 'Ability Not Loaded'": ["Ability Not Loaded"],
    "wire: storage race (ClientReceiveStorage)": ["ClientReceiveStoragePayload"],
}

def scan(path: str):
    counts = Counter()
    samples = {}
    cats = Counter()
    n = 0
    with open(path, encoding="utf-8", errors="replace") as f:
        for raw in f:
            n += 1
            mc = RE_CATQ.search(raw)
            cat = mc.group(1) if mc else "?"
            if cat != "?":
                cats[cat] += 1
            need = any(sub in raw for subs in PROBE_SUBS.values() for sub in subs)
            for name, c in CAT_PROBES.items():
                if cat == c:
                    counts[name] += 1
                    if not samples.get(name):
                        samples.setdefault(name, [])
                        if '"message":"' in raw:
                            mm0 = RE_MSGQ.search(raw)
                            samples[name].append((raw.split('"timestamp":"', 1)[1][:23] if '"timestamp":"' in raw else "?") +
                                                 f" [{cat}] " + (mm0.group(1)[:140] if mm0 else raw[:140]))
            if not need:
                continue
            mm = RE_MSGQ.search(raw)
            msg = mm.group(1) if mm else raw
            fn = RE_FUNC.search(raw)
            hay = msg + (" |Fn:" + fn.group(1) if fn else "")
            ts_m = re.search(r'"timestamp":"([^"]*)","frame":\s*(\d+)', raw)
            v_m = re.search(r'"verbosity":"([^"]*)"', raw)
            ts = ts_m.group(1) if ts_m else "?"
            frame = ts_m.group(2) if ts_m else "?"
            verb = v_m.group(1) if v_m else "?"
            for name, rx in PROBES:
                if rx.search(hay):
                    counts[name] += 1
                    s = samples.setdefault(name, [])
                    if len(s) < 3:
                        s.append(f"{ts} f{frame} [{cat}/{verb}] {hay[:160]}")
    return n, counts, samples, cats

def main():
    os.makedirs(OUT, exist_ok=True)
    res = {}
    for label, rel in LOGS:
        p = os.path.join(ROOT, rel)
        if not os.path.exists(p):
            print("skip", p); continue
        print("scanning", rel, flush=True)
        res[label] = scan(p)
        print(f"  lines={res[label][0]} patterns-hit={sum(1 for k in res[label][1] if res[label][1][k])}", flush=True)

    labels = list(res)
    md = os.path.join(OUT, "r144-hotbar-logdiff.md")
    with open(md, "w", encoding="utf-8") as f:
        f.write("# r144 - hotbar line-presence diff: genuine vs emulator client logs\n\n")
        f.write("Counts are WHOLE-LOG; the genuine log holds FOUR connection attempts (divide by ~4 for per-session).\n")
        f.write("A zero must be read against CHANNEL AVAILABILITY (bottom table): LogRep is OFF in the genuine log.\n\n")
        f.write("| probe | " + " | ".join(l.split(" (")[0] for l in labels) + " |\n")
        f.write("|---|" + "---|" * len(labels) + "\n")
        for name, _ in PROBES + [(k, None) for k in CAT_PROBES]:
            row = []
            for l in labels:
                n = res[l][1].get(name, 0)
                row.append(str(n) if n else "0")
            f.write(f"| {name} | " + " | ".join(row) + " |\n")
        f.write("\n## Sample lines\n\n")
        for name, _ in PROBES + [(k, None) for k in CAT_PROBES]:
            f.write(f"### {name}\n\n")
            for l in labels:
                ss = res[l][2].get(name, [])
                f.write(f"- **{l}**:\n")
                for s in ss:
                    f.write(f"    - `{s}`\n")
                if not ss:
                    f.write("    - (none)\n")
            f.write("\n")
        f.write("\n## Category availability histogram (top 25 per log)\n\n")
        for l in labels:
            f.write(f"### {l} ({res[l][0]} lines)\n\n")
            for c, k in res[l][3].most_common(25):
                f.write(f"- {c}: {k}\n")
            f.write("\n")
    print("wrote", md)

if __name__ == "__main__":
    main()
