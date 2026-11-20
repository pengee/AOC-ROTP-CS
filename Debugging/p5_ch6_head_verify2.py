#!/usr/bin/env python -I
"""P5-i5 head verifier round 2 (r98c).

Round-1 conclusion: wire ordinal = CNTB idx + 1; sequence 1,8,16,19,21,23,28,30,33...
LEAF entries log pos = value-start; CNTB(c=next ordinal, pos = end of the NEXT entry's
8-bit SIP). This script:
  1. re-checks every head SIP slot under the corrected ordinal map
  2. dumps raw bits for the 3-bit role fields
  3. cross-checks the CNTB c-sequence straight from the trace
  4. searches the ord-19 128-bit value (F417B1429E1749E1) across local capture files
     to classify it: session-random (mint ours) vs deterministic static hash (reuse)
"""
import os, struct, re

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
CH = 3887

def bit(p):
    return (data[(CH + p) >> 3] >> ((CH + p) & 7)) & 1

def rd(p, n):
    v = 0
    for i in range(n):
        v |= bit(p + i) << i
    return v

def sip_at(p):
    v = 0; sh = 0
    while True:
        grp = rd(p + sh, 8)
        v |= ((grp >> 1) & 0x7F) << sh
        if (grp & 1) == 0:
            return v, sh + 8
        sh += 8

ok = True
def check(label, got, want):
    global ok
    if got != want: ok = False
    print(f"  [{'OK ' if got == want else 'FAIL'}] {label}: got {got!r} want {want!r}")

print('1) corrected SIP map (wire ord = CNTB idx+1):')
SLOTS = [(1,1), (41,8), (52,16), (63,19), (199,21), (208,23), (280,28), (320,30), (360,33)]
for p, ordv in SLOTS:
    check(f'SIP@{p}', sip_at(p), (ordv, 8))

print('\n2) raw bits [49..72):')
for p in range(49, 72):
    pass
bits = ''.join(str(bit(p)) for p in range(49, 72))
print('   ' + bits + '   (bit49 first)')
print(f"   RemoteRole [49..52) = {rd(49,3)}  (bits {bits[0:3]})")
print(f"   SIP16      [52..60)  (bits {bits[3:11]})")
print(f"   Role       [60..63) = {rd(60,3)}  (bits {bits[11:14]})")
print(f"   SIP19      [63..71)  (bits {bits[14:22]})")

print('\n3) value fields at corrected widths:')
print(f"   AuthID      [9..41)  u32      = {rd(9,32):#010x}")
tri = [rd(71+32*i, 32) for i in range(4)]
print('   ord19 128b  [71..199) u32x4   = ' + ' '.join(f'{x:08X}' for x in tri))
lo = rd(71, 64); hi = rd(135, 64)
print(f"   as u64 pair: lo={lo:#018X} hi={hi:#018X}")
print(f"   begunPlay   [207..208)        = {rd(207,1)}")
print(f"   RWTSD       [216..280) f64    = {struct.unpack('<d', struct.pack('<Q', rd(216,64)))[0]!r}")
print(f"   GTS         [288..320) f32    = {struct.unpack('<f', struct.pack('<I', rd(288,32)))[0]!r}")
print(f"   ord30 f     [328..360) f32    = {struct.unpack('<f', struct.pack('<I', rd(328,32)))[0]!r}")

print('\n4) CNTB c-sequence from the trace (head region):')
M32 = 0xFFFFFFFF
rx = re.compile(r"V81B CNTB c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=123427")
seen = []
with open(os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt"),
          "r", encoding="utf-8", errors="replace") as f:
    started = False
    for ln in f:
        if "V81B HDR" in ln and "tot=123841" in ln and not started:
            started = True
        if not started:
            continue
        m = rx.search(ln)
        if m:
            c, idx, pos = int(m.group(1)) & M32, int(m.group(2)), int(m.group(3))
            seen.append((idx, c, pos))
            if len(seen) >= 14:
                break
print("   (idx, c, pos):", seen)
print("   c values:", [c for _, c, _ in seen])

print('\n5) ord19 guid byte search (E1 49 17 9E 42 B1 17 F4):')
pat = struct.pack('<Q', 0xF417B1429E1749E1)
targets = []
for d in ("output", "."):
    od = os.path.join(HERE, d)
    if os.path.isdir(od):
        for fn in sorted(os.listdir(od)):
            fp = os.path.join(od, fn)
            if os.path.isfile(fp) and fn.endswith((".bin", ".dump")):
                targets.append(fp)
for fp in targets:
    with open(fp, "rb") as f:
        blob = f.read()
    n = blob.count(pat)
    if n:
        i = blob.find(pat)
        print(f"   {os.path.relpath(fp, HERE)}: {n} hit(s), first at byte {i} (bit {i*8})")
if not any(True for _ in targets):
    print("   no .bin fixtures found")
print("   in-archive occurrences: byte", data.find(pat), "(chain-rel bit",
      (data.find(pat)*8 - CH) if data.find(pat) >= 0 else None, ")")

print("\nVERDICT:", "grammar OK" if ok else "grammar BROKEN")
