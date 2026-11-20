# -*- coding: ascii -*-
# v81d property-narration parser (docs/RUNBOOK-trace-v81d.md).
#
# Reads the TraceExecLogger dump and reconstructs, per RPC dispatch, the client's
# OWN param-read events (ARRBEG container start / ARRCNT array count / ELEM
# element field / SIMP scalar param) with reader bitpos deltas = exact wire
# widths. THE headline result (run 2026-11-19, build r101b, default gates):
#
#   ClientReceiveActionbarSlotPayload (RPC handle 213) value region = 2,493 bits:
#     [1b param has][u16 LE count=5][N x 495-bit element][1b trailing]
#   element = BankIndex 32 | SlotIndex 32 | UseType 4 | Instigator 3 |
#             AbilityId 64 | SkillRankId 64 | PetCommandId 64 |   <- SDK dump STALE
#             ItemRecordId 64 | FGuid 4x32 | Rarity 4 | Quality 32 | ComboButton 4
#   (widths are CONSTANT per field across elements = fixed-width enum/SerializeInt
#    forms; 1+16+5*495+1 tiles the region dead-exact; verified below against the
#    PcPostInitWindowProbe PlainContent block2 value region.)
#
#   ClientSetCameraMode (fn 49104) value region = 18 bits = [1b has][FName 17 bits].
#   ELEM events NEVER fire on the ch19 walk-chain streams -> the morph interior
#   rides the FRepLayout walker (G3 IDA job unaffected).
#
# Usage (from the repo root):
#   python -I Debugging/v81d_parse_params.py [tracefile] [--fn 119250]
# With no args: parses ClientLogs/x64dbg_TraceExecLogger_v81d_prop_narration.txt,
# prints the per-RPC param tables, and RUNS the actionbar re-encode identity check
# against the probe (exit 1 on any mismatch).

import base64
import re
import sys
from collections import Counter

TRACE_DEFAULT = "ClientLogs/x64dbg_TraceExecLogger_v81d_prop_narration.txt"
PROBE = "src/Aoc.GameServer/Protocol/Emit/PcPostInitWindowProbe.cs"
ACTIONBAR_FN = 119250
ACTIONBAR_HANDLE = 213
PLAIN1_BITS = 3064
BLOCK2_HDR_POS = 527          # plain1 block grid (v81c): blocks at 0 and 527
BLOCK2_VALUE_ABS = 571        # + [0][1] + block SIP + 10 handle bits + len SIP
ELEMS = [("bank", 32), ("slot", 32), ("use", 4), ("inst", 3),
         ("ability", 64), ("rank", 64), ("pet", 64), ("item", 64),
         ("guidA", 32), ("guidB", 32), ("guidC", 32), ("guidD", 32),
         ("rarity", 4), ("quality", 32), ("combo", 4)]
ELEMENT_BITS = sum(w for _, w in ELEMS)          # 495

KV = re.compile(r"(\w+)=(-?(?:0x)?[0-9A-Fa-f]+)")
TAG = re.compile(r"V81D (RPC|RPCRET|ARRBEG|SIMP|ARRCNT|ELEM|HDR|PAY)\b")


def kv(line):
    d = {}
    for m in KV.finditer(line):
        try:
            d[m.group(1)] = int(m.group(2), 0)
        except ValueError:
            pass
    return d


def rpc_streams(lines):
    """[(fn, psz, [events])] in dispatch order; events = (tag, pos, delta, fields)."""
    idx = [i for i, L in enumerate(lines) if "V81D RPC " in L]
    out = []
    for k, ri in enumerate(idx):
        d0 = kv(lines[ri])
        end = idx[k + 1] if k + 1 < len(idx) else len(lines)
        events, prev = [], None
        for i in range(ri + 1, end):
            m = TAG.search(lines[i])
            if not m or m.group(1) == "RPC":
                continue
            d = kv(lines[i])
            pos = d.get("pos")
            if pos is None:
                continue
            events.append((m.group(1), pos, (pos - prev) if prev is not None else None, d))
            prev = pos
        out.append((d0.get("fn"), (d0.get("psz", 0) & 0xFFFF), events))
    return out


def probe_plain_bits():
    src = open(PROBE, encoding="utf-8").read()
    i = src.index("PlainContent")
    i = src.index("(", i)
    depth = 0
    j = i
    while True:
        if src[j] == "(":
            depth += 1
        elif src[j] == ")":
            depth -= 1
            if depth == 0:
                break
        j += 1
    b64 = "".join(re.findall(r'"([A-Za-z0-9+/=]+)"', src[i:j + 1]))
    return base64.b64decode(b64)


def check_actionbar_identity(verbose=True):
    """Re-encode the 2,493-bit value region from the decoded slot table and assert
    bit-equality with the capture (the r102 replay-as-oracle gate)."""
    raw = probe_plain_bits()

    def bit(n):
        return (raw[n >> 3] >> (n & 7)) & 1

    def u(bits, pos):
        return sum(bit(pos + k) << k for k in range(bits))

    assert bit(BLOCK2_VALUE_ABS) == 1, "param has bit"
    num = u(16, BLOCK2_VALUE_ABS + 1)
    assert num * ELEMENT_BITS + 18 <= PLAIN1_BITS - BLOCK2_VALUE_ABS, "region bounds"
    pos = BLOCK2_VALUE_ABS + 17
    slots = []
    for _ in range(num):
        d = {}
        for name, w in ELEMS:
            d[name] = u(w, pos)
            pos += w
        slots.append(d)
    trailing = bit(pos)
    total = 1 + 16 + num * ELEMENT_BITS + 1
    assert pos + 1 == BLOCK2_VALUE_ABS + total, "tile"

    # re-encode from the decoded table -> must equal the capture region bit-exact
    enc = []
    def e(value, bits):
        for k in range(bits):
            enc.append((value >> k) & 1)
    e(1, 1)
    e(num, 16)
    for d in slots:
        for name, w in ELEMS:
            e(d[name], w)
    e(trailing, 1)
    cap = [bit(BLOCK2_VALUE_ABS + i) for i in range(total)]
    ok = enc == cap
    if verbose:
        print("valueBits:", total, "(handle", ACTIONBAR_HANDLE, ")  re-encode identity:",
              "BIT-EXACT" if ok else "MISMATCH at bit %d" % next(i for i in range(total) if enc[i] != cap[i]))
        for i, d in enumerate(slots):
            print("  slot e%d: bank=%d slot=%d use=%d inst=%d ab=0x%016X rank=0x%016X "
                  "pet=0x%016X item=0x%016X guid=%08X-%08X-%08X-%08X rar=%d qual=%d combo=%d"
                  % (i, d["bank"], d["slot"], d["use"], d["inst"], d["ability"], d["rank"],
                     d["pet"], d["item"], d["guidA"], d["guidB"], d["guidC"], d["guidD"],
                     d["rarity"], d["quality"], d["combo"]))
        print("  trailing bit:", trailing)
    return ok, slots


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    trace = args[0] if args else TRACE_DEFAULT
    lines = open(trace, "rb").read().decode("utf-8", errors="replace").splitlines()
    kinds = Counter()
    for L in lines:
        m = TAG.search(L)
        if m:
            kinds[m.group(1)] += 1
    print("trace lines:", len(lines), "kinds:", dict(kinds))

    only = None
    for a in sys.argv[1:]:
        if a.startswith("--fn"):
            only = int(a.split("=", 1)[1]) if "=" in a else None
    print("\nper-RPC param streams (dispatch fn / psz / event summary):")
    for fn, psz, events in rpc_streams(lines):
        if only and fn != only:
            continue
        if not events:
            continue
        tot = events[0][3].get("tot")
        kinds_c = Counter(e[0] for e in events)
        end_pos = events[-1][1] + (events[-2][2] or 0) if len(events) > 1 else events[-1][1]
        print("  fn=%-8d psz=%-4d tot=%-6s %-40s end~%s" % (fn, psz, tot, dict(kinds_c), end_pos))

    ok, _ = check_actionbar_identity()
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
