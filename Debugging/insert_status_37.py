# r37 STATUS insert: the 2026-10-23e entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23e - round 37 (THE LOOKUP TABLES - THE USER'S DIRECTIVE IMPLEMENTED): the new Archetypes and Races tables keyed by the WIRE ids; the Characters table slimmed (ClassName/RaceName/GenderName/GenderId dropped, the gender = the IsFemale bit); the archetype/race references = many-to-one into the lookups; the client-facing proto values UNCHANGED; suites Store 6/0 + Services 36/0 + GameServer 471/5/0

- THE SCHEMA: Archetypes {ArchetypeId INTEGER PK = the WIRE id (ArchetypeBase 17747 +
  the class enum), Name} and Races {RaceId INTEGER PK = the WIRE id (the create-info's
  field 4 varint, 2 = the default), Name}. The Characters: ArchetypeId/RaceId = the
  many-to-one references into the lookups; ClassName/RaceName/GenderName/GenderId
  REMOVED; the gender = IsFemale (the bool; the game = male/female only; the wire
  encoding 1 = male, 2 = female).
- THE MIGRATION (CharacterStore.Initialize, the idempotent raw SQL): the legacy
  databases seed the lookups from their own rows (INSERT SELECT DISTINCT
  ArchetypeId/ClassName + RaceId/RaceName) BEFORE dropping the name columns; IsFemale
  = filled from GenderName (the GenderId column was never written - the name was the
  truth); the retired columns dropped (the SQLite 3.35+ DROP COLUMN; the bundled
  provider qualifies); fresh databases = empty lookups (the creation flow upserts).
- THE FLOW: the create = ExtractCreateInfo returns (className, raceName) for the
  UpsertArchetype/UpsertRace calls (the names live on the lookup rows), stamps the
  wire ids + IsFemale on the character; BuildCharacterProto = UNCHANGED wire values
  (the archetype 17747+N, the race field-4 id, the gender 1/2 from the IsFemale bit).
  The JSON sidecar = the is_female bool (the names gone).
- THE GOTCHAS: (1) the SQLite EF provider cannot translate the ulong comparisons -
  the lookups' queries are simple key reads (translatable); (2) the legacy Characters
  rows' GenderId was ALWAYS 0 (never written) - the migration reads GenderName;
  (3) the Character.cs had a pre-existing duplicated ids block (the earlier edit-era
  artifact) - deduped.
- THE SUITES: Store 6/0, Services 36/0, GameServer 471/5/0 (the StoreTests' Sample =
  the new shape; the class-name assert -> the IsFemale assert).
- NEXT: the same program as r36 (the live validation of the select-screen preselect +
  the Quick Wit arc: the stat writes, the ResourceStorage bind, the reply emitter).

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp37'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23e - round 37' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
