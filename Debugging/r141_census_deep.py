# r141 OFFLINE CENSUS (2/3): per-surface DEEP DIVES keyed off pass-1 hits.
#  S1 BAR : locate 'ActionbarSlotIndex' + every actionbar/hotbar/preset NAME context;
#           join the captured bar-row ids (bard bar e1-e4) to sec161 names; whole-file
#           string search for starter/default bar table names.
#  S2 STATS: enumerate ALL 732 stat-table (anchor sec2, th 0x4A74AE5ED850DC97) row keys +
#           names; test whether the wire BaseCharacterStatOps Record ids ARE row keys;
#           dump the 16 SEC43 class rows + 25 sec24 pair rows fully (hex tails + names);
#           class-id x stat-id co-occurrence scan (per-class stat refs).
#  S3 GCD : dump 'GCD_Prototype' + every 'GlobalCool' string hit; list the
#           Get(Initial|Remaining)AbilityCooldown call-site ability ids + names.
#  S4 PROG: decode every EvalCurve($#0x61A95485CA13E0CE:obj$) objectId to a sec161 NAME
#           (xp/level curve hunt); 'XpToLevel|LevelReward|LevelTable' name sweep; class-id
#           co-occurrence in the Skill/SkillRank sections (per-class unlock hunt).
# Output: stdout + Debugging/output/r141_deep_*.json
import struct, sys, os, re, json, bisect

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output'
data = open(P, 'rb').read()

SECS = json.load(open(os.path.join(OUT, 'r141_sections.json')))
ANCH = SECS['anchor']
def anchor(idx):
    a = ANCH[idx]
    return int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])

named = {int(k): v for k, v in json.load(open(os.path.join(OUT, 'dbc', 'sec161_named.json'))).items()}
def nm(v):
    return named.get(v) or named.get(v >> 16) or named.get(v << 16) or '?'

STAT_TH = 0x4A74AE5ED850DC97      # anchor 2 - stat definitions (GetConsumedItemStat)
CURVE_TH = 0x61A95485CA13E0CE     # header 296 - EvalCurve table
CLASS_TH = 0x2B2122875FCEE9FA     # anchor 43
PAIR_TH = 0x7B15E94E64DC37E7      # anchor 24
ABILITY_TH = 0x198CB7F1DD552CB7

CLASS_ROWS = {'Ranger': 0x62CEC1ED5678, 'Bard': 0x62CEC20F5679, 'Cleric': 0x62CEC23A567A,
              'Fighter': 0x62CEC256567B, 'Rogue': 0x62CEC312567C, 'Summoner': 0x62CEC3A3567D,
              'Tank': 0x62CEC4A1567E, 'Mage': 0x62CEC52C567F}

# ---------------- S1: BAR ----------------
print('=' * 72); print('S1) ACTION BAR SURFACE')
bar_names = ['ActionbarSlotIndex', 'GCD_Prototype']
recs = open(os.path.join(OUT, 'dbc', 'records.tsv'), encoding='utf-8').read().splitlines()
recs_map = {}
for l in recs:
    parts = l.split('\t')
    if len(parts) >= 4:
        try:
            recs_map[parts[1]] = (int(parts[0]), int(parts[2]), int(parts[3]))
        except ValueError:
            pass
for n in bar_names:
    if n in recs_map:
        off, poff, size = recs_map[n]
        print(f'  record {n!r} off={off} poff={poff} size={size}')
        print('   payload hex:', data[poff:poff+min(size, 64)].hex(' '))
        txt = data[poff:poff+min(size, 400)]
        pr = re.sub(rb'[^\x20-\x7e]', b'.', txt).decode()
        print('   payload txt:', pr[:200])
    else:
        print(f'  record {n!r}: NOT in record-store names')

# whole-file ASCII sweep for starter/default bar table-name candidates
PATS = [r'StarterAbilit', r'StartingAbilit', r'DefaultAbilit', r'DefaultBar', r'DefaultActionBar',
        r'StarterBar', r'InitialBar', r'BarPreset', r'ActionBarPreset', r'ActionbarPreset',
        r'QuickbarPreset', r'DefaultHotbar', r'DefaultSlots', r'SlotPreset', r'DefaultKeybind',
        r'ClassBar', r'ArchetypeBar', r'StarterKit', r'StarterGear']
print('  whole-file ASCII string sweep (case-insensitive):')
for pat in PATS:
    hits = [m.start() for m in re.finditer(pat.encode(), data, re.I)]
    print(f'    {pat:<20} {len(hits)} hits' + (f'  first@{hits[0]} ctx={data[max(0,hits[0]-20):hits[0]+50]!r}' if hits else ''))

# captured bard-bar quickslot ids -> sec161 names
print('  captured bar-row ids -> sec161 names:')
for i in (0x5429E58601CD0000, 0x0000621F69885678, 0x5429E658A60B0054, 0x0000618D1B8C5678):
    print(f'    {i:016X} -> {nm(i)!r}')

# 'ActionbarSlotIndex' context: which section / neighbours
if 'ActionbarSlotIndex' in recs_map:
    off, poff, size = recs_map['ActionbarSlotIndex']
    # neighbours in the chain = the record list around off
    seq = []
    for l in recs:
        pr = l.split('\t')
        if len(pr) >= 4 and abs(int(pr[0]) - off) < 4000:
            seq.append((int(pr[0]), pr[1]))
    seq.sort()
    print('  chain neighbourhood of ActionbarSlotIndex:')
    for o, n in seq:
        print(f'    {o:9d}  {n[:90]!r}')

# ---------------- S2: STATS ----------------
print('=' * 72); print('S2) PER-CLASS STATS SURFACE')
th, off2, size2, cnt2 = anchor(2)
print(f'  stat table anchor[2] th={th:016X} off={off2} size={size2} cnt={cnt2}')

# row keys: the section body is keyed rows; the 6-byte LE tail design-id law (r139) says
# keys ride the row tails. Instead of full row-framing, take the KNOWN wire stat Record
# ids and find where they sit in this section.
WIRE_STATS = {  # (Id, Record) heads from BaseCharacterStatOps.H3/H6 (value != 0 rows only)
    'STR30  h3 op0': 0x0000634D499C567C, 'DEX30 h3 op1': 0x0000634D499C567A,
    'CON30 h3 op2': 0x0000634D499C567B, 'INT30 h3 op3': 0x0000634D499C567F,
    'WIS30 h3 op4': 0x0000634D499C567D, 'MEN30 h3 op5': 0x0000634D499C567E,
    'h3 op6 1.6': 0x000063727E7756DE, 'h3 op7 30': 0x0000636BE8915678,
    'h3 440(430)': 0x0000634D4A1D5689, 'h6 0x631F5CD6': 0x0000631F5CD65678,
    'h6 0x634D4845': 0x0000634D48455678, 'h6 0x6357C09A': 0x00006357C09A5679,
}
blob2 = data[off2:off2+size2]
print('  wire stat Record ids inside stat-table section body (6-byte tail form):')
s2map = {}
for lab, v in WIRE_STATS.items():
    v6 = struct.pack('<Q', v)[:6]
    hits = [m.start() for m in re.finditer(re.escape(v6), blob2)]
    s2map[lab] = [hex(h) for h in hits[:5]]
    print(f'    {lab:<16} {v:016X} -> {len(hits)} hits @ {[hex(h) for h in hits[:4]]}')

# enumerate candidate row keys of the stat table: every 6-byte tail design id in the
# 0x63xx family that appears at a row-boundary-ish position. Cheap proxy: collect ALL
# qwords in the section that sec161 knows a name for.
found = {}
for o in range(0, size2 - 8):
    q = struct.unpack_from('<Q', blob2, o)[0]
    n = named.get(q) or named.get(q & 0xFFFFFFFFFFFF) or named.get(q << 16)
    if n:
        found.setdefault(q & 0xFFFFFFFFFFFF, (o, n))
print(f'  distinct qwords named via sec161 inside stat table: {len(found)}')
# sample the stat names: qwords in 0x634D499C family (known stat-key family)
fam = sorted((k, v) for k, v in found.items() if (k >> 24) in (0x634D49, 0x634D4A, 0x634D48, 0x631F5C, 0x63727E, 0x637271, 0x637260, 0x637261, 0x63725E))
print(f'  named rows in the stat-key families (first 60 of {len(fam)}):')
for k, (o, n) in fam[:60]:
    print(f'    {k:012X} @{o:#x} {n!r}')
json.dump({str(k): [v[0], v[1]] for k, v in found.items()},
          open(os.path.join(OUT, 'r141_stat_tbl_named.json'), 'w'))

# full SEC43 class rows + SEC24 pair rows (row tails + names)
for label, aidx in [('CLASS sec43', 43), ('PAIR sec24', 24)]:
    th, offx, sizex, cntx = anchor(aidx)
    blobx = data[offx:offx+sizex]
    print(f'--- {label}: th={th:016X} off={offx} size={sizex} cnt={cntx}')
    # 6-byte design ids with 0x62 prefix: row keys + inner refs
    ids = []
    for o in range(0, sizex - 6):
        q = int.from_bytes(blobx[o:o+6], 'little')
        if 0x620000000000 <= q <= 0x62FFFFFFFFFF:
            ids.append((o, q))
    # collapse: distinct ids with first offset
    seen = {}
    for o, q in ids:
        seen.setdefault(q, []).append(o)
    for q, os_ in sorted(seen.items(), key=lambda kv: kv[1][0]):
        print(f'    id {q:012X} x{len(os_)} @{os_[:4]}  name={nm(q)!r}')

# class-row-id x stat-family co-occurrence (per-class stat table hunt):
# for EVERY section, count rows containing BOTH a class row key and a 63xx stat key.
print('  per-section co-occurrence of CLASS row ids with 6-byte 0x63 design ids:')
co = []
for a in ANCH:
    th, offx, sizex, cntx = int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])
    bx = data[offx:offx+sizex]
    has_class = [nm_ for nm_, q in CLASS_ROWS.items() if struct.pack('<Q', q)[:6] in bx]
    if not has_class:
        continue
    n63 = sum(1 for o in range(0, sizex - 6)
              if bx[o + 5] == 0x63 and 0x630000000000 <= int.from_bytes(bx[o:o+6], 'little') <= 0x63FFFFFFFFFF)
    co.append((a['aidx'], hex(th), has_class, n63))
for aidx, th, hc, n63 in co:
    print(f'    anchor[{aidx}] th={th} class-ids={hc} stat-ish6={n63}')

# ---------------- S3: GCD ----------------
print('=' * 72); print('S3) GCD SURFACE')
for pat in [rb'[Gg]lobal[Cc]ool', rb'Global Cool', rb'GCD', rb'(?i)globalcooldown']:
    hits = [m.start() for m in re.finditer(pat, data)]
    ex = [re.sub(rb'[^\x20-\x7e]', b'.', data[max(0,h-24):h+48]).decode() for h in hits[:6]]
    print(f'  pattern {pat!r}: {len(hits)} hits')
    for e in ex:
        print('      ', repr(e))

# Get(Initial|Remaining)AbilityCooldown call-sites -> ability ids -> names
call_sites = []
for m in re.finditer(rb'Get(Initial|Remaining)Ability(?:Cooldown|Charges)\(\$#(\d+):(\d+)\$', data):
    call_sites.append((m.group(1).decode(), int(m.group(2)), int(m.group(3))))
print(f'  Get*AbilityCooldown/Charges call-sites: {len(call_sites)}')
for kind, tid, obj in call_sites[:20]:
    print(f'    Get{kind}Ability tid={tid:016X} obj={obj:016X} name={nm(obj & 0xFFFFFFFFFFFF)!r}')

# ---------------- S4: PROGRESSION ----------------
print('=' * 72); print('S4) PROGRESSION / XP SURFACE')
# EvalCurve objectIds -> names
curve_ids = set()
_cpre = re.escape(b'$#' + str(CURVE_TH).encode() + b':')
for m in re.finditer(_cpre, data):
    m2 = re.match(rb'(-?\d+)\$', data[m.end():m.end() + 30])
    if m2:
        curve_ids.add(int(m2.group(1)) & 0xFFFFFFFFFFFFFFFF)
print(f'  EvalCurve distinct objectIds: {len(curve_ids)}')
named_cv = []
for q in sorted(curve_ids):
    n48 = q & 0xFFFFFFFFFFFF
    n = named.get(n48) or named.get(q)
    named_cv.append((q, n))
    if n:
        print(f'    curve {q:016X} -> {n!r}')
print(f'  (named {sum(1 for _, n in named_cv if n)}/{len(named_cv)})')
json.dump([[q, n] for q, n in named_cv], open(os.path.join(OUT, 'r141_curve_names.json'), 'w'))

# name sweep for xp-to-level tables in the record store
XPAT = re.compile(r'(?i)(xpto|to_?level|level_?(up_?)?(table|reward|curve|data|xp)|xp_?(table|curve|to|data|reward)|levelling|leveling_(table|xp|curve)|initiallevel|startinglevel|levelcap|maxlevel)')
hits4 = []
for l in recs:
    parts = l.split('\t')
    if len(parts) >= 4 and XPAT.search(parts[1]):
        hits4.append(parts[1])
print(f'  record-name xp/level-table sweep: {len(set(hits4))} distinct')
for n in sorted(set(hits4))[:60]:
    print('    ', repr(n[:110]))

# class-id co-occurrence in Skill(272)/SkillRank(270)/other skill-ish sections (anchor numbering: 271/269)
for aidx in (271, 269, 267, 295):
    th, offx, sizex, cntx = anchor(aidx)
    bx = data[offx:offx+sizex]
    hc = [c for c, q in CLASS_ROWS.items() if struct.pack('<Q', q)[:6] in bx]
    print(f'  anchor[{aidx}] th={th:016X} cnt={cntx}: class row ids present: {hc}')

# 'destiny' + starting-area unlock hunt (the FFMap Destiny row suggests Destiny trees per class)
DEST = re.compile(rb'(?i)destiny')
dn = {}
for l in recs:
    parts = l.split('\t')
    if len(parts) >= 4 and b'estiny' in parts[1].encode():
        dn[parts[1]] = (int(parts[0]), int(parts[2]), int(parts[3]))
print(f'  record names containing Destiny: {len(dn)} (first 40)')
for n in sorted(dn)[:40]:
    print('    ', repr(n[:110]))
