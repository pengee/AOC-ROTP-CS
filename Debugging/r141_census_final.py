# r141 OFFLINE CENSUS (7/3): final probes.
#  H1: keyed-header bodies for the StartingStats tables (the r122 C1 law re-used with
#      each table's typeHash as TAG): locate [TAG][u64 99][0x43][guid @+26]; dump the
#      48B body BEFORE each header (the stat/value payload) and record guid->class map.
#  H2: name the two mystery typeIds referenced by the pool entries: 0x32F75D59D9DBA70D
#      (anchor1) and 0x63244C80FFFAF093 - section geometry + their expression context
#      tokens (what functions reference them).
#  H3: expression-store naming of the 8 per-class universal Skill ids + the 3 StartingStats
#      design ids: find '$#<dec>:' reference sites, print the record NAME enclosing them.
#  H4: stat-table (anchor2) FULL short-label dump already in r141_stat_shortnames.json;
#      here: confirm which stat ids the BOONTHUG wire ops ride (H3/H5/H6 record ids)
#      appear in StartingStats* pool windows (does the class body name them?).
#  H5: FTUE/tooltip text law for the action bar (client-side model proof): every string
#      matching 'Action Bar' / 'drag' in the section bodies (context quotes).
import struct, os, re, json, bisect

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output'
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
def anchor(idx):
    a = ANCH[idx]
    return int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])

TABLES = {'BASE': 0x135D2B042D06AC1F, 'CLASS': 0x7E8E3E7C3FF6A339, 'RACE': 0x479F50B7B04DE0D6}
CLASS_ORDER = ['Ranger', 'Bard', 'Cleric', 'Fighter', 'Rogue', 'Summoner', 'Tank', 'Mage']

print('=' * 72); print('H1) keyed-header bodies of the StartingStats tables')
for lab, th in TABLES.items():
    tag = struct.pack('<Q', th)
    hits = []
    i = data.find(tag)
    while i != -1:
        if (i + 34 <= len(data) and struct.unpack_from('<Q', data, i + 8)[0] == 99
                and data[i + 16] == 0x43):
            guid = struct.unpack_from('<Q', data, i + 26)[0]
            hits.append((i, guid))
        i = data.find(tag, i + 1)
    print(f'  {lab} th={th:016X}: keyed headers = {len(hits)}')
    for h, guid in hits[:12]:
        body = data[h - 64:h]
        sec = next((a['aidx'] for a in ANCH if a['off'] <= h < a['off'] + a['size']), None)
        print(f'    hdr@{h} (sec {sec}) guid={guid:016X}')
        print(f'      body[-64:]: {body.hex(" ")}')

print('=' * 72); print('H2) mystery tables')
for th in (0x32F75D59D9DBA70D, 0x63244C80FFFAF093):
    secs = [a for a in ANCH if int(a['typeHash'], 16) == th]
    print(f'  typeHash {th:016X}: anchors {[(a["aidx"], a["off"], a["size"], a["count"]) for a in secs]}')
    hs = [s for s in json.load(open(os.path.join(OUT, 'r141_sections.json')))['header']
          if int(s['typeId'], 16) == th]
    print(f'    header rows: {[(h["hidx"], h["off"], h["size"], h["count"]) for h in hs]}')
    # expression context: what function tokens precede $#<dec>: references of this type?
    dec = str(th).encode()
    ctx = {}
    for m in re.finditer(re.escape(b'$#' + dec + b':'), data):
        before = re.sub(rb'[^\x20-\x7e]', b' ', data[max(0, m.start()-60):m.start()]).decode()
        tok = re.findall(r'([A-Za-z_][A-Za-z0-9_.]{2,40})\s*\(?\s*$', before)
        if tok:
            ctx[tok[-1]] = ctx.get(tok[-1], 0) + 1
    print(f'    expr call tokens: {sorted(ctx.items(), key=lambda kv: -kv[1])[:8]}')
    # sample strings inside the section
    for a in secs:
        blob = data[a['off']:a['off'] + min(a['size'], 200000)]
        ss = re.findall(rb'[\x20-\x7e]{6,60}', blob)
        print(f'    anchor[{a["aidx"]}] sample strings: {[s.decode() for s in ss[:6]]}')

print('=' * 72); print('H3) expression enclosing-record names for the 8 universal skills')
uni = {'Bard': 0x5429E4BFDB512A84, 'Cleric': 0x0000619281D956AD, 'Fighter': 0x620E5A965678,
       'Rogue': 0x5429E53CDF930126, 'Summoner': 0x5429E526AF120B24, 'Tank': 0x00006192820256AE,
       'Mage': 0x00006192747B5679}
recs = open(os.path.join(OUT, 'dbc', 'records.tsv'), encoding='utf-8').read().splitlines()
recs_l = [l.split('\t') for l in recs]
offs = [int(p[0]) for p in recs_l if len(p) >= 4 and p[0].isdigit()]
names = [p[1] for p in recs_l if len(p) >= 4]
for cls, sid in uni.items():
    d = str(sid).encode()
    hits = [m.start() for m in re.finditer(re.escape(b'$#' + d + b':'), data)]
    encl = []
    for h in hits[:4]:
        k = bisect.bisect_right(offs, h) - 1
        if k >= 0:
            encl.append(names[k][:60])
    print(f'  {cls} {sid:016X}: $#-refs {len(hits)} in records {encl[:3]}')

print('=' * 72); print('H4) wire stat record ids inside the StartingStats pool region 0xC48900..0xC48D00')
win = data[0xC48900:0xC48D00]
stat_ids = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
            0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}
for sid, lab in stat_ids.items():
    v6 = struct.pack('<Q', sid)[:6]
    print(f'  {lab} {sid:012X}: {"HIT" if v6 in win else "no"}', end='   ')
print()
# also typed refs of the STAT type inside the pool window
pat = struct.pack('<Q', 0x4A74AE5ED850DC97)
print('  STAT-typed refs in pool window:', [hex(m.start() + 0xC48900) for m in re.finditer(re.escape(pat), win)][:10])

print('=' * 72); print('H5) action-bar model texts (client-local drag/equip)')
pats = [rb'[Dd]rag[^.]{0,80}Action Bar', rb'Action Bar to equip', rb'[Aa]ction [Bb]ar',
        rb'hotbar', rb'[Ss]pell [Bb]ar']
shown = 0
for pat in pats:
    cnt = 0
    for m in re.finditer(pat, data):
        if m.start() < 129008505:   # section region texts
            cnt += 1
            if shown < 14:
                seg = re.sub(rb'[^\x20-\x7e]', b'.', data[max(0, m.start()-40):m.start()+120]).decode()
                print(f'  @{m.start()}: {seg[:160]!r}')
                shown += 1
    print(f'  pattern {pat!r}: {cnt} section-region hits')
