# r52 STATUS insert: the 2026-10-25 entry (the run verified + the dbc tool + the archetype plan)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-25 - round 52 (THE r50/r51 RUNS VERIFIED + THE DBC TOOL + THE ARCHETYPE PLAN): the user verified the r50/r51 fixes live - the UI nametag = 'boonthug' CLEAN (the space-pad landed); the client handles the Quick Wit cooldown CLIENT-LOCAL (the ability activates, shows the cooldown, returns) - the SERVER REPLY DEFERRED per the user until a genuine spell-activation capture exists; the pawn tag 'Player' triaged: the whole-fixture bit search (ASCII + UTF-16 + the account name) = the name rides in ONLY TWO gamewire sites (the BaseCharacterInfo block + the design data - BOTH rewritten) + 4 character-select-phase hits (irrelevant - our character list = the store's) - the pawn tag reads the LOCAL PlayerState.PlayerName (the UE default 'Player'), which the genuine sets CLIENT-SIDE from its login (never on the gamewire) - the proper fix = the PS name as a content-block property record (needs the APlayerState engine-field ordinal - an IDA dig); THE DBC TOOL SHIPPED (Debugging/dbc_dump.py): the record form [u32 nameLen][name+NUL][u32 payloadSize][payload], the CHAIN walk (the back-to-back candidates only - the naive walk derailed into the payload text), 294,627 records mapped to Debugging/output/dbc/records.tsv (Gear/CSQ/Recipe/Consumable/the hash-named design records; the tail name table = 22,433 quest/narrative names = the LAST section's); the ARCHETYPE finding: the store carries the class per character (boonthug=Bard 17747, nerdkiller=Rogue) but the appearance payload rides the CAPTURED SharedAppearanceInfoId (0x5429E4D51CE60000 = the bard's design id - ONE reference in the whole dbc, inside an ability record) so every character renders the bard; the mapper maps the store's class into the CC struct but AOC_SYNTH_MORPH/AOC_APPEARANCE_FROM_STORE = default OFF; THE EXPERIMENT: arm them for a non-bard character (does the struct's Class flip the base mesh?) - if not, the dig = the id->record index (the SharedAppearanceInfo records = string-reference payloads; the ids = tool-assigned, the cache index = the header's 369-section table - undecoded)

- THE DBC LAWS (the tool's): the record names = full asset paths OR bare design names OR
  [md5-hex] OR <name>_<int64 design id> (the id-suffixed family!); the expression payloads
  carry the inline guid references in the "$#<int64>:<int64>$" form; the ids = NOT stored
  plain next to the records - the id->record index = the client's own resolution machinery
  (the undecoded header table).
- THE NEXT-SESSION QUEUE: (1) the synth-arming experiment (the archetype), (2) the PS
  PlayerName ordinal dig (the pawn tag), (3) the reply emitter (deferred - needs the
  genuine capture), (4) the W3 pInit alignment (one corrupt packet per run, benign).

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
