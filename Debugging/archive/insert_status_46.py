# r46 STATUS insert: the 2026-10-24d entry (the order flip's lesson + the warm-up)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24d - round 46 (THE ORDER FLIP'S LESSON + THE PAWN-ARCHETYPE WARM-UP): the r45 flip rode cleanly (ch19's create now after ch4's) - and the race moved with it: CH4'S OWN eager archetype pair lost the residency race this time (6 "Failed to load path name" + 3 corrupt verdicts right after ch4's Bunch Create; 32 queued bunches; no ch19 window) - THE REINTERPRETED LEDGER: ch4 never won the race on its own; ch19's earlier FAILED attempt was the warm-up (the failed eager load TRIGGERS the client's async package load; ch4 processed after it completed); remove the warm-up and the first eager reference dies wherever it sits; THE FIX (AOC_SEND_ARCHETYPE_WARMUP, default ON): a DEDICATED exports-only reliable NON-PARTIAL ch3 bunch (the genuine chSeq-956/HUD form, generalized to BuildExportsOnlyBunch) carrying the eager archetype pair, inserted BETWEEN the PC open and the first ch4 bunch - a failed load there corrupts only ONE packet (a plain bunch has NO partial state to destroy) and the reliable RETRANSMISSION reprocesses the exports a few frames later into the now-resident package (the r42 f841 recovery pattern), after which BOTH the ch4 open's pair and fragA's pair resolve from the bound cache; the possession/name ch3 seqs shift +1 (gapless); the WorldSim count test updated (13 bunches); suite pending

- THE WARM-UP LAW (the general form): the FIRST eager static-asset reference in a
  session must sit on a RECOVERABLE bunch (plain reliable, non-partial) so the
  corrupt-then-retransmit cycle can bootstrap the async load; every LATER reference
  then resolves from the cache. Partial-initial bunches are NEVER the right first home
  for an asset-path export (the corrupt verdict destroys their channel state).
- THE EXPECTED NEXT-RUN SHAPE: possibly ONE "corrupted packet" line (the warm-up's
  first attempt - HARMLESS and expected), then the retransmission registering the pair,
  ch4's open resolving from cache (no load-fail lines), the ch19 chain clean, the SNA
  resolving, Instantiating ResourceStorageComponent, the morphs landing.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
