import sys, json
sys.stdout.reconfigure(encoding='utf-8')
from functools import lru_cache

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

def rb(p_, n):
    v = 0
    for i in range(n): v |= ((bits[(p_+i)>>3] >> ((p_+i)&7)) & 1) << i
    return v

def read_sip(pos):
    v = 0; shift = 0; consumed = 0
    while True:
        if pos + consumed + 8 > len(bits)*8: return None, None
        b = rb(pos+consumed, 8); consumed += 8
        v |= (b & 0x7F) << shift
        if not (b & 1): return v, consumed
        shift += 7
        if consumed > 40: return None, None

def read_fstring(pos):
    n = rb(pos, 32)
    if n == 0: return '', 32, True
    if n & 0x80000000:  # negative => UTF-16, |n| chars incl NUL
        m = -(n | ~0xFFFFFFFF) if n > 0x7FFFFFFF else None
        sn = n - (1 << 32)
        if sn <= 0: return None, None, False
        s = bytes(rb(pos+32+16*i, 16) & 0xFFFF for i in range(sn-1)).decode('utf-16-le','replace')
        return s, 32 + 16*sn, True
    if n > 512: return None, None, False
    b = bytearray(rb(pos+32+8*i, 8) for i in range(n-1))
    return b.decode('utf-8','replace'), 32 + 8*n, True

# value readers: return list of (width, desc) candidates
def val_candidates(pos, end):
    out = []
    b0 = rb(pos,1)
    out.append((1, f'bool={b0}'))
    for w,name in ((8,'u8'),(16,'u16'),(32,'u32'),(64,'u64')):
        if pos+w <= end:
            v = rb(pos,w)
            out.append((w, f'{name}=0x{v:x}'))
    if pos+32 <= end:
        import struct
        f = struct.unpack('<f', struct.pack('<I', rb(pos,32)))[0]
        if f == f and abs(f) < 1e12:
            out.append((32, f'f32={f:g}'))
    if pos+128 <= end:
        lo, hi, sid, rnd = rb(pos,32), rb(pos+32,32), rb(pos+64,32), rb(pos+96,32)
        out.append((128, f'guid=0x{lo|(hi<<32):X}|{sid}|{rnd:x}'))
    if pos+32 <= end:
        s, w, ok = read_fstring(pos)
        if ok and w and pos+w <= end:
            out.append((w, f'fstr="{s}"'))
    # small-SIP object ref
    v, w = read_sip(pos)
    if w and pos+w <= end and 0 < v < 0xFFFF:
        out.append((w, f'sipref={v}'))
    # array: SIP count then count * fixed-width elements (guid or u32)
    cnt, cw = read_sip(pos)
    if cw and cnt and 0 < cnt <= 16:
        for ew in (128, 64, 32, 16):
            for pw in (0, 8, 32):  # per-element prefix padding allowance: skip pw bits (status-like)? no - elements contiguous
                pass
        # contiguous elements, uniform width, exact-run candidates recorded below via recursion in solver
    return out

def solve(payload_start, payload_end, n_entries, name):
    # chain: flag(1) at payload_start must be 0; then SIP ord; val; SIP ord; val; ...; SIP 0
    start = payload_start
    if rb(start,1) != 0: print(f'{name}: flag != 0'); return
    o1, w1 = read_sip(start+1)
    if not w1: print(f'{name}: no first SIP'); return
    print(f'{name}: flag0 SIP o1={o1} ({w1}b)')
    pos0 = start+1+w1
    L = payload_end - payload_start
    # DP over entries
    sols = []
    def rec(pos, idx, trail):
        if idx == n_entries:
            # final status SIP must be 0 and land exactly at payload_end
            v, w = read_sip(pos)
            if w and pos+w == payload_end and v == 0:
                sols.append(trail)
            return
        for (w, desc) in val_candidates(pos, payload_end):
            # status SIP after value: next ordinal > previous, fits, and remaining room for (n_entries-idx-1) values min 1 bit each + their statuses + final 0
            npos = pos + w
            nv, nw = read_sip(npos)
            if nw is None: continue
            prev = trail[-1][0] if trail else o1
            ok_status = (idx == n_entries-1 and nv == 0 and npos+nw == payload_end) or \
                        (idx < n_entries-1 and nv is not None and nv > prev and nv < 10000)
            if ok_status:
                rec(npos+nw, idx+1, trail + [(o1 if idx==0 else None, (desc,), nv, nw)])
    # restructure: keep explicit ordinals
    sols = []
    def rec2(pos, cur_ord, idx, acc):
        if idx == n_entries - 1:
            # last value, then final SIP 0 exactly at end
            for (w, desc) in val_candidates(pos, payload_end):
                nv, nw = read_sip(pos+w)
                if nw and nv == 0 and pos+w+nw == payload_end:
                    sols.append(acc + [(cur_ord, desc)])
            return
        for (w, desc) in val_candidates(pos, payload_end):
            nv, nw = read_sip(pos+w)
            if nw is None: continue
            if nv is not None and cur_ord < nv < 100000:
                rec2(pos+w+nw, nv, idx+1, acc + [(cur_ord, desc)])
    rec2(pos0, o1, 0, [])
    print(f'  solutions: {len(sols)}')
    for s in sols[:6]:
        for o, d in s: print(f'    visit {o}: {d}')
        print('    (final SIP 0 exact-end)')
        print('   ---')

# LEAF counts: root 6, Alignment 1, BaseChar 6, Combat 1, Ability 231, Owner 3, Appearance 4, Resource 1
blocks = [
    ('CombatInfo', 8982, 9000, 1),
    ('Resource', 82422, 82444, 1),
    ('OwnerInfo', 80891, 81357, 3),
    ('Appearance', 81504, 82153, 4),
    ('Alignment', 4851, 5828, 1),
    ('root', 4227, 4704, 6),
    ('BaseChar', 5975, 8843, 6),
]
for name, s, e, n in blocks:
    print(f'\n=== {name} payload {e-s}b, {n} entries')
    solve(s, e, n, name)
