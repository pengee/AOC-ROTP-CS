# r38 STATUS insert: the 2026-10-23f entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23f - round 38 (THE PRESELECT RULE VERIFIED + THE STAMP MOVED TO PLAY): the user's flip test VERIFIED the client's preselect rule = the LAST roster entry (the flip changed the shown character) - the roster order corrected to ASCENDING by LastPlayedMs (the most recently played lands LAST = the preselect); the LastPlayedMs stamp MOVED to the PlayRequest receipt (the XClient's Play flow - the user's directive: the stamp = when the player chooses to enter the game world, NOT at the game-server world entry); suites Services 37/0 + Store 6/0 + GameServer 482/5/0

- THE FLIP TEST (the user ran it): flipping the roster order changed the shown
  character -> the client takes the LAST entry (the r33-era "preselects the FIRST"
  assumption = WRONG; the r36 descending order = the backfires direction).
- THE WIRE VERIFICATION (TmpWireDecode, kept): the decoded GetCharacters reply against
  the LIVE emulator.db = the roster correct per the design (the order + the fresh
  field-11 stamps) - the server side was never the bug; the client's rule was.
- THE CLIENT'S OWN STATE: UISave_Dev.sav contains NO character-selection memory (the
  window/HUD states only) - the preselect = computed per session from OUR reply.
- THE STAMP RELOCATION (the user's directive): MarkPlayed moved from the game server's
  ResolveSelectedCharacter (removed there - the resolver only reads now) to the XClient
  emulator's Play flow (at the PlayRequest receipt, alongside RegisterPlayToken).
- THE SUITES: Services 37/0 (the PlayFlow test rewritten: the Play stamps -> the roster
  ASCENDING -> the played character = the LAST entry; the restart persistence via the
  tail assert), Store 6/0, GameServer 482/5/0.
- NOTE: the user's parallel edits (the Archetypes/Races data population + the real FK
  constraints on the rebuilt Characters table) = verified compatible: the FKs are
  declared-not-enforced (the SQLite pragma defaults off), the create flow orders the
  lookup upserts before the character write, and the Archetypes names the user set were
  MISASSIGNED from 17748 on (the genuine capture's own decode - AOC-ROTP/docs/
  CRITICAL-DATA-SOURCE-INSIGHT.md - proves 17747 = Bard, 17750 = Mage, i.e. the
  XClientEmulator's Archetypes enum order; the data fix = on the user's side) and the
  Races row 0 (Kaelar) is missing its name.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp38'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23f - round 38' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
