# r32b: scan ALL captured ch3/ch19 bins for 64-bit ability-family guids (low32 = F10F73BC)
# at ANY bit offset - Quick Wit's guid (never triggered -> never on the wire as a trigger)
# must live in the action-bar data (the W2 Equipment window) or the related payloads.
import glob, os, collections

D = r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/'

def load(p):
    d = open(p, 'rb').read()
    bits = []
    for b in d:
        for i in range(8):
            bits.append((b >> i) & 1)
    return bits

def rd(B, pos, n):
    v = 0
    for i in range(n):
        v |= B[pos + i] << i
    return v

FAM = 0xF10F73BC
fb = [(FAM >> i) & 1 for i in range(32)]
KNOWN = {0x0EF0111DF10F73BC: 'SPRINT', 0x2EF0121DF10F73BC: 'dodge', 0x10E36381F10F73BC: 'sprint-END'}

files = sorted(glob.glob(D + 'pc_postinit_*.bin')) + sorted(glob.glob(D + 'ch19_postinit_*.bin'))
# also the gamestate window + the ch19 region/tail probes if present
files += [f for f in [D + 'gamestate_ch6_window.bin'] if os.path.exists(f)]

hits = collections.defaultdict(list)
for f in files:
    B = load(f)
    n = len(B)
    for off in range(0, n - 64):
        if all(B[off + i] == fb[i] for i in range(32)):
            g = rd(B, off, 64)
            hits[g].append((os.path.basename(f), off))
print('distinct 64-bit guids with the F10F73BC low word:')
for g in sorted(hits):
    occ = hits[g]
    tag = KNOWN.get(g, '')
    print('  0x%016X %-12s hits=%d  first=%s@%d' % (g, tag, len(occ), occ[0][0], occ[0][1]))
    if not tag:
        for o in occ[:4]:
            print('        also %s@%d' % o)
