# r147 CELL-PATCH manual card — finish the RenF body (x64dbg lane)

**Why manual:** the v1.2.0 gate (`ClientMods/BodySync/VERSIONS.md`) requires a raw-memory scan/write
API for the mod to patch the cell itself. Audited 2026-12-21 against THIS install: UE4SS v4.0.0's
documented Lua surface (`ue4ss\Docs\lua-api\global-functions\` - full listing read) contains NO
raw-memory functions (no ReadMemory/WriteMemory/scan; the RCP mirror trick works only because the
mirror is anchored inside a UObject). DLL string scan agrees. Per the gate: no Lua hacks - this card.

**What we patch:** the in-memory copy of sec242 **rec1 (player row), cell9 (Renkai-Female)**:
current word `0x5429E5A50AFD0007` = a **KaeM clone** definition (the shipped wiring bug, see
`renf_body_finish_r147.md` VERDICT) -> write the game's own real-RenF def word
**`0x0000637CE709567A`** (verbatim copy from `output/r147_q1_map_framing.txt` - the word the game
itself wires at rec2/slot3 + rec12/slot3, so the lookup is proven-resolvable; NEVER tail-derive).

Runtime framing is PROVEN by attempt-4 itself (runtime cells == file framing): cell0 `62598D32567E`,
cell8 `62B1A23E5698`, cell9 keyed (materialized `5429E5A50AFD0000` in the rga), cell11 `62BB12A256C1`.

## Procedure (one boot, ~10 min; user-driven)

1. **Boot normally**: host + game, play RenKaiMage, reach the world. Let BodySync do its full
   attempt-4 dance (mirror write, VERDICT PASS, partial body visible). This also proves the store is
   loaded and live.
2. **Attach x64dbg** (attach to the running `AOCClient.exe`, NOT a fresh start - attaching at process
   start re-enters the UE4SS TLS/VEH noise documented in the root AGENTS.md). If first attach stalls:
   pause->run once settles it.
3. **Pattern search** (Ctrl+B in the CPU view supports whole-memory search; or the Memory map ->
   select all user-private committed regions -> search). Pattern = keyed word + its slot's type token
   glued (16 bytes, should be effectively unique; slot frame
   `[u64 def][u64 type 0x55A077F5C133D504][u32 rt][u32 pad]`):

   ```
   07 00 FD 0A A5 E5 29 54 04 D5 33 C1 F5 77 A0 55
   ```

4. **Validate each hit H** (expect 1..3: heap copy + a file-mapped view of CacheDB.dbc if the loader
   maps the file):
   - at `H-0xB4`:  `7E 56 32 8D 59 62 00 00`   (cell0 KaeM word, LE)
   - at `H-0xAC`:  type token `04 D5 33 C1 F5 77 A0 55` (cell0's slot middle u64)
   - at `H-0x14`:  `98 56 3E A2 B1 62 00 00`   (cell8, LE)
   - at `H+0x28`:  `C1 56 A2 12 BB 62 00 00`   (cell11, LE)
   - at `H+0xB4`:  `7A 56 5F 48 AF 61 00 00`   (rec1 self-id `0x000061AF485F567A` at rec+0x16F - the
     player row identity, and it IS the known map id `0x61AF485F`)
   If NO validated hit -> runtime framing differs (store transpiled at load) -> **stop**, report.
5. **Patch every validated H** (not the file-mapped view if the view is mapped COPY-on-write of the
   real file - if unsure whether a hit is the dbc file mapping, check the Memory map region backed by
   `CacheDB.dbc` and SKIP that one; the heap copy is what the resolver reads; if unsure which, patch
   the non-file-backed hits only, and as a second attempt patch all):
   the 8 bytes at H -> `7A 56 09 E7 7C 63 00 00`  (= `0x0000637CE709567A`, LE).
6. **Re-enter the world** (exit to character screen -> select RenKaiMage -> enter = same process,
   the proven re-resolve lane; the mod re-arms on the new component automatically). If the client
   re-entered within the SAME map instance and the rga does NOT change (selector caches per-process),
   a full client restart is REQUIRED with a re-patch before world-entry (do step 5 right AFTER login
   screen shows the character list - store is loaded early; pattern still finds it).
7. **Read-out**: the mod's `S5 APPLIED`/`HEARTBEAT` line should show rga `0x637CE709567A`-family
   (no longer `5429E5A50AFD...`), `AOC.log` keeps logging `MeshSet ... RenF Guid 0x5429E5A513B40001`,
   and EYES on the four regions: **head gender, lower torso, upper legs, wrists**.

## Expected outcomes (pre-declared)

| outcome | meaning | next |
|---|---|---|
| complete RenF female body | VERDICT confirmed; wiring bug was it | mod v1.3: replicate patch automatically ONLY if a future UE4SS build ships a memory API; otherwise this card is the permanent recipe (document in VERSIONS v1.2.0 as MANUAL-LANE PERMANENT) |
| female head + material thinness | real RenF record has 5 aux vs KaeM 18 (documented) | aux-completion dig (`E6BB11DB/E6BB127B` vs KaeM per-region families) - offline first |
| rga unchanged after validated patch | selector caches the word at process start | re-patch-then-first-entry lane (step 6b); if STILL unchanged: two-source model incomplete -> re-open from sub_5FFECF0 |
| crash after patch | patched a copy a third consumer validates | dump triage via `r146_dump_triage.py` (expect fault near the store consumer, NOT UE4SS+0xB0A64A) |

Fallback words (same slot, same procedure, one per boot): `0x5429E6EC55E00003` (complete Ren**M**
runtime - full male Renkai as "at least complete race" proof) / `0x5429E41083370002` (shared builtin).

**Send back**: whether validated hits were found (how many), the mod's rga line after re-entry, and
eyes-report on the four regions. That trio decides which row of the outcome table we're in.
