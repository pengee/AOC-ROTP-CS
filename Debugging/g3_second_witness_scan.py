# G3 second-witness scan (2026-11-19): find a SECOND CharacterCustomization instance
# (appearance struct) in ANY capture artifact, for a field-by-field diff against
# morph_fixture_payload.bin. Anchors: (a) bit-aligned u64 raw ids of the 0x5429 family,
# (b) the entry frame [u32 L incl NUL][chars+NUL][i32][f32][1b] with a known morph name.
# Entry frames are BIT-packed (fixture names start at bit 8204 = 4 mod 8), so a plain
# byte grep misses them; for every candidate name we test all 8 LSB-first shifts.
# Run:  python -I g3_second_witness_scan.py [files-or-dirs ...]
#   default targets: replay_data.bin, ClientLogs/*.bin, Debugging/output/*.bin
import os, sys, glob, struct

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

NAMES = [  # distinctive FaceMorphWeight / decal names from the 83-entry array
    b"Nose_Bridge_Hooked", b"Temples_Sharp", b"Temples_Width",
    b"Cheekbone_UpDown", b"Eyebrows_Shape2",
]

def bit(data, p):
    return (data[p >> 3] >> (p & 7)) & 1

def readu(data, p, n):
    v = 0
    for i in range(n):
        v |= bit(data, p + i) << i
    return v

def f32(data, p):
    u = readu(data, p, 32)
    return struct.unpack("<f", struct.pack("<I", u))[0]

def shift_patterns(name):
    """Bytes to find when `name`'s chars start at bit offset 8k+s (LSB-first pack).
    LSB-first: char c at bit 8m+s puts c's low (8-s) bits in byte m (bits s..7) and
    its high s bits in byte m+1 (bits 0..s-1). Byte m has s free low bits and the
    final spill byte has 8-s free high bits, so for s>0 we search ONLY the fully
    determined middle bytes m+1..m+len-1 (anchor j gives m = j-1)."""
    pats = []
    for s in range(8):
        if s == 0:
            pats.append((0, name))
            continue
        bs = bytearray()
        for k in range(1, len(name)):
            bs.append(((name[k] << s) | (name[k - 1] >> (8 - s))) & 0xFF)
        pats.append((s, bytes(bs)))
    return pats

def check_entry(data, p, name):
    """Entry start candidate p: [u32 L][chars+NUL][i32][f32][1b]. Verify fully."""
    nbits = len(data) * 8
    if p + 32 + 8 * len(name) + 65 + 1 > nbits:
        return None
    L = readu(data, p, 32)
    if L != len(name) + 1:
        return None
    for i in range(len(name)):
        if readu(data, p + 32 + 8 * i, 8) != name[i]:
            return None
    if readu(data, p + 32 + 8 * len(name), 8) != 0:
        return None
    number = readu(data, p + 32 + 8 * L, 32)
    weight = f32(data, p + 32 + 8 * L + 32)
    flag = readu(data, p + 32 + 8 * L + 64, 1)
    return (p, L, name.decode(), number, weight, flag)

def scan_name_hits(data):
    """All bit positions where a known entry frame starts."""
    hits = []
    for name in NAMES:
        for s, pat in shift_patterns(name):
            start = 0
            while True:
                j = data.find(pat, start)
                if j < 0:
                    break
                # match anchors the CHAR bytes; entry start = chars start - 32 (the u32 len)
                c = (j * 8 + s) if s == 0 else ((j - 1) * 8 + s)
                p = c - 32
                if p >= 0:
                    e = check_entry(data, p, name)
                    if e:
                        hits.append(e)
                start = j + 1
    hits.sort()
    return hits

def scan_rawids(data, label):
    """Byte-aligned raw u64s with hi32 == 0x5429XXXX design family."""
    out = []
    for off in range(0, len(data) - 8):
        hi = struct.unpack_from("<I", data, off + 4)[0]
        if (hi >> 16) == 0x5429:
            lo = struct.unpack_from("<I", data, off)[0]
            out.append((off, hex((hi << 32) | lo)))
    return out

def report(path):
    data = open(path, "rb").read()
    hits = scan_name_hits(data)
    ids = scan_rawids(data, path)
    fam = {}
    for off, v in ids:
        fam.setdefault(v, []).append(off)
    print(f"== {path}  ({len(data)} B)")
    if hits:
        print(f"   ENTRY-FRAME hits: {len(hits)}")
        for p, L, name, number, weight, flag in hits[:20]:
            print(f"     {name!r:26} @bit {p} L={L} number={number} weight={weight:+.4f} flag={flag}")
    if fam:
        print(f"   raw 0x5429 u64s: {sum(len(v) for v in fam.values())} occurrences, {len(fam)} distinct")
        for v, offs in sorted(fam.items(), key=lambda kv: -len(kv[1]))[:10]:
            print(f"     {v}  x{len(offs)}  @bytes {offs[:6]}")
    if not hits and not fam:
        print("   (no hits)")
    return bool(hits)

def main():
    args = sys.argv[1:]
    targets = []
    if args:
        for a in args:
            if os.path.isdir(a):
                targets += [p for p in glob.glob(a + "/**/*", recursive=True)
                            if os.path.isfile(p) and not p.endswith((".txt", ".md", ".log", ".json", ".csv"))]
            else:
                targets.append(a)
    else:
        targets = [os.path.join(ROOT, "src/Aoc.Server/Resources/replay_data.bin")]
        targets += sorted(glob.glob(os.path.join(ROOT, "ClientLogs/*.bin")))
        targets += sorted(glob.glob(os.path.join(ROOT, "Debugging/output/*.bin")))
        targets += sorted(glob.glob(os.path.join(ROOT, "Debugging/output/PC/*")))
        targets += sorted(glob.glob(os.path.join(ROOT, "Debugging/output/Appearance/**/*"), recursive=True))
    found = {}
    for t in targets:
        if not os.path.isfile(t):
            continue
        try:
            if report(t):
                found[t] = True
        except Exception as ex:
            print(f"== {t}: ERROR {ex}")
    print("\nFILES WITH ENTRY-FRAME HITS:")
    for t in found:
        print("  ", t)

main()
