#!/usr/bin/env python -I
"""v81b walk-chain decoder - ch3 post-init registry track (P4b i0c, 2026-11-18).

Fork of v81b_parse_ch6.py for the P4b region: the 17 plain bunches (68,535b) +
the two wrapped windows (19,013 / 17,597b) replayed from PcPostInitWindowProbe.
The Nov-15 v81b trace (ClientLogs/x64dbg_TraceExecLogger_v81b_walk_ordinals.txt)
ALREADY brackets every archive: each plain = one HDR line per content block
(tot = the plain's bit size; plain #1 = [tot=3064 @pos0][tot=3064 @pos527]),
the wrapped windows = HDR tot=19013 / tot=17597 (single merged line each, like
the ch6 123841). NO WALK/LEAF/CNT lines fire inside (the streams are RPC-call
content blocks - sub_3F33E80 params, NOT the FRepLayout walker) - the semantic
oracle is instead the client's own LogRep AddPropertyCmd struct-type events
(WarDisplayData / SiegeParticipantDisplayData / ItemStorageData ...) interleaved
in the trace, plus the r75 byte-level recon of the probe bytes.

This tool assembles, per archive, in send order:
  - the block map (HDR/PAY lines, pos/tot)
  - the ordered unique AddPropertyCmd property signatures inside the bracket
  - bracket line range + client-log frame/timestamp window
Writes output/v81c_ch3_registry_tables.md.

Anchors (auto-detected, validated): ch3 W3 law completion HDR tot=18697,
WRAP1 tot=19013, WRAP2 tot=17597. Plains = the 17 sizes from
PcPostInitWindowProbe.PlainBits found BETWEEN the W3 and WRAP1 anchors in
ascending line order (send order); duplicates outside the window are ignored.

Usage: python -I v81b_parse_ch3.py <x64dbg_trace_log>
"""
import sys, os, re, json

sys.stdout.reconfigure(encoding="utf-8")
if len(sys.argv) < 2:
    print(__doc__); sys.exit(2)
log_path = sys.argv[1]

HERE = os.path.dirname(os.path.abspath(__file__))

# Exact sizes from src/Aoc.GameServer/Protocol/Emit/PcPostInitWindowProbe.cs (PlainBits)
PLAIN_BITS = [3064, 5153, 3026, 6020, 3066, 6036, 3082, 6084, 3226, 6100,
              3122, 6380, 1649, 7589, 1521, 1557, 1860]
WRAP1, WRAP2 = 19013, 17597
ANCHOR_W3 = 18697          # ch3 storage W3 generative law completion (r85b)

RX_HDPP = re.compile(r"V81[BC] (HDR|PAY) ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RX_ANY  = re.compile(r"V81[BC] (HDR|PAY|WALK|LEAF|CNTA|CNTB|WTYPE|BEGINPLAY|RPC|RPCRET)")
# v81c additions (log prefix V81C only)
RX_RPC  = re.compile(r"V81C RPC fn=(-?\d+) num=(-?\d+) fl=(-?\d+) psz=(-?\d+) obj=(\w+)")
RX_RPCR = re.compile(r"V81C RPCRET fn=(-?\d+) psz=(-?\d+) p0=(\S+) p1=(\S+) p2=(\S+)")
RX_PROP = re.compile(r"AddPropertyCmd.*?\[([\w]+Property /Script/[\w:.]+)\]")

lines = open(log_path, "r", encoding="utf-8", errors="replace").read().splitlines()
print("log lines: %d" % len(lines))

# ---- fname dictionary (packed FName index -> name; used for RPC fn + params) ----
DICT = []
for d in [os.path.join(HERE, "..", "docs", "reference", "fname_dictionary.json"),
          os.path.join(HERE, "..", "ClientLogs", "fname_dictionary.json")]:
    if os.path.exists(d):
        raw = json.load(open(d, encoding="utf-8"))
        DICT = [None] * (max(int(k) for k in raw) + 1)
        for k, v in raw.items():
            DICT[int(k)] = v if isinstance(v, str) else str(v)
        print("fname dict: %s (%d names)" % (d, len(raw)))
        break

M32 = 0xFFFFFFFF
def fname(idxq):
    idx = idxq & M32
    num = (idxq >> 32) & M32
    base = DICT[idx] if (DICT and idx < len(DICT) and DICT[idx]) else "idx=%d" % idx
    return base + ("_%d" % num if num else "")

# ---- pass 1: all V81B HDR/PAY events + property events + frame/timestamp ----
hdpp = []          # (line, kind, ar, pos, tot)
props = []         # (line, "Type /Script/X:Y")
frame = {}         # line -> (frame, ts)
rpcs = []   # (line, kind, groups)
for i, ln in enumerate(lines):
    if "V81B " in ln or "V81C " in ln:
        m = RX_HDPP.search(ln)
        if m:
            hdpp.append((i, m.group(1), m.group(2), int(m.group(3)), int(m.group(4))))
        m = RX_RPC.search(ln)
        if m:
            rpcs.append((i, "RPC", m.groups()))
        m = RX_RPCR.search(ln)
        if m:
            rpcs.append((i, "RPCRET", m.groups()))
    if "AddPropertyCmd" in ln:
        m = RX_PROP.search(ln)
        if m:
            props.append((i, m.group(1)))
    if "DebugString" in ln:
        m = re.search(r'"frame":(\d+),"category":"(\w+)"', ln)
        if m:
            frame[i] = (int(m.group(1)), m.group(2))

hdr_lines = [e for e in hdpp if e[1] == "HDR"]

def anchor(tot, lo=0, hi=None):
    cand = [e for e in hdr_lines if e[4] == tot and e[0] >= lo and (hi is None or e[0] < hi)]
    return cand

w3 = anchor(ANCHOR_W3)
print("anchor W3 tot=%d: %s" % (ANCHOR_W3, [e[0] for e in w3]))
if not w3:
    print("FATAL: W3 anchor (tot=%d) not found - wrong trace?" % ANCHOR_W3); sys.exit(1)
w3_line = w3[0][0]

wr1 = [e for e in hdr_lines if e[4] == WRAP1 and e[0] > w3_line]
wr2 = [e for e in hdr_lines if e[4] == WRAP2 and e[0] > w3_line]
print("WRAP1 lines %s  WRAP2 lines %s" % ([e[0] for e in wr1], [e[0] for e in wr2]))
if not (wr1 and wr2):
    print("FATAL: wrapped-window HDRs not found after W3"); sys.exit(1)
win_lo, win_hi = w3_line, wr1[0][0]

# ---- pass 2: plains in send order = per size, ascending HDR lines within the window ----
plains = []
cursor = win_lo
for si, size in enumerate(PLAIN_BITS):
    cand = [e for e in hdr_lines if e[4] == size and win_lo < e[0] < win_hi and e[0] > cursor]
    if not cand:
        print("MISSING plain %d (size %d) after line %d" % (si, size, cursor)); sys.exit(1)
    plains.append((si, size, cand[0][0]))
    cursor = cand[0][0]
print("plains found:", [(s, l) for _, s, l in plains])

# ---- assemble brackets: run of same-tot HDR/PAY from the plain's HDR to the next HDR of another tot ----
def bracket(start_line, tot):
    """lines start..(next HDR with different tot)"""
    blocks = []
    end = len(lines) - 1
    for e in hdpp:
        if e[0] < start_line:
            continue
        if e[1] == "HDR" and e[4] != tot:
            end = e[0] - 1
            break
        if e[1] == "HDR":
            blocks.append(("HDR", e[0], e[3]))
    if not blocks:
        return None, end
    return blocks, end

def events_in(lo, hi):
    ps = []
    seen = set()
    for (li, sig) in props:
        if lo <= li <= hi and sig not in seen:
            seen.add(sig)
            ps.append((li, sig))
    frames = {frame[l][0] for l in frame if lo <= l <= hi and l in frame}
    other_hdpp = [e for e in hdpp if lo <= e[0] <= hi and e[1] == "PAY"]
    return ps, sorted(frames), other_hdpp

# ch19 pawn deltas ride immediately after the wrapped windows in the same frame
# (67 = 984 NetDormancy, 5150 = 985 ResourceStorage RPC, 1508 = 986).
def find_after(line, tot):
    cand = [e for e in hdr_lines if e[4] == tot and e[0] > wr2[0][0]]
    return cand[0][0] if cand else None

PAWN = [("pd984", 67), ("pd985", 5150), ("pd986", 1508)]

# Received: Channel[N]. Seq M lines for the correlation column
recvs = []
RX_RECV = re.compile(r'Received: Channel\[(\d+)\]\. Seq (\d+)')
for i, ln in enumerate(lines):
    m = RX_RECV.search(ln)
    if m:
        recvs.append((i, int(m.group(1)), int(m.group(2))))

def last_recv(line):
    r = None
    for li, ch, sq in recvs:
        if li <= line:
            r = (ch, sq)
        else:
            break
    return r

archives = [("W3-anchor", ANCHOR_W3, w3_line)]
archives += [("plain%d" % (si + 1), size, ln) for si, size, ln in plains]
archives += [("WRAP1", WRAP1, wr1[0][0]), ("WRAP2", WRAP2, wr2[0][0])]
archives += [(nm, t, find_after(wr2[0][0], t)) for nm, t in PAWN if find_after(wr2[0][0], t)]

def fn_names(lo, hi):
    """Resolved RPCRET function names dispatched within the line window."""
    cnt = {}
    for i, kind, g in rpcs:
        if kind == "RPCRET" and lo <= i <= hi:
            n = fname(int(g[0]))
            cnt[n] = cnt.get(n, 0) + 1
    return ", ".join("%s x%d" % (n, c) if c > 1 else n for n, c in cnt.items())

out = ["# P4b - ch3 post-init registry track: trace-assembled archive tables\n",
       "\n\nSource trace: `%s`.\n" % os.path.basename(log_path),
       "\n\nPlain sizes from PcPostInitWindowProbe.PlainBits; anchors W3=%d @%d, WRAP1 @%d, WRAP2 @%d.\n" % (ANCHOR_W3, w3_line, wr1[0][0], wr2[0][0]),
       "\n\nNo WALK/LEAF/CNT events fire inside (RPC-call content blocks, not the FRepLayout walker). The RPC functions column comes from the v81c RPC/RPCRET BPs (one dispatch per content block; p=??? lines = zero-param RPCs). The AddPropertyCmd column = the client's own struct-type deserialization events in the bracket (lazy - attributed to the window up to the next archive start).\n\n",
       "| archive | tot | bracket | last RECV before bracket | blocks (HDR pos) | client frames | RPC functions (RPCRET dispatches) | AddPropertyCmd property types (ordered unique) |\n",
       "|---|---|---|---|---|---|---|---|\n"]
for ai, (name, tot, ln) in enumerate(archives):
    blocks, end = bracket(ln, tot)
    # AddPropertyCmd events fire during APPLY, slightly after the HDR bracket -
    # extend the event window to the next archive's start (capped).
    ev_end = archives[ai + 1][2] - 1 if ai + 1 < len(archives) else min(ln + 400, len(lines) - 1)
    ev_end = max(ev_end, min(end, ln + 400))
    ps, frs, pays = events_in(ln, ev_end)
    bpos = ",".join(str(p) for _, _, p in (blocks or []))
    rr = last_recv(ln)
    fns = fn_names(ln, min(ev_end, (archives[ai + 1][2] - 1) if ai + 1 < len(archives) else len(lines) - 1))
    out.append("| %s | %d | %d..%d | ch%s seq%s | %s | %s | %s | %s |\n" % (
        name, tot, ln, end, rr[0] if rr else "?", rr[1] if rr else "?", bpos,
        ",".join(map(str, frs[:3])), fns,
        "; ".join(s.replace(" /Script/GameSystemsPlugin.", ".") for _, s in ps)))
    print("%-10s tot=%-6d lines %d..%-6d blocks=%s fns=[%s] props=%d" %
          (name, tot, ln, end, bpos, fns, len(ps)))

# ---- v81c RPC dispatch table (chronological; fn FName resolved via dictionary) ----
out.append("\n\n## RPC dispatches (v81c RPC/RPCRET lines; empty if this trace predates v81c)\n\n")
if rpcs:
    out.append("| line | after archive | fn FName | flags | ParamSize | p0 | p1 | p2 |\n|---|---|---|---|---|---|---|---|\n")
    arch_starts = [(ln, nm2) for nm2, _, ln in archives]
    for i, kind, g in rpcs:
        if kind != "RPCRET":
            continue
        fn, psz = int(g[0]), int(g[1])
        prev = None
        for ln_a, nm_a in arch_starts:
            if ln_a <= i:
                prev = nm_a
        out.append("| %d | %s | **%s** | - | %d | %s | %s | %s |\n" % (
            i, prev, fname(fn), psz & 0xFFFF, g[2], g[3], g[4]))
    # also flag pure RPC lines (unresolved functions print error garbage - fn idx=0-ish)
    print("RPC lines: %d" % len(rpcs))
else:
    out.append("(no V81C RPC lines in this log - run with x64_bp_setup_v81c_rpc_pins.dd64)\n")

opath = os.path.join(HERE, "output", "v81c_ch3_registry_tables.md")
open(opath, "w", encoding="utf-8", newline="\n").write("".join(out))
print("wrote %s" % opath)
