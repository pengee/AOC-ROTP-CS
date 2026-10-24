# r51 STATUS insert: the 2026-10-24j entry (the space-pad + the run verified)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24j - round 51 (THE r50 RUN VERIFIED + THE SPACE-PAD): the r50 run = CLEAN - in-world, the bind instantiating, ZERO ConnectionLost/queues; the UI nametag now reads the character name (the design-data rewrite LANDED live) but displayed 'BoonThug[][]' - the two NUL pads RENDERED AS GLYPH BOXES: the design-data UI reads the string by the LENGTH PREFIX (11 bytes), not NUL-termination, so the pads must be visible-safe -> the r51 fix = SPACE-pad (0x20) instead of NUL-pad (the emitter + the test helper); the one corrupt packet = the KNOWN pre-existing W3 pInit alignment bug (BitsLeft=545, deferred since r44, the client survives it); the pawn tag 'Player' = the known deferred item (the name as a proper content-block record)

- THE FString LAW (the design-data form): a length-prefixed string renders ALL its
  bytes on UI surfaces that trust the prefix - NUL padding displays as boxes; pad with
  spaces when the length must stay fixed.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
