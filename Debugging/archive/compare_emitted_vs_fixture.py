import re

def bytes_to_bits(b):
    out = []
    for by in b:
        for i in range(8):
            out.append((by >> i) & 1)
    return out

def parse_dump_raw(path):
    raw = open(path, encoding='utf-8', errors='replace').read()
    start = raw.find('--- bunch #0 (RAW')
    end = raw.find('--- bunch #0 (WRAPPED')
    sec = raw[start:end]
    out = bytearray()
    for line in sec.splitlines():
        m = re.match(r'\s*[0-9A-Fa-f]+:\s*((?:[0-9A-Fa-f]{2}\s+)+)', line)
        if m:
            for h in m.group(1).split():
                out.append(int(h, 16))
    return bytes(out)

emit = parse_dump_raw('C:/Users/penge/AppData/Local/Temp/aoc_spawn_dump.txt')
fix  = open('src/Aoc.Server/Resources/captured_pc_spawn_reassembled.bin','rb').read()
eb = bytes_to_bits(emit); fb = bytes_to_bits(fix)
print(f"emitted {len(eb)} bits, fixture {len(fb)} bits")

# Find header offset: first bit where emitted[k+off] == fixture[0..] sustained
best = None
for off in range(0, 80):
    n = min(len(eb)-off, len(fb))
    match = sum(1 for i in range(n) if eb[off+i]==fb[i])
    if best is None or match > best[0]:
        best = (match, off, n)
print(f"best shift: off={best[1]} match={best[0]}/{best[2]} ({100*best[0]/best[2]:.1f}%)")

# diff regions at the winning offset
off = best[1]
n = min(len(eb)-off, len(fb))
runs = []
inrun = False
for i in range(n):
    eq = eb[off+i] == fb[i]
    if not eq and not inrun:
        runs.append([i, i]); inrun = True
    elif eq and inrun:
        runs[-1][1] = i-1; inrun = False
if inrun: runs[-1][1] = n-1
print(f"diff regions (fixture coords, {len(runs)} runs):")
for r in runs[:40]:
    print(f"  {r[0]}..{r[1]}  len {r[1]-r[0]+1}")
