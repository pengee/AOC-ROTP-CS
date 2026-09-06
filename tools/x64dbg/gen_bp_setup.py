#!/usr/bin/env python3
"""Generate the x64dbg scriptcmd file from Debugging/x64_breakpoints.csv.

The CSV holds log-only breakpoints as RVAs with the full `breakif(0), log(...)`
command in the Summary column. x64dbg's command parser accepts module-relative
addresses ("module+RVA"), so the generated script needs NO rebasing — it works
against whatever image base the running AOCClient.exe has.

Usage:
    python Tools/x64dbg/gen_bp_setup.py
Writes:
    Debugging/x64_bp_setup_v3.txt   (one `bpset` + `bplog` per BP row)

Load it in x64dbg (attached to the running client, before the replay stream
reaches the parser):
    scriptcmd 0 <repo>\\Debugging\\x64_bp_setup_v3.txt
"""

import csv
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
CSV_PATH = REPO / "Debugging" / "x64_breakpoints.csv"
OUT_PATH = REPO / "Debugging" / "x64_bp_setup_v3.txt"

HEADER_ROW = "Type,Address(RVA),Module,State,Disassembly,Hits,Summary"


def main() -> int:
    rows = []
    module = None
    for raw in CSV_PATH.read_text(encoding="utf-8").splitlines():
        if not raw.strip() or raw.startswith("#"):
            continue
        if raw.startswith(HEADER_ROW):
            continue
        parts = next(csv.reader([raw]))
        if len(parts) < 7:
            continue
        rva = parts[1].strip()
        if not re.fullmatch(r"0[xX][0-9A-Fa-f]+", rva):
            continue
        module = parts[2].strip()
        rows.append((rva, parts[6].strip()))

    if module is None or not rows:
        print("no breakpoint rows found", file=sys.stderr)
        return 1

    lines = [
        "# Generated from Debugging/x64_breakpoints.csv by Tools/x64dbg/gen_bp_setup.py —",
        "# do not edit by hand; edit the CSV and regenerate.",
        f"# Module: {module} — addresses are module-relative, no rebasing needed.",
        "# All breakpoints are log-only (breakif(0)); the client runs uninterrupted.",
        "",
    ]
    for rva, cmd in rows:
        addr = f"{module}+{int(rva, 16):X}"
        # x64dbg bplog: the command text is a quoted string; inner quotes are
        # escaped with a backslash (the log("...") call carries its own quotes).
        escaped = cmd.replace('"', '\\"')
        lines.append(f"bpset {addr}, 0")
        lines.append(f'bplog {addr}, "{escaped}"')
        lines.append("")

    OUT_PATH.write_text("\n".join(lines), encoding="utf-8")
    print(f"wrote {OUT_PATH.relative_to(REPO)} ({len(rows)} breakpoints)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
