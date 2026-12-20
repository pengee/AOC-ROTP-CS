# r141 OFFLINE CENSUS (1/3): the ground-truth search for per-class gameplay surfaces -
# ACTION BAR layout, per-class STATS, GCD, PROGRESSION/XP. Pure read of CacheDB.dbc.
#
# It builds:
#  A) the HEADER section table  (law of dbc_export_abilities.py: u32@20=369, stride 32
#     at +56 = [16B table FGuid][u32 0][u32 size][u32 0][u32 count], bodies concatenated
#     from 11864; mid-8 of the FGuid = the typeId used in $#typeId:objectId$ refs)
#  B) the ANCHOR typeHash section table (law of dbc_prescan_r130 / r139_class_sections:
#     stride-32 [u64 typeHash][u64 off][u64 size][u32 count][u32 crc] walked from the
#     UCharacterInfo typeHash anchor) and cross-checks A vs B by (off,size).
#  C) keyword census over EVERY section body's printable strings (bar/slot/preset/stat/
#     gcd/xp/level patterns) -> candidate tables.
#  D) keyword census over the record-store names (the r52/r53 chain walk, records.tsv).
#  E) typeId SEMANTIC join: every '$#<decTypeId>:<decObjectId>$' expression reference,
#     grouped by typeId, with the call-site context words (names tables like
#     GetSkillPurchased -> Skill; would similarly name GetStat/GetLevelReward/... sites).
# Artifacts -> Debugging/output/ (gitignored scratch). Zero-hit patterns are PRINTED so
# the negative is rerunnable.
# Usage: python -I -X utf8 Debugging\r141_census_sections.py [sections|names|typeids]
import struct, sys, os, re, json, bisect

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output'

# ---- the census patterns (surface -> label -> regex, case-insensitive, run on ASCII strings)
SURFACES = {
    'BAR': {
        'actionbar':  r'action\s*bar',
        'hotbar':     r'hot\s*bar',
        'quickbar':   r'quick\s*bar',
        'bar_word':   r'(?<![a-z])bar(?![a-z])',
        'loadout':    r'load\s*out',
        'preset':     r'pre\s*set',
        'slot':       r'slot',
        'keybind':    r'key\s*bind|keybind|shortcut',
    },
    'STATS': {
        'stat_word':  r'(?<![a-z])stats?(?![a-z])',
        'health':     r'health',
        'mana':       r'(?<![a-z])mana(?![a-z])',
        'endurance':  r'endurance',
        'attribute':  r'attribute',
        'sixstats':   r'strength|dexterity|constitution|intelligence|wisdom|mentality',
        'vigor':      r'vigor|vitality|stamina',
    },
    'GCD': {
        'gcd':        r'(?<![a-z])gcd(?![a-z])',
        'cooldown':   r'cool\s*down|cooldown',
        'globalcd':   r'global\s*cool',
        'recharge':   r'recharge',
    },
    'PROG': {
        'xp':         r'(?<![a-z])xp(?![a-z])',
        'experience': r'experience',
        'level':      r'(?<![a-z])levels?(?![a-z])|leveling',
        'curve':      r'curve',
        'progress':   r'progression',
        'unlock':     r'unlock',
        'reward':     r'reward',
        'skilltree':  r'skill\s*tree|skilltree',
        'starting':   r'start(er|ing)',
    },
}
COMPILED = {s: {k: re.compile(v) for k, v in d.items()} for s, d in SURFACES.items()}

data = open(P, 'rb').read()
print('dbc size: %d bytes' % len(data))

# ---------------- A) header section table ----------------
def header_table():
    n = struct.unpack_from('<I', data, 20)[0]
    assert n == 369, 'section count %d' % n
    secs, cum = [], 11864
    off = 56
    for k in range(n):
        fg = data[off:off + 16]
        _, size, _, count = struct.unpack_from('<IIII', data, off + 16)
        mid8 = struct.unpack_from('<Q', fg, 4)[0]
        secs.append({'hidx': k, 'typeId': mid8, 'off': cum, 'size': size, 'count': count})
        off += 32
        cum += size
    assert off == 11864
    return secs, cum

HSECS, STORE_START = header_table()
print('record store start: %d' % STORE_START)

# ---------------- B) anchor typeHash table ----------------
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
            ents.append({'aidx': len(ents), 'entry_off': i, 'typeHash': th,
                         'off': off, 'size': size, 'count': cnt})
            i += 32
        if len(ents) > 50:
            return ents
    return []

ASECS = anchor_table()
print('anchor typeHash table: %d sections' % len(ASECS))

# cross-check: map anchor idx -> header idx by (off,size)
by_off = {}
for s in HSECS:
    by_off.setdefault((s['off'], s['size']), []).append(s['hidx'])
xmap = {}
for a in ASECS:
    a['hidx'] = by_off.get((a['off'], a['size']), None)
    if a['hidx'] is not None:
        xmap[a['aidx']] = a['hidx']
print('anchor<->header matched by (off,size): %d/%d' % (len(xmap), len(ASECS)))

# check the KNOWN anchors of the class-table law (r139): typeHash 0x2B2122875FCEE9FA
# anchor idx 43 / 0x7B15E94E64DC37E7 idx 24
for th, want in [(0x2B2122875FCEE9FA, 43), (0x7B15E94E64DC37E7, 24),
                 (0x030FB117541C5ABD, 15), (0x198CB7F1DD552CB7, 0)]:
    got = [a['aidx'] for a in ASECS if a['typeHash'] == th]
    hs = [s['hidx'] for s in HSECS if s['typeId'] == th]
    print('  typeHash %016X: anchor idx %s (want %d) | header typeId idx %s' % (th, got, want, hs))

# do header typeIds equal the anchor typeHashes where matched?
agree = sum(1 for a in ASECS if a['hidx'] and HSECS[a['hidx'][0]]['typeId'] == a['typeHash'])
print('anchor typeHash == header mid8 typeId on matched sections: %d' % agree)

json.dump({'header': [{**s, 'typeId': '0x%016X' % s['typeId']} for s in HSECS],
           'anchor': [{**a, 'typeHash': '0x%016X' % a['typeHash'],
                       'hidx': a['hidx'][0] if a['hidx'] else None} for a in ASECS]},
          open(os.path.join(OUT, 'r141_sections.json'), 'w'))

# ---------------- C) section-body string keyword census ----------------
STR_RE = re.compile(rb'[\x20-\x7e]{4,200}')
def sec_str_hits(lo, hi, cap=400_000):
    blob = data[lo:lo + min(hi - lo, cap)]
    hits = {}
    for m in STR_RE.finditer(blob):
        s = m.group(0).decode('ascii')
        low = s.lower()
        for surf, pats in COMPILED.items():
            for lab, rx in pats.items():
                if rx.search(low):
                    e = hits.setdefault(surf, {}).setdefault(lab, {'n': 0, 'ex': []})
                    e['n'] += 1
                    if len(e['ex']) < 4:
                        e['ex'].append(s[:120])
    return hits

want = sys.argv[1] if len(sys.argv) > 1 else 'all'
if want in ('all', 'sections'):
    sec_report = []
    for a in ASECS:
        h = sec_str_hits(a['off'], a['off'] + a['size'])
        if h:
            sec_report.append({'aidx': a['aidx'], 'hidx': a['hidx'][0] if a['hidx'] else None,
                               'typeHash': '0x%016X' % a['typeHash'],
                               'off': a['off'], 'size': a['size'], 'count': a['count'],
                               'hits': h})
    json.dump(sec_report, open(os.path.join(OUT, 'r141_sec_strhits.json'), 'w'), indent=1)
    print('\n=== C) SECTION STRING HITS: %d sections matched (details r141_sec_strhits.json)' % len(sec_report))
    for r in sec_report:
        n_by_surf = {s: sum(v['n'] for v in r['hits'][s].values()) for s in r['hits']}
        # keep the printout tight: sections with >=3 total hits
        if sum(n_by_surf.values()) >= 3:
            print('sec[%3d|h %s] th=%s off=%d size=%d cnt=%d %s' %
                  (r['aidx'], r['hidx'], r['typeHash'], r['off'], r['size'], r['count'], n_by_surf))
            for s in r['hits']:
                for lab, e in sorted(r['hits'][s].items(), key=lambda kv: -kv[1]['n'])[:3]:
                    for ex in e['ex'][:2]:
                        print('      %-9s %-10s x%-6d %r' % (s, lab, e['n'], ex))

# ---------------- D) record-store NAME keyword census ----------------
if want in ('all', 'names'):
    counts = {}
    samples = {}
    with open(os.path.join(OUT, 'dbc', 'records.tsv'), encoding='utf-8') as f:
        for line in f:
            parts = line.rstrip('\n').split('\t')
            if len(parts) < 2:
                continue
            name = parts[1]
            low = name.lower()
            if low.startswith('/game/') or low.startswith('/engine/') or low.startswith('/plugin'):
                cat = 'PATH'
            elif re.match(r'^\[[0-9A-F]{32}\]$', name):
                continue   # FText key entries
            else:
                cat = 'NAME'
            for surf, pats in COMPILED.items():
                for lab, rx in pats.items():
                    if rx.search(low):
                        key = (cat, surf, lab)
                        counts[key] = counts.get(key, 0) + 1
                        s = samples.setdefault(key, [])
                        if len(s) < 14 and cat == 'NAME':
                            s.append(name)
                        elif len(s) < 4 and cat == 'PATH':
                            s.append(name)
    print('\n=== D) RECORD-STORE NAME/PATH KEYWORD HITS (294,627 records scanned)')
    for key in sorted(counts):
        cat, surf, lab = key
        print('%-5s %-7s %-10s x%-7d' % (cat, surf, lab, counts[key]))
        for s in samples[key][:14]:
            print('        %r' % s)
    json.dump({'%s|%s|%s' % k: {'n': v, 'ex': samples[k]} for k, v in counts.items()},
              open(os.path.join(OUT, 'r141_namehits.json'), 'w'), indent=1)

# ---------------- E) typeId semantic join ($#typeId:objectId$ refs) ----------------
if want in ('all', 'typeids'):
    REF = re.compile(rb'\$\#(\d{6,20}):(-?\d{1,20})\$')
    # context = the 60 printable bytes BEFORE each ref (function calls name the table)
    ctx = {}
    for m in REF.finditer(data):
        tpe = int(m.group(1)) & 0xFFFFFFFFFFFFFFFF
        lo = max(0, m.start() - 60)
        before = data[lo:m.start()]
        keep = re.sub(rb'[^\x20-\x7e]', b' ', before).decode('ascii', 'replace')
        e = ctx.setdefault(tpe, {'n': 0, 'left': {}, 'objs': set()})
        e['n'] += 1
        # the nearest call token ending right before the ref, e.g. 'GetStat(' / 'HasLevel(' 
        tok = re.findall(r'([A-Za-z_][A-Za-z0-9_.]{2,40})\s*\(?\s*$', keep)
        if tok:
            t = tok[-1]
            e['left'][t] = e['left'].get(t, 0) + 1
        if len(e['objs']) < 8:
            e['objs'].add(int(m.group(2)) & 0xFFFFFFFFFFFFFFFF)
    h_by_tid = {}
    for s in HSECS:
        h_by_tid.setdefault(s['typeId'], []).append(s['hidx'])
    print('\n=== E) $#typeId refs grouped (%d distinct typeIds)' % len(ctx))
    out = []
    for tpe, e in sorted(ctx.items(), key=lambda kv: -kv[1]['n']):
        tops = sorted(e['left'].items(), key=lambda kv: -kv[1])[:6]
        out.append({'typeId': '0x%016X' % tpe, 'n': e['n'], 'sections': h_by_tid.get(tpe, []),
                    'leftTokens': tops, 'sampleObjs': ['0x%016X' % o for o in sorted(e['objs'])]})
    json.dump(out, open(os.path.join(OUT, 'r141_typeid_semantics.json'), 'w'), indent=1)
    # print the ones whose tokens or hex pattern smell of the four surfaces
    SMELL = re.compile(r'stat|health|mana|endur|attr|cool|gcd|xp|exp|level|progress|reward|'
                       r'curve|bar|slot|preset|loadout|skill|class|unlock', re.I)
    for o in out:
        if o['n'] >= 3 or any(SMELL.search(t[0]) for t in o['leftTokens']):
            print('tid %s n=%-6d sections=%s  %s' % (o['typeId'], o['n'], o['sections'], o['leftTokens']))
