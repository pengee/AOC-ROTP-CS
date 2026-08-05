"""Comprehensive grammar-space search for the client's ch3/seq954 open-bunch in packet 14289.

Ground truth (client trace): first bunch = control=1, open=1, close=0, reliable=1, ch=3,
seq=954, exports=1, partial=1, init=1, comp=0, fin=0, ChName hardcoded "Actor",
header 51 bits, bdb 3545. Subsequent: ch3 seq 955/956/957, bdb 1314/873/173,
headers 49 bits (ChName present on every reliable bunch).
"""

CONTEXT_HEX = "0c6012d1f70700000065af0953ec918950dd9339244b00000008d95d748b31a4"
WIN_HEX = (
    "50dd9339244b00000008d95d748b31a4e500000000000000002868f822e6103bb67e0400000000000000280000000000000000"
    "00000000000000003002000078390a6b2b7b212a9b4b3b730b9a9b2ba39b7b817a83ab630ba34b7b737b71821a7a811a920a"
    "1b2b9b7b717a232b7b314a63632b937b717a232bfbb24a63630b3b2b93fb320200000000d8000000202a330bab63a3fbfa72"
    "7a232bfbb24a63630b3b2b93fb32fa1a02b02d6e16c8102f56f3577b21070000000000000038883e1979ee54773307000000"
    "0000000038380592a5908ac99a050000000000000038000000000000000000000000000000009801000078390a6b2b7b612a"
    "b32b639b7bb12a93930bfbba7a936323fb6a0a9ba32b937bb12a93930bfbba7a936323fb6a0a9ba32b930300000000980000"
    "00b02a93930bfbba7a936323fb6a0a9ba32b93030000000080000000802a939b4b9ba32b73a3632ab32b630300000000b069"
    "000000000000e001000020f743773b8069000000000000e001000020f74377339800000008624b3b736b2b73a31b7a6b837b7"
    "32b73a303e014ecfdc169000000000000e001000020f743773b8069000000000000e001000020f7437733680000004872a32b"
    "930b1ba34b72337b03886c4d17d769000000000000e001000020f743773b8069000000000000e001000020f7437733900000"
    "00100a9b2b1b420b930b1ba32b934b72337b0348c5f862e669000000000000e001000020f743773b8069000000000000e001"
    "000020f743773358000000187a6b130ba34b72337b0308623cc7f169000000000000e001000020f743773b80690000000000"
    "00e001000020f74377338800000008124b634ba3cb1b7a6b837b732b73a303e0721df3046a000000000000e001000020f743"
    "773b8069000000000000e001000020f74377337800000098a20ba39b1b7a6b837b732b73a30390c649827f3be45d64283824"
    "020000000000000028c8f9e92adcbaa51100000000000000002800000000000000000000000000000000d000000078991a93"
    "4b83a37b390a6b2b9bca9ba32b6b9b8362ab3b4b730300000000b800000070821a0a82832b0b930b731b2b1b7a6b837b732b"
    "73a303289c1f291c"
)

def bits_from_hex(h):
    out = []
    for b in bytes.fromhex(h):
        for i in range(8):
            out.append((b >> i) & 1)
    return out

ctx_bits = bits_from_hex(CONTEXT_HEX)   # bits 32..288
win_bits = bits_from_hex(WIN_HEX)       # bits 160..
MAX = 160 + len(win_bits)
bits = [None] * MAX
for i, b in enumerate(ctx_bits):
    if 32 + i < MAX:
        bits[32 + i] = b
for i, b in enumerate(win_bits):
    bits[160 + i] = b

WINDOW_START = 160
WINDOW_END = 160 + 6476

class R:
    def __init__(self, bits, start):
        self.bits = bits
        self.pos = start
    def bit(self):
        if self.pos >= len(self.bits) or self.bits[self.pos] is None:
            raise IndexError
        v = self.bits[self.pos]
        self.pos += 1
        return v
    def serialize_int(self, max_val):
        if max_val <= 1:
            return 0
        accum = 0
        mask = 1
        while mask + accum < max_val:
            b = self.bit()
            if b:
                accum |= mask
            mask <<= 1
        return accum
    def sip_lsb(self):
        value = 0
        shift = 0
        for _ in range(10):
            byte = 0
            for j in range(8):
                byte |= self.bit() << j
            value |= ((byte >> 1) & 0x7F) << shift
            if (byte & 1) == 0:
                break
            shift += 7
        return value
    def sip_msb(self):
        value = 0
        shift = 0
        for _ in range(10):
            byte = 0
            for j in range(8):
                byte |= self.bit() << j
            value |= (byte & 0x7F) << shift
            if (byte & 0x80) == 0:
                break
            shift += 7
        return value

def parse_bunch(r, sip, pflags, name_gate):
    """Generic bunch header parse. pflags: 'icf' or 'ifc'; name_gate: 'ro' or 'r_ni'."""
    try:
        control = r.bit()
        open_ = False
        if control:
            open_ = r.bit()
            if r.bit():
                r.serialize_int(15)
        paused = r.bit()
        reliable = r.bit()
        ch = sip(r) if (reliable or open_) else 0
        exports = r.bit()
        mustmap = r.bit()
        partial = r.bit()
        seq = r.serialize_int(1024) if reliable else 0
        pin = pfin = comp = False
        if partial:
            if pflags == 'icf':
                pin = r.bit(); comp = r.bit(); pfin = r.bit()
            else:
                pin = r.bit(); pfin = r.bit(); comp = r.bit()
        name = None
        if (name_gate == 'ro' and (reliable or open_)) or (name_gate == 'r_ni' and reliable and (not partial or pin)):
            hardcoded = r.bit()
            if hardcoded:
                name = f"EName#{sip(r)}"
            else:
                ln = 0
                for j in range(32):
                    ln |= r.bit() << j
                nbytes = []
                for _ in range(ln):
                    nbytes.append(chr(r.bit()))
                for j in range(32):
                    r.bit()
                name = "".join(nbytes).rstrip("\x00")
        hdr_end = r.pos
        bdb = r.serialize_int(8192)
        start = r.pos
        if start + bdb > len(bits):
            raise IndexError
        r.pos = start + bdb
        return dict(control=control, open=open_, paused=paused, reliable=reliable,
                    ch=ch, exports=exports, mustmap=mustmap, partial=partial,
                    seq=seq, pin=pin, comp=comp, pfin=pfin, name=name, bdb=bdb,
                    hdr_end=hdr_end, hdr_bits=hdr_end - (start - bdb - 0) - (r.pos - start - bdb))
    except IndexError:
        return None

# Search space
results = []
for s in range(80, 240):
    for sip_name, sip in (('lsb', R.sip_lsb), ('msb', R.sip_msb)):
        for pflags in ('icf', 'ifc'):
            for name_gate in ('ro', 'r_ni'):
                r = R(bits, s)
                b1 = parse_bunch(r, sip, pflags, name_gate)
                if b1 is None:
                    continue
                if (b1["ch"] == 3 and b1["seq"] == 954 and b1["bdb"] == 3545
                        and b1["open"] and b1["reliable"] and b1["partial"] and b1["pin"]
                        and b1["exports"] and b1["pfin"] is False and b1["comp"] is False):
                    results.append((s, sip_name, pflags, name_gate, b1))

print(f"full matches: {len(results)}")
for s, sn, pf, ng, b1 in results[:10]:
    print(f"  offset {s} (win rel {s - WINDOW_START}) sip={sn} pflags={pf} namegate={ng} hdr={b1['hdr_end'] - s} name={b1['name']}")
    # decode whole window
    r2 = R(bits, s)
    bunches = []
    while True:
        b = parse_bunch(r2, R.sip_lsb if sn == 'lsb' else R.sip_msb, pf, ng)
        if b is None:
            break
        bunches.append(b)
        if r2.pos >= WINDOW_END - 4:
            break
    for i, b in enumerate(bunches):
        print(f"    bunch{i}: ch={b['ch']} seq={b['seq']} rel={b['reliable']} open={b['open']} "
              f"part={b['partial']} init={b['pin']} fin={b['pfin']} exp={b['exports']} "
              f"name={b['name']} bdb={b['bdb']}")
    print(f"    leftover in window: {WINDOW_END - r2.pos}")

# Near-misses: ch==3 anywhere
print("\nnear-misses (first bunch ch==3):")
count = 0
for s in range(80, 240):
    for sip_name, sip in (('lsb', R.sip_lsb), ('msb', R.sip_msb)):
        for pflags in ('icf', 'ifc'):
            for name_gate in ('ro', 'r_ni'):
                r = R(bits, s)
                b1 = parse_bunch(r, sip, pflags, name_gate)
                if b1 is not None and b1["ch"] == 3 and b1["open"] and b1["reliable"]:
                    print(f"  offset {s} sip={sip_name} pflags={pflags} namegate={name_gate}: "
                          f"seq={b1['seq']} bdb={b1['bdb']} partial={b1['partial']} init={b1['pin']} name={b1['name']}")
                    count += 1
                    if count > 15:
                        break
            if count > 15: break
        if count > 15: break
    if count > 15: break
