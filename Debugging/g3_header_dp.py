# G3 header DP (2026-11-19): find an exact tiling of [81..1091) (struct head region)
# by the known member stream, where each member is one of:
#   SKIP    = [1b pres=0]                        (value = default, not on wire)
#   RAW     = [1b pres=1][value raw w bits]      (w from member kind)
# and the two anomaly gaps ([115..131), [1025..1057)) must be filled by unknown
# all-zero fields (any widths, no pres bit) or by extra skipped slots.
# DP state = (member index, bit pos); transitions = {SKIP, RAW}; at the end require
# exact reach of the decal pres @1057 with only-zero fills.
import struct, sys

data = open(sys.argv[1], "rb").read()
nbits = len(data) * 8

def bit(p): return (data[p >> 3] >> (p & 7)) & 1
def readu(p, n):
    v = 0
    for i in range(n): v |= bit(p + i) << i
    return v
def fb(f): return struct.unpack("<I", struct.pack("<f", f))[0]

I64 = [  # (name, kind, value) — kind i64/f32/i32; value None = default-suspect
    ("PresetGuid", "i64", 0, True),          # True = observed skipped (pres@81=0)
    ("RandomSeed", "i32", 1454, False),
    ("SkinColorHue", "f32", fb(0.9068386555), False),
    ("SkinColorPigmentation", "f32", fb(0.7126605511), False),
    ("NormalDetailStrength01", "f32", 0, True),
    ("NormalDetailStrength02", "f32", 0, True),
    ("SkinSet", "i32", 2, False),
    ("EyeColor", "i64", 108238840485496, False),
    ("EyeShape", "i64", 108136968836729, False),
    ("ScleraShape", "i64", 6064630690389884928, True),
    ("Eyebrows", "i64", 6064630961557340187, True),
    ("HeadHair", "i64", 6064630961557471281, True),
    ("HeadHairRootColor", "i64", 6064630707203407875, False),
    ("HeadHairTipColor", "i64", 6064630707191808000, False),
    ("HeadHairLength", "f32", fb(0.4242168665), False),
    ("HeadHairContrast", "f32", 0, False),    # present as ZERO (pres@528=1) -> template != 0
    ("HeadHairGradient", "f32", fb(0.6938892603), False),
    ("FacialHairLip", "i64", 6064630961557209093, False),
    ("FacialHairChin", "i64", 6064630961557340189, True),   # not found raw -> skipped
    ("FacialHairCheek", "i64", 6064630961557340186, False),
    ("FacialHairLipLength", "f32", fb(0.6637607813), False),
    ("FacialHairChinLength", "f32", 0, False),
    ("FacialHairCheekLength", "f32", 0, False),
    ("EyelashLength", "f32", 0, False),
    ("FacialHairRootColor", "i64", 6064630707191808000, False),
    ("FacialHairTipColor", "i64", 6064630707203407875, False),
    ("FacialHairContrast", "f32", 0, False),
    ("FacialHairGradient", "f32", fb(-0.3065648079), False),
    ("RacialHorns", "i64", 0, False),
    ("RacialHornsLength", "f32", 0, False),
    ("NailColor", "i64", 0, False),
    ("NailOpacity", "f32", 0, False),
]
W = {"i64": 64, "f32": 32, "i32": 32}

# DP over exact pres-bit semantics: at position p, member m:
#   pres = bit(p); if pres==1: read value at p+1, must equal member value (else skip)
#   if pres==0: member not serialized (value on wire = its default)
# We REQUIRE every RAW to match its exact value; we ALLOW skip even if value!=0
# (template default) — but we record the choice.
def walk_report(start):
    p = start
    rows = []
    ok = True
    for name, kind, val, _ in I64:
        pres = bit(p)
        rows.append((name, p, "pres=%d" % pres))
        p += 1
        if pres:
            got = readu(p, W[kind])
            m = "OK" if got == val else f"BAD(got={got:016X} want={val:016X})"
            if got != val: ok = False
            rows.append((f"  {name}-value", p, f"{got:016X} {m}"))
            p += W[kind]
    return ok, p, rows

ok, endp, rows = walk_report(81)
for r in rows: print(f"  {r[0]:28} @{r[1]:5d}  {r[2]}")
print(f"\nwalk ends @ {endp} (need decal area: pres @1057/1058, Num u8 @1059 = {readu(1059,8)}, el0 pres @1090={bit(1090)}, decal guid @1091={readu(1091,64):016X})")
print(f"gap [{endp}..1057) = {1057-endp} bits, ones: {[p for p in range(endp,1057) if bit(p)]}")
print(f"[1057]={bit(1057)} [1058]={bit(1058)}")
# decal element[0] fields: pres? then guid64 s32 su32 sv32 slot8 base64 ou32 ov32 an32 col64 disc32 = 393
# verify against known values
g0 = readu(1091, 64); s = readu(1155, 32); su = readu(1187, 32); sv = readu(1219, 32)
def f32(u): return struct.unpack("<f", struct.pack("<I", u))[0]
print(f"decal0: guid={g0:016X} strength={f32(s):.4f} scaleU={f32(su):.4f} scaleV={f32(sv):.4f}")
slot = readu(1251, 8); base = readu(1259, 64)
ou = readu(1323, 32); ov = readu(1355, 32); an = readu(1387, 32); col = readu(1419, 64); di = readu(1483, 32)
print(f"slot={slot} base={base:016X} offU={f32(ou):.4f} offV={f32(ov):.4f} angle={f32(an):.4f} color={col:016X} disc={f32(di):.4f}")
print(f"element ends @ {1483+32}")
