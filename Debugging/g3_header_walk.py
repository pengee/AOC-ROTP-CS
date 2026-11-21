# G3 header walk solver (2026-11-19). Real member order + fixture values from the v31
# in-memory dump (Appearance/Generated/Character Customization.txt) — the actual wire
# struct differs from the stale Dumper-7 list (has RacialHorns, two vis bools).
# Model M1: per member [1b pres: 1 = non-default -> raw value follows].
# Try every struct start s in a range and both flag orders; report best score + walk.
import struct, sys

data = open(sys.argv[1], "rb").read()
nbits = len(data) * 8

def bit(p): return (data[p >> 3] >> (p & 7)) & 1
def readu(p, n):
    v = 0
    for i in range(n): v |= bit(p + i) << i
    return v
def fbits(f): return struct.unpack("<I", struct.pack("<f", f))[0]

I64, F32, I32, U8 = 64, 32, 32, 8
# (name, width_model, expected_value)  — value None = zero/unknown default
# width_model: "i64","f32","i32","u8","arr_decal","arr_blend","maps","sections"
MEMBERS = [
    ("PresetGuid", "i64", 0),
    ("RandomSeed", "i32", 1454),
    ("SkinColorHue", "f32", fbits(0.9068386555)),
    ("SkinColorPigmentation", "f32", fbits(0.7126605511)),
    ("NormalDetailStrength01", "f32", 0),
    ("NormalDetailStrength02", "f32", 0),
    ("SkinSet", "i32", 2),
    ("EyeColor", "i64", 108238840485496),
    ("EyeShape", "i64", 108136968836729),
    ("ScleraShape", "i64", 6064630690389884928),
    ("Eyebrows", "i64", 6064630961557340187),
    ("HeadHair", "i64", 6064630961557471281),
    ("HeadHairRootColor", "i64", 6064630707203407875),
    ("HeadHairTipColor", "i64", 6064630707191808000),
    ("HeadHairLength", "f32", fbits(0.4242168665)),
    ("HeadHairContrast", "f32", 0),
    ("HeadHairGradient", "f32", fbits(0.6938892603)),
    ("FacialHairLip", "i64", 6064630961557209093),
    ("FacialHairChin", "i64", 6064630961557340189),
    ("FacialHairCheek", "i64", 6064630961557340186),
    ("FacialHairLipLength", "f32", fbits(0.6637607813)),
    ("FacialHairChinLength", "f32", 0),
    ("FacialHairCheekLength", "f32", 0),
    ("EyelashLength", "f32", 0),
    ("FacialHairRootColor", "i64", 6064630707191808000),
    ("FacialHairTipColor", "i64", 6064630707203407875),
    ("FacialHairContrast", "f32", 0),
    ("FacialHairGradient", "f32", fbits(-0.3065648079)),
    ("RacialHorns", "i64", 0),
    ("RacialHornsLength", "f32", 0),
    ("NailColor", "i64", 0),
    ("NailOpacity", "f32", 0),
    # then DecalData[] ...
]
W = {"i64": 64, "f32": 32, "i32": 32}

def walk(s, flag_after=False, pres_one_means_present=True):
    """Pres bit + raw value (pres=1 -> value present). flag_after: bit AFTER value."""
    p = s
    trace = []
    ok = fail = 0
    for name, w, val in MEMBERS:
        width = W[w]
        pres_pos = p
        pres = bit(p)
        present = (pres == 1) == pres_one_means_present
        p += 1
        vpos = None
        if present:
            got = readu(p, width)
            vpos = p
            if got == val:
                ok += 1
                trace.append((name, pres_pos, p, got, "OK"))
            else:
                fail += 1
                trace.append((name, pres_pos, p, got, f"BAD got={got:016x} want={val if isinstance(val,int) else '?':016x}"))
            p += width
        else:
            trace.append((name, pres_pos, None, 0, "skip(default)" if val == 0 else f"skip? WANT {val}"))
            if val != 0: fail += 1
            else: ok += 1
    return ok, fail, p, trace

print("=== raw bits [73..135):")
print("  " + "".join(str(bit(p)) for p in range(73, 135)))

best = None
for s in range(73, 100):
    ok, fail, endp, tr = walk(s)
    if best is None or ok > best[0]:
        best = (ok, fail, s, endp, tr)
print(f"\nbest M1 start = {best[2]}  ok={best[0]} fail={best[1]} end@{best[3]}")
for name, pp, vp, got, st in best[4]:
    print(f"  {name:24} pres@{pp}" + (f" val@{vp} {st}" if vp is not None else f" {st}"))
