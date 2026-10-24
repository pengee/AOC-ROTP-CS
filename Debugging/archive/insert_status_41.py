# r41 STATUS insert: the 2026-10-23i entry (the r40 live triage + the v2 bind)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23i - round 41 (THE r40 LIVE TRIAGE + THE V2 BIND): the run entered the world but the WHOLE ch19 stream (seqs 256-285) queued on an unreceived dependency - the r40 class chain's sid=0 static guids NEVER BOUND (the client path-registered /Script/GameSystemsPlugin + ResourceStorageComponent under its own counter guids 158953490572197689/11144499416456600109, leaving our 0x5253435000000056 dangling) -> the creation block's ClassGuid = the dependency -> the region + tail never processed (default model, no armor, floating, 0 stats, no movement, "RandomChar" nameplate); THE LAW: fragA's export processing binds sid=60 SESSION guids verbatim (12/12 this run: the components, the storages, the appearance) but REPLACES sid=0 static entries with client counter guids (4/4: the archetype pair, our module + class) - a sid=0 guid only resolves client-side when it is a REAL asset guid (the SNA's archetype/level statics resolve locally); THE V2 BIND = both class-chain entries in the sid=60 + RandomHash session form (the block's ClassGuid byte-identical), tests updated; PLUS the r41 second find: window A's sub-object blocks reference the CAPTURED PC guid 10341530 unremapped (4x "Stably named sub-object not found" on ch3, the payloads silently dropped since round 34b) -> BuildCh3 now takes sessionPcGuid + the generalized RemapCapturedGuid (the pawn AND the PC remaps, every fragment); suites pending

- THE SYMPTOM MAP (all one root cause): "customization absent" + "no armor" + "floating"
  + "cannot move" + stats 0/0/0 + "Quick Wit disabled" = the queued ch19 stream; the
  nameplate "RandomChar" = the queued BaseCharacterInfo block (the patched name never
  delivered); the ch3 10341530 not-founds = the separate window-A remap gap (fixed).
- THE MINT LEDGER (the r41 log's registration table, f184-f214): f184 the PC open chain
  (sid=0) BOUND ours - the ch3-open context binds statics; f190-202 the fragA context:
  every sid=60 -> ours, every sid=0 -> minted (the client's counter family
  58844837324931031xx + the hash-like 158953.../111444...); the minted archetype pair =
  PRE-EXISTING and harmless (the SNA's static refs resolve from the client's own asset
  data - the AppearanceChainEmitter comment's form).
- THE LIVE CHECKLIST v2: the ch19 queue GONE (no "unreceived dependency" lines after the
  exports register); OUR sid=60 class guid visible in RegisterNetGUIDFromPath; "Instantiating
  sub-object. Class: ResourceStorageComponent" in ReadContentBlockHeader; the morph/armor
  delivery restored; the two NULL lines gone; window A's 10341530 not-founds gone; then
  the Quick Wit press.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
