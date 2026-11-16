#!/usr/bin/env python -I
"""P6-c increment 3c/3d/3e offline decoder: the four still-captured ch19 972-983 window
blocks (BaseCharacterInfo / Ability / OwnerInfo / Appearance).

Input: Debugging/output/ch19_tail_fragments.json (the raw PRE-REMAP capture; session guid
triples appear as the capture's static ids - the C# swap test is the remapped arbiter).

Window-absolute geometry (82,444 bits; pInit head [0..4,209)):
  root        [4209, 4704)   Alignment [4704, 5828)   BaseChar [5828, 8843)
  Combat      [8843, 9000)   Ability   [9000, 23038)  Stats    [23038, 80744)
  OwnerInfo   [80744, 81357) Appearance[81357, 82153) Resource [82153, 82444)

Headers: root 18 (2 + SIP477=8), stably 147 (1+1+128+1+SIP16), Combat 139, Resource 269
(header = [1 bHasRepLayout][0 bIsActor][obj64][sid32][rnd32][stably1] then for stably=0:
[deleted1][class-triple 128][outerIsActor1]; then SIP NumPayloadBits).

Chain payload grammar (IDA sub_44E6570 walker):
  [flag 0][SIP visit-ordinal][FProperty::SerializeItem value][SIP ordinal]...[SIP 0]
Wire SIP: continuation bit FIRST, then 7 value bits (r91 law).

v81b-verified leaf geometry (block-LOCAL archive positions = payload bits):
  OwnerInfo: WeaponSkillLineId i64 value-read at 9, second leaf at 81, nested walk
             (ResourceContainers) leaf at 322, CNTB idx=102 @458, SIP0 -> 466 EXACT
  Appearance: ordinal @9, CNTA c=1 @33, four 152-bit elements @33/185/337/489,
              CNTB idx=3 chain, terminator CNTA c=0 @649 EXACT
"""
import sys, os, json, struct

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
data = json.load(open(os.path.join(HERE, "output", "ch19_tail_fragments.json"), encoding="utf-8"))
frags = [f for f in data if f["ChSeq"] >= 972]
print("window frags:", len(frags), "chseqs", [f["ChSeq"] for f in frags])

# merge bit-contiguous LSB-first
bits = bytearray()
def push(bytearr, nbits):
    for i in range(nbits):
        bits.append((bytearr[i >> 3] >> (i & 7)) & 1)
for f in frags:
    c = bytes.fromhex(f["Content"])
    push(c, f["ContentBits"])
print("merged bits:", len(bits))
assert len(bits) == 82_444, len(bits)

class BR:
    def __init__(self, bits, pos=0):
        self.b = bits; self.p = pos
    def bit(self):
        v = self.b[self.p]; self.p += 1; return v
    def bits(self, n):
        v = 0
        for i in range(n):
            v |= self.bit() << i
        return v
    def u32(self): return self.bits(32)
    def u64(self): return self.bits(64)
    def sip(self):
        v = 0; sh = 0
        while True:
            grp = self.bits(8)
            v |= ((grp >> 1) & 0x7F) << sh
            sh += 7
            if (grp & 1) == 0: return v
    def align(self): self.p = (self.p + 7) & ~7

def hexwin(start, count, per=64):
    """hex of bit window, LSB-first grouping into bytes of 8 from `start`"""
    out = []
    for i in range(0, count, 8):
        v = 0
        for j in range(8):
            p = start + i + j
            if p < len(bits) and bits[p]: v |= 1 << j
        out.append("%02x" % v)
    return " ".join(out)

BLOCKS = [
    ("root",      4209,  4704, 18),
    ("Alignment", 4704,  5828, 147),
    ("BaseChar",  5828,  8843, 147),
    ("Combat",    8843,  9000, 139),
    ("Ability",   9000,  23038, 147),
    ("Stats",     23038, 80744, 147),
    ("Owner",     80744, 81357, 147),
    ("Appearance",81357, 82153, 147),
    ("Resource",  82153, 82444, 269),
]

def parse_header(name, s):
    r = BR(bits, s)
    hrl = r.bit(); isActor = r.bit()
    objLo, objHi = r.u32(), r.u32()
    sid, rnd = r.u32(), r.u32()
    stably = r.bit()
    extra = ""
    cls = None
    if not stably:
        deleted = r.bit()
        cLo, cHi = r.u32(), r.u32()
        cs, cr = r.u32(), r.u32()
        outerActor = r.bit()
        cls = (cLo | (cHi << 32), cs, cr)
        extra = " del=%d class=%016x|%d|%d outerActor=%d" % (deleted, cLo | (cHi << 32), cs, cr, outerActor)
    npay = r.sip()
    print("  %-10s hdr@%5d hrl=%d actor=%d obj=%d(0x%x)|%d|%d stably=%d%s -> payload %d (hdr %d bits)"
          % (name, s, hrl, isActor, objLo | (objHi << 32), objLo | (objHi << 32), sid, rnd, stably, extra, npay, r.p - s))
    return r.p, npay

def dump_chain(name, p0, npay, maxentries=40):
    r = BR(bits, p0)
    end = p0 + npay
    flag = r.bit()
    print("  [%s] chain flag=%d  (payload %d..%d)" % (name, flag, p0, end))
    n = 0
    while r.p < end and n < maxentries:
        ordp = r.p
        o = r.sip()
        vp = r.p
        rem = end - vp
        # candidate value forms (read-only probes)
        probe = ""
        if rem >= 64:
            v64 = BR(bits, vp).u64()
            v32 = BR(bits, vp).u32()
            f32 = struct.unpack("<f", struct.pack("<I", v32))[0]
            probe = " u64=%016x u32=%d f32=%.6g" % (v64, v32, f32)
            probe += " f32@32=%.6g" % struct.unpack("<f", struct.pack("<I", BR(bits, vp+32).u32()))[0]
        print("   ord=%-4d (bits %d..%d) val@%d rem=%d%s" % (o, ordp, vp, vp, rem, probe))
        n += 1
        if o == 0:
            break
        # we cannot skip values without the schema - this dump is INSPECTION, list next 8-bit
        # aligned steps are pointless; instead stop and let per-block handlers walk.
        break
    return r

# ---- header pass over the four unknown blocks ----
print("\n=== headers (unknown blocks) ===")
PAY = {}
for name, s, e, hd in BLOCKS:
    if name in ("BaseChar", "Owner", "Appearance", "Ability"):
        p0, npay = parse_header(name, s)
        PAY[name] = (p0, npay, s, e)
        assert p0 + npay == e, (name, p0, npay, e)

print("\n=== Owner payload full hex (window-absolute) ===")
p0, npay, s, e = PAY["Owner"]
print(hexwin(p0, npay))
print("\n=== Appearance payload full hex (window-absolute) ===")
p0, npay, s, e = PAY["Appearance"]
print(hexwin(p0, npay))
