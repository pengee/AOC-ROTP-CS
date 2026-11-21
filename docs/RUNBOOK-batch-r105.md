# RUNBOOK — batch r105: the generative ch19 region wrapper (G3c — the last captured emission)

> **Status: DONE - LIVE A/B PASSED 2026-11-21 (ch19 864 completed 29,638b on-par with baseline, zero property-receive errors; 19 Error lines = known families only). FLIPPED DEFAULT ON at r105b; the default path emits ZERO captured content bits. The known cosmetic open item (3D pawn nametag = 'player', local PS.PlayerName) predates r105 and is banked as r106.** Original header: ONE gate: `AOC_CH19_WRAPPER_GENERATIVE=1`.
> With it ON the ch19 region-955 content (SNA + all 9 blocks) is emitted END-TO-END by
> `Ch19WrapperEmitter` from our session state — `AppearanceChainRegionProbe` is never read
> and the name-patch/bind-splice/guid-remap steps are all skipped (the wrapper carries the
> profile name and the bind block). This is the program's LAST live-path captured region
> (~2.3Kb of emitted-captured after r104d). PASS -> flip default ON (r105b) and the
> default-path emitted-captured reads ZERO; the probes then remain only as the ratchet
> measure + rollback until the G5 deletions.

## The law (decoded 2026-11-20, offline)

* TILE: `Debugging/output/g3c_wrapper_tile.md` (`G3cRegionWrapperTriageTests`) — SNA 487b +
  9 blocks tiling the region exactly.
* LEAF NAMES: `Debugging/output/v81b_walk_table_ch19_region.md` — the r96 v81b trace ALREADY
  contained the region's 10 HDR lines (`tot=29603`); `Debugging/v81b_parse_ch19_region.py`
  brackets them (no new live run was needed). root = AuthServerIDReplicated /
  ReplicatedMovement / RemoteRole / Owner / Role; BaseCharacterInfo = CharacterGuid x4 /
  CharacterName / CurrentBreathingTime; CombatInfo = bIsDead / PrimaryClassId.
* WIDTHS: `G3cWrapperLawTests` — anchored solver, exact tiling:
  root `[0][SIP1 u32=0][SIP7 Movement 117b][SIP8 RemoteRole 3b=1][SIP15 Owner PC-triple]
  [SIP16 Role 3b=4][SIP0]`; BCI `[0][SIP3..6 = the appearance-instance FGuid u32s
  (D8B2FE19/95FB4DF9/9B1E3958/6C2B2BD4 = the r94 alignment-rec2 pair)][SIP8 FString name]
  [SIP61 CurrentBreathingTime f32 30.0][SIP0]` (name lands at the r17 anchor +169 for the
  fixture name — verified); Combat `[0][SIP5 bIsDead=false][SIP23 PrimaryClassId i64
  0x000062CEC20F5679][SIP0]` (unique tiling). The ordinals are walk-chain SIPs; the CNTB
  next-ordinal law from the trace (idx+1) did NOT hold — the SIP sequence is wire truth.
* SNA: actor triple + pawn-CDO archetype + PersistentLevel + the spawn transform through
  `SpawnHeaderWriter.WriteSpawnTransformTail` — round-trip PROVEN bit-identical over the
  fixture window. The 117-bit ReplicatedMovement = the spawn-point constant (same epistemic
  status as r93's RootVisit1Value52 / r94's alignment records; a per-session spawn-position
  program would replace both from one source).

## Offline evidence (all green pre-run)

* `Ch19WrapperEmitterTests`: **W1 the capture-form swap = bit-identical to the probe**
  (all 29,350 bits; ELEVEN-SWAP style), W2 the session-form walks exact through
  `ContentBlockReader` with the minted triples (+ the bind block's class guid), W3 short /
  long names re-SIP correctly and the walk stays exact.
* The gate-OFF default path is byte-unchanged (full suite green).

## Run

1. `dotnet build AOC-ROTP-CS.sln`, restart the host, verify
   `[HOST] BUILD STAMP: r105 ...` before login (the standing rebuild law).
2. Start the host with `AOC_CH19_WRAPPER_GENERATIVE=1`. Everything else default — the
   r99b/r101b/r102b/r104d generative defaults unchanged, the tail untouched.
3. Use an XClient-created character (a store row with `CustomizationJson`) so the morph
   rides the M1 store path; a json-less row still boots (rung-2 struct window inside the
   generative envelope, provenance honest).
4. Login -> enter world -> LOOK AT THE FACE, read your own nametag, exercise as usual
   (bar, Quick Wit, move, ~60 s).

## Server-side confirms (host console)

- `[Sequencer] AOC_CH19_WRAPPER_GENERATIVE: the ch19 region-955 wrapper emitted GENERATIVE
  end-to-end (NNNNNb; morph NNNNNb M1-STORE; name '<name>')` — THE wrapper marker; its
  absence = the gate did not reach the host (stale host / wrong env).
- The OLD markers must be GONE: no `AOC_SYNTH_MORPH ... spliced`, no `AOC_PATCH_CHAR_NAME`,
  no `AOC_BIND_RESOURCE_STORAGE ... spliced` (the wrapper replaces all three).

## PASS = world alive (r99 checklist) + the face is the CREATED face + the nametag = your name

- ch19 must complete at its law length (~29,9xx b with a short name — it VARIES with the
  name length; that variation is the point, not a regression).
- The nametag above the pawn = the profile's CharacterName (the wrapper writes the FString
  directly — the r24 patch is bypassed).
- Baseline error profile (r104c run): BitsLeft partial-bunch family + PVP + NodeAudio +
  `outdated bunch` retransmits = known, NOT blockers.

**Hard fails to report verbatim (tail of AOC.log):** any `ReadContentBlockPayload FAILED` /
`BunchIsError` on ch19 right after the wrapper marker, a missing pawn body, or a dead face.

## Dispositions

- **PASS** -> **r105b: flip the gate DEFAULT ON**. STATUS round 105/105b, ledger rows
  (the region's EMITTED-captured -> 0), PLAN G3c CLOSED, README, memory. The probe fields
  stay until G5 (they are the ratchet measure + the W1 swap oracle + the no-json rung-2).
- **FAIL (framing/desync)** -> gate OFF (zero cost: the default path is the proven r104d
  build). Bisect from the W1 swap oracle: the swap proves every block EXCEPT anything the
  client resolves differently for minted ids (e.g. an unexpected outer resolution on a
  marker block) — each suspect is its own increment behind the same gate, NEVER a re-splice.
- **PARTIAL (world alive, cosmetic delta)** -> document like the ch6 markers; keep the flip
  decision per-delta.

Rollback ladder: `AOC_CH19_WRAPPER_GENERATIVE 0` (everything r104d) -> pre-r105 binary.
