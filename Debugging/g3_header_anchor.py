# G3 header anchors (2026-11-19): the v31 in-memory dump of the FIXTURE character's
# FCharacterCustomizationSaveData gives ground-truth values. Bit-search each in the
# morph payload to reconstruct the per-member wire offsets of the compacted header.
# Run: python -I g3_header_anchor.py output/morph_fixture_payload.bin
import struct, sys

data = open(sys.argv[1], "rb").read()
nbits = len(data) * 8

def bit(p): return (data[p >> 3] >> (p & 7)) & 1
def readu(p, n):
    v = 0
    for i in range(n): v |= bit(p + i) << i
    return v

U64 = [  # decimal values from Appearance/Generated/Character Customization.txt
    ("PresetGuid=0", 0),  # skip trivial
    ("RandomSeed=1454", 1454),
    ("EyeColor=108238840485496", 108238840485496),
    ("EyeShape=108136968836729", 108136968836729),
    ("ScleraShape=6064630690389884928", 6064630690389884928),
    ("Eyebrows=6064630961557340187", 6064630961557340187),
    ("HeadHair=6064630961557471281", 6064630961557471281),
    ("HeadHairRootColor=6064630707203407875", 6064630707203407875),
    ("HeadHairTipColor=6064630707191808000", 6064630707191808000),
    ("FacialHairLip=6064630961557209093", 6064630961557209093),
    ("FacialHairChin=6064630961557340189", 6064630961557340189),
    ("FacialHairCheek=6064630961557340186", 6064630961557340186),
    ("FacialHairRootColor=6064630707191808000(dup)", 6064630707191808000),
    ("FacialHairTipColor=6064630707203407875(dup)", 6064630707203407875),
    ("Decal0.Guid=6064631051941838856", 6064631051941838856),
    ("Blend1.DecalGuid=6064631035312930818", 6064631035312930818),
    ("RaceGender.Guid=108136760497790", 108136760497790),
    ("MasterMatTable.Guid=6064631187846594560", 6064631187846594560),
    ("AppearanceID0.RecordGuid=6064630736269279236", 6064630736269279236),
]
# u64 dedupe by value; also search narrow forms (i32 = low 32b if value < 2^32)
seen_u64 = {}
for name, v in U64:
    if v:
        seen_u64.setdefault(v, []).append(name)

def find_u64(v):
    pat = v.to_bytes(8, "little")
    out = []
    start = 0
    while True:
        j = data.find(pat, start)
        if j < 0: break
        out.append(j * 8)
        start = j + 1
    # unaligned: bit search every position (value is 64b)
    for p in range(0, nbits - 64):
        if p & 7 and readu(p, 64) == v:
            out.append(p)
    return sorted(set(out))

print("=== u64 anchors")
hits = []
for v, names in seen_u64.items():
    ps = find_u64(v)
    print(f"  {hex(v):>20}  {'/'.join(names)}  @ {ps}")
    for p in ps:
        hits.append((p, '/'.join(names)))

F32 = [
    ("SkinColorHue", 0.9068386555), ("SkinColorPigmentation", 0.7126605511),
    ("HeadHairLength", 0.4242168665), ("HeadHairGradient", 0.6938892603),
    ("FacialHairLipLength", 0.6637607813), ("FacialHairGradient", -0.3065648079),
    ("Section0.X~0.6896", 0.6896), ("Section0.Y~0.3066", 0.3066), ("Section0.Z~0.3718", 0.3718),
    ("Section1.~0.4735", 0.4735),
]
print("\n=== f32 anchors (search float bits at every offset)")
f32hits = []
for name, f in F32:
    want = struct.unpack("<I", struct.pack("<f", f))[0]
    ps = [p for p in range(0, nbits - 32) if readu(p, 32) == want]
    print(f"  {name:24} = {f:+.10g} -> {ps[:10]}{' ...' if len(ps)>10 else ''}")
    for p in ps[:4]:
        f32hits.append((p, name))

print("\n=== merged sorted anchors")
for p, n in sorted(hits + f32hits):
    print(f"  @{p:6d}  {n}")

print("\n=== gap structure between the six big id anchors (i64 members)")
ids = sorted([h for h in hits if "FacialHair" in h[1] or "Hair" in h[1] or "Eye" in h[1] or "Sclera" in h[1]])
prev = None
for p, n in ids:
    d = "" if prev is None else f" (+{p-prev})"
    print(f"  @{p:6d}  {n}{d}")
    prev = p
