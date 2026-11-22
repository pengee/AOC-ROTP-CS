# Docs round 106 follow-up (STATUS single-line reps already applied by part A). Run once, delete.
import sys, re
sys.stdout.reconfigure(encoding='utf-8')

def rd(p): return open(p, encoding='utf-8').read()
def wr(p, d): open(p, 'w', encoding='utf-8', newline='').write(d)

P = 'docs/STATUS.md'
d = rd(P)

# --- 1) the three multi-line regex reps (status-anchor fixed: 2-space continuation) ---
NOTE = """**G5 (r106, 2026-11-21): the entire conversion-era generative-gate family is REMOVED** (25
`CommandLineArgs` members - the `AOC_CH19_*_GENERATIVE` window swaps, `AOC_STORAGE_(CH19_)GENERATIVE`,
`AOC_WINDOW_B_GENERATIVE`, `AOC_PC_ROOTS_GENERATIVE`, `AOC_GAMESTATE_GENERATIVE`,
`AOC_PAWN_DELTAS_GENERATIVE`, `AOC_CH3_REGISTRY_GENERATIVE`, `AOC_CH19_WRAPPER_GENERATIVE`,
`AOC_SYNTH_MORPH`, `AOC_PATCH_CHAR_NAME`, `AOC_BIND_RESOURCE_STORAGE`, `AOC_RESOURCE_CLASS_GUID`,
`AOC_DROP_CH19_COMPONENTS`, `AOC_SEND_H69_STATUS`, `AOC_SEND_ABILITY_REPLY`): those paths are
unconditional-generative and the captured bytes they could roll back to now live only in
`src/Aoc.GameServer.Tests/Oracle/`. Everything listed above is a route kill-switch or a diagnostic.

`AOC_SPAWN_SOURCE` is **retired** (2026-08-09): the generated path is the only spawn source;
captured-replay paths exist for diagnostics only."""

BULLET = """Verified on this box:

- **2026-11-21 (r106, G5 CLOSED - rollback machinery deleted):** `Aoc.GameServer.Tests` **650 passed /
  5 skipped / 0 failed (655 total)** + `Aoc.DocTests` **9/9** + Protocol 154 / Services 37 / Store 6 /
  Tether 19. Delta vs r105b's 670: ~25 replay-parity/gate-corner tests DELETED together with the
  mechanisms they guarded; 12 retargeted to the generative law form (window laws, determinism,
  per-block writer bit-exactness through the live path, the M1 ReadStructValue round-trip).
  `ConversionLedgerTests` + `CaptureCertificationTests` now enforce the CLOSED set (both ledger lists
  empty, ratchet 0/0, production capture arrays empty, no decoder blobs). Server 3/4 - the sole
  failure remains the live-only `ClearTextGrpcTests` (needs a plaintext-h2c listener on :5001)."""

pairs = [
    (r"r104c LIVE PASSED 2026-11-20 - ch19 29,638b completed, zero errors; rollback\r?\n  AOC_SYNTH_MORPH=0\)\. Known cosmetic open item: the 3D pawn nametag shows the client-local PS\.PlayerName default \('player'\) while the UI tag is correct - see the open-items row \(r106 candidate\)\.",
     "r104c LIVE PASSED 2026-11-20 - ch19 29,638b completed, zero errors; the SYNTH_MORPH gate and\n  its rollback retired at G5 (r106)). Known cosmetic open item: the 3D pawn nametag shows the\n  client-local PS.PlayerName default ('player') while the UI tag is correct - see the open-items\n  row (banked as r107).",
     "the SYNTH_MORPH gate and"),
    (r"`AOC_SPAWN_SOURCE` is \*\*retired\*\* \(2026-08-09\): the generated path is the only spawn source;\r?\ncaptured-replay paths exist for diagnostics only\.",
     NOTE, "conversion-era generative-gate family is REMOVED"),
    (r"Verified on this box:\r?\n", BULLET, "2026-11-21 (r106, G5 CLOSED - rollback machinery deleted)"),
]
for rx, new, guard in pairs:
    if guard in d:
        print('SKIP (already applied):', rx[:50])
        continue
    d, n = re.subn(rx, lambda m: new, d)
    assert n == 1, f'regex {rx[:60]!r} count={n}'

# --- 2) delete the 22 dead gate table rows ---
P_DEL = ['AOC_GAMESTATE_GENERATIVE', 'AOC_WINDOW_B_GENERATIVE', 'AOC_STORAGE_GENERATIVE',
    'AOC_SEND_H69_STATUS', 'AOC_PC_ROOTS_GENERATIVE', 'AOC_PATCH_CHAR_NAME',
    'AOC_BIND_RESOURCE_STORAGE', 'AOC_SEND_ABILITY_REPLY', 'AOC_SYNTH_MORPH',
    'AOC_DROP_CH19_COMPONENTS', 'AOC_CH19_STATS_GENERATIVE', 'AOC_CH19_COMBAT_GENERATIVE',
    'AOC_CH19_RESOURCE_GENERATIVE', 'AOC_CH19_ROOT_GENERATIVE', 'AOC_CH19_ALIGNMENT_GENERATIVE',
    'AOC_CH19_PINIT_GENERATIVE', 'AOC_CH19_OWNER_GENERATIVE', 'AOC_CH19_APPEARANCE_GENERATIVE',
    'AOC_CH19_ABILITY_GENERATIVE', 'AOC_CH19_BASECHAR_GENERATIVE', 'AOC_CH3_REGISTRY_GENERATIVE',
    'AOC_PAWN_DELTAS_GENERATIVE']
lines = d.split('\n')
present = sum(1 for l in lines if any(l.startswith(f'| `{v}` |') for v in P_DEL))
if present:
    keep = [l for l in lines if not any(l.startswith(f'| `{v}` |') for v in P_DEL)]
    assert present == len(P_DEL), f'gate rows present {present}, expected {len(P_DEL)}'
    lines = keep
    print(f'STATUS: {present} dead gate rows deleted')
else:
    print('SKIP gate rows (already deleted)')
d = '\n'.join(lines)

# --- 3) round 106 entry ---
ROUND106 = """### 2026-11-21 - round 106 (G5 CLOSED: THE ROLLBACK MACHINERY DELETED - production holds ZERO captured bytes; the 536,727 ratchet retires to 0/0)

THE USER RELEASED the gate-0 rollback duty after the r105b verdict and the WHOLE G5 deletion program
shipped in this round (batches B1-B5; the plan section "G5 DELETION PLAN" is now CLOSED):

- PROBES OUT OF PRODUCTION (same-FQN oracle trick): the capture sources moved VERBATIM to
  `src/Aoc.GameServer.Tests/Oracle/` (namespace `Aoc.GameServer.Protocol.Emit` preserved so the
  oracle/walk/swap tests compile UNCHANGED): GameStateChainRegionProbe, PcPostInitWindowProbe,
  PlayerConfigWindowProbe, AppearanceChainTailProbe, AppearanceChainRegionProbe, PawnPostInitDeltaProbe,
  Ch77ReplyProbe + Ch77ReplyEmitter, PawnSpawnTemplate, plus a new `OracleMorph` (the region-surgery
  helpers - ExtractGenuineStructBits / StructWindowOfChain / ReplaceMorphBlockPayload - ported from
  the retired rung-2 model, test-only by law).
- EMITTERS GENERATIVE-ONLY: GameStateChainEmitter (BuildGenerative is the only path),
  PawnPostInitDeltaEmitter (the r101 sparse-omit stub - zero bunches), PlayerConfigEmitter (law + the
  adopted 9-row window TOPOLOGY table; DesignDataNamePattern DELETED - the r51 rewrite was a no-op on
  generative bytes), PcPostInitWindowEmitter (trio + r102 law-form trailer), AppearanceChainEmitter
  (unconditional r105b wrapper + the NEW top-level Ch19TailTopology framing law + the ten-writer
  generative component window with runtime geometry asserts - 12 bunches / 82,444 bits),
  MorphBlockSynthesizer (rung-2 genuine-struct slice + splice helpers gone; helmet/cape stay
  never-emitted).
- h69 GONE: the 3,449b streaming-status blob + AOC_SEND_H69_STATUS + StreamingStatusHex deleted (the
  r73/r74 A/B had retired the push live-proven; the login bunch is the value-less voice pair now).
- ch77 REPLY OUT: the dead replay deleted from GameServer.cs (ServerTriggerAbility log + break);
  forensics live in the Oracle copies only.
- DEAD GATES SWEPT: 25 conversion-era CommandLineArgs members REMOVED (see the gates section); the
  surviving flags are route kill-switches + diagnostics only. Two live-path behavior bugs were fixed
  en route: a dangling `if` from the ch77-block deletion had made the case `break;` conditional, and
  PlayerConfigWindowProbe had survived in production (duplicate FQN vs its Oracle copy).
- LEDGER CLOSED: ConversionLedger.DefaultPath + GateOffOrDead EMPTY; BaselineDefaultPathDebtBits = 0
  (the 536,875 -> 0 arc is documented round-by-round in the PLAN); CaptureCertificationTests rewritten
  to the PERMANENT closed form - no capture arrays, no decoder blobs, ledger 0/0: a new capture
  landing in production fails on contact.
- TESTS: ~25 replay-parity/gate-corner tests deleted WITH the mechanisms they guarded
  (CharacterNamePatchTests whole, the DropTriage + 18-bunch replay pins, every GateOff byte-identity
  corner, the r71 intermediate-swap arbiter); 12 retargeted to the law form (BuildChain tail =
  24-bunch law layout with PI/PF/pme positions, the 972 pInit head reindexed to bunch 14, the
  sparse-default morph 127b window pin, the config BuildCh3 [1009][306]+[1449][3189] law, the
  voice-pair 57b prefix-vs-genuine). Suite: GameServer.Tests 650/5/0 + DocTests 9/9 + Protocol 154 /
  Services 37 / Store 6 / Tether 19. Stamp r106.
- RISK NOTE: the emission logic is BY CONSTRUCTION the flipped-on r105b path (branches made
  unconditional, replay code deleted), so the live delta is the sequencer rewiring + the marker prints
  only. ONE default-path confirming run on stamp r106 (no flags) is owed before further rounds build
  on this baseline - docs/RUNBOOK-batch-r106.md.

"""
anchor = "### 2026-10-16a — E-B: the SCHEMA-DRIVEN + IDA-GROUNDED component-state grammar (the morph block cracked)"
if 'round 106 (G5 CLOSED' not in d:
    assert d.count(anchor) == 1
    d = d.replace(anchor, ROUND106 + anchor)
    print('STATUS round 106 entry inserted')
else:
    print('SKIP round 106 entry')
wr(P, d)

b = open(P, 'rb').read()
assert b.count(b'\x00') == 2, 'STATUS NUL count moved: %d' % b.count(b'\x00')
print('STATUS NULs intact (2)')

# ================= PLAN =================
PL = 'docs/plans/PLAN - Generative Emission Conversion.md'
d = rd(PL)
if 'r106 2026-11-21: G5 CLOSED' not in d:
    arc_tail = "the ratchet constant (536,745 \u2192 536,727 at r103 - the SetCameraModeHex field deletion) measures PROBE bytes and only moves when probes/fields are deleted (G5)."
    assert d.count(arc_tail) == 1
    d = d.replace(arc_tail, arc_tail + " **r106 2026-11-21: G5 CLOSED - the rollback machinery DELETED (probes -> same-FQN reader-side oracles in src/Aoc.GameServer.Tests/Oracle/; 25 conversion gates removed; the h69 blob gone; ConversionLedger empty + ratchet 0/0; CaptureCertificationTests = the permanent closed-set pin). THE ARC IS DONE: the production assembly holds ZERO captured bytes.**")
    assert d.count("### G5 \u2014 certification\n") == 1
    d = d.replace("### G5 \u2014 certification\n", "### G5 \u2014 certification **(CLOSED r106, 2026-11-21)**\n")
    anchor2 = "Every moved array keeps its swap/regression tests in `Aoc.GameServer.Tests` (captures stay legal as\nreader-side oracles)."
    assert d.count(anchor2) == 1
    d = d.replace(anchor2, anchor2 + """

**G5 EXECUTED + CLOSED (r106, 2026-11-21, after the user released the rollback obligation):** all four
batches shipped in one round. The probe content arrays moved to `src/Aoc.GameServer.Tests/Oracle/`
(same-FQN copies - production compiles with ZERO of them and the oracle/walk/swap tests compile
UNCHANGED); `Ch19TailTopology` adopted the tail FLAG table as OUR framing law (flags + sizes, no
bytes) with runtime asserts (storage spans + the 12/82,444 component-window geometry); the rung-2
genuine-struct fallback retired (`MorphStructLawTests` + the retargeted law-form tests cover the
reader/writer identity); the ch77 reply replay + probe left production (`GameServer.cs` logs + breaks
on the trigger); `PawnSpawnTemplate` moved to the oracle. The two outside-the-probe sites closed as
planned: `StreamingStatusHex`/`AOC_SEND_H69_STATUS` DELETED with the push (the voice pair remains) and
`DesignDataNamePattern` DELETED (the profile name rides the wrapper BCI FString + the wB root chain).
25 dead `CommandLineArgs` members removed; `ConversionLedger` lists EMPTY + baseline 0;
`CaptureCertificationTests` = the permanent empty-set pin (capture arrays, decoder blobs, ledger 0/0).
Suite GameServer.Tests 650/5/0 + DocTests 9/9; stamp r106. ONE default-path live confirming run is owed
(docs/RUNBOOK-batch-r106.md) - the emission logic is the flipped-on r105b path by construction.""")
    old_p7 = "- **P7 \u2014 G5 certification.**"
    assert d.count(old_p7) == 1
    d = d.replace(old_p7, "- **P7 \u2014 G5 certification. CLOSED r106 (2026-11-21).**")
    wr(PL, d)
    print('PLAN updated')
else:
    print('SKIP PLAN (already applied)')

# ================= README =================
p = 'README.md'
d = rd(p)
old = "The default path emits ZERO captured content bits; captures live only in gate-0 rollback replays + test oracles until the G5 deletions |"
new = "The default path emits ZERO captured bits and the rollback machinery was DELETED at G5 (r106, 2026-11-21): captures live only as reader-side test oracles in `src/Aoc.GameServer.Tests/Oracle/` |"
if old in d:
    assert d.count(old) == 1
    wr(p, d.replace(old, new))
    print('README updated')
else:
    print('SKIP README')

# ================= parent AGENTS.md (CRLF) =================
AG = '../AGENTS.md'
d = open(AG, encoding='utf-8', newline='').read()
if 'Current state (2026-11-21, round 106):' not in d:
    def agrep(old, new):
        global d
        assert d.count(old) == 1, f'parent AGENTS anchor {old[:60]!r} count={d.count(old)}'
        d = d.replace(old, new)
    agrep("Current state (2026-11-21, round 105b):", "Current state (2026-11-21, round 106):")
    agrep("(G5; the G5-i\r\n  inventory pin shipped r105) are the named remainder, plus the long-standing cosmetic:",
          "(G5) CLOSED at r106 - the deletion batches shipped and production now holds zero\r\n  capture arrays / decoder blobs (`CaptureCertificationTests` is the permanent pin); one cosmetic remains:")
    agrep("banked as r106.", "banked as r107.")
    agrep("the r105/r105b batch (wrapper + G5-i cert + docs) pending user commit.",
          "r105/r105b = 709170d + docs 1f9f95b; G5/r106 (deletions + closed ledger + certification + docs) follows.")
    open(AG, 'w', encoding='utf-8', newline='').write(d)
    print('parent AGENTS updated')
else:
    print('SKIP parent AGENTS')

# ================= INDEX row (LF) =================
p = 'docs/INDEX.md'
d = rd(p)
if 'RUNBOOK-batch-r106' not in d:
    old = "| r105 batch runbook (G3c \u2014 the generative ch19 region wrapper, the last captured emission) \u2014 **LIVE A/B PASSED 2026-11-21, FLIPPED DEFAULT ON r105b: default-path emitted-captured = ZERO, G3 CLOSED** | `docs/RUNBOOK-batch-r105.md`"
    new = "| r106 batch runbook (G5 \u2014 rollback machinery DELETED, stamp r106) \u2014 **CONFIRMING RUN OWED: one DEFAULT-PATH run, no flags** | `docs/RUNBOOK-batch-r106.md` (the emission logic is the flipped-on r105b path by construction - this run confirms the sequencer rewiring + the deleted-gate sweep; PASS = in-world per the r105 checklist, error profile = baseline)\n" + old
    assert d.count(old) == 1
    wr(p, d.replace(old, new))
    print('INDEX updated')
else:
    print('SKIP INDEX')

# ================= RUNBOOK r106 =================
RUNBOOK = """# RUNBOOK \u2014 batch r106 (G5 CLOSED: confirm the rollback-deleted default path)

**What changed:** the entire G5 deletion program (STATUS round 106 + PLAN section G5 CLOSED). NO emission
logic changed: every deleted branch was the gate-OFF replay; the live path runs the same generative
writers it ran at r105b. What DID change: the sequencer call sites, the marker prints, 25 dead
command-line gates, the login cluster (h69 deleted - it was already OFF by default), and the ch77
ability trigger (its dead replay is gone).

**Build + stamp:**

```
dotnet build AOC-ROTP-CS.sln
dotnet run --project src/Aoc.Server
```

The first lines must include: `[HOST] BUILD STAMP: r106 (G5 - ...)`. A different stamp = stale host -
STOP and rebuild (the stale-host law).

**Run:** NO environment variables, NO command-line flags. Launcher -> login -> select your character
-> enter the world, exactly as the r105b run.

**PASS = the r105 checklist, all of it:**
1. World entered and STAYS; model correct; stat bar live; action bar populated; Quick Wit castable.
2. `ClientLogs/AOC.log` (save it next to `aoc_spawn_dump.txt`):
   - ch19 `Completed` at 29,638b (region) + the component window at 78,235b; storage windows
     13,338 / 15,652 / 18,694; the ch3 login cluster + every actor-open final at their law lengths
     (config windows 1,315 / 4,638; ch6 GameState Completed).
   - ZERO new error families vs the r105b baseline (known residuals: corrupted-packet retransmit
     early seqs, NodeAudio x4, PVP opt-in x1, tether reply_* x2). Specifically watch for ANY
     `ReceiveProperties` / `BunchIsError` / `ReadContentBlockPayload FAILED` / `ConnectionLost` line.
3. Console: the sequencer markers now print `GENERATIVE ... G5 unconditional` /
   `ch19 region-955 wrapper emitted GENERATIVE end-to-end` - no `spliced`/`captured replay`
   markers exist anymore.

**FAIL handling:** the only plausible r106 regressions are wiring bugs (a chSeq seed slip after the
marker changes, a bunch dropped by a rewritten emitter). Capture AOC.log + the console, note the
first failing channel/seq; the replay rollback does NOT exist - fix forward (the ratchet stays at 0).

**Verdict protocol:** PASS -> the r106 baseline is confirmed. Known cosmetic (pre-existing, NOT
r106): the 3D pawn nametag shows 'player' (banked r107).
"""
open('docs/RUNBOOK-batch-r106.md', 'w', encoding='utf-8', newline='').write(RUNBOOK)
print('RUNBOOK-batch-r106.md written')
print('DOCS ROUND 106b DONE')
