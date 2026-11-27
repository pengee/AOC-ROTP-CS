# -*- coding: ascii -*-
# r107o: generate Debugging/x64_bp_setup_r107o_nameplate2.dd64 - the nameplate
# STRING-LENGTH pass (follow-up to r107n).
#
# WHY: the r107n run proved (a) BIND reaches its deep text-push (the PUSH pin's ret
# lands INSIDE sub_653B950 at +0x2F2 = the 'sub_6083120(v34, v35)' line), (b) the
# record setter / SetOwningPlayersName / HUD producer NEVER fire all session, and
# (c) at bind the TWeakObjectPtr OwningCharacter (+0x73C) is UNSET (dword 0).
# But every {w:} string read printed "[Formatting Error]" - an operator this
# toolchain never exercised before (all historical pins used {p:}/{d:} only). So the
# pushed string's CONTENT is unresolved: empty (-> FText::GetEmpty via sub_13F30C0,
# tag would show the baked '[GTAG] Char. Name Here') or literally 'Player'.
#
# r107o therefore logs ONLY proven operators: pointers via {p:} (incl. nested
# derefs like [[rcx+7C8]+130], proven by v81d's [[r15+8]+0xA8]) and FString Num
# lengths via {d:[reg+8]}. FString layout: [0]=Data ptr, [8]=Num int32. Num alone
# discriminates: 0/1 = empty fallback branch; 7 = 'Player'; other = a real name.
# One {w:} diagnostic rides along to settle the operator question directly.
#
# Chains (IDA 2026-11-27, session 7c03e5cd):
#   comp = nameplate component (sub_653B950 a1)
#   comp+0x0C8  raw owning character ptr used by the bind (v11)
#   comp+0x718  bind fallback FString (a1+1816 in sub_653B950)
#   comp+0x73C  TWeakObjectPtr OwningCharacter (dword only here)
#   comp+0x748  DefaultName FString
#   comp+0x830  widget wrapper (bind's v34/v24)
#   char+0x7C8  name record; record+0x130 display FString; record+0x140 second FString
#   sub_6B3D100(char) = accessor returning record+0x130 (bind calls it at the branch)
#   sub_6083120(widgetWrapper, FString*) = the push (bind chain; -> sub_13F1E50)

import json
import os
import struct
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
AOC_ROOT = os.path.dirname(REPO)
EXE = os.path.join(AOC_ROOT, r"GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe")
OUT = os.path.join(REPO, "Debugging", "x64_bp_setup_r107o_nameplate2.dd64")
MODULE = "aocclient-win64-shipping.exe"
TEXT_FILEOFF_DELTA = 0xA00

BPS = [
    (0x6A8D2C0, "R107O BEGINPLAY",
     "R107O BEGINPLAY pc={p:rcx}"),
    # the record-name accessor: THE slot the bind's branch reads. Also prints the
    # second string (record+0x140) the HUD/SOWN family uses.
    (0x6B3D100, "R107O RECACC",
     "R107O REC char={p:rcx} rec={p:[rcx+7C8]} name_data={p:[[rcx+7C8]+130]} "
     "name_len={d:[[rcx+7C8]+138]} s2_data={p:[[rcx+7C8]+140]} s2_len={d:[[rcx+7C8]+148]} "
     "ret={p:[rsp]}"),
    # the record setter (proven zero-fires r107n; kept to catch any late write)
    (0x6B5F430, "R107O NAMESET",
     "R107O SET pawn={p:rcx} data={p:[rdx]} len={d:[rdx+8]} "
     "old_data={p:[[rcx+7C8]+130]} old_len={d:[[rcx+7C8]+138]} ret={p:[rsp]}"),
    # the bind entry: branch inputs
    (0x653B950, "R107O BIND",
     "R107O BIND comp={p:rcx} char={p:[rcx+C8]} dn_data={p:[rcx+748]} dn_len={d:[rcx+750]} "
     "fb_data={p:[rcx+718]} fb_len={d:[rcx+720]} owndword={d:[rcx+73C]} ret={p:[rsp]}"),
    # the widget text push (called from inside BIND +0x2F2): what actually paints
    (0x6083120, "R107O WPUSH",
     "R107O PUSH w={p:rcx} str={p:rdx} data={p:[rdx]} len={d:[rdx+8]} wtest={w:[rdx]} "
     "ret={p:[rsp]}"),
    # SetOwningPlayersName (zero-fires r107n; kept)
    (0x65455B0, "R107O SOWN",
     "R107O SOWN comp={p:rcx} data={p:[rdx]} len={d:[rdx+8]} tick={p:r8} ret={p:[rsp]}"),
    # HUD-side second-string producer (zero-fires r107n; kept)
    (0x5FE93B0, "R107O HUDPUSH",
     "R107O HUDP obj={p:rcx} s2_data={p:[[rcx+7C8]+140]} s2_len={d:[[rcx+7C8]+148]} "
     "ret={p:[rsp]}"),
]

SELFTEST = {0x3F2C340: 0x5540, 0x6A8D2C0: 0x8948}


def oldbytes_at(data, rva):
    return struct.unpack_from("<H", data, rva - TEXT_FILEOFF_DELTA)[0]


def main():
    with open(EXE, "rb") as f:
        data = f.read()
    for rva, want in SELFTEST.items():
        got = oldbytes_at(data, rva)
        if got != want:
            sys.stderr.write("selftest FAILED at 0x%X: want %04X got %04X\n" % (rva, want, got))
            return 1
    entries = []
    for rva, name, logtext in BPS:
        entries.append({
            "address": "0x%X" % rva,
            "enabled": True,
            "oldbytes": "0x%04X" % oldbytes_at(data, rva),
            "type": 0,
            "titantype": "0x0",
            "name": name,
            "module": MODULE,
            "breakCondition": "0",
            "logText": "",
            "logCondition": "",
            "commandText": 'log "%s"' % logtext,
            "commandCondition": "",
            "logFile": "",
            "fastResume": False,
            "silent": False,
        })
    with open(OUT, "w", encoding="utf-8", newline="") as f:
        json.dump({"breakpoints": entries}, f, indent=1)
    print("wrote %s (%d breakpoints)" % (os.path.relpath(OUT, REPO), len(entries)))
    for e in entries:
        print("  %-16s @ %s old=%s" % (e["name"], e["address"], e["oldbytes"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
