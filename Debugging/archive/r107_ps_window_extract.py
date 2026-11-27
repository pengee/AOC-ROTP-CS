# r107: extract the PlayerState-window replication events from the v81d trace.
# The trace interleaves raw V81D lines with 'DebugString: "{client log json}"' echoes;
# every event is keyed to the LAST seen client-log timestamp; PS-open window = 21:49:24..30
# (fixture ordering: PS registered at 21:49:25.147). Naming/masking mirrors v81b_parse.py.
import sys, re, json, os
sys.stdout.reconfigure(encoding='utf-8')

trace = sys.argv[1]
T0, T1 = '21:49:24.000', '21:49:30.000'

DICT = None
for d in ['ClientLogs/fname_dictionary.json', 'docs/reference/fname_dictionary.json']:
    if os.path.exists(d):
        raw = json.load(open(d, encoding='utf-8'))
        n = max(int(k) for k in raw) + 1
        DICT = [raw.get(str(i)) for i in range(n)]
        print('fname dict: %s (%d names)' % (d, len(DICT)))
        break
M32 = 0xFFFFFFFF
def nm(idxq):
    idx = idxq & M32
    num = (idxq >> 32) & M32
    base = DICT[idx] if (DICT and idx < len(DICT) and DICT[idx]) else 'idx=%d' % idx
    return base + ('_%d' % num if num else '')

ts_re = re.compile(r'"timestamp":"2026-11-22T(\d\d:\d\d:\d\d\.\d+)')
RX = {
    'HDR':  re.compile(r'V81D HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)'),
    'PAY':  re.compile(r'V81D PAY ar=(\w+) pos=(-?\d+) tot=(-?\d+)'),
    'WALK': re.compile(r'V81D WALK idx=(-?\d+) max=(-?\d+) exp=(-?\d+) tot=(-?\d+) pos=(-?\d+)'),
    'LEAF': re.compile(r'V81D LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)'),
    'CNTA': re.compile(r'V81D CNTA c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)'),
    'CNTB': re.compile(r'V81D CNTB c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)'),
    'WTYPE':re.compile(r'V81D WTYPE case=(-?\d+)'),
    'RPC':  re.compile(r'V81D RPC fn=(-?\d+) num=(-?\d+) fl=(-?\d+) psz=(-?\d+) obj=(\w+)'),
    'RPCRET': re.compile(r'V81D RPCRET fn=(-?\d+) psz=(-?\d+)'),
    'ARRBEG': re.compile(r'V81D ARRBEG prop=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)'),
    'SIMP': re.compile(r'V81D SIMP prop=(-?\d+) foff=(-?\d+) pos=(-?\d+) tot=(-?\d+)'),
    'ARRCNT': re.compile(r'V81D ARRCNT prop=(-?\d+) cnt=(-?\d+) pos=(-?\d+) tot=(-?\d+)'),
    'ELEM': re.compile(r'V81D ELEM prop=(-?\d+) foff=(-?\d+) pos=(-?\d+) tot=(-?\d+)'),
    'BEGINPLAY': re.compile(r'V81D BEGINPLAY pc=(\w+)'),
}

cur = '00:00:00.000'
out = []
stats = {}
with open(trace, encoding='utf-8', errors='replace') as f:
    for line in f:
        if 'DebugString: "{' in line:
            m = ts_re.search(line)
            if m: cur = m.group(1)
            continue
        if not line.startswith('V81D '):
            continue
        if not (T0 <= cur < T1):
            continue
        kind = line[5:].split(' ', 1)[0]
        rx = RX.get(kind)
        stats[kind] = stats.get(kind, 0) + 1
        if rx is None:
            continue
        m = rx.match(line.strip())
        if not m:
            continue
        g = m.groups()
        if kind in ('HDR', 'PAY'):
            out.append(f"{cur} {kind} ar={g[0][-6:]} pos={int(g[1]) & M32} tot={int(g[2])}")
        elif kind == 'WALK':
            out.append(f"{cur} WALK idx={int(g[0]) & M32} max={int(g[1]) & M32} exp={int(g[2]) & 0xFFFF} tot={int(g[3])} pos={int(g[4]) & M32}")
        elif kind == 'LEAF':
            nq = int(g[0]) & 0xFFFFFFFFFFFFFFFF
            out.append(f"{cur} LEAF nm={nm(nq)} cmd={int(g[1]) & 0xFFFF} nx={int(g[2]) & 0xFFFF} fl={int(g[3]) & 0xFF} pA={int(g[4]) & M32} pB={int(g[5]) & M32}")
        elif kind in ('CNTA', 'CNTB'):
            out.append(f"{cur} {kind} c={int(g[0]) & M32} idx={int(g[1]) & M32} pos={int(g[2]) & M32} tot={int(g[3])}")
        elif kind == 'WTYPE':
            out.append(f"{cur} WTYPE case={int(g[0]) & 0x3F}")
        elif kind == 'RPC':
            out.append(f"{cur} RPC fn={nm(int(g[0]) & 0xFFFFFFFF)} psz={int(g[3]) & 0xFFFF} obj={g[4][-6:]}")
        elif kind in ('ARRBEG', 'SIMP', 'ARRCNT', 'ELEM'):
            out.append(f"{cur} {kind} prop={nm(int(g[0]) & 0xFFFFFFFF)} k={g[1]} pos={int(g[2]) & M32} tot={int(g[3])}")

print('window stats:', stats)
print('lines kept:', len(out))
with open('Debugging/output/r107_ps_events.txt', 'w', encoding='utf-8', newline='\n') as w:
    w.write('\n'.join(out) + '\n')
# PS-region focus: lines with tot 2360 or events whose pos < 2400 near the burst; print first 250
for l in out[:250]:
    print(l)
