# r95 increment 3b solver: OwnerInfo (466b payload) + Appearance (649b payload) walk chains.
# FIXES vs p6c_chain_solve.py:
#   (1) TRUE wire SIP (continuation = bit 0 FIRST, 7 value bits after) - the old reader was the
#       r91 phantom double-shift (Combat o1 printed 10 instead of the true 5).
#   (2) Entry count UNKNOWN (1..MAXN), dedup across n.
#   (3) Wider value set: bool/u8/16/32/52/64 + f32/f64 (plausible) + guid128 + ANSI fstring +
#       map-delta blob (u32 added + k*stride + u32 removed) for strides 224/96/64/32/8.
# Self-checks (known blocks): Combat -> visit 5 bool=0; Resource -> visit 3 5-bit 0b01011;
# root -> visits 1(52b const)/18/21/22 guid; Alignment -> visit 4 map delta (stride 224, added 4).
import sys, json, struct
from functools import lru_cache
sys.stdout.reconfigure(encoding='utf-8')

frags = json.load(open('output/ch19_tail_fragments.json'))
wins = sorted([f for f in frags if f['ChSeq'] >= 972], key=lambda f: f['ChSeq'])
tot = sum(f['ContentBits'] for f in wins)
bits = bytearray((tot + 7) // 8)
p = 0
for f in wins:
    c = bytes.fromhex(f['Content'])
    for i in range(f['ContentBits']):
        if (c[i >> 3] >> (i & 7)) & 1: bits[(p+i)>>3] |= 1 << ((p+i)&7)
    p += f['ContentBits']

NB = tot
def rb(p_, n):
    v = 0
    for i in range(n):
        k = p_ + i
        if k < NB: v |= ((bits[k>>3] >> (k&7)) & 1) << i
    return v

def read_sip(pos):
    """TRUE wire form: [cont:1][val:7] groups, cont FIRST (the r91 law)."""
    v = 0; shift = 0; consumed = 0
    while True:
        if pos + consumed + 8 > NB: return None, None
        b = rb(pos+consumed, 8); consumed += 8
        v |= ((b >> 1) & 0x7F) << shift
        if not (b & 1): return v, consumed
        shift += 7
        if consumed > 40: return None, None

def read_fstring(pos):
    if pos + 32 > NB: return None, 0, False
    n = rb(pos, 32)
    if n & 0x80000000:
        sn = (1 << 32) - n if n else 0
        if sn <= 0 or sn > 512 or pos + 32 + 16*sn > NB: return None, 0, False
        s = bytes(rb(pos+32+16*i, 16) & 0xFFFF for i in range(sn-1)).decode('utf-16-le','replace')
        return s, 32 + 16*sn, True
    if n == 0 or n > 512 or pos + 32 + 8*n > NB: return None, 0, False
    b = bytes(rb(pos+32+8*i, 8) for i in range(n-1))
    if not all(32 <= x < 127 for x in b): return None, 0, False
    return b.decode('ascii'), 32 + 8*n, True

WIDTHS = (1, 5, 8, 16, 32, 52, 64)

def val_candidates(pos, end):
    out = []
    b0 = rb(pos, 1)
    out.append((1, f'bool={b0}'))
    for w in WIDTHS:
        if w == 1 or pos + w <= end:
            v = rb(pos, w)
            if w != 1: out.append((w, f'u{w}=0x{v:x}'))
            if w == 32:
                f = struct.unpack('<f', struct.pack('<I', v))[0]
                if f == f and 0 <= abs(f) < 1e9 and (f == 0 or abs(f) > 1e-9):
                    out.append((32, f'f32={f:g}'))
            if w == 64:
                d = struct.unpack('<d', struct.pack('<Q', v))[0]
                if d == d and 0 <= abs(d) < 1e15 and (d == 0 or abs(d) > 1e-12):
                    out.append((64, f'f64={d:g}'))
    if pos + 128 <= end:
        lo, hi, sid, rnd = rb(pos,32), rb(pos+32,32), rb(pos+64,32), rb(pos+96,32)
        out.append((128, f'guid=0x{lo|(hi<<32):X}|{sid}|{rnd:x}'))
    s, w, ok = read_fstring(pos)
    if ok and w and s is not None and pos + w <= end:
        out.append((w, f'fstr="{s}"'))
    # map delta: [u32 added][added*stride][u32 removed] landing exactly somewhere <= end
    if pos + 64 > end: return out
    a = rb(pos, 32)
    if 0 <= a <= 64:
        for stride in (224, 96, 64, 32, 8):
            rpos = pos + 32 + a*stride
            if rpos + 32 <= end:
                rem = rb(rpos, 32)
                if rem <= 64:
                    # records must be structurally sane: first u32 of each record (flag-ish) small,
                    # and design-family keys for stride 224 (0x5429E4.. high bytes per r60/r89 law)
                    out.append((64 + a*stride, f'mapdelta added={a} stride={stride} removed={rem}'))
    # empty map delta shortcut a=0 rem=0 already covered (width 64)
    return out

def solve(payload_start, payload_end, name, maxn=8, known=None):
    print(f'\n=== {name} payload {payload_end-payload_start}b')
    if rb(payload_start, 1) != 0:
        print('  flag != 0 - NOT a walk chain'); return
    o1, w1 = read_sip(payload_start + 1)
    if not w1:
        print('  no first SIP'); return
    print(f'  flag0 SIP o1={o1} ({w1}b)')
    sols = set()
    def rec(pos, cur_ord, k):
        # try to close: final SIP 0 exactly at payload_end
        v, w = read_sip(pos)
        if w and v == 0 and pos + w == payload_end:
            return True
        if k >= maxn: return False
        for (wd, desc) in val_candidates(pos, payload_end):
            nv, nw = read_sip(pos + wd)
            if nw is None or nv is None or nv <= cur_ord or nv > 200000: continue
            if rec(pos + wd + nw, nv, k + 1):
                sols.add(tuple(sorted([(cur_ord, desc)])))  # placeholder; rebuilt below
        return False
    # simpler: full trail enumeration collecting all completions
    all_sols = []
    def walk(pos, cur_ord, trail, depth):
        if depth > maxn: return
        v, w = read_sip(pos)
        if w and v == 0 and pos + w == payload_end:
            all_sols.append(list(trail)); return
        for (wd, desc) in val_candidates(pos, payload_end):
            nv, nw = read_sip(pos + wd)
            if nw is None: continue
            if nv == 0:
                if pos + wd + nw == payload_end:
                    all_sols.append(list(trail) + [(cur_ord, desc)])
                continue
            if nv <= cur_ord or nv > 200000: continue
            if pos + wd + nw >= payload_end: continue
            trail.append((cur_ord, desc))
            walk(pos + wd + nw, nv, trail, depth + 1)
            trail.pop()
    walk(payload_start + 1 + w1, o1, [], 0)
    print(f'  completions: {len(all_sols)}')
    seen = set()
    for s in all_sols[:12]:
        key = tuple(s)
        if key in seen: continue
        seen.add(key)
        for o, d in s: print(f'    visit {o}: {d}')
        print('   ---')
    return all_sols

# window-absolute payload starts (headers excluded) per the r94 solver table
blocks = [
    ('CombatInfo(self)', 8982, 9000),
    ('Resource(self)', 82422, 82444),
    ('root(self)', 4227, 4704),
    ('Alignment(self)', 4851, 5828),
    ('OwnerInfo', 80891, 81357),
    ('Appearance', 81504, 82153),
]
for name, s, e in blocks:
    solve(s, e, name)
