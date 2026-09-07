# -*- coding: ascii -*-
# Generate the x64dbg scriptcmd file from Debugging/x64_breakpoints.csv.
#
# The CSV holds log-only breakpoints as RVAs with the full `breakif(0), log(...)`
# command in the Summary column. x64dbg's command parser accepts module-relative
# addresses ("module+RVA"), so the generated script needs NO rebasing -- it works
# against whatever image base the running AOCClient.exe has.
#
# The generated file is a PLAIN x64dbg script (native bpset/bplog commands,
# no Python plugin involved) -- the plugin is limited (e.g. cannot set
# breakpoint messages). Regenerate it on the HOST (Python 3):
#     python Tools/x64dbg/gen_bp_setup.py
# Writes:
#     Debugging/x64_bp_setup_v3.txt   (one `bpset` + `bplog` per BP row)
#
# Load it in x64dbg (attached to the running client, before the replay stream
# reaches the parser):
#     scriptcmd 0 <repo>\Debugging\x64_bp_setup_v3.txt
#
# The script is also 2.7/3-compatible ASCII Python, so it CAN be run inside
# x64dbg as a fallback (console: `python execfile(r"...\gen_bp_setup.py")`).

import csv
import io
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
CSV_PATH = os.path.join(REPO, "Debugging", "x64_breakpoints.csv")
OUT_PATH = os.path.join(REPO, "Debugging", "x64_bp_setup_v3.txt")

HEADER_ROW = "Type,Address(RVA),Module,State,Disassembly,Hits,Summary"


def main():
    rows = []
    module = None
    with io.open(CSV_PATH, "r", encoding="utf-8") as f:
        for raw in f:
            raw = raw.strip("\r\n")
            if not raw.strip() or raw.startswith("#"):
                continue
            if raw.startswith(HEADER_ROW):
                continue
            parts = next(csv.reader([raw]))
            if len(parts) < 7:
                continue
            rva = parts[1].strip()
            if not re.match(r"^0[xX][0-9A-Fa-f]+$", rva):
                continue
            module = parts[2].strip()
            rows.append((rva, parts[6].strip()))

    if module is None or not rows:
        sys.stderr.write("no breakpoint rows found\n")
        return 1

    lines = [
        "# Generated from Debugging/x64_breakpoints.csv by tools/x64dbg/gen_bp_setup.py",
        "# do not edit by hand; edit the CSV and regenerate.",
        "# Module: %s - addresses are module-relative, no rebasing needed." % module,
        "# All breakpoints are log-only (breakif(0)); the client runs uninterrupted.",
        "",
    ]
    for rva, cmd in rows:
        addr = "%s+%X" % (module, int(rva, 16))
        # x64dbg bplog: the command text is a quoted string; inner quotes are
        # escaped with a backslash (the log("...") call carries its own quotes).
        escaped = cmd.replace('"', '\\"')
        lines.append("bpset %s, 0" % addr)
        lines.append('bplog %s, "%s"' % (addr, escaped))
        lines.append("")

    # Binary write: Py2's csv module yields bytes, so the joined text is `str`
    # there and a text-mode io.open (which wants unicode) rejects it.
    out = "\n".join(lines).encode("utf-8")
    with io.open(OUT_PATH, "wb") as f:
        f.write(out)
    print("wrote %s (%d breakpoints)" % (os.path.join("Debugging", "x64_bp_setup_v3.txt"), len(rows)))
    return 0


# Unconditional (not under an __main__ guard): the x64dbg Python plugin runs
# this via execfile, where __name__ is NOT "__main__".
main()
