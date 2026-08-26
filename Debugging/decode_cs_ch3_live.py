"""Decode C->S ch3 bunches pasted from a live run.

Q1: is the 28-bit bunch (seq208, 24B90200) a parameterless RPC
    [handle][SIP(payload=0)] -- i.e. RequestInitializeCharacter-shaped?
Q2: do the long bunches (seq213/224 extra segments) contain any of OUR
    known constant GUIDs at ANY bit offset (client echoing server refs)?
"""
import sys

BITS = lambda b: [(byte >> i) & 1 for byte in b for i in range(8)]

def bits_to_int(bits, pos, n):
    v = 0
    for k in range(n):
        if pos + k >= len(bits):
            return None, pos + k
        v |= bits[pos + k] << k
    return v, pos + n

def read_sip(bits, pos):
    """UE SerializeIntPacked: 8-bit groups, 7 data bits + continuation."""
    value, shift = 0, 0
    while True:
        if pos + 8 > len(bits):
            return None, pos
        group = bits_to_int(bits, pos, 8)[0]
        pos += 8
        value |= (group & 0x7F) << shift
        if not (group & 0x80):
            return value, pos
        shift += 7

def u64_at_bit(bits, pos, n=64):
    v = 0
    for k in range(n):
        if pos + k >= len(bits):
            return None
        v |= bits[pos + k] << k
    return v

def hexbits(h):
    b = bytes.fromhex(h)
    return BITS(b[: len(b)])  # may include padding tail bits

# ---------------- Q1: the 28-bit bunch ----------------
print("=" * 70)
print("Q1  seq208  bits=28  hex=24B90200")
raw = bytes.fromhex("24B90200")
bits = BITS(raw)
print(f"bitstring: {''.join(map(str, bits[:28]))}")
for off in range(0, 7):
    for w in range(5, 15):
        handle, p = bits_to_int(bits, off, w)
        if handle is None:
            continue
        sip, p2 = read_sip(bits, p)
        if sip is None:
            continue
        tag = ""
        if sip == 0 and p2 <= 30:
            tag = "   <<< parameterless RPC shape"
        print(f"  off={off} width={w:2d} handle={handle:4d} sip={sip}"
              f" consumed={p2}{tag}")

# ---------------- Q2: GUID echo scan ----------------
KNOWN = {
    "PawnArchetype 0x6D5B8B6E7A3DDD97": 0x6D5B8B6E7A3DDD97,
    "GameSystemsModule 0x4753504C00000001": 0x4753504C00000001,
    "PcArchetype    0x309FD7F5912A3C33": 0x309FD7F5912A3C33,
    "PsArchetype    0xC3E8EE6168429C0D": 0xC3E8EE6168429C0D,
    "PcLevel        0xE42F6AFE6AC5E219": 0xE42F6AFE6AC5E219,
}

SEGS = {
    "seq213 extra (after first ~1050 bits)": (
        "18C6C0450BC3C902000078390A6B2B7B612AB32B639B7BB12A93930BFBBA7A93"
        "6323FB6A0A9BA32B937BB12A93930BFBBA7A936323FB6A0A9BA32B937BF93A2A"
        "732B930BA32B23FB7A197AA2C2CAB2A2215A522A921A92B2C932AA1A6A62AAA1"
        "81A2020000000000601803172D0C270B0000E0E528ACADEC85A9CCAE8C6DEEC5"
        "AA4C4E2EECEBEA4D8E8DECAB296C8EAE4CEEC5AA4C4E2EECEBEA4D8E8DECAB29"
        "6C8EAE4CEEBA8CCAD4C2E8CAE8CECEBA5264808A7C8C8EA48E906276808CB266"
        "60A8A4849ABE60A6B06000000000000"),
    "seq224 extra": (
        "18C6C0450BC3C902000078390A6B2B7B612AB32B639B7BB12A93930BFBBA7A93"
        "6323FB6A0A9BA32B937BB12A93930BFBBA7A936323FB6A0A9BA32B937BF93A2A"
        "732B930BA32B23FB7A915122AAD2A259C2D292791A9229D26A126ABAB18A323A"
        "42CA01000000000000"),
    "seq209 cell tail": (
        "82A486B0B2AE829A629E64A89EA8A09C6A9682606E6A9266A200000000000000"),
}

print()
print("=" * 70)
for name, hx in SEGS.items():
    hx = "".join(c for c in hx if c in "0123456789abcdefABCDEF")
    if len(hx) % 2:
        hx += "0"
    b = bytes.fromhex(hx)
    bits = BITS(b)
    # trim trailing zero-padding bits for consumption math
    last = max((i for i, v in enumerate(bits) if v), default=0) + 1
    bits = bits[:last]
    print(f"--- {name}: {last} significant bits")
    for label, val in KNOWN.items():
        lo_ok = True  # scan full 64-bit ObjectId at every bit offset
        hits = []
        for pos in range(0, max(1, len(bits) - 63)):
            if u64_at_bit(bits, pos) == val:
                hits.append(pos)
        if hits:
            print(f"    MATCH {label} at bit(s) {hits}")
    # dump first 24 bytes as shifted-ascii candidates
    def sh(x, s):
        return ((x >> s) & 0xFF)
    for s in (0, 1):
        txt = "".join(chr(sh(b[i], s)) if 0x20 <= sh(b[i], s) < 0x7F else "."
                      for i in range(min(len(b), 48)))
        print(f"    ascii>>{s}: {txt}")
