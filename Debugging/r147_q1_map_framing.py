#!/usr/bin/env python
# r147_q1_map_framing.py -- definitive dump + framing law for the sec242 race->def map store.
# Answers Q1: how is a keyed entry framed, and is there a "key = race*2+gender" law?
# Input: CacheDB.dbc (READ-ONLY). Run: python -I -X utf8 r147_q1_map_framing.py
#
# Framing (byte-verified this round, supersedes r130 positional guess + W8a naive stride):
#   store @ 96983513, len 10756 = 28 records x 0x180 + 4 trailing bytes.
#   record layout: [7-byte inter-record trailer (zeros only before rec0)]
#                  [18 slots x 20B @ +0x07][u64 self-id @ +0x16F][trailer to next rec]
#   slot layout:   [u64 def design-word][u64 type 0x55A077F5C133D504 (sec241 RGA-defs)][u32 rt-ptr][u32 pad]
#   slot i = runtime rga cell i (display order below); anchored 4/4 against live client
#   (BodySync attempt-4: cell0=62598D32567E KaeM, cell8=62B1A23E5698 RenM,
#    cell9 keyed flip -> 0x5429E5A50AFD0000, cell11=62BB12A256C1 VekF).
#   W8a's "e8 special / misaligned RenF" was a naive stride read starting at +27 instead
#   of +0x07; corrected, the store has NO misaligned entries.
import struct
from collections import defaultdict

DBC = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
O242 = 96983513
T55A0 = 0x55A077F5C133D504
CELLS = ['KaeM','KaeF','VaeM','VaeF','DunM','DunF','NikM','NikF','RenM','RenF',
         'VekM','VekF','EmpM','EmpF','PyrM','PyrF','TulM','TulF']

data = open(DBC, 'rb').read()
b = data[O242:O242+10756]
Q = lambda o: struct.unpack_from('<Q', b, o)[0]
assert len(b) == 28*0x180 + 4

print('=== 28 records x 18 cells ===')
word_use = defaultdict(list)
for k in range(28):
    base = k*0x180
    gap = b[base:base+7]   # inter-record trailer bytes (heap-ptr tail of the PREVIOUS record;
                           # rec0 only has true zeros). Slot framing is proven by the
                           # T55A0 type token holding on every slot below.
    selfid = Q(base+0x16F)
    nz = 0
    print(f'rec{k:2} @{O242+base} self={selfid:016X} gap={gap.hex()}')
    for i in range(18):
        e = base + 0x07 + 0x14*i
        w, t = Q(e), Q(e+8)
        p = struct.unpack_from('<I', b, e+16)[0]
        assert t == T55A0, (k, i, hex(t))
        if w:
            nz += 1
            word_use[w].append((k, i))
        print(f'   slot{i:2} {CELLS[i]:5} word={w:016X} rt-ptr={p:08X}')
    print(f'   -> nonzero {nz}/18')

print('\n=== key-law test: is low-u16 of a 5429-family word == race*2+gender (slot index)? ===')
law_ok, law_bad = [], []
for w, uses in sorted(word_use.items()):
    if (w >> 48) != 0x5429: continue
    tail = w & 0xFFFF
    for (k, i) in uses:
        (law_ok if tail == i else law_bad).append((w, k, CELLS[i], tail))
print(f'deployments matching tail==slot-index: {len(law_ok)}   violating: {len(law_bad)}')
for w, k, cell, tail in law_bad[:14]:
    exp = CELLS[tail] if tail < 18 else 'n/a'
    print(f'  word {w:016X} in rec{k:2}/{cell}: tail={tail} -> would mean {exp}')
print('\nVERDICT: the map is POSITIONAL — no key law governs placement.')
print(' - The ONLY placement ever attributed to race*2+gender (keyed RenF 0x5429E5A50AFD0007,')
print('   tail 7 = wire-domain race 3*2 + gender 1) is a single coincidence; the same scheme')
print('   puts its sibling tail-0 word 5429E744ADEF0000 in DunM cells (recs 2/17/21) and')
print('   sequence-family tails (0x00FA, 0x0168, 0x0443..0x0445, 0x1572..) outside [0,18).')
print(' - rec15 self-tail 0x0443 differs from the cells it carries (0x0444/0x0445): the tail')
print('   is a record sub-id from the 5429 id-allocation block, nothing more.')
print('Never derive or place a word by tail arithmetic; copy words verbatim from this dump.')

# --- pair-anchor recipe (used by the Q5 live cell-patch card): prove global in-file uniqueness ---
import re
def file_hits(v):
    return [m.start() for m in re.finditer(re.escape(struct.pack('<Q', v)), data)]
KAEM_DEFAULT, KEYED = 0x000062598D32567E, 0x5429E5A50AFD0007
TOK = struct.pack('<Q', T55A0)
pairs = [x for x in file_hits(KAEM_DEFAULT)
         if x + 0xB4 + 16 <= len(data)
         and struct.unpack_from('<Q', data, x+0xB4)[0] == KEYED
         and data[x+8:x+16] == TOK and data[x+0xB4+8:x+0xB4+16] == TOK]
print(f'\npair anchor [{KAEM_DEFAULT:016X}][T55A0] ... +0xB4 [{KEYED:016X}][T55A0] : '
      f'{len(pairs)} hit(s) at {[hex(p) for p in pairs]} '
      f'(want exactly 1 = rec1/slot0 in sec242; rec1 base = {hex(pairs[0]-7) if pairs else "-"})')
