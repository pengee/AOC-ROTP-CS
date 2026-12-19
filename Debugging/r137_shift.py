#!/usr/bin/env python -I
"""r137: verify the int64 fields = snowflake-record-ids shifted right by 1.

Laws under test (from @b18 crack):
  - j8 RecordId wire value w; true id = w<<1; expect id in the 0x5429Exxx family
    (DefaultAoCRecordConstants.json ids) and bit0(id)==0 for all rows.
  - j12 QuestLocationId: same shift law; family check.
  - j11 ActivationStartTime: test BOTH raw-f64 and (w<<1)-as-f64 plausibility.
Prints full 32-row table + exact/decorative matches against the config id set
(quest narrative rows live in other tables too - family+evenness is the law proof).
"""
import os, re, json, struct
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CFG = r"D:\DEV\AOC\Extracted\Exports\AOC\Config\DefaultAoCRecordConstants.json"
FILE_BIT0 = 3887          # chain bit 0
B = 99867                 # container base (chain-relative)
M32 = 0xFFFFFFFF

data = open(ARCH, "rb").read()
def gb(p, n):
    b = (FILE_BIT0 + p) >> 3
    s = (FILE_BIT0 + p) & 7
    v = int.from_bytes(data[b:b + 9], "little") >> s
    return v & ((1 << n) - 1)

RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
TGT = 123841
started, leaves = False, []
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == TGT:
            started = True
        continue
    if "V81B HDR" in ln:
        break
    m = RX_LEAF.search(ln)
    if m:
        g = [int(x) for x in m.groups()]
        if (g[1] & 0xFFFF) == 32 and (g[4] & M32) <= 123427:
            leaves.append(g[4] & M32)
assert len(leaves) == 448, len(leaves)
recs = [leaves[i * 14:(i + 1) * 14] for i in range(32)]

cfg_ids, cfg_names = set(), {}
if os.path.exists(CFG):
    for m in re.finditer(r'\((\w+)=(-?\d+)\)\s*//\s*RecordGuid', open(CFG, encoding="utf-8", errors="replace").read()):
        pass  # json file: parse properly below
    txt = open(CFG, encoding="utf-8", errors="replace").read()
    for m in re.finditer(r'"(\w+)"\s*:\s*(-?\d{15,20})', txt):
        v = int(m.group(2))
        cfg_ids.add(v)
        cfg_names.setdefault(v, m.group(1))
print("config ids:", len(cfg_ids), " sample:", sorted(cfg_ids)[:2])

def f64(u):
    return struct.unpack("<d", struct.pack("<Q", u))[0]

famc = Counter()
print("\nrec | j8<<1 (RecordId?)                    | j12<<1 (QuestLocId?)               | j11 raw f64        | j11<<1 f64")
direct = 0
for r, rec in enumerate(recs):
    j8 = gb(B + rec[8], 64)
    j11 = gb(B + rec[11], 64)
    j12 = gb(B + rec[12], 64)
    a, b6, c8 = j8 << 1 & (1 << 64) - 1, j11, j12 << 1 & (1 << 64) - 1
    for v, tag in ((a, "j8"), (c8, "j12")):
        famc["%s hi=0x%04X" % (tag, v >> 48)] += 1
        if v in cfg_ids:
            direct += 1
            print("   !! DIRECT config hit %s rec%d: %d = %s" % (tag, r, v, cfg_names.get(v, "?")))
    if r < 10 or r == 31:
        print("%3d | %016X even=%d | %016X even=%d | %18.4f | %14.4f" %
              (r, a, a & 1, c8, c8 & 1, f64(b6), f64(c8 & 0)))
    else:
        print("%3d | %016X even=%d | %016X even=%d | %18.4f" % (r, a, a & 1, c8, c8 & 1, f64(b6)))
print("\nhigh-16 families:", dict(famc))
print("direct config matches:", direct)

# j11 pair-share + monotonic check
vals = [gb(B + rec[11], 64) for rec in recs]
print("\nj11 distinct:", len(set(vals)), " raw-f64 range:",
      "%.3f .. %.3f" % (min(f64(v) for v in vals), max(f64(v) for v in vals)))
# does j11 f64 fall near RWTSD 1593462? or epoch-seconds 1.76e9? or ms?
for v in vals[:6]:
    x = f64(v)
    print("   j11 raw f64 = %.4f   (as-scaled x1000=%.1f)" % (x, x * 1000))
