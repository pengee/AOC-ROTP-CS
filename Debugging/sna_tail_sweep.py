#!/usr/bin/env python3
"""Phase 0.4 — IDA-grounded sweep of the 197-bit spawn-info tail (3929..4126).

OUTCOME (2026-08-08): the tail is CLOSED as two parts —
  transform 3929..4013 (84 bits, RESOLVED): loc MAIN (prefix=88, v7=1, numbits=24,
      comps [9000571, 6165787, 159520] -> sdec -> [-777664.5, 616578.7, 15952.0] cm, a1=10)
      + rot-has(1)=0 @4010 + scale-has(1)=0 @4011 + vel-has(1)=0 @4012
  residual  4013..4126 (113 bits): SNA-caller (ProcessBunch) field, undecoded; the sweep
      below ends at 4013, so closing at TAIL_END=4126 REQUIRES the documented 113-bit skip
      (SpawnHeaderReader.SpawnTailResidualBits). See memory v3-region-start-4126.

Grammar source (2026-08-08, IDA base-0 RVAs; see memory spawn-tail-ida-serialize-new-actor
+ finbunch-header-grammar-ida-confirmed + sub_1D30010 / sub_14436C0 decompiles):

  SNA transform (sub_4285F10) tail, order loc -> rot -> scale -> vel:
    LOC  : sub_42618D0: has(1) | q(1) [slot69 = 0 WIRE BITS] | SMALL|MAIN   (type byte_D294DB0 = 1)
    ROT  : sub_14436C0: 3x(flag(1) [+16b]) x 0.0054931640625                (quant path, byte_D294DB2 = 1)
    SCALE: sub_42618D0: has(1) | q(1) [slot69 = 0] | SMALL|MAIN             (type byte_D84FB35 = 0xFF)
    VEL  : sub_42618D0: has(1) | q(1) [slot69 = 0] | SMALL|MAIN             (type byte_D294DB1 = 1)

  Version gate (EngineNetworkVersion): version<23 || ==26 -> SMALL else MAIN.
  This build runs the content-block path at EngineNetVer >= 0x1E (30) -> MAIN expected.

  MAIN codec (sub_1D30010(a1=scale, a2=out, a3=bunch)):
    prefix   = SerializeInt(v22, 128)      # CeilLogTwo(128)=7 bits; +1 ovf bit iff v22==127
    v7       = prefix >> 6                  # 1-bit scale selector (prefix is 7 bits, NOT 8)
    numbits  = prefix & 0x3F                # 6-bit 0..63
    numbits != 0 -> 3x SerializeBits(numbits), each decoded sdec = (raw^(1<<(n-1)))-(1<<(n-1))
                    (== sign-extend of the n-bit 2's-complement); if v7: divide by a1
    numbits == 0 -> v7 ? 3x64b raw doubles : 3x32b raw floats (finite-checked)

  SMALL codec: N = SerializeInt(24) [5 bits + ovf iff ==31]; bias=1<<(N+1); max=1<<(N+2);
                3x SerializeInt(max) [N+2 bits + ovf iff all-ones]; decode (comp - bias) * 0.1

  SerializeInt(max) faithful UE semantics: nbits=CeilLogTwo(max); if (1<<nbits)-1 != max and
  value==(1<<nbits)-1 -> read 1 extra bit and add it.

  ROT decode: value * 0.0054931640625 (= 360/65536).

Sweep: branch in {MAIN, SMALL}, a1 in {1,10,100}, rot in {quant, full64}; the transform
part ends at 4013; TAIL_END=4126 is only reachable with the 113-bit residual skip.

Run:  python Debugging/sna_tail_sweep.py   (from AOC-ROTP-CS/)
"""
import struct

FIXTURE = r"src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin"

TAIL_START, TAIL_END = 3929, 4126  # spawn-info tail; content blocks begin at 4126

data = open(FIXTURE, "rb").read()
N = len(data) * 8


def bit(i):
    return (data[i >> 3] >> (i & 7)) & 1


class R:
    """LSB-first bit reader."""
    def __init__(self, pos, total):
        self.pos = pos
        self.total = total
    def read_bit(self):
        b = bit(self.pos); self.pos += 1; return b
    def read_bits(self, n):
        v = 0
        for k in range(n):
            v |= bit(self.pos + k) << k
        self.pos += n
        return v


def serialize_int(r, maxval):
    """UE FBitReader::SerializeInt semantics."""
    if maxval <= 1:
        return 0
    nbits = (maxval - 1).bit_length()          # CeilLogTwo(maxval)
    v = r.read_bits(nbits)
    maxvalue = (1 << nbits) - 1
    if maxvalue != maxval and v == maxvalue:    # overflow bit
        v += r.read_bit()
    return v


def sdec(raw, nbits):
    """(raw ^ (1<<(nbits-1))) - (1<<(nbits-1)) == sign-extend n-bit 2's complement."""
    if nbits == 0:
        return 0
    sign = 1 << (nbits - 1)
    return (raw ^ sign) - sign


def read_doubles(r):
    return [struct.unpack("<d", r.read_bits(64).to_bytes(8, "little"))[0] for _ in range(3)]


def read_floats(r):
    return [struct.unpack("<f", r.read_bits(32).to_bytes(4, "little"))[0] for _ in range(3)]


def read_vector(r, branch, a1):
    """sub_42618D0 vector. Returns (ok, dict) — no recursion (SNA calls it flat)."""
    start = r.pos
    has = r.read_bit()
    if not has:
        return True, {"has": False, "bits": r.pos - start}
    q = r.read_bit()
    res = {"has": True, "quantize": q, "bits": r.pos - start}
    if not q:
        vals = read_doubles(r)
        res.update(branch="FULL", vals=vals, raw=True, bits=r.pos - start)
        return True, res
    # slot 69 call = 0 wire bits (custom-version cache lookup) — nothing to consume
    if branch == "SMALL":
        Nv = serialize_int(r, 24)
        bias = 1 << (Nv + 1)
        mx = 1 << (Nv + 2)
        comps = [serialize_int(r, mx) for _ in range(3)]
        vals = [(c - bias) * 0.1 for c in comps]
        res.update(branch="SMALL", N=Nv, numbits=Nv + 2, comps_raw=comps, vals=vals, bits=r.pos - start)
        return True, res
    prefix = serialize_int(r, 128)
    v7 = prefix >> 6
    numbits = prefix & 0x3F
    if numbits != 0:
        comps = [r.read_bits(numbits) for _ in range(3)]
        vals = [sdec(c, numbits) for c in comps]
        if v7:
            vals = [v / a1 for v in vals]
        res.update(branch="MAIN", prefix=prefix, v7=v7, numbits=numbits,
                   comps_raw=comps, vals=vals, bits=r.pos - start)
    else:
        if v7:
            vals = read_doubles(r)
        else:
            vals = read_floats(r)
        res.update(branch="MAIN", prefix=prefix, v7=v7, numbits=0, vals=vals,
                   raw=True, bits=r.pos - start)
    return True, res


def read_rot_quant(r):
    """sub_14436C0: 3x (flag(1) [+16b]) x 0.0054931640625."""
    comps = []
    for _ in range(3):
        f = r.read_bit()
        v = r.read_bits(16) if f else 0
        comps.append(v * 0.0054931640625)
    return {"has": True, "mode": "quant", "vals": comps}


def read_rot_full(r):
    """fallback: sub_141ED80 full precision (3x64 doubles)."""
    return {"has": True, "mode": "full", "vals": read_doubles(r)}


def run_model(branch, a1, rot_mode):
    r = R(TAIL_START, N)
    ok, loc = read_vector(r, branch, a1)
    if not ok:
        return False, r.pos, "loc"
    rot_has = r.read_bit()
    rot = None
    if rot_has:
        rot = read_rot_quant(r) if rot_mode == "quant" else read_rot_full(r)
    else:
        rot = {"has": False, "vals": None}
    ok, scale = read_vector(r, branch, a1)
    if not ok:
        return False, r.pos, "scale"
    ok, vel = read_vector(r, branch, a1)
    if not ok:
        return False, r.pos, "vel"
    return True, r.pos, {"loc": loc, "rot": rot, "rot_has": rot_has,
                         "scale": scale, "vel": vel}


def main():
    print("fixture bits:", N)
    print("tail", TAIL_START, "..", TAIL_END, "=", TAIL_END - TAIL_START, "bits")
    print("(transform part closes at 4013; residual 4013..4126 = 113 bits is skipped)")
    print("tail bytes (bits %d..%d):" % (TAIL_START, TAIL_END))
    for b in range(TAIL_START // 8, (TAIL_END - 1) // 8 + 1):
        print("  byte %d: 0x%02X" % (b, data[b]))
    print("bitstring:", "".join(str(bit(i)) for i in range(TAIL_START, TAIL_END)))

    TRANSFORM_END = 4013  # 84-bit transform; +113-bit residual skip -> TAIL_END
    print("\n=== sweep (branch, a1, rot) — transform closure target %d ===" % TRANSFORM_END)
    closes = []
    for branch in ("MAIN", "SMALL"):
        for a1 in (1, 10, 100):
            for rot_mode in ("quant", "full"):
                ok, end, dec = run_model(branch, a1, rot_mode)
                status = "CLOSES@4013" if (ok and end == TRANSFORM_END) else "end=%d (transform %+d, +113 skip -> %d)" % (end, TRANSFORM_END - end, end + 113)
                print("  %-5s a1=%-4d rot=%-5s -> %s loc=%s" % (
                    branch, a1, rot_mode, status,
                    dec.get("loc", {}) if isinstance(dec, dict) else dec))
                if ok and end == TRANSFORM_END:
                    closes.append((branch, a1, rot_mode, dec))

    print("\n=== closures ===")
    for branch, a1, rot_mode, dec in closes:
        print("  MODEL: branch=%s a1=%s rot=%s" % (branch, a1, rot_mode))
        print("    loc  : %s" % dec["loc"])
        print("    rot  : %s (has=%s)" % (dec["rot"].get("vals"), dec["rot_has"]))
        print("    scale: %s" % dec["scale"])
        print("    vel  : %s" % dec["vel"])

    if not closes:
        print("  (no model closes at 4013 — residual above has cause)")


if __name__ == "__main__":
    main()
