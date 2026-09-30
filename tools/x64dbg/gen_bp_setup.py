# -*- coding: ascii -*-
# Generate the x64dbg breakpoint databases Debugging/x64_bp_setup_v4.dd64 (the
# V3 content-block parse verification set) and Debugging/x64_bp_setup_v5.dd64
# (the items-4/5 capture set, 2026-09-23) from Debugging/x64_breakpoints.csv.
#
# The CSV is the single source of truth: RVAs (Address(RVA)), the original
# first two bytes (OldBytes, little-endian uint16), and the full command in
# the Summary column (console form: breakif(0), log("...")).
#
# Rows route to their output file by the log-message prefix: "=== SM ..."
# rows -> v5, all others -> v4 (NAMES_V5 below; order matters, longer
# prefixes before their shorter prefixes).
#
# The .dd64 is the x64dbg database format (JSON; x64dbg wiki "Database
# format"):
#   - "address" is RELATIVE to the base of "module", so the file needs NO
#     rebasing -- it loads against whatever image base the running client
#     has (cross-checked: the current on-disk exe carries the same
#     oldbytes as a .dd64 saved from a live capture session).
#   - log-only is expressed as "breakCondition": "0" with "silent": false
#     (USER STANDARD, 2026-09-12 - every generated BP uses this pair; the
#     break condition 0 never fires, and the entry stays visible/editable
#     in the BP window). commandText carries the log "..." action.
#   - The "hash"/"hashAlgorithm" fields that x64dbg writes on save are NOT
#     generated: the murmurhash variant/input is undocumented and was not
#     recoverable from a saved sample, and the loader tolerates missing
#     keys (a hand-saved set carries only the "breakpoints" array). If a
#     build ever rejects the file for the missing hash, save it once
#     through x64dbg (the hash is then written) or port the algorithm.
#
# Regenerate on the HOST with Python 3, after any edit to the CSV (never in
# the x64dbg console):
#     python Tools/x64dbg/gen_bp_setup.py
# Then load the database in x64dbg (attached to the client, before the
# replay stream reaches the parser) via the same breakpoint-database dialog
# used to SAVE a .dd64 file.

import csv
import io
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
CSV_PATH = os.path.join(REPO, "Debugging", "x64_breakpoints.csv")
OUT_V4 = os.path.join(REPO, "Debugging", "x64_bp_setup_v4.dd64")
OUT_V5 = os.path.join(REPO, "Debugging", "x64_bp_setup_v5.dd64")
OUT_V6 = os.path.join(REPO, "Debugging", "x64_bp_setup_v6.dd64")

# (prefix of the log message, breakpoint name shown in the BP list window)
NAMES = [
    ("HDR ", "V3 HDR"),
    ("=== PB entry", "V3 PB entry"),
    ("=== SNA entry", "V3 SNA entry"),
    ("=== SNA ret", "V3 SNA ret"),
    ("=== SNA postVel", "V3 SNA postVel"),
    ("=== PB preBlock", "V3 PB preBlock"),
    ("=== Export entry", "V3 Export entry"),
    ("=== Export exit", "V3 Export exit"),
    ("=== SetChannelActor", "V3 SetChannelActor"),
    ("=== RCP", "V3 RCP entry"),
    ("=== Block payload", "V3 Block payload"),
    ("=== FieldHeader", "V3 FieldHeader"),
    ("=== ApplyContentBlock", "V3 ApplyContentBlock"),
    ("=== RepLayoutWalk", "V3 RepLayoutWalk"),
    ("=== HDR-ENUM", "V3 HDR-ENUM"),
    ("=== BDB-MAX", "V3 BDB-MAX"),
    ("=== BDB-VAL", "V3 BDB-VAL"),
]

# The v5 rows (items-4/5 capture, 2026-09-23) route to x64_bp_setup_v5.dd64.
# Order matters: longer prefixes before their shorter prefixes ("=== SM send
# entry" before "=== SM send").
NAMES_V5 = [
    ("=== SM send entry", "SM send entry"),
    ("=== SM packed entry", "SM packed entry"),
    ("=== SM payload", "SM payload"),
    ("=== SM postV16", "SM postV16"),
    ("=== SM send", "SM send"),
]

# The v6 rows (the items-5 FastArray walk capture + the move-record container
# probe, 2026-09-24) route to x64_bp_setup_v6.dd64.
NAMES_V6 = [
    ("=== SM container", "SM container"),
    ("=== FA prelude", "FA prelude"),
    ("=== FA walker", "FA walker"),
    ("=== FA state", "FA state"),
    ("=== FA leaf", "FA leaf"),
    ("=== FA init", "FA init"),
]


def to_commandtext(summary):
    # Console form  breakif(0), log("msg")  ->  database form  log "msg"
    s = summary.strip()
    if s.startswith("breakif(0), "):
        s = s[len("breakif(0), "):]
    if s.startswith('log("') and s.endswith('")'):
        return 'log "%s"' % s[5:-2]
    return s


def classify(commandtext):
    # returns (breakpoint name, output path); v5 prefixes are checked first
    msg = commandtext.split('"', 2)[1] if '"' in commandtext else commandtext
    for prefix, name in NAMES_V6:
        if msg.startswith(prefix):
            return name, OUT_V6
    for prefix, name in NAMES_V5:
        if msg.startswith(prefix):
            return name, OUT_V5
    for prefix, name in NAMES:
        if msg.startswith(prefix):
            return name, OUT_V4
    return "", OUT_V4


def main():
    rows = []
    module = None
    with io.open(CSV_PATH, "r", encoding="utf-8") as f:
        for raw in f:
            raw = raw.strip("\r\n")
            if not raw.strip() or raw.startswith("#"):
                continue
            if raw.startswith("Type,Address(RVA)"):
                continue
            parts = next(csv.reader([raw]))
            if len(parts) < 7:
                continue
            rva = parts[1].strip()
            if not re.match(r"^0[xX][0-9A-Fa-f]+$", rva):
                continue
            module = parts[2].strip()
            oldbytes = parts[7].strip() if len(parts) > 7 else "0x0000"
            if not re.match(r"^0[xX][0-9A-Fa-f]{1,4}$", oldbytes):
                sys.stderr.write("bad OldBytes for %s: %s\n" % (rva, oldbytes))
                return 1
            rows.append((int(rva, 16), oldbytes, parts[6].strip()))

    if module is None or not rows:
        sys.stderr.write("no breakpoint rows found\n")
        return 1

    grouped = {}
    for rva, oldbytes, summary in rows:
        commandtext = to_commandtext(summary)
        name, out_path = classify(commandtext)
        entries = grouped.setdefault(out_path, [])
        entries.append({
            "address": "0x%X" % rva,
            "enabled": True,
            "oldbytes": oldbytes,
            "type": 0,
            "titantype": "0x0",
            "name": name,
            "module": module,
            "breakCondition": "0",
            "logText": "",
            "logCondition": "",
            "commandText": commandtext,
            "commandCondition": "",
            "logFile": "",
            "fastResume": False,
            "silent": False,
        })

    for out_path in (OUT_V4, OUT_V5, OUT_V6):
        entries = grouped.get(out_path, [])
        out = json.dumps({"breakpoints": entries}, indent=1)
        with io.open(out_path, "w", encoding="utf-8", newline="") as f:
            f.write(out)
        print("wrote %s (%d breakpoints, module %s)" % (
            os.path.relpath(out_path, REPO), len(entries), module))
    return 0


if __name__ == "__main__":
    sys.exit(main())
