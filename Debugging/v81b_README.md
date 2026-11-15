# v81b - walk-chain leaf capture (P6-c increment 3c instrument)

<!-- kept at Debugging/v81b_README.md (committed); output/ is gitignored -->

Purpose: ordered per-block LEAF tables (property FName + type case + node links + wire
count ordinals) for the four still-captured ch19 972-983 blocks (BaseCharacterInfo 3,015b /
Ability 14,038b / OwnerInfo 613b / Appearance 796b).

**Why v81b:** the v81 capture run (2026-11-15) proved the BURST FRAMING (HDR/PAY lines and
the WTYPE cases worked; leaf counts per HDR bracket matched the v80 table exactly: root 6 /
Alignment 1 / BaseChar 6 / Combat 1 / Ability 231 / Stats 0 / Owner 3 / Appearance 4 /
Resource 1), but the walker-internal lines logged garbage: x64dbg `{d:}` reads are
POINTER-SIZED (`.4`/`.2` suffixes silently ignored) and the entry-site BPs used IDA's
post-prologue stack offsets. v81b re-derives every site from verified register state and
masks qwords in the parser.

## Run recipe (one session, NO host flags)

1. Start the host normally (default gates; stamp r95b or later).
2. x64dbg (admin): launch/attach `AOCClient-Win64-Shipping.exe` before world entry
   (same timing as v80/v81).
3. Import breakpoints: `Debugging/x64_bp_setup_v81b_walk_ordinals.dd64`
   (8 breakpoints, all log-only, module `aocclient-win64-shipping.exe`).
4. Enter world, press Quick Wit once, play a few seconds, quit.
5. Save the x64dbg log (Log tab > right-click > Save all) as `ClientLogs/v81b_log.txt`.

## Decode

```
python -I Debugging/v81b_parse.py ClientLogs/v81b_log.txt
```

Writes `Debugging/output/v81b_walk_table.md` and prints the self-check: per-block LEAF counts
must equal the v80 table, and the PROVEN blocks' names should read plausibly (Alignment ->
the instance-map member; Combat -> the bool; root -> the state + self/PS/PC refs). If both
hold, the four unknown tables are directly usable for the typed emitters.

## What each V81B line is

| line | BP | meaning |
|---|---|---|
| `V81B BEGINPLAY` | 0x6A8D2C0 | session anchor |
| `V81B HDR` | 0x3F2C340 | content-block header; tot=78235 selects the window archive; the nine lines bracket the blocks |
| `V81B PAY` | 0x3F2DA40 | payload-read cross-check |
| `V81B WALK` | 0x44E6570 | walker entry per nesting level: idx/max at frame +18/+1C, exp at walkCtx+90, tot/pos via [walkCtx+8] |
| `V81B LEAF` | 0x44E6C47 | per-property leaf INSIDE sub_44E6B90 after resolution: nm=[rdi+8] FName (qword: idx low32, Number high32), cmd/nx/flag from the node (r14), pA/pB = archive position candidate forms (parser auto-selects) |
| `V81B WTYPE` | 0x44E6F1A | scalar type-selector case (fires only on the 26-case path - struct/container leaves skip it; Ability 231 leaves with 0 WTYPE is EXPECTED) |
| `V81B CNTA` | 0x44E674C | wire count read #1 result ([rbp+7F]) + node idx + pos/tot |
| `V81B CNTB` | 0x44E68F9 | wire count read #2 (seed-slot form) |

Verified formulas (RVA, module base 0; re-derived from the prologues in IDA session
95b786a8): walker r14=walkCtx/rcx, r15=frame/rdx, frame+18 idx, +1C max, +2C visits;
walkCtx+8 = archive PP (vtable slot 0x198 count reads; +A0 tot, +A8 pos); leaf rdi = cmdBase +
48*cmdIdx with FName at +8, r14 = &node (+8 next, +16 cmdIdx, +1C flag).

## Lessons encoded (x64dbg log-BP rules for future instruments)

1. `{d:EXPR}` is ALWAYS pointer-sized - never append `.4`/`.2` (they are ignored for the
   read width); mask widths in the parser instead.
2. Nested deref with a size (`[[a].2]`) is a syntax error (logs `???`).
3. Stack-argument offsets must be ENTRY-rsp based (`[rsp+0x20+8k]` for arg5+); IDA's
   displayed `[rsp+X]` is post-prologue - never copy them into an entry BP.
4. Put `tot` (archive identity) on EVERY line type, or attribution silently fails.
5. When a register is provably live at a mid-function site (compiler-verified from the
   disasm), prefer that site over entry-stack archaeology (the v81b LEAF @0x44E6C47 pattern).
