# r112 offline decoder for the sweep-run ServerTriggerAbility bunches (2026-12-04).
# The detector's byte-aligned BC 73 0F F1 scan missed these; AbilityGuid is an
# Int64Property written into a BIT stream. Scan for guid-family bit patterns at
# EVERY bit offset (LSB-first SerializeBits order), then walk the params:
#   (i64 AbilityGuid, i32 ClientInstanceId, i32 AnimationIndex, FVector2D InputVector,
#    bool bPvPForceFlag, Targets, TargetLocations, FItemAbilityData ItemData)
import sys

BUNCHES = {
    "seq468(437b, seen x2)": "1808000400000000F00000007CB40A231C11F00E8278568C1B8D6100001600000004000000000080FF0100000000000000C0FFFFFF7F18",
    "seq469(613b)": "1808000400000000F00000007CB40A239C1AF03E830000CD0186E52954030000000600000004000000000000000000000000000000300060F005591FFA69D18307000040E7ECD1CAFFFFFF7F18",
    "seq470(613b)": "1808000400000000F00000007CB40A239C1AF03E830000CD0186E52954050000000600000004000000000000000000000000000000300060F005591FFA69D18307000040E7ECD1CAFFFFFF7F18",
    "seq471(613b)": "1808000400000000F00000007CB40A239C1AF03E830000CD0186E52954070000000600000004000000000000000000000000000000300060F005591FFA69D18307000040E7ECD1CAFFFFFF7F18",
}

GUIDS = {
    "quickwit_canonical 0x3EF01A9DF10F73BC": 0x3EF01A9DF10F73BC,
    "quickwit_predicted 0x1EF0199DF10F73BC": 0x1EF0199DF10F73BC,
    "sprint           0x0EF0111DF10F73BC": 0x0EF0111DF10F73BC,
    "dodge            0x2EF0121DF10F73BC": 0x2EF0121DF10F73BC,
    "END-family mask  low32=F10F73BC (any high)": None,
    "ability-state    0x10E36381F10F73BC": 0x10E36381F10F73BC,
}

def bits_of(payload):
    # LSB-first within each byte (UE4 FBitReader order)
    out = []
    for b in payload:
        for i in range(8):
            out.append((b >> i) & 1)
    return out

def read_bits(bs, pos, n):
    v = 0
    for i in range(n):
        v |= bs[pos + i] << i
    return v

def scan(bs, nbits, value, width):
    hits = []
    for p in range(0, nbits - width + 1):
        if read_bits(bs, p, width) == value:
            hits.append(p)
    return hits

class R:
    def __init__(self, bs):
        self.bs = bs
        self.p = 0
    def read(self, n):
        v = read_bits(self.bs, self.p, n)
        self.p += n
        return v
    def byte_align(self):
        self.p = (self.p + 7) & ~7

for label, hexs in BUNCHES.items():
    payload = bytes.fromhex(hexs)
    bs = bits_of(payload)
    nbits = len(bs)
    print("=" * 100)
    print(f"{label}: {len(payload)} bytes = {nbits} bits")
    for name, g in GUIDS.items():
        if g is None:
            hits = scan(bs, nbits, 0xF10F73BC, 32)
            if hits:
                for p in hits:
                    hi = read_bits(bs, p + 32, 32) if p + 64 <= nbits else None
                    full = (hi << 32) | 0xF10F73BC if hi is not None else None
                    print(f"  LOW32-F10F73BC at BIT OFFSET {p} (byte {p//8}.{p%8}) full64={hex(full) if full else '?'}")
            continue
        hits = scan(bs, nbits, g, 64)
        for p in hits:
            print(f"  {name} at BIT OFFSET {p} (byte {p//8}.{p%8})")
    # also scan 40-bit and 56-bit windows of the family low bytes for partials
    for w in (48, 56):
        for p in range(0, nbits - w + 1):
            if (read_bits(bs, p, 32) & 0xFFFFFFFF) == 0xF10F73BC and w == 48:
                pass  # covered by low32 scan
    # design-id family 0x5429E5xx / 0x5429E4xx as dwords anywhere byte-aligned
    for off in range(0, len(payload) - 3):
        d = int.from_bytes(payload[off:off+4], "little")
        if 0x5429E400 <= d <= 0x5429E5FF:
            print(f"  design-id dword {hex(d)} at byte offset {off} (bit {off*8})")
        if 0x5429E400 <= int.from_bytes(payload[off:off+4], "big") <= 0x5429E5FF:
            print(f"  design-id dword(BE-order LE-read flipped?) {hex(int.from_bytes(payload[off:off+4],'big'))} at byte {off}")

# structured walk attempt from a chosen bit start (set via args)
if len(sys.argv) >= 3:
    key = sys.argv[1]
    start = int(sys.argv[2])
    payload = bytes.fromhex(BUNCHES[key])
    bs = bits_of(payload)
    r = R(bs); r.p = start
    print("-" * 100)
    print(f"structured walk of {key} from bit {start}:")
    fields = ["guid i64", "inst i32", "anim i32", "invec.X f64", "invec.Y f64"]
    for f in fields:
        if f.endswith("i64"):
            print(f"  {f}: 0x{r.read(64):016X}")
        elif f.endswith("i32"):
            print(f"  {f}: {r.read(32)}")
        else:
            import struct
            v = r.read(64)
            print(f"  {f}: {struct.unpack('<d', v.to_bytes(8,'little'))[0]}")
    print("  next 8 bits:", "".join(str(bs[r.p+i]) for i in range(8)))
