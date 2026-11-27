# -*- coding: ascii -*-
# r107n: generate Debugging/x64_bp_setup_r107n_nameplate.dd64 - the NAMEPLATE PRODUCER
# TRACE (Run F of the r107 self-nametag program).
#
# Question this run answers: our client's self-pawn tag shows the literal 'Player'.
# The widget's baked designer text is "[GTAG] Char. Name Here" (WBP_NamePlateWidget
# export) - so 'Player' is a RUNTIME push. The bind chain (sub_653B950) takes the per-
# pawn NAME RECORD (*(pawn+0x7C8))->+0x130 when len>1, else the component fallback
# FString comp+0x718. Every native writer of the record is authority-side or NPC-side
# (IDA 2026-11-26), the name provably never rides the game wire (H2), and the UE4SS
# write-plane probes (v13/v14) land but are not consumed. This trace catches, in OUR
# session: who writes the record (caller + value + previous value), what the bind's
# branch inputs are (fallback, DefaultName, OwningCharacter), what every widget text
# push carries, and whether SetOwningPlayersName / the Player_%d fallback / the HUD
# second-string producer ever run.
#
# Format = the proven v81d schema (module-relative RVA, breakCondition "0" = log-only,
# commandText 'log "..."' with {p:}/{d:}/{w:} expression substitution; nested derefs
# [[a]+b] proven by the v81d set). OldBytes read from the on-disk exe (.text VA=0x1000
# FO=0x600 -> fileOff = RVA - 0xA00), little-endian uint16, same as every prior set.
# Self-tests recompute two v81d entries and assert their published oldbytes.

import json
import os
import struct
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
AOC_ROOT = os.path.dirname(REPO)  # the game lives one level above the emulator repo
EXE = os.path.join(AOC_ROOT, r"GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe")
OUT = os.path.join(REPO, "Debugging", "x64_bp_setup_r107n_nameplate.dd64")
MODULE = "aocclient-win64-shipping.exe"
TEXT_FILEOFF_DELTA = 0xA00  # RVA -> file offset for .text

# (rva, name, log text) - all addresses IDA base-0 == RVA.
BPS = [
    (0x6A8D2C0, "R107N BEGINPLAY",
     "R107N BEGINPLAY pc={p:rcx}"),
    (0x6B5F430, "R107N NAMESET",
     "R107N SET pawn={p:rcx} arg={p:rdx} len={d:[rdx+8]} val={w:[rdx]} "
     "old={w:[[rcx+7C8]+130]} ret={p:[rsp]}"),
    (0x5D82D60, "R107N NAMESER",
     "R107N SERS pawn={p:rcx} arch={p:rdx} q0={d:[rdx]} q1={d:[rdx+8]} ret={p:[rsp]}"),
    (0x653B950, "R107N BIND",
     "R107N BIND comp={p:rcx} dn={w:[rcx+748]} fb={w:[rcx+718]} "
     "owner={d:[rcx+73C]} wid={p:[rcx+830]} ret={p:[rsp]}"),
    (0x6545310, "R107N REFR",
     "R107N REFR comp={p:rcx} fb={w:[rcx+718]} dn={w:[rcx+748]} ret={p:[rsp]}"),
    (0x65455B0, "R107N SOWN",
     "R107N SOWN comp={p:rcx} arg={p:rdx} len={d:[rdx+8]} val={w:[rdx]} "
     "tick={x:r8d} ret={p:[rsp]}"),
    (0x6083120, "R107N WPUSH",
     "R107N PUSH a={p:rcx} b={p:rdx} s1={w:[rdx]} s2={w:rdx} ret={p:[rsp]}"),
    (0x6C346C0, "R107N PFALL",
     "R107N PFALL obj={p:rcx} ret={p:[rsp]}"),
    (0x5FE93B0, "R107N HUDPUSH",
     "R107N HUDP obj={p:rcx} s2nd={w:[[rcx+7C8]+140]} ret={p:[rsp]}"),
]

SELFTEST = {0x3F2C340: 0x5540, 0x6A8D2C0: 0x8948}  # v81d published oldbytes


def oldbytes_at(data, rva):
    off = rva - TEXT_FILEOFF_DELTA
    return struct.unpack_from("<H", data, off)[0]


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
        ob = oldbytes_at(data, rva)
        entries.append({
            "address": "0x%X" % rva,
            "enabled": True,
            "oldbytes": "0x%04X" % ob,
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
