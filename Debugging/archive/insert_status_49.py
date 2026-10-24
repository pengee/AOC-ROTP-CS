# r49 STATUS insert: the 2026-10-24h entry (THE MILESTONE + the nametags)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24h - round 49 (THE MILESTONE: IN-WORLD, CORRECT MODEL, LIVE STATS, QUICK WIT ACTIVATED): the r48 run entered the gameworld - the pawn renders CORRECTLY (the morphs + the armor landed), the player HAS health/mana/energy (the stats landed - the storage payloads resolved against the BOUND ResourceStorageComponent), and QUICK WIT ACTIVATED - four ServerTriggerAbility captures with the guid 0x3EF01A9DF10F73BC (QUICK WIT's own design guid - the first resource-cost ability to reach the wire; labeled in DescribeAbility + the test; clientInstanceIds 9/11/13/15 = the client's counter stepping by 2 per press); the remaining two nametag issues triaged + fixed: (1) the UI tag 'RandomChar' = the DESIGN-DATA name inside the ch3-996 window's final fragment (byte 182, the UE FString [i32 11]["RandomChar\\0"]) - the BaseCharacterInfo patch DID apply (the console: "patched to 'boonthug'") but the UI reads the design data - fixed with a SAME-LENGTH NUL-padded rewrite in PlayerConfigEmitter (the r48 lesson: no size changes; >10-char names degrade to verbatim + a warning); (2) the pawn tag 'Player' = the unset PC name (the UE default) - the NameUpdateBunch now routes ALWAYS (it was gated behind AOC_SPAWN_MINIMAL - backwards; the r24-era runs proved it live-safe), the init chain shifted +1 (baseSeq = pc+4+(warmup?1:0)); WorldSim = 14 bunches; suite pending

- THE NEXT ARC (the reply emitter): the ability press now ARRIVES (ServerTriggerAbility,
  the 613-bit bunches) and the server must REPLY - the cooldown/GCD records (the ability
  component's Cooldowns FastArray + ReplicatedActiveAbilities) or the
  ProxyMulticastHitConfirmation RPC - blocked on the export-handle enumeration (the
  55-vs-57 base pin, the deferred r39c instrument).
- THE NAME LAW (the r49 form): the character name rides in AT LEAST THREE wire sources -
  the BaseCharacterInfo block (patched), the design-data map (the ch3-996 window,
  now rewritten), and the PC/PS name property (the NameUpdateBunch). A name change must
  consider ALL of them; the UI surfaces differ in which they read.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
