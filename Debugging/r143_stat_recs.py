# r143 STATS DIG (5): the record-store BODIES of the StartingStats* records.
# The r122 C1 keyed-header law says design records live in the named record store (from
# 129,008,505). F1 (r141) printed payloads but its output lives in the untouchable main
# checkout. This regenerates: every record named StartingStats* (and the 15 names before/
# after each), framing [u32 len][name NUL][u32 size][payload], payload FULL hex +
# (a) typed-ref pairs [u64 obj][u64 type] with the stat/class typeHashes
# (b) f32 decode of every 4B slot in plausible stat ranges.
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)

STAT_TH = 0x4A74AE5ED850DC97
CLASS_TH = 0x2B2122875FCEE9FA
T32F7 = 0x32F75D59D9DBA70D
TYPES = {STAT_TH: 'Stat', CLASS_TH: 'CLASS', T32F7: 'T32F7',
         0x63244C80FFFAF093: 'T6324', 0x198CB7F1DD552CB7: 'ABILITY',
         0x04224F3ACCDD26A6: 'Skill'}
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}
CLASS_ROWS = {0x62CEC1ED5678: 'Ranger', 0x62CEC20F5679: 'Bard', 0x62CEC23A567A: 'Cleric',
              0x62CEC256567B: 'Fighter', 0x62CEC312567C: 'Rogue', 0x62CEC3A3567D: 'Summoner',
              0x62CEC4A1567E: 'Tank', 0x62CEC52C567F: 'Mage'}

# The chain window (F1): 141,888,610..141,889,507. Walk records backwards/forwards with the
# [u32 len][name NUL][u32 size][payload] framing.
def walk(lo, hi):
    recs = []
    k = lo
    while k < hi - 8:
        ln = struct.unpack_from('<I', data, k)[0]
        if 4 <= ln <= 64 and k + 4 + ln + 4 <= len(data):
            nm = data[k + 4:k + 4 + ln - 1]
            if data[k + 4 + ln - 1] == 0 and re.fullmatch(rb'[\x20-\x7e]+', nm):
                psz = struct.unpack_from('<I', data, k + 4 + ln)[0]
                if psz <= 4096:
                    recs.append((k, nm.decode(), psz))
                    k += 4 + ln + 4 + psz
                    continue
        k += 1
    return recs

recs = walk(141888400, 141890200)
print(f'framed records in window: {len(recs)}')
for k, nm, psz in recs:
    body = data[k + 8 + len(nm) + 1:k + 8 + len(nm) + 1 + psz]
    tag = '*' if 'StartingStats' in nm else ' '
    print(f'\n{tag} {nm} @{k} body={psz}B')
    for j in range(0, min(psz, 240), 32):
        print('    %s' % body[j:j + 32].hex(' '))
    # typed refs inside
    for m in re.finditer(re.escape(struct.pack('<Q', STAT_TH)), body):
        obj = struct.unpack_from('<Q', body, m.start() - 8)[0]
        af = body[m.start() + 8:m.start() + 20]
        print(f'      Stat-ref {obj:012X} {NAMES.get(obj & 0xFFFFFFFFFFFF, "")} after={af.hex(" ")}')
    for th in (CLASS_TH, T32F7):
        for m in re.finditer(re.escape(struct.pack('<Q', th)), body):
            obj = struct.unpack_from('<Q', body, m.start() - 8)[0]
            print(f'      {TYPES[th]}-ref {obj:012X} {CLASS_ROWS.get(obj & 0xFFFFFFFFFFFF, "")}')
    # f32 scan
    vals = []
    for j in range(0, psz - 3, 4):
        f = struct.unpack_from('<f', body, j)[0]
        if f != 0 and abs(f) < 5000 and abs(f - round(f)) < 1e-6 and 1 <= round(f) <= 200:
            vals.append((j, int(round(f))))
    if vals:
        print(f'      int-f32 slots: {vals[:24]}')
    # u32 scan (small ints)
    ui = []
    for j in range(0, psz - 3, 4):
        u = struct.unpack_from('<I', body, j)[0]
        if 0 < u <= 200:
            ui.append((j, u))
    if ui:
        print(f'      small-u32 slots: {ui[:32]}')
