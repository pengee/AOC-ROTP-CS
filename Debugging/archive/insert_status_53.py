# r53 STATUS insert: the 2026-10-25b entry (the design-map decode)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'raw.count(ANCHOR) == %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-25b - round 53 (THE DESIGN-MAP DECODE): the ch3-996 window walked with the record grammar (Debugging/walk_996_records.py): the content = [the export section (3 entries: CollisionCylinder/XPTracker/QuestConsumerComponent - the pawn sub-objects, the parse = the recursive-outer form fixed)][the content blocks (the 2.1 grammar)]; the design maps = INSIDE the PC ROOT BLOCK (the actor-root RepLayout payload, 9,544 bits - the Phase-A root blob!) as its property records; THE ENTRY STRUCTURE DECODED: [the guid 64 (the raw LSB-first int64, NOT shifted)][the 73-bit CONSTANT type-prefix per group = the TypeId + the framing][the value tail 0/16/32 bits] - two type groups interleaved (A = the skill-rank map incl. THE QUICK WIT SKILL ID 6064629885900499588 = the EXACT id from the ability's GetSkillPurchased expression! = the map = the purchased-skill ranks; B = the second design map); the values = small ints (6/8/10/12... = the ranks); the 0-value entries = the key-only (the purchased flag); THE REBUILD = extend PcV3BlockGenerator's root-state writer with the map properties per archetype: the keys = the skill ids (the dbc GetSkillPurchased expressions per class!) + the SAME 73-bit type-prefix constants (reusable verbatim per group) + the values = the ranks; the remaining precision = the exact record framing inside the root blob (the changelist grammar walk) + the count/head form

- THE WALK INSTRUMENT: Debugging/walk_996_records.py (the export section = the
  recursive-outer form; the content blocks = the 2.1 grammar; the root block's payload =
  the maps' container). The export parse fix: the outer = a recursive entry OR the
  128-bit null (NOT a length prefix); the FString = i32.
- THE ARCHETYPE DELIVERY SPEC (the working model): the per-archetype difference = THE
  MAP ENTRIES (the skill ids + the ranks + the design references); the client resolves
  its abilities/stats from these + the archetype id. The bard's map = the capture; the
  other archetypes' ids = the dbc GetSkillPurchased expressions (the per-class skill
  node ids - extractable).

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
