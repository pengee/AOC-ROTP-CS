# r145 PROGRESSION-SEED generator: regenerate src/Aoc.GameServer/World/LevelingCurves.cs
# from CacheDB.dbc anchor[295] (READ-ONLY on the dbc; writes ONLY inside this repo tree).
#
# Self-contained re-derivation of the row census (same laws proven in
# r145_prog_frames.py / r145_prog_shapes.py, re-asserted here) + the XP-family selection:
#   shape F  marker u16 0x0043 within +0x14..+0x2A, count u16 @marker+4 (1..128),
#            f32 1.0 @marker+0x0B, keyframes f32 @marker+0x0F stride 27  -> inline values
#   shape B  stub: FLT_MAX (0x7f7fffff) u32 + duplicated 0x000E4132 pointer pair,
#            no inline keyframes (externalized DesignAsset per the r141 census)
#   shape G  [pool u32][u16 0][pool2 u32][u32 count (1..64)][pre 1.0][keyframes @+0x26 stride 27]
#   tail     one row truncated at the section end (XpPerQuest - header only)
# Pins (off-by-one law): anchor[295] th 0x61A95485CA13E0CE, off 101,683,428, count 122;
# 122 distinct ids = F+B+G+truncated. Usage evidence = the $#7037248826340794574:<dec>$
# EvalCurve call sites (typeHash 0x61A95485CA13E0CE - 447 sites, 99 distinct objects).
import struct, os, re, json

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..'))
OUT = os.path.join(HERE, 'output')
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
CURVE_TH = 0x61A95485CA13E0CE
CURVE_DEC = str(CURVE_TH)
data = open(P, 'rb').read()

# ---- anchor law (r141_census_sections.py) + pins ----
def anchor_table():
    pat = struct.pack('<Q', 0xB93D5E4BADCBD1A)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    n = len(data)
    def ok(ent):
        if ent + 32 > n:
            return False
        th, off, size, cnt = struct.unpack_from('<QQQI', data, ent)
        return th != 0 and 0 < off < n and 0 < size <= n and off + size <= n and 0 < cnt < 10_000_000
    for h in hits:
        start = h
        while start - 32 >= 64 and ok(start - 32):
            start -= 32
        ents, i = [], start
        while ok(i):
            th, off, size, cnt = struct.unpack_from('<QQQI', data, i)
            ents.append({'aidx': len(ents), 'typeHash': th, 'off': off, 'size': size, 'count': cnt})
            i += 32
        if len(ents) > 50:
            return ents
    return []

a295 = anchor_table()[295]
assert a295['typeHash'] == CURVE_TH and a295['off'] == 101_683_428 and a295['count'] == 122, \
    'anchor[295] moved - STOP, the census pins changed'
b5 = data[a295['off']:a295['off'] + a295['size']]

# ---- usage counts (EvalCurve $#th:obj$) ----
ref = re.compile(('%s:(\\d{1,20})\\$' % CURVE_DEC).encode())
sites = {}
for m in ref.finditer(data):
    sites[int(m.group(1))] = sites.get(int(m.group(1)), 0) + 1

# ---- row census ----
FLT_MAX_BITS = 0x7F7FFFFF
EXT_PTR = 0x000E4132
cands = []
pos = 0
while pos + 8 <= len(b5):
    q = struct.unpack_from('<Q', b5, pos)[0]
    if (q >> 48) in (0x5429, 0x542A) and b5[pos + 8:pos + 16] == b'\x00' * 8:
        cands.append(pos)
        pos += 16
        continue
    pos += 1
assert len(cands) == 122 and len(set(cands)) == 122, 'id census != 122 (got %d)' % len(cands)

def decode(pos):
    win = b5[pos:pos + 4200]
    def grid(koff, cnt, upto):
        vals = []
        for i in range(cnt):
            o = koff + 27 * i
            if o + 4 > upto:
                return None
            v = struct.unpack_from('<f', win, o)[0]
            if not (abs(v) < 1e10):
                return None
            vals.append(v)
        return vals
    # G (pool2 frame): only when NO 0x43 marker exists anywhere in the F window;
    # variable pad: pool2 u32 (0x00C4-0x00C6 range) at +0x14..+0x1F, count u32 right after,
    # keyframe grid at +8..+0x17 past the count with struct stride 20/24/27
    if not any(struct.unpack_from('<H', win, mm)[0] == 0x43 for mm in range(0x14, min(0x2B, len(win) - 2))) and \
            len(win) > 0x30:
        for o in range(0x14, 0x20):
            if o + 8 > len(win):
                break
            p2 = struct.unpack_from('<I', win, o)[0]
            cnt = struct.unpack_from('<I', win, o + 4)[0]
            if not (0x00C40000 <= p2 <= 0x00C6FFFF and 1 <= cnt <= 64):
                continue
            for koff in range(o + 8, min(o + 0x18, len(win) - 4)):
                for step in (20, 24, 27):
                    vals = grid(koff, cnt, len(win))
                    if vals is not None and any(abs(v) > 0 for v in vals):
                        return {'shape': 'G', 'count': cnt, 'keyframes': vals,
                                'gkoff': koff, 'gstep': step}
    for m in range(0x14, 0x2B):
        if m + 6 > len(win):
            break
        if struct.unpack_from('<H', win, m)[0] == 0x43:
            cnt = struct.unpack_from('<H', win, m + 4)[0]
            if 1 <= cnt <= 128:
                for koff in (m + 0x0F, m + 0x13, m + 0x0B):
                    vals = grid(koff, cnt, len(win))
                    if vals is not None:
                        return {'shape': 'F', 'marker': m, 'count': cnt, 'keyframes': vals}
    for o in range(0x18, 0x2C):
        if o + 12 <= len(win):
            f = struct.unpack_from('<I', win, o)[0]
            p1, p2 = struct.unpack_from('<II', win, o + 4) if o + 12 <= len(win) else (0, 0)
            if f == FLT_MAX_BITS and p1 == EXT_PTR and p2 == EXT_PTR:
                return {'shape': 'B', 'count': 0, 'keyframes': []}
    if pos + 21 == len(b5):
        return {'shape': 'TAIL', 'count': None, 'keyframes': []}
    return {'shape': 'U', 'count': None, 'keyframes': []}

rows = {}
for pos in cands:
    q = struct.unpack_from('<Q', b5, pos)[0]
    pool = struct.unpack_from('<I', b5, pos + 16)[0]
    d = decode(pos)
    d.update({'secrel': pos, 'id': q, 'pool': pool, 'sites': sites.get(q, 0)})
    assert q not in rows, 'duplicate id %016X at %#x' % (q, pos)
    rows[q] = d
from collections import Counter
shapes = Counter(d['shape'] for d in rows.values())
print('census: 122 ids ->', dict(shapes))
U = [d for d in rows.values() if d['shape'] == 'U']
for d in rows.values():
    if d['shape'] == 'G':
        print('G row %016X secrel %#x count=%d k@%#x step=%d: %s' % (
            d['id'], d['secrel'], d['count'], d['gkoff'], d['gstep'],
            ['%g' % v for v in d['keyframes'][:12]]))
assert not U, 'undecoded rows: %s' % [hex(d['secrel']) for d in U]

# ---- XP-family selection (ids + usage evidence) ----
XP_SET = [
    # id, constant name, usage evidence (call-site text, first site), note
    (0x5429E56F4B0E001B, 'XpBaseByTargetLevel',
     "EvalCurve(id, TargetLevel) as 'const baseXpMult' (kill-XP base by target level)", 21),
    (0x5429E792514D000B, 'XpPerLevel',
     "EvalCurve(id, 25.0/15.0/9.0) as 'const xp'/'const cur' (level-threshold ladder)", 16),
    (0x5429E7F54E460B11, 'XpLevelDecay',
     "EvalCurve(id, 15.0) as 'const xp' (decays from 1.0 after the tier boundary)", 10),
    (0x5429E570535D020B, 'XpDebtFraction',
     "EvalCurve(id, 15.0) riding '* curLevelXP' and '+ xpDebt' (fractional modifier)", 13),
    (0x5429E72ABD350034, 'LevelDecayByDiff',
     "EvalCurve(id, TargetLevel-PlayerLevel) as 'const levelDeltaMult' (Experience_LevelDiff "
     "family; 1.0 flat then linear decay to 0.0 across the 11 keys)", 2),
    (0x5429E72CC7B20000, 'XpPerLevelDiff',
     "EvalCurve(id, Delta) * (grantXP / 5) (XP granted per level difference)", 1),
    (0x5429E92578DF0001, 'XpPerQuest',
     "EvalCurve(id, eventLevel) as 'const XpPerQuest' (Round(XpPerQuest / 2), FTUE_XP_Easy)", 4),
    (0x5429E679A4650000, 'TotalStatsByLevel',
     "EvalCurve(id, GetTerm(...)) as 'const totalStats' (level-scaled totals - CONTEXT row, NOT a seed)", 17),
    (0x5429E526CDC40000, 'StatScaleByLevelTrap',
     "EvalCurve(id, Float(GetCharacterLevel(GetOwner()))) as 'const v' (STAT SCALING - the census "
     "anchor-trap family: level-scaled stats, never starting values)", 6),
]
STUB_SET = [
    (0x5429E792513A000A, 'XpCurveExternal132', 'the most-referenced leveling curve (x132) - NO inline keyframes in the cache', 132),
    (0x5429E79251140009, 'XpCurveExternal10', 'same XP formula family - NO inline keyframes', 10),
    (0x5429E75B07350153, 'CurveExternalStub3', 'third stub row (same sentinel + shared external ptr 0x000E4132)', 0),
]
G_SET = [
    (0x5429E5CA7F940002, 'LevelUpCurveSeriesA',
     'shape-G row (no EvalCurve call site - consumed via design-map references, not expressions); '
     'identical 12-key series to B/C; candidate row for the externalized '
     '/Game/DesignAssets/Artisanship/*LevelUpCurve trio - PLAUSIBLE, NOT proven (name join negative)'),
    (0x5429E65EFCA30005, 'LevelUpCurveSeriesB',
     'shape-G row, identical 12-key series to A/C; same LevelUpCurve-trio candidacy (unproven)'),
    (0x5429E66C36B40001, 'LevelUpCurveSeriesC',
     'shape-G row, identical 12-key series to A/B; same LevelUpCurve-trio candidacy (unproven)'),
]

def fmt(v):
    s = '%.9g' % v
    if '.' not in s and 'e' not in s:
        s += '.0'
    return s + 'f'

def emit_curve(id, name, ev, expect_sites, d):
    lines = []
    lines.append('    /// <summary>%s</summary>' % ev)
    lines.append('    /// <remarks>anchor[295] secrel 0x%05X (abs %d); EvalCurve call sites: %d; '
                 'shape %s; row text-pool ptr 0x%06X (anchor[59] GUID-fragment pool - name join '
                 'proven negative).</remarks>' %
                 (d['secrel'], a295['off'] + d['secrel'], d['sites'], d['shape'], d['pool']))
    kf = d['keyframes']
    if kf:
        items = [fmt(v) for v in kf]
        body_lines = []
        for i in range(0, len(items), 5):
            chunk = ', '.join(items[i:i + 5])
            if i + 5 < len(items):
                chunk += ','
            body_lines.append(chunk)
        lines.append('    public static CurveRow %s { get; } = new(0x%016XUL, %d,' % (name, id, d['count']))
        lines.append('        [' + '\n         '.join(body_lines))
        lines.append('        ]);')
    else:
        lines.append('    public static CurveRow %s { get; } = new(0x%016XUL, 0, '
                     'Array.Empty<float>());   // %s' % (name, id, 'keyframes externalized (stub sentinel)'
                     if d['shape'] == 'B' else 'row truncated at the section end (header-only)'))
    return '\n'.join(lines)

cs = []
cs.append('''// GENERATED by Debugging/r145_prog_gen.py - DO NOT HAND-EDIT (rerun the script).
// Source: CacheDB.dbc (the client design-data cache, 144,085,052 B,
//   D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc),
//   CURVE table anchor[295]: typeHash 0x61A95485CA13E0CE, section @101,683,428 (84,155 B),
//   122 rows (anchor law: anchor idx = header idx - 1; every geometry pin asserts in the script).
//
// ROW FRAME LAW (r145 dig, scripts r145_prog_frames/_join/_namejoin/_shapes/_gcheck2/_namejoin2):
//   [u64 id][u64 0][u32 text-pool ptr][variable pad]  - the pool ptr lands INSIDE bracketed-
//     GUID/localization strings in anchor[59] (probe r145_prog_namejoin2.py), NOT display names
//   shape F (inline): u16 0x0043 marker @+0x14..+0x2A, u16 0, u16 count (+4),
//                     f32 1.0 @marker+0x0B, keyframes f32 @marker+0x0F stride 27
//   shape G (inline variant, the 3 artisan-track candidates): no 0x0043 marker; a
//            [pool2 u32][u32 count] frame at +0x14..+0x20, keyframes SAME stride-27 key
//            layout as F (byte-verified r145_prog_gcheck2.py) - all three decode to the
//            IDENTICAL 12-key series 0,10,316,700,1264,1984,2880,3712,4448,5840,7008,8409
//   shape B (stub): FLT_MAX (0x7F7FFFFF) + duplicated external ptr 0x000E4132, NO keyframes
//                   (matches the AssetRegistry's /Game/DesignAssets/Artisanship/*LevelUpCurve
//                   DesignAssets - the r141 census: 3 curve assets exist outside the dbc)
//   tail: the 122nd row is TRUNCATED at the section end (header-only - XpPerQuest)
//   Census: F + G + B + 1 truncated = 122 distinct ids (asserted).
//
// NAME->ID JOIN - PROVEN NEGATIVE: the design NAMES (Adventuring_LevelUpCurve,
//   Adventuring_BaseXP_T1/T2/T3(_Novice), Base_Kill_XP, Base_Quest_XP, Experience_LevelDiff_*)
//   occur EXACTLY ONCE file-wide, in the [u32 len][name+NUL] name-chain runs at
//   141,890,129..141,892,500 - they are chain CONTEXT keys, never joined to row ids in the
//   dbc. Ids join to MEANING through the EvalCurve expression references $#7037248826340794574:
//   <decId>$ (0x61A95485CA13E0CE - 447 sites, 99 distinct objects, all 99 land on this table):
//   the usage evidence quoted per row below is THAT join (use-derived labels, not name claims).
//   Do NOT rename these to the census track names as fact - the labels state the formula use.
//
// WIRE RELATIONSHIP: NONE shipped. The ch3 window-B ULevelingComponent FFMap chain carries
//   Skill/SkillRank design-map entries (MapEntryWriter prefix constants 0x04224F3ACCDD26A6 /
//   0x434767EE0D8559EC - the only two table ids ever observed on the wire); curve ids from
//   THIS table (0x61A95485CA13E0CE) have never ridden the wire. Shipping analysis + the
//   CLOSED-BY-ANALYSIS verdict + run card: Debugging/progression_seed_r145.md.

namespace Aoc.GameServer.World;

/// <summary>One extracted curve row from anchor[295]: the design id (the same 64-bit value the
/// client\'s EvalCurve $#...:dec$ references address), the keyframe count, and the f32 keyframes
/// (index 0 = first keyframe; the engine curve x-axis per the call sites is the value passed to
/// EvalCurve - level/TargetLevel/levelDiff depending on the row; the x-axis LAW is documented
/// per row in the usage remark, NOT assumed uniform).</summary>
/// <param name="Id">The curve design id (row id in anchor[295]; decimal form rides expressions).</param>
/// <param name="KeyframeCount">The framed keyframe count (0 for stub/truncated rows).</param>
/// <param name="Keyframes">The extracted f32 keyframes (empty for stub/truncated rows).</param>
public sealed record CurveRow(ulong Id, int KeyframeCount, IReadOnlyList<float> Keyframes);

/// <summary>The extracted authentic GLOBAL leveling curves (offline design-state data - NOT
/// emission input: nothing on this surface is wire-eligible today, see the header + the r145
/// doc). Bard/gate-off emission stays the byte-identical window-B placeholder (assumption 4).</summary>
public static class LevelingCurves
{
    /// <summary>anchor[295] typeHash - the same 64 bits the EvalCurve $#th:obj$ references carry.</summary>
    public const ulong CurveTableTypeHash = 0x61A95485CA13E0CEUL;

    /// <summary>The pinned row count of the curve table (anchor[295] count field == physical ids).</summary>
    public const int CurveTableRowCount = 122;

    /// <summary>Shape census from the extraction (F inline, G inline-variant, B stub, 1 truncated).</summary>
    public const int CensusF = %d;
    public const int CensusG = %d;
    public const int CensusB = %d;
    public const int CensusTruncatedTail = %d;

''')
shape_n = Counter(d['shape'] for d in rows.values())
cs[0] = cs[0] % (shape_n['F'], shape_n['G'], shape_n['B'], shape_n['TAIL'])

cs.append('    // ---- XP-family rows (usage-evidence labels; keyframes verbatim from the dbc) ----\n')
for q, name, ev, expect in XP_SET:
    d = rows[q]
    assert d['sites'] == expect, 'site count moved for %016X (%d vs %d)' % (q, d['sites'], expect)
    cs.append(emit_curve(q, name, ev, expect, d))
    cs.append('')
cs.append('    // ---- the three STUB rows (keyframes externalized - no inline data to extract) ----\n')
for q, name, ev, _ in STUB_SET:
    d = rows[q]
    assert d['shape'] == 'B', '%016X is not a stub (%s)' % (q, d['shape'])
    cs.append(emit_curve(q, name, ev, 0, d))
    cs.append('')

cs.append('    // ---- the three shape-G rows (identical 12-key series; LevelUpCurve candidates) ----\n')
for q, name, ev in G_SET:
    d = rows[q]
    assert d['shape'] == 'G', '%016X is not shape G (%s)' % (q, d['shape'])
    assert d['keyframes'] == rows[G_SET[0][0]]['keyframes'], 'G series diverged'
    cs.append(emit_curve(q, name, ev, 0, d))
    cs.append('')

allrows = [n for _, n, _, _ in XP_SET] + [n for _, n, _, _ in STUB_SET] + [n for _, n, _ in G_SET]
cs.append('    /// <summary>Every extracted row (XP family + stubs + shape-G series).</summary>')
cs.append('    public static IReadOnlyList<CurveRow> All { get; } =')
cs.append('        [' + ', '.join(allrows) + '];')
cs.append('}')

dst = os.path.join(ROOT, 'src', 'Aoc.GameServer', 'World', 'LevelingCurves.cs')
open(dst, 'w', encoding='utf-8').write('\n'.join(cs) + '\n')
print('wrote', dst)
