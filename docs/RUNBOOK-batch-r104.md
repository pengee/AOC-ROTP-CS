# RUNBOOK — batch r104: the generative M1 morph struct (the de-splice program's LAST live gate)

> **Status:** PENDING RUN. TWO gates, both default OFF: `AOC_SYNTH_MORPH=1` +
> `AOC_APPEARANCE_FROM_STORE=1`. Together they put the ch19 morph block's 26,950-bit payload
> on the RUNG-3 path: the ord-7 `FCharacterCustomizationSaveData` struct value written by the
> **M1 law** (`MorphBlockSynthesizer.WriteStructValue`) from the store's per-character
> `CustomizationJson` — ZERO captured bits in the entire morph block. This is the last
> live-path captured region (emitted debt ~29,350): a PASS + r104b flip lands the program at
> **0 emitted-captured bits**.
>
> Offline, the writer is already PROVEN bit-exact: decoding the genuine fixture window
> `[81..26942)` with `ReadStructValue` and re-emitting it reproduces the fixture's whole
> 26,950-bit payload bit-for-bit (`MorphStructLawTests`, 4/4). What the live run arbitrates
> is SEMANTICS the bits cannot see: the client applying a fully-present (not template-diffed)
> struct, the FName `number` lookup on morph names, and the unobserved helmet/cape
> present-form bits.

## Run

1. `dotnet build AOC-ROTP-CS.sln`, restart the host, verify
   `[HOST] BUILD STAMP: r104 ...` before login (standing rebuild law).
2. Start the host with BOTH flags: `AOC_SYNTH_MORPH=1 AOC_APPEARANCE_FROM_STORE=1`.
   Everything else default (the r99b/r101b/r102b generative defaults unchanged).
3. **The character matters**: the store row must carry `CustomizationJson` — that is written
   by the XClient `CreateCharacter` flow. Use a character CREATED through XClient (a store row
   without json falls back to the rung-2 captured struct and the run proves nothing — the
   console line below tells you which path shipped).
4. Login → enter world → LOOK AT THE FACE, then exercise as usual (bar, Quick Wit, move, ~60 s).

## Server-side confirms (host console)

- `[Sequencer] >> AOC_APPEARANCE_FROM_STORE armed: '<name>'s appearance rides the store's CustomizationJson (NNNN chars)`
- `[Sequencer] AOC_APPEARANCE_FROM_STORE: the morph block synthesized from the store's CustomizationJson (race=... gender=... class=... morphs=N decals=N)`
- `[Sequencer] AOC_SYNTH_MORPH: the synthetic morph block (NNNNNb, GENERATIVE M1 struct) spliced into the ch19 region (29,3xx b)`
  — **`GENERATIVE M1 struct` is the rung-3 marker**; `rung-2 captured struct slice` = the
  store json was absent/parsed-failed (invalid run — create the character via XClient first).

## PASS = world alive (r99 checklist) + the face is the CREATED face + no NEW error family

- **The discriminating check: the pawn's face/body reflects the character's creator settings**
  (skin hue/pigmentation, hair styles+colors, decals, the 83 morph sliders, body sections).
  Expect it to DIFFER from the baseline default path (which replays the FIXTURE character's
  struct = the old look) — a store-accurate face that is not the fixture face is the success
  signal, not a regression.
- The rest of ch19 (the SNA, the other 8 blocks, the bind, the name patch) is untouched code.
- Baseline error profile (r102b run): the BitsLeft partial-bunch family + PVP + NodeAudio
  lines + `outdated bunch` retransmits = known, NOT blockers.

**Watch items (the three unobserved-law edges, in order of likelihood):**
- **Morph sliders off / face "close but not exact"** → the FName `number` field: the wire entry
  carries `[i32 number]` and the mapper writes 0, while fixture entry 0 rode number 1
  (`Nose_Bridge_Hooked`). If specific sliders look unapplied, this is the first suspect.
- **Helmet/cape present-form bits**: only exercised if the json carries
  `bIsHelmetVisible`/`bIsCapeVisible`; the fixture rode both pres 0 and the present VALUE bit
  was never observed (we emit `[1][value]`).
- **Fully-present vs template-diffed presence**: the genuine server skipped members equal to
  the client template default; we emit every json field present. Semantically equivalent —
  if the client visibly misbehaves (template-reload artifacts), this is the suspect and the
  fix = a server-side template-diff (documented fallback, never a re-splice).

**Hard fails to report verbatim (tail of AOC.log):** any `ReadContentBlockPayload FAILED` /
ConnectionLost on ch19 right after the morph splice (would indict the window's framing — the
struct value + SIP envelope walk bit-exact offline, so suspect length/SIP arithmetic in
`ReplaceMorphBlockPayload` at the new payload size); any world-entry breakage.

## Dispositions

- **PASS** → **r104b: flip both gates DEFAULT ON**, STATUS rounds 104/104b, ledger
  ch19 row → CLOSED (morph block generative at the store path), PLAN
  `docs/plans/PLAN - Generative Emission Conversion.md` program CLOSED at **0 emitted-captured**
  (emitted debt ~29,350 → 0), AGENTS.md debt lines, memory. The captured region probe stays
  as the reader-side test oracle + the no-json fallback until the G5 rollback obligation.
- **PARTIAL (world alive, face wrong in specific ways)** → keep the gate ON, fix the named law
  edge (FName number = a mapper/writer increment behind the same gate), rerun. Each edge is
  its own increment; NEVER fall back to shipping the captured window "just for the mismatch".
- **FAIL (framing/connection)** → gate OFF; the struct re-encode is bit-exact offline, so
  suspect the splice geometry at non-fixture payload lengths (the store model's struct length
  ≠ 26,861 → the block SIP + fragment re-split are the suspects), bisect with a store json
  truncated to the fixture's member set.

Rollback ladder: `AOC_SYNTH_MORPH 0` (whole morph block replay) → pre-r104 host binary.
