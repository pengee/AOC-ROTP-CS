# RUNBOOK — batch r111/r111k: ch77 GAMEPLAY REPLY G2-2 CLOSED + G2-3 per-cast COOLDOWN REPLY (A/B)

## r120 (2026-12-08): G2-4 CLOSED — THE r119 ONE-CLOCK RUN PASSED LIVE (Quick Wit showed a TRUE 2-MINUTE cooldown); GENERATIVE FLIPPED DEFAULT ON; PROGRAM ENDS

**THE LIVE VERDICT (user, 2026-12-08, GENERATIVE=1 SECONDS=120, stamp r119):** the ability entered
cooldown and **displayed a true 2-minute cooldown** — the FIRST time the displayed countdown matched
the server-chosen duration. That is `end - clientNow == duration` landing in the SharedWorldClock
domain: the ONE-CLOCK LAW is confirmed as the fix, and every prior frozen/wrong display was the
pushed-clock SCALE being wrong (session-uptime vs the genuine world-uptime), never the mechanism.
ClientLogs/AOC.log (r119) VERIFIED CLEAN offline: **zero** fatal error families (no BunchIsError /
ConnectionLost / ReadContentBlockPayload FAILED / NetChecksumMismatch / Invalid replicated field /
Mismatch read across the whole session), 45 CooldownInst consumes across 3 casts, and the only
LogNetTraffic Errors are the SIX-line load-storm corrupt trio at +0 s (the documented r46 warm-up
corrupt-then-retransmit cycle, present on baseline too) — error profile = BASELINE.

**THE G2-4 SHIP (defaults → production):**
- **`AOC_CH77_GENERATIVE` FLIPPED DEFAULT ON** (NativeConnectSequencer:713 + the truth line). This is
  the ch77 design-actor identity window (r111e CLOSED-STABLE) + its cooldown carriers — nothing wider.
  **Kill-switch `AOC_CH77_GENERATIVE=0`** restores the exact pre-ch77 baseline.
- Clock default already `world` (r119); ClientSetTime push default already 120 s (r119); cooldown
  duration default is the design 8 s. **A PLAIN `dotnet run --project src/Aoc.Server` with ZERO args
  now produces server-authoritative ability cooldowns.**
- Truth-line pin extended: `EffectiveSettingsLine` now asserts GENERATIVE=True default; the
  GameplayActorEmitterTests header comment updated to "DEFAULT ON since G2-4".
- Stamp **r120**.

**PROGRAM STATE — ch77 GAMEPLAY REPLY COMPLETE:** G2-2 identity CLOSED (r111e); G2-3 per-cast
server-authoritative cooldown CLOSED (key law r113 + mechanism lockout r116/117 + clock domain
r119); G2-4 flip CLOSED (this round). The banked x64dbg read-BP arbiter is NOT NEEDED — the display
resolved without it. Remaining non-blocking backlog: the true Quick Wit design cooldown (8 s = the
client's native sweep, our best-known default; a real design-data value would only change SECONDS,
not any law) and the LOOKUP-KEY/other-bar-spells coverage (bar cooldown set = {Quick Wit} until the
design cooldown table lands). See the owner doc `docs/archive/PLAN - Gameplay Reply ch77.md`.

## r119 (2026-12-07): THE USER'S SECOND QUESTION EXCAVATED THE GENUINE CLOCK - ALL 8 ClientSetTime PAIRS DECODED FROM THE CAPTURE; ONE-CLOCK LAW SHIPPED (h260 + ch6 ord23 + cooldown doubles ride ONE SharedWorldClock at the genuine scale)

**THE QUESTION (user):** "do we know if the captured data used for replay contains any of this
data?" Two answers, both decisive.

**ANSWER 1 - THE CAPTURE CARRIES NO GENUINE COOLDOWN ROWS (verified):** a shape-scan of the capture
master **AOC-ROTP/fixtures/replay_data.bin** (29,010 packets, 7.77 MB - the YLPR container the
AOC-ROTP replay_inspect tool parses) found ZERO design-id-keyed double pairs, ZERO Quick Wit guid
(0x5429E58601CD0000) occurrences, and no CooldownInst fixture in fastarray_delta. The capture session
never entered an ability cooldown - which is exactly why this field has been guesswork since r111.

**ANSWER 2 - BUT IT CARRIES THE CLOCK ITSELF, COMPLETE AND DECODED:** the h260 value region is
[1b flag][f64 NewGameTime][1b flag][f64 NewSynchronizedTime] = 130 bits. A two-double bit-window
scan found ALL EIGHT pushes (ch3 bunch bit 252; pkts 23/5128/8807/12400/15994/19587/23179/26773):

| ts ms | NewGameTime | NewSynchronizedTime |
|-------|-------------|---------------------|
| 3 779 | 174 944 068.070 | 15 061 647.014 |
| 123 801 | 174 945 148.207 | 15 061 766.971 |
| 243 817 | 174 946 228.406 | 15 061 887.049 |
| 363 799 | 174 947 307.968 | 15 062 006.956 |
| 483 801 | 174 948 388.146 | 15 062 127.027 |
| 603 815 | 174 949 468.365 | 15 062 247.045 |
| 723 801 | 174 950 548.201 | 15 062 367.027 |
| 843 808 | 174 951 628.401 | 15 062 487.042 |

**THE LAWS:** (1) push period = **120.0 s EXACTLY** (r118's guessed 10 superseded); (2) sync =
**SERVER WORLD-UPTIME seconds** (~15.06e6 = 174 days of shard uptime), rate **exactly 1.0** - not
epoch, not boot, not session; (3) **game = 9.0 x sync + 39,389,244.94** (mean 8.9998 + sub-second
sim skew - NOT the ini 6.0). Cross-confirmed twice inside the capture: the ch6 GameState window
replicates a same-domain double (gamestate_ch6_window.bin @13957 = 15,055,990.515 -
ReplicatedWorldTimeSecondsDouble, ord 23) and the gameplay **StatInt32InstRep** rows embed a
sync stamp (15,061,647.568 - THE SAME SECOND as the login h260's 15,061,647.014). The genuine
server stamps EVERYTHING with this one clock.

**THE r118 LIVE VERDICT (from ClientLogs/AOC.log):** pushes SENT + PARSED (the 6-error corrupted
burst is the load-storm trio family at 02:09:47-48, matching the documented warm-up
corrupt-then-retransmit cycle, NOT the 10 s push cadence; no ch3 cursor collision - the spawn-route
flush seeds it before the pump starts). Yet the display stayed frozen at '2,784m'. So the client
did NOT pull its comparator toward our SESSION-UPTIME-scale pushes - consistent with it ignoring
implausible-scale clock claims or latching its first anchor. The one experiment never tried: the
GENUINE SCALE.

**THE r119 SHIP - ONE-CLOCK LAW (World/SharedWorldClock.cs):** sync = 15,000,000 + host-process
wall seconds (rate 1.0, genuine-family scale); game = 9.0 x sync + 39,389,244.9399627. Wired into
ALL THREE sites: h260 BuildSetTimeContent (x2 doubles), ch6 GameState ord 23 (default
BuildGenerative paths), and the cooldown clock DEFAULT RUNG **'world'** (AOC_CH77_COOLDOWN_CLOCK;
legacy bootwall/boot/sync/epoch/bracket/ladder rungs stay for A/B). Push period DEFAULT now 120 s
(knob override; 0/negative off). Cooldown ADD/REMOVE untouched otherwise; no margins on 'world'.
Pins: SharedWorldClockTests (4: period/rate/game-law fit vs the 8-pair table/clock consistency),
rewritten default-rung + SetTime-content + push-default tests. Suite GameServer **736/5/0**
(+4 pins, CONFIRMED full-suite), DocTests **9/9**. Stamp **r119**.

### THE RUN (yours)

```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=120
```

Defaults do the rest (CLOCK=world, push=120). Verify stamp **r119** + EFFECTIVE CLOCK=world. Cast
ONCE shortly after world entry, then again >130 s later. EXPECT: display near **'0,120m'** (the
bar's 'N,NNNm' minutes) and reset at 2 min - G2-4 CLOSED. **PLEASE PASTE THE
`[Sequencer] >> ClientSetTime PUSH r119 ...` LINES** (they confirm emission + show the pushed sync).
If the display is still frozen-scale-wrong DESPITE pushes at genuine scale, the comparator is
client-local for the cooldown path - next step is the banked x64dbg read-BP session (I drive,
software BPs only) as the one-shot arbiter, armed with this run's exact WireHex values.

## r118 (2026-12-07): THE USER NAMED THE MISSING MECHANISM - THE GENUINE REFRESHES THE SHARED CLOCK (fixture: h260 x8 on ch3); NEW KNOB PUSHES ClientSetTime PERIODICALLY

**THE QUESTION THAT REFRAMED THE BOARD (user):** "the client & server have a shared clock on
connection, yes? is that timer supposed to be updated, and are we doing that?" Grounded in the
fixture: the ch3 per-channel handle tally reads **h=260 x8 ClientSetTime** - the genuine re-pushed
the clock EIGHT times across the capture window. We have sent it exactly ONCE per session at login
since Phase D. The r117 anomaly (frozen comparator clock whose stale value the send-moment anchor
could not move: error ~unchanged at ~51.6k between runs) is EXACTLY what a never-refreshed sync
clock predicts - the client keeps the anchor it latched first; nothing updates it. Engine-side
corroboration: the same design exists in UE (GameState.ReplicatedWorldTimeSecondsDouble +
GetServerWorldTimeSeconds with the ServerWorldTimeSeconds UpdateFrequency/Delta cvars) - clock
sync IS a stream, not a one-shot.

**THE r118 SHIP:** knob **AOC_SETTIME_PUSH_SECONDS** (CLI, default 0/off). The post-spawn keepalive
pump (1 Hz) re-emits BuildSetTimeContent on ch3 every N seconds via ReliableDelivery +
NextReliableChSeq (the spawn-route flush already maintains the ch3 cursor). Each push RE-ANCHORS
the client's synchronized clock AND refreshes the bootwall model ATOMICALLY - BuildSetTimeContent
re-records LastSetTimeSyncSeconds + LastSetTimeBootWallSeconds at the same instant - so
cooldown-vs-clock comparisons use the FRESHEST value the client actually received. Pin:
SetTimePushSeconds_Defaults_0_And_The_Knob_Enables_r118. Stamp **r118**. Suite GameServer **732/5/0**
(+1 pin), DocTests 9/9.

### THE RUN (yours - the warm client is fine; the pushes should overwrite the stale clock)

```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=120 AOC_CH77_COOLDOWN_CLOCK=bootwall AOC_SETTIME_PUSH_SECONDS=10
```
Verify stamp **r118** + the `[Sequencer] >> ClientSetTime PUSH r118 (ch3 chSeq=... every=10s)` lines
appearing every ~10 s once the session is in-world (they start after the spawn burst). Wait ~30 s in
world (>=2 pushes landed), cast TWICE (>130 s apart). EXPECT: display **'0,120m'** (2 min in the bar's
'N,NNNm' format) and reset at ~2 min - G2-4. If it reads '0,8XXm' DESPITE the push lines: the client
does not re-anchor from ClientSetTime for the cooldown path -> the banked x64dbg read-BP session (I
drive) is the one-shot arbiter. Mid-session box sleep >10 s can still skew a display by the slept
span - re-cast after waking to confirm.

## r117 (2026-12-07): THE BOOTWALL RUN LANDED THE MECHANISM - enters cooldown, clears at EXACTLY 60 s; the '0,862m' display WAS the last error term (box sleep) - anchor now sampled at the h260 send

**THE r116 LIVE RESULT (2 casts, CLOCK=bootwall):** BOTH casts entered cooldown and reset at the 60 s
mark, display IDENTICAL both times '0,862m'. Decoded: the bar prints a zero-filled two-group format
'N,NNNm', so '0,862m' = 862 MINUTES (same rule as r115's true-438-min cast reading '0,438m' - the
decimal-seconds reading never fits the r115 cluster, integer minutes always does). Display remaining
= (end - C)/60 with end = C_model + 60 => **C_model ran 60*862 - 60 = 51,660 s ~ 14 h 21 m AHEAD of
the client's frozen clock.** Identity of the term: the client freezes (wall - QPC) ONCE at ITS process
launch; r116 sampled it at CAST time, eating every second the box slept in between (overnight - the
magnitude fits, and it was constant within the session because the box stayed awake). THE MECHANISM
IS OTHERWISE CONFIRMED: enter-on-ADD, frozen comparator clock, server REMOVE clears at duration.

**THE r117 SHIP:** PcPostOpenPropertyEmitter.BUILDSETTIMECONTENT now ALSO records
`LastSetTimeBootWallSeconds` = (UtcNow - TickCount64/1000) AT THE SEND; the `bootwall` rung uses the
RECORDED anchor (fallback to live only pre-login). The client launches, then pushes h260 within the
same awake window - send-vs-launch sleep ~ 0 while the session runs. Pin re-pinned in place
(Bootwall_Clock_..._r116 anchor-aware). Stamp **r117**. Suite GameServer **731/5/0**, DocTests 9/9.

**R117 LIVE (SECONDS=20):** enters cooldown, resets at exactly 20 s (mechanism re-proven at a second
duration), display '0,860m' = 860 min - the r117 anchor moved the error ~80 s only, NOT the 14 h
it targeted => the client's frozen clock did NOT anchor at today's h260 send (stale carry-in; prime
suspect = the client process up across server sessions). THE DECISIVE RE-RUN: QUIT THE CLIENT
PROCESS (cold start), relaunch, enter world, then the command below with SECONDS=120 - a launch-
anchored clock must display '0,120m' (2 min) and reset at ~2 min. Reads '0,8XXm' even cold = staleness
survives process restart -> banked x64dbg read-BP session (one-shot, I drive).

### THE RE-RUN (same command - this is G2-4)

```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60 AOC_CH77_COOLDOWN_CLOCK=bootwall
```
Verify stamp **r117**, cast twice (>70 s apart). EXPECT: display **'0,001m'** (= 1 minute in the
bar's format; small residual groups = sleep between client launch and login, harmless if minutes)
and the reset at ~60 s. Bonus datum if visible: whether the number counts down (C ticks) or holds
till the REMOVE (C frozen) - either is program-PASS. On PASS: `bootwall` becomes the DEFAULT clock
and the flip-policy cycle closes (G2-4 + program close-out).

## r116 (2026-12-06): THE LADDER CRACKED THE CLOCK - client cooldown-now = MACHINE BOOT WALL + our h260 sync push (FROZEN); new `bootwall` clock reproduces it server-side; ONE verification run left (G2-4)

**THE r115 VERDICT (user's 8-cast ladder run - textbook execution):** all 8 probes PAINTED and each
cleared at exactly 60 s (our scheduled REMOVE). The marker end= values + the displayed minutes solve
client-now INDEPENDENTLY per cast: C = end - 60*displayed-minutes:

| cast (backdate) | end (marker) | display | implied C |
|---|---|---|---|
| 1 (0, control) | 1796601068 | 11,432m (refit of the clipped '1,432') | 1795915148 |
| 2 (400k) | 1796201153 | 4,768m | 1795915074 |
| 4 (550k) | 1796051308 | 2,270m | 1795915108 |
| 5 (625k) | 1795976376 | 1,022m | 1795915057 |
| 6 (660k) | 1795941442 | 438m | 1795915163 |
| 7 (640k) | 1795961509 | 772m | 1795915189 |
| 8 (630k) | 1795971582 | 940m | 1795915183 |

SEVEN probes agree to **+-60 s: C = 1,795,915,0xx..1xx and FROZEN for the whole session** (the spread
carries no time trend). Identify it: UtcNow - TickCount64/1000 on this box = **machine boot
wall-time = 2026-11-28 ~21:40Z**, and C sits at that anchor PLUS a small offset = exactly **the sync
double our ClientSetTime h260 pushes at login** (session uptime at that instant). THE WHOLE r113/r114
'K-SAGA' DECODES: K = machine uptime - anchor, advancing only while the box is AWAKE (the
4.63 h-grew-in-11-h was sleep), which is why no wall/epoch/boot domain ever matched. (OPEN, not
blocking: cast 3 (bd 700k) painted with end ~14k BELOW the cluster - its clipped digits '9,770m' did
not solve onto C; treated as a read/truncation artifact, revisit only if bootwall misses.)

**THE r116 SHIP:** clock mode **`bootwall`**: C_model = (UtcNow - TickCount64/1000) +
PcPostOpenPropertyEmitter.LastSetTimeSyncSeconds (the h260 push value now RECORDED at emission -
both terms server-side, same box as the client; no margin: start never gates the paint, and the
display should land ON the duration). Pin: Bootwall_Clock_Is_BootWall_Plus_The_Pushed_SetTime_Sync_r116.
Stamp **r116**; default stays `boot` until the live PASS flips it (G2-4). Suite GameServer **731/5/0**
(+1 pin), DocTests 9/9.

### THE FINAL VERIFICATION RUN (yours - two casts decide G2-4)

```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60 AOC_CH77_COOLDOWN_CLOCK=bootwall
```
Verify stamp **r116** + `EFFECTIVE COOLDOWN: ... CLOCK=bootwall`, enter world, cast TWICE (>70 s
apart). **PASS = the bar reads ~`1m` (NOT a wall of digits, NOT 10k) and the spell returns to ready
at ~60 s.** Then the default flips to `bootwall` and the close-out ships (STATUS/PLAN/memory) - G2-4
closes the ch77 cooldown program. If the display is stable-but-not-1m, paste the marker lines: the
offset between display and 60 s IS the model's error term (one knob's worth, no new theories). If the
bar clears itself BEFORE the 60.2 s REMOVE line, note that too - the frozen-C still ticks at some
rate (bonus datum, not required).

## r115 (2026-12-06): REGROUP - THE BAR'S DIGITS ARE RETIRED AS EVIDENCE; THE PROBE LADDER BISECTS THE CLIENT CLOCK WITH PAINT/NO-PAINT ONLY (one session, 8 casts, no debugger) — CLOSED BY r116: the ladder FOUND the clock

**CAST 5 RESULT (r114e, CLOCK=boot PROVEN on the server):** nothing painted. Boot ELIMINATED - the
sixth domain tried under the working key (pipeline again perfect: consumed +18 ms, zero real errors).
HONEST LEDGER (the user's call to regroup, accepted): five live rounds (r114..r114e) burned bar-text
readings against shifting offline models; the digits are CLIPPED and transcribed, the anchor re-seats
per session, and the r114d "8-digit" reinterpretation was itself wrong (cast 1's tail `0,382` fits
`10,382` exactly). The ONE signal that never lies is **PAINTS vs NOT** - a single comparison of
client-now C against our end. (Also banked from re-reading the matrix: casts 1-3 painted with
epoch windows whose START was far ABOVE C - so the paint gate is end-vs-C only; start can be pinned
to 0 forever.)

**MODEL-FREE MEASUREMENT (the ladder, clock `ladder`):** start = 0 always; the Nth cast emits
`end = epoch_now - table[N]` (computed at emission). Since PAINT <=> C < end, the paint set is
MONOTONE in the backdate: **max painted backdate < K = epoch - C < min unpainted backdate** - the
Y/N sequence BOUNDS K directly, zero arithmetic against rendered numbers, immune to clipping. Default
table (coarse-to-fine over the cast 1-3 anchor zone): `0, 400000, 700000, 550000, 625000, 660000,
640000, 630000`. Probe 0 (backdate 0) is the CONTROL (casts 1-3 painted at end ~ epoch - it MUST
paint; if it doesn't, abort + report - the session/key regressed). Round 2 if K lands outside the
grid needs NO rebuild: `AOC_CH77_COOLDOWN_LADDER=0,600000,620000,...` (single token).

**THE RUN (yours - one world entry, 8 casts, ~9 minutes):**
```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60 AOC_CH77_COOLDOWN_CLOCK=ladder
```
Verify stamp **r115** + `EFFECTIVE COOLDOWN: ... CLOCK=ladder ... SECONDS=60`. Then CAST EIGHT TIMES,
**at least 70 s apart** (each row self-clears via the scheduled REMOVE at 60.2 s - the next cast
probes fresh). Per cast report just: **DID IT GO GREY? Y/N** (a wall of clipped digits still counts
as Y - engagement only). Paste the eight `COOLDOWN ADD GENERATIVE r113` marker lines from the server
console if convenient (they print each probe's end=). The pattern + the marker end values bound K
within ~10k; the FOLLOW-UP cast then emits end = C + 60 -> a REAL ~1-minute sweep = G2-4. Stamp
r115. Suite GameServer **730/5/0** (+1 ladder pin), DocTests 9/9.

## r114e (2026-12-06): CAST 4 ELIMINATES THE SYNC DOMAIN — SURVIVING MODEL = MACHINE BOOT SECONDS; RE-TEST IT UNDER THE WORKING KEY (r111j's boot death was measured guid-keyed = INERT) — CAST 5 ELIMINATED BOOT TOO (see r115)

**CAST 4 RESULT (r114d, params PROVEN again: `CLOCK=sync EPOCH_OFFSET=0` in the truth lines):** the
spell NEVER entered cooldown — the sync window `[~uptime, +60]` painted NOTHING. Clean elimination,
and the matrix now has ONE survivor. ALL FOUR ABILITYID-KEYED CASTS (the only rounds with a live key;
every r111i-l verdict ran guid-keyed = INERT and is MOOT) fit `client cooldown-now ~= MACHINE BOOT
SECONDS` (UE's `FPlatformTime::Seconds` = QPC since boot; this box: ~622k s, booted ~Nov 29):

| round | window | boot-C prediction | OBSERVED |
|---|---|---|---|
| r113-B, casts 1-3 | epoch `[1.796e9, +60]` | `C < end` -> PAINT, display (end-C)/60 ~ 29.9 MILLION min (clipped 8 digits) | painted, clipped 8-digit tails; offset shifts invisible (stays 8 digits) ✓ |
| cast 4 | sync `[~200, +260]` | `C >> end` -> instantly expired, NOTHING | nothing ✓ |
| r113-A | bracket `[0, 1e19]` | inside forever -> paint until REMOVE | painted, cleared on our REMOVE ✓ |

**THE SHIP (r114e):** default clock `sync` -> **`boot`** (Environment.TickCount64/1000 - same machine
as the client, same origin as `FPlatformTime::Seconds`), PLUS `WindowEntryMarginSeconds = 10`: the
boot/sync window start is backdated 10 s so the receipt instant can never read "not started yet"
(r111o law; costs display precision only — a 60 s sweep reads ~50 s). `sync` stays an explicit rung.
Pins re-pinned in place: `SyncNowSeconds_Defaults_To_Boot_Seconds_r114e_And_Sync_Explicit_Rung_Honors_The_Margin`
+ `CLOCK=boot` in `EffectiveSettingsLine_...`. Stamp **r114e**. Suite GameServer **729/5/0** (unchanged - pins re-pinned in place), DocTests 9/9.

### THE BOOT-DISCRIMINATOR RUN (yours — one cast, three-way verdict)

```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60
```
Verify `BUILD STAMP: r114e` + `EFFECTIVE COOLDOWN: ... CLOCK=boot ... EPOCH_OFFSET=0`, cast once,
report:
1. **~`0,833m`/`50s`-ish small number, TICKING, ready at ~50-60 s** = BOOT IS THE DOMAIN -> the
   cooldown is fully SERVER-DRIVEN in the client's comparator clock -> G2-4 (default ON + close-out).
   BONUS datum: does it clear on its own ~50 s (client expiry `bExpiredOnClient` flipping - first
   time EVER) or only at our 60.2 s REMOVE line?
2. **Clipped wall of digits again** = C exceeds boot (filetime scales) — the r111l ladder reopens NOW
   THAT THE KEY IS VALID: next rung `AOC_CH77_COOLDOWN_CLOCK=filetime_ms`.
3. **Still nothing** = C is BELOW the boot window start (the margin lost) — report verbatim, the
   window semantics get one careful revisit (e.g. end-only paint).

## r114d (2026-12-06): THE CLOCK DOMAIN ROOT-CAUSED — COOLDOWN DOUBLES NOW RIDE OUR OWN CLIENTSETTIME CLOCK (default `sync`); THE EPOCH/EPOCH_OFFSET CHASE IS RETIRED — CAST 4 ELIMINATED `sync` (see r114e); the epoch-gap insight STANDS

**CAST 3 RESULT (r114c, all three params PROVEN on the server process):** the truth lines read
`CMDLINE: ...AOC.Server.dll AOC_CH77_GENERATIVE TRUE AOC_CH77_COOLDOWN_SECONDS 60
AOC_CH77_COOLDOWN_EPOCH_OFFSET 639540` + `EFFECTIVE COOLDOWN: ... SECONDS=60.0 EPOCH_OFFSET=639540`
— the cast-2 "wrong process" theory is DEAD, the knob applied — yet the bar again displayed a
CLIPPED "?0,438m" (user). The digit-forensics program is EXHAUSTED and hereby closed.

**THE INSIGHT THAT ENDS IT (offline):** the container clips the LEADING digits, and we kept reading
the number as if only ONE digit were clipped ("0,438m" ≈ 10,438m). The user's own words: "the first
part of the number is cutoff because it doesn't fit". An **8-digit** value like `19,284,438m` displays
its last ~6 glyphs — `4,438m`/`0,438m`-ish — exactly the reported shape. Re-fitting ALL THREE casts as
8-digit epoch-domain predictions: remaining = (epoch_end − C)/60 ≈ 19–30 MILLION minutes with
C ≈ small — consistent with the clipped 5+-digit readings within transcription error, whereas the
"K ≈ 620k min, offset-invariant" reading never converged. **C ≈ small is not a coincidence: the
client's `GetSynchronizedTimeSeconds` IS OUR OWN push** — `ClientSetTime` (h260, `BuildSetTimeContent`,
generative since r63) sends `sync = session uptime seconds` (the genuine fixture's value 15,061,647
is the same DOMAIN: a world-uptime count, never wall-clock) and the ch6 GameState clock shares the
source. Our cooldown rows rode Unix-epoch doubles the whole time: every "K" was the gap between our
TWO OWN pushes, re-anchored at every host restart — unmodelable by construction, which is why no
offset ever behaved.

**THE r114d SHIP:** `AOC_CH77_COOLDOWN_CLOCK` DEFAULT FLIPPED `epoch` -> **`sync`**: start =
`PcPostOpenPropertyEmitter.SessionUptimeSeconds` (the identical source the h260 push reads),
end = start + duration, seconds-scale. `EPOCH_OFFSET` RETIRED (knob kept for explicit epoch-rung
diagnostics; default 0). epoch/boot/filetime*/bracket remain explicit rungs. Also per user feedback:
**the build stamp is compact again** (one line; history lives in STATUS). Stamp **r114d**. Suite
GameServer **<fill>** (+0 test-count: two clock tests re-pinned in place:
`SyncNowSeconds_Defaults_To_The_ClientSetTime_Sync_Domain_r114d` + the sync-scale offset arm),
DocTests 9/9.

### THE VERIFICATION RUN (yours — this is the G2-4 evidence run; NO offset, NO clock arg)

```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60
```
Verify at startup: `[HOST] BUILD STAMP: r114d` and `EFFECTIVE COOLDOWN: ... CLOCK=sync ...
EPOCH_OFFSET=0`. Enter world, cast Quick Wit, then OBSERVE AND REPORT:
1. **Does the number read ~`1m`** (small — NOT a clipped wall of digits)?
2. **Does it TICK DOWN in real time?**
3. **Does the spell become ready at ~60 s** (client expiry and/or our REMOVE at 60.2 s)?
PASS (all three) = the sweep is server-DRIVEN in the client's own clock domain — G2-4 (flip default
ON + close-out) opens. If it PAINTS but sits STATIC at ~1m and never clears, the sweep advances on a
different per-frame clock — report, that pins the remaining half. If it STILL shows a wall of digits,
report the EFFECTIVE line + the display verbatim — then the domain is neither sync nor epoch and the
next instrument is the banked x64dbg read-BP on the CooldownSynchronizedEndTime field.

## r114c (2026-12-06): CAST 2 CONSUMED CLEAN BUT UNCALIBRATED — THE PARAMETERS MUST SIT ON THE *SERVER* PROCESS, AND THE TRUTH LINES PROVE IT — SUPERSEDED by r114d (the offset chase itself was the wrong model)

**CAST 2 RESULT (2026-12-06 17:21Z, r114b, logs mined from `ClientLogs/AOC.log`):** the row pipeline
was PERFECT again - `Sent RPC ... ServerTriggerAbility [76.6 bytes]` 17:21:00.530Z -> +16 ms
`FastArrayDeltaSerialize for CooldownInst` (both carriers) + `Items.Num: 1` + ZERO `Mismatch read`.
But the bar STILL displayed a clipped 5+-digit number ("?0,660m"). The arithmetic is decisive:
with the offset applied the display must be `(K2 - 622,860 + 60)/60 = ~279m` (no clipping); the
observed 10,660m equals the UN-SHIFTED `K2 + duration` (K2 = 639,540 s). => **`EPOCH_OFFSET` never
reached the server process.** (`GENERATIVE` evidently still reaches it - most plausibly a stale env
leak in the console profile, which also explains why "it worked" while the offset died. NOTE: K grew
16,680 s over 11.0 h of real time between casts - the anchor does NOT tick 1:1 with wall time, so
ALWAYS re-read M in the current session before computing the offset; within a few minutes it is
stable enough.)

**THE ROOT-CAUSE CLASS + FIX (r114c SHIPPED):** "did my parameters arrive?" was invisible from the
bar. The host now prints two TRUTH LINES at startup:
- `[HOST] CMDLINE: <exact process command line>` - args on the WRONG process (e.g. the game
  launcher's client args) simply do not appear here.
- `[HOST] EFFECTIVE COOLDOWN: GENERATIVE=.. SECONDS=.. CLOCK=.. KEY=.. REMOVE=.. EPOCH_OFFSET=..` -
  the RESOLVED set after CLI > env > default, so leaks show up too. Test pin:
  `EffectiveSettingsLine_Reflects_The_Resolved_Knobs_r114c`. Suite GameServer **729/5/0**
  (728 baseline + 1), DocTests 9/9. Stamp **r114c**.

### THE CALIBRATION RUN, r114c EDITION (the knobs belong to the SERVER, not the client!)

The launcher's client command line has a DIFFERENT process - the server never sees its args. Start
the server itself with them (both spellings work; `--` separates dotnet's own args):
```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60 AOC_CH77_COOLDOWN_EPOCH_OFFSET=<N>
```
**FIRST four lines to verify (paste them with your next report):**
1. `[HOST] BUILD STAMP: r114c`
2. `[HOST] CMDLINE:` - must contain ALL THREE `AOC_CH77_*` tokens
3. `[HOST] EFFECTIVE COOLDOWN:` - must read `GENERATIVE=True SECONDS=60.0 CLOCK=epoch KEY=abilityId EPOCH_OFFSET=<N>`
Then enter world + cast:
- Display ~1m (or a small D) clearing on schedule = calibration converging:
  iterate `new_offset = current_offset + D*60 - 60` (D = the displayed minutes you can READ; ignore
  clipped leading digits only while D is single/double-digit).
- Display clipped ~10k again with EFFECTIVE showing EPOCH_OFFSET=622860 = K re-anchored at world
  entry: recast ONCE more in the same session (or re-read M with offset 0 first, same session, then
  restart server with offset = M*60-60).
- No cooldown painted at all = report immediately (that would now contradict everything - key law).

## r114 (2026-12-05): THE KEY IS CLOSED (P1 = DESIGN ABILITYID) — the CLOCK is the last unknown (self-calibrating OFFSET) + PARAMETERS UNIFIED ONTO THE COMMAND LINE

**THE r113 VERDICTS (user, three legs, no logs).** B (AbilityId key + epoch + 60 s): cooldown displayed
"9644m", never returned to ready (nobody waited the 60.2 s REMOVE). A (AbilityId key + bracket):
cooldown painted ("7968m" - bracket LENGTH is meaningless by design) and returned to ready AFTER 8 s =
**our REMOVE**. C (guid key + bracket): nothing.

- **KEY LAW CLOSED: the client consumes Cooldowns rows keyed by the CLIENT'S OWN DESIGN ABILITYID
  (`0x5429E58601CD0000`). Our ADD paints the bar and our REMOVE clears it - the FULL server-driven
  lifecycle works.** Runtime-guid-keyed rows are INERT (C + the r111q guid-keyed bracket = two
  witnesses; even if C's session missed the BC730FF1 grep and emitted nothing, A alone clinches P1).
- **THE CLOCK FINDING:** displayed_remaining = our_end − client_now. B: end = epoch + 60 s displayed
  9644m ⇒ client_now ≈ epoch − K, K = 9644·60 − 60 = 578,580 s ≈ 6.7 days - fits the client's
  synchronized clock being anchored BELOW Unix epoch (e.g. machine-boot epoch; displayed = uptime +
  duration). A's "7968m" is meaningless-garbage from the 1e19 window - the ENGAGEMENT evidence is the
  8 s hold + REMOVE-clear. Every earlier "clock domain" verdict was measured under the inert guid key
  and is moot.

**THE r114 SHIP:**
1. **PARAMETER UNIFICATION (user request):** every ch77 cooldown knob is now a COMMAND-LINE ARG -
   `GetCommandLineArg` reads `"NAME value"` pairs with precedence **CLI > env > default** (env fallback
   retained so historical runbook lines still work - but NOTHING has to be SET in the console anymore,
   no more fresh-console discipline). New `CommandLineArgs` entries: `AOC_CH77_COOLDOWN_SECONDS`,
   `AOC_CH77_COOLDOWN_CLOCK`, `AOC_CH77_COOLDOWN_KEY`, `AOC_CH77_COOLDOWN_REMOVE`,
   `AOC_CH77_COOLDOWN_EPOCH_OFFSET` (GENERATIVE already was CLI). Every active arg echoes at startup
   as `[HOST] <NAME> -> <value>` - built-in run logging.
2. **`AOC_CH77_COOLDOWN_EPOCH_OFFSET` (seconds):** SyncStart/End -= offset (scaled by the clock domain;
   bracket mode unaffected). Self-calibration: cast 1 at offset 0 READS the error off the bar; cast 2
   with offset = displayed_minutes·60 − duration lands the window on the client clock.
   Pins: `EpochOffsetSeconds_Defaults_0_Shifts_The_Sync_Clock_Bracket_Ignores_r114`,
   `CooldownSeconds_Defaults_To_8_And_The_Knob_Overrides_r112_r114` (renamed, now calls
   `CooldownSeconds()`). Stamp r114. Suite: GameServer **727/5/0** (726 baseline + 1), DocTests 9/9.

### THE CALIBRATION RUN (yours; two server starts, NO env vars anywhere)

Start (dotnet passes everything after `--`):
```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE 1 AOC_CH77_COOLDOWN_SECONDS 60
```
Stamp must read `r114`, and the echo `[HOST] AOC_CH77_COOLDOWN_SECONDS -> 60` must appear.

- **CAST 1 RESULT (2026-12-06 06:20Z, log-CONFIRMED, stamp r114):** the client log (`ClientLogs/AOC.log`)
  closes the loop end-to-end: `Sent RPC ... ServerTriggerAbility [76.6 bytes]` at 06:20:56.567Z ->
  **+17 ms** `FastArrayDeltaSerialize for CooldownInst` (both carriers) +
  `Recreating Items map. Struct: CooldownInst, Items.Num: 1` + **ZERO** `Mismatch read`. The bar showed
  "?0,382m" with the leading digit CLIPPED by the container = **10,382 m** (622,920 s vs r113 Leg B's
  9644 m): the display = K + duration with K growing between sessions (anchor identity still empirical -
  boot-epoch fits best, but the calibration does NOT depend on knowing it).
  => **offset = 10,382·60 − 60 = 622,860** - and cast 2 ITERATES if K moved again (rule below).
- **Cast 2 - the `<M*60-60>` in the instruction above was a FORMULA PLACEHOLDER (my fault) - pass the
  NUMBER.** r114b now also accepts the natural single-token `NAME=value` spelling (pair form still
  works; stamp must read `r114b`; re-read the bar's CURRENT M right before starting if significant time
  has passed):
```
dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60 AOC_CH77_COOLDOWN_EPOCH_OFFSET=622860
```
  PROOF the value landed: the startup echo `[HOST] AOC_CH77_COOLDOWN_EPOCH_OFFSET -> 622860`
  (an unparsed value silently defaults to 0 = the old ~10k display; always check the echo lines).
- **Cast 2 verdict:** cooldown shows ~1m and clears on schedule (our 60.2 s REMOVE) = **SERVER-
  AUTHORITATIVE COOLDOWN ACHIEVED** -> G2-4 (default-ON at the real 8 s duration + close-out).
  Still ~10k or any D minutes = K drifted; iterate - new offset = previous offset + D·60 − 60
  (converges in 1-2 steps). 8 s = prediction drives after all.

Paste: the displayed number (and the `[HOST]` echo lines); the client log needs no special capture
(`ClientLogs/AOC.log` is written anyway and I can mine it). Note the ADD marker label still prints
`COOLDOWN ADD GENERATIVE r113 (...)` - label lag; the `[HOST] BUILD STAMP: r114b` line is the law.

## r113 (2026-12-04): THE r112 RUN STILL MEASURED THE OLD KEY — SHADOWING + SESSION-VARIABLE GUIDS (priority invert; the key NOW gets tested)

**THE RESULT (user, both r112 legs): spell never entered cooldown.** The server console shows every cast
caught by the OLD r29 detector (`<< ** ServerTriggerAbility ... abilityGuid=0x3EF01A9DF10F73BC`) and both
legs emitted `COOLDOWN ADD GENERATIVE r112 (key=0x3EF01A9DF10F73BC designGuid ...)` - **the new r112
AbilityId path NEVER RAN**: the guid loop matched first and the `!emittedCooldown` guard silenced it.
**The AbilityId-key hypothesis is STILL untested.** The r112 result is simply: runtime-guid key +
epoch-seconds clock + (8 s | 60 s) -> no sweep (a valid epoch-seconds elimination *under the guid key*,
and consistent with a client clock at ms-scale treating the window as expired).

**THE NEW LAWS (pinned offline from the verbatim hex, `RealBarCast_Carries_Both_Ids_And_Runtime_Guid_Is_SessionVariable_r113`):**
1. **COEXISTENCE** - a real bar cast carries BOTH ids in the same 613-bit bunch: the runtime ability guid
   at **byte 12** AND the design AbilityId `0x5429E58601CD0000` at **byte 21** (instance dword at 29; the
   3->5->7->9->11 step law re-confirmed deep in the session). The two "trigger-id forms" are NOT disjoint -
   the r112 decode read only a session where the guid differed.
2. **SESSION-VARIABILITY** - that byte-12 guid's LOW DWORD IS PER-SESSION: `0x3EF01A9C230AB47C` in the
   earlier client-log capture vs `0x3EF01A9DF10F73BC` in the r112 session (the r29f "per-weapon, re-arm"
   note was really per-session). Consequences: the hard-coded `BC 73 0F F1` grep is session-fragile, AND
   when the family DOES match, the r29 detector echoed the guid **the client itself sent** - so r111i-l
   and r112 rows were correctly keyed **under the runtime-guid hypothesis (P2)**; their clock verdicts may
   still stand. The P1 (design AbilityId) hypothesis - r112's actual bet - has NEVER been exercised.
   The two keying hypotheses are now ONE ENV APART and bracket mode arbitrates engagement for each.

**THE r113 SHIP:**
- `GameServer.cs` - **PRIORITY INVERT**: `TryDetectBarTriggerAbilityId` checked FIRST (the stable id);
  the BC730FF1 loop is the FALLBACK for guid-only bunches (437-bit first-press form). Marker line is now
  `COOLDOWN ADD GENERATIVE r113 (key=0x5429E58601CD0000 abilityId ...)` - proof the new path ran.
- `AOC_CH77_COOLDOWN_KEY=guid` - forces the key back to the runtime-guid path even when the design id is
  present (Leg C below, zero code change).
- Tests: +2 pins (coexistence/session-variability + the env override); the stale
  `..._Disjoint_From_GuidFamily` name retired (coexistence falsified it). Suite GameServer **726/5/0**
  (724 baseline + 2), DocTests 9/9.

### THE RUN (yours; fresh console per leg; NEVER leak `AOC_CH77_COOLDOWN_*` between runs)

Stamp check: first line must read `[HOST] BUILD STAMP: r113`.

- **Leg B (authority) - do FIRST.** `AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60`
  Enter world, press '1' once. PROOF line: `key=0x5429E58601CD0000 abilityId` (if it says
  `designGuid`, you are on a stale host - rebuild).
  - Bar counts 60 -> 0 = **SERVER AUTHORITY ACHIEVED** (P1 right + epoch clock right) -> G2-4 (flip
    default ON at the real duration).
  - Bar sweeps 8 s = our row coexists but native prediction drives it (pivot to the prediction law).
  - Nothing = go Leg A.
- **Leg A (engagement).** fresh console `AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_CLOCK=bracket`
  Cast once. The row = window [0, 1e19) - contains ANY client clock; sweep LENGTH is meaningless here,
  ENGAGEMENT is the whole question.
  - Bar grays / ring stuck at max = **the consumer DOES evaluate our AbilityId-keyed rows** -> the domain
    is merely unknown; next round = bracket-halving (env-only) to bound it.
  - Nothing -> **Leg C**: fresh console `AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_CLOCK=bracket
    AOC_CH77_COOLDOWN_KEY=guid` - engagement under the runtime-guid key (P2).
    - C engages, A does not = the key IS the session runtime guid -> Leg D = guid key +
      `AOC_CH77_COOLDOWN_SECONDS=60` (epoch clock) to confirm the domain under P2.
    - NEITHER A nor C engages = replicated Cooldowns rows NEVER drive the bar with both candidate keys
      correct-by-echo -> CLOSE Q3 client-local (the earlier fork's other branch) + retire the instrument.

Paste per leg: the `ServerTriggerAbility` lines, the `COOLDOWN ADD GENERATIVE r113 (...)` lines (they
carry key + clock values verbatim), and what the bar did. If handy, the CLIENT log lines around the cast
(`ClientLogs/AOC.log`): `Cooldowns` / `Mismatch read` / `FastArrayDeltaSerialize` / `LogNetFastTArray`
`New. ID:` / `Changed.` - consumption proof separates "wrong key" from "row never read".

**r113 LIVE VERDICT (2026-12-05, user, three legs, no logs pasted):** B (AbilityId + epoch + 60 s):
cooldown displayed "9644m", never returned to ready (the 60.2 s REMOVE was surely not waited out).
A (AbilityId + bracket): cooldown displayed "7968m" (bracket length is meaningless BY DESIGN) and
returned to ready AFTER 8 SECONDS = our REMOVE. C (guid key + bracket): nothing. VERDICTS: **(1) KEY
LAW CLOSED - the client's Cooldowns array is keyed by the client's OWN DESIGN AbilityId
(0x5429E58601CD0000): our rows PAINT the bar and our REMOVE CLEARS it (full server-driven lifecycle!);
runtime-guid-keyed rows are INERT** (C + the r111q guid-keyed bracket = two witnesses; even if C's
session missed the BC730FF1 grep and emitted nothing, A alone clinches P1 engagement). **(2) CLOCK =
the only unknown: displayed_remaining = our_end - client_now; B's 9644m for end=epoch+60 puts
client_now ~9643 min BELOW Unix epoch (fits a boot-epoch anchor: displayed = uptime + duration).
=> r114 self-calibrating AOC_CH77_COOLDOWN_EPOCH_OFFSET - see the r114 section above.**

<!-- SUPERSEDED 2026-12-04 by r113: the r112 section's "F10F73BC ABSENT at every bit offset" and
"disjoint forms" claims were CAPTURE-SPECIFIC - a real bar cast carries the runtime guid at byte 12 too,
and that guid is per-session-variable (low dword). The emission-priority design in r112 let the guid
path shadow the AbilityId path, so the r112 live run never tested the key swap. The decode (AbilityId
0x5429E58601CD0000 @byte21, instance step-2 law) and the CORRECTION (server never silent) STAND. -->

## r112 (2026-12-04): THE SERVER WAS NEVER SILENT — DETECTOR BLINDNESS, and the WRONG COOLDOWN KEY (CORRECTION + FIX + decisive run)

**THE CORRECTION (user clarified).** My r111q "behavior matrix" said the sweeping casts had the server
SILENT. WRONG. The user pasted the raw `<< C→S bunch` lines and the client's own `LogNetTraffic`
(`ClientLogs/AOC.log`) confirms them: **every cast reached the server** as a ch19 reliable
`AoCAbilityComponent::ServerTriggerAbility` bunch.

**THE DECODE (offline, `Debugging/r112_trigger_decode.py`).** Client log lines, byte sizes matching the
pasted bunch bit counts exactly:
- `Sent RPC … ServerTriggerAbility [54.6 bytes]` = 437 bits = seq 468 (first press; retransmitted identically = baked-seq).
- `Sent RPC … ServerTriggerAbility [76.6 bytes]` = 613 bits = seq 469/470/471 (the '1'-key casts), right after `ServerClientIsReadyToPhaseIn` seq 467.

The bunch head `18 08 00 04 00000000 F0000000 7CB40A23` is common. **The 613-bit form names the skill by
its DESIGN DATA AbilityId, not the runtime guid:** the 8 bytes `00 00 CD 01 86 E5 29 54` at **byte 21** =
LE u64 `0x5429E58601CD0000` = **Quick Wit** (`ActionbarSlotTable` e0 AbilityId; design family `0x5429E586…`),
with the **instance id in the dword right after** (bytes 29-32 = 3, 5, 7 — the "step 2/press" law). The
`BC 73 0F F1` runtime-guid family is **ABSENT at every byte offset and every bit offset in both bit
orders** (exhaustive scan). THAT is why the r29 detector (`payload[off]==0xBC && 0x73 0x0F 0xF1`) never
fired on a real bar-spell cast: `AOC_CH77_GENERATIVE` emission never actually triggered on the sweeping
casts — it only ever fired on the seq-958 first-press, which used the old F10F73BC form.

**THE SECOND, DEAPER FINDING (the likely root of "never cools").** `CooldownInst` schema confirmed from
the client `LogRep` "AddPropertyCmd Falling back" lines: `{Int64Property CooldownInst:AbilityGuid,
DoubleProperty CooldownSynchronizedStartTime, DoubleProperty CooldownSynchronizedEndTime}` — our emitter
shape is right. But our `CooldownInst:AbilityGuid` VALUE `0x3EF01A9DF10F73BC` is an **r49 inference**
(the genuine Cooldowns payload is ZERO bits, so no capture ever pinned the key), whereas the live
trigger + the action-bar both key Quick Wit by **`0x5429E58601CD0000`**. If the cooldown array is keyed
by the AbilityId, then EVERY r111 ADD was mis-keyed → the fast-array delta was accepted structurally
(`Items.Num` incremented) but never matched the predicted entry → the r111i-q "array held our rows but
never cooled". **This ALSO voids the r111i-l clock-domain eliminations**: those verdicts measured a
mis-keyed no-op, not the domain. With the correct key, epoch may engage first try.

**THE FIX SHIPPED (r112, all behind the existing `AOC_CH77_GENERATIVE` default-off gate):**
- `Abilities.TryDetectBarTriggerAbilityId(byte[], out id, out off)` — byte-scan a reliable trigger payload
  for a bar-spell DESIGN AbilityId (Quick Wit `0x5429E58601CD0000`); disjoint from the BC730FF1 family.
- `GameServer.cs`: ONE emission path `EmitGenerativeCooldownReply(clientSession, cooldownKey, keyKind)`,
  fired by EITHER trigger form (a per-bunch `emittedCooldown` guard prevents double-emit). The
  design-AbilityId form keys the element by **the client's own AbilityId (echo, no canonicalization —
  design ids carry no prediction offset)**; the runtime-guid first-press keeps the r111j canonical design guid.
- `AOC_CH77_COOLDOWN_SECONDS` env (default 8) sets the emitted sweep length; the expiry REMOVE delay now
  follows it so a long discriminator window stays coherent.
- Stamp `r112`. Pins: `GameplayCooldownReplyEmitterTests` +2 (AbilityId detected at byte 21 in the pasted
  bunch, disjoint from the guid family; `CooldownSecondsFromEnv` default/override).

**THE DECISIVE RUN (user-operated; fresh console, no leaked env, no debugger).** The discriminator that
separates server-authoritative from client-prediction, given the sweep is 8 s natively:

1. **Leg A — detection only, default key.** Fresh console; `AOC_CH77_GENERATIVE=1` only (NO clock var, NO
   seconds var — epoch default, 8 s default). Enter world, cast Quick Wit '1' two-three times, wait it out.
   EXPECT NEW log lines the whole r111 program never produced: `<< ** ServerTriggerAbility
   (design-AbilityId form) … abilityId=0x5429E58601CD0000 … clientInstanceId=3/5/7` and, per cast,
   `>> ch19/ch77 COOLDOWN ADD GENERATIVE r112 (key=0x5429E58601CD0000 abilityId …)`. THIS PROVES the detector
   now sees the real casts. Record the bar behavior.
2. **Leg B — the discriminator.** Fresh console; `AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60`.
   Enter world, cast Quick Wit ONCE, watch the bar countdown.
   - **Bar counts 60→0** ⇒ our correctly-keyed row DRIVES the sweep = **server authority ACHIEVED** (and
     the epoch clock domain is right after all) → G2-4 (flip default ON).
   - **Bar still 8→0** ⇒ the client's local prediction wins/overrides regardless of our key → the honest
     read is the replicated cooldown cannot override the local prediction; pivot to that (and keep emission off).
   - **No sweep / instant clear / error** ⇒ key right, domain wrong again → resume the clock ladder WITH the
     correct key (the prior eliminations are void).
3. Paste both legs' `ServerTriggerAbility (design-AbilityId form)` + `COOLDOWN ADD GENERATIVE r112` lines
   and the observed bar behavior. Also confirm no `Mismatch read. Property: Cooldowns` lines.

**HONESTY ITEMS unchanged:** November's no-rows baseline ALSO showed no sweep (client/account state delta
unknown); the r111o heap datum (bExpiredOnClient=0 on every element) still argues the array may not be the
sweep source at all — Leg B's 60s test is the clean arbiter and will settle whether our row is read at all.

---

> **Status:** **r111j RAN 2026-12-01 — BOTH r111j fixes delivered EXACTLY (every ADD line carried
> the canonical `designGuid=0x3EF01A9DF10F73BC` + boot-seconds start/end in the thousands) and the
> behavior did NOT change: still never cooled, immediately recastable. That RESULT PINS TWO DOMAIN
> ELIMINATIONS: boot-seconds is DEAD (740,630+ values still expired instantly => the client's
> synchronized "now" EXCEEDS machine uptime), and world-seconds was already dead (r111i's ~0
> values CLEARED instead of freezing). The comparison clock = an ABSOLUTE WALL CLOCK (the binary
> names it: `GetSynchronizedTimeSeconds` on `UAoCGameplayStatics` + `GetServerWorldTimeSeconds` /
> the `ServerWorldTimeSeconds*` ack cvars on the engine side; the client also keeps client-local
> `bExpiredOnClient`/`PredictionState` per element — the SDK struct proves it). r111k = write
> UNIX EPOCH SECONDS (the persistence-across-sessions semantics demand it; env kill-switch
> `AOC_CH77_COOLDOWN_CLOCK=epoch|boot|filetime`) **+ the R111KCooldownProbe UE4SS mod MEASURES
> THE TRUTH THIS RUN**: every ~5 s it logs `CLOCKS sync=.. srvWorld=..` and on every change dumps
> each live `AoCAbilityComponent.Cooldowns` element incl. `EXPIRED=`/`PRED=`. One run therefore
> either PASSES (epoch law right, sweep runs) OR hands us the client's actual clock value + what
> it did with our elements — the domain law closes either way. The probe is POLL-ONLY (no
> RegisterHook — the fork's hook discovery is broken, see mods.txt header; every call pcall'd).
> **THE r111k RUN IS OWED.** Guid/carrier/element/handle laws UNCHANGED (all live-proven).**
>
> _Earlier this batch — r111e RUN PASSED (G2-2 CLOSED); r111d RUN 2026-11-30 = CLIENT CRASH
> (BaseCharacter archetype) -> r111e REVERTED to the r111c-PROVEN stable state (pawn-CDO archetype
> + 2 km altitude + normal scale)._ The r111d crash forensics
> (full minidump triage this round, PLAN §2.8): the class RESOLVED
> (`InternalLoadObject loaded Class /Script/GameSystemsPlugin.BaseCharacter from NetGUID
> 5884483732493103362|0|0` — the ECHO LAW worked!) but the client then ACCESS-VIOLATED (READ of
> `0xFFFFFFFFFFFFFFFF`) inside the actor-construction path at `sub_269B8C0` (component/render init,
> ~0.9 s after the ch77 window; `SerializeNewActor END` NEVER logged — it printed in r111/r111c).
> LAW: the genuine only net-spawns BLUEPRINT subclasses; a bare C++ character class CDO cannot be
> spawned as a net actor (missing BP-supplied subobject/render state) -> the raw-C++ route is DEAD.
> Plus the STABLY-NAMED BINDING LAW: the six component blocks carry no class and bind to the OWNER
> CLASS'S CDO subobjects by name, so the owner MUST be BaseCharacter-derived — a plain Actor can't
> host them. Reverting to the pawn CDO (the only construct-proven archetype) is therefore correct,
> and the ghost stays solved by GEOMETRY (2 km altitude, r111c-verified) rather than by class.
> ZERO-SCALE as an extra mesh-killer was DEFERRED (unverified; engine transform math can divide by
> scale — not worth a burned run for a cosmetic gain the altitude already delivers).
>
> _Earlier this batch — r111c RUN 2026-11-29 = CLEAN + THE ECHO LAW + GENUINE IDENTITY FOUND ->
> r111d SHIPPED (archetype = our registered meshless BaseCharacter class, ground coords), the r111d
> RUN then CRASHED the client (see above)._ Three things the r111c log proved: (1) the
> window/profile stayed perfect (zero fatal
> families, ch77 closer `Completed Partial Bunch ... Total: 1533`); (2) THE ECHO LAW — the client
> registers a not-yet-known /Script path under the SERVER-DECLARED ObjectId VERBATIM (our
> `PlayerCharacter`/`BaseCharacter` leaves logged back `5884483732493103361`/`5884483732493103362`
> = our own `0x51A9E2C701D0F101/F102`): there is NO client-side mint hash; every historic
> "client mint" traces to values declared by us or by the splice-era genuine streams (the module
> `5139539887107604481` = `0x4753504C00000001` is OUR `SpawnEmitters.GameSystemsPluginModuleObj`);
> (3) THE GENUINE ARCHETYPE IS IDENTIFIED (Q9 CLOSED) — the genuine client log
> (`ClientLogs/AOC_replay.log` frame 543) registers `ObjectId: 2068425675736070945` =
> `Default__Node_Villager_F_C`, the CDO of the population-NPC Blueprint
> `/Game/DesignAssets/Population/NPC/PCRaces/Node/Filler/Node_Villager_F` (outer
> `10364690816643129101` = the asset package path). The genuine ch77 entities are VILLAGER
> population fillers with meshes — we deliberately deviate: the r111d archetype is the meshless
> C++ `BaseCharacter` (class CDO carries no skeletal-mesh ASSET -> renders NOTHING; the SDK confirms
> the six component members live on it), resolved through the class-registration exports the r111c
> run already proved the client accepts. The 2 km ghost mitigation RETIRES with the flip: the
> runbook below now spawns at ground level and "no entity beside the avatar" is the decisive check.
>
> _Earlier rounds (r111 window PERFECT + ghost pawn found; r111c reveal route shipped, which
> produced the echo-law + identity findings above):_ The r111 log (`ClientLogs/AOC.log`,
> 2026-11-29 23:10) proves the identity surface end to end: ch77 created, INIT logged
> `Received New partial bunch. It only contained NetGUIDs` (the genuine signature), closer
> `Completed Partial Bunch ... NumBits Total: 1533` (our exact emitted size),
> `SerializeNewActor END` + replicator, and ALL SIX components resolved by real class name
> (`InternalLoadObject loaded AlignmentComponent / CharacterSecondaryInfo / PlayerInfo /
> PlayerCombatInfo / AoCAbilityComponent / AoCStatsComponent ... .BaseCharacterInfo` etc.) —
> checksum-0 PASS, stably-form blocks PASS, registration law PASS. ZERO ch77 errors (the six
> `Bunch.IsError()` lines are the baseline ch3/ch19 residual, count-identical to
> `AOC-r107p-tag-fix.log`). THE ARTIFACT: the client spawned the design actor as a visible second
> pawn (unarmored, tag 'Player', user-inspected class readout mage/elementalist) — the pawn-CDO
> archetype (`Default__PlayerPawn_C`) is a RENDERED class; the genuine design entity is invisible.
> Forensics (this round, all banked in the PLAN §2.6): the genuine archetype `0x1CB486316E8BBB21`
> is a client-known STATIC /Script class — 11 actors share it in the July capture, all in Verra
> PersistentLevel at ~normal coordinates, and NO path registration for it exists anywhere in the
> capture (client-side static identity, like the r41 ResourceStorageComponent mint). The SDK dump
> puts the six component members on C++ `BaseCharacter` (inherited by `PlayerCharacter`) — a bare
> C++ character CDO carries no skeletal-mesh asset, so spawning it renders NOTHING. r111c reveals
> the client's own deterministic mints for both candidates in ONE harmless run; r111d rides the
> matching value as the archetype (the ghost dies, the genuine form is matched).
>
> _Original r111 plan (shipped, ran, validated):_ Program owner:
> `docs/archive/PLAN - Gameplay Reply ch77.md` (content model **(b) SIGNED OFF 2026-11-29**:
> identity window + per-cast stat deltas). This run arbitrates the IDENTITY HALF only (G2-2):
> does our OWN ch77 window open + register + complete on the real client with ZERO captured bits
> and ZERO new error families? The per-cast deltas (G2-3) ship on top of a PASS.

## r111o run (NEXT) — THE x64dbg HARDWARE-READ SESSION (the ladder is RETIRED; no more guessing rounds)

**RUNG 2 FORENSICS (2026-12-02): the "filetime_ms" paste was TICKS-scale** —
`start=134407103085597232.000 end=134407103165597232.000` = 1.344e17 with gap EXACTLY 8e7. The code
proves env resolved to `filetime_ticks` (filetime_ms returns 1.344e13, pinned by tests). So RUNG 3
ran (accidentally, VALID: gap 8e7 correct, both carriers, consumed clean) and is DEAD; filetime_ms
was never actually delivered. NOT re-run — see the semantics law below.

**THE WINDOW SEMANTICS LAW (why the ladder dies here):** every dead rung proves only
`client-now NOT-IN [start, end)`. A start ABOVE the client clock ("cooldown scheduled in the
future") ALSO paints nothing — indistinguishable from "expired" from outside the process. With one
8-second window per run there is no way to tell which side of the window the clock is on, so further
point-sampling cannot converge. The ladder did its job (six domains excluded from their own
windows); the comparator itself is now the target.

**IDA DIG RECORD (2026-12-02, DB Win64/AOCClient-Win64-Shipping.exe.i64, session 03a9005d):**
1. Property/function names exist ONLY as embedded FName-pool strings (CooldownSynchronizedEndTime
   0xb29f068, bExpiredOnClient 0xb29f178, GetSynchronizedTimeSeconds 0xb398dc8) with ZERO code
   xrefs; no UTF-16 literals, no FName-index immediates (the pool indices from fname_dictionary
   appear nowhere as operands). Reflection registration tables (0xd3xxxxx, 0x30-byte entries:
   classStaticGetter + name + name2 + meta words 0x45/'D'/'DT') carry NO native pointers.
   THE COMPARATOR IS NOT STATICALLY PINNABLE — stop trying.
2. The consumer chain IS mapped down to the last static mile: the AoCExpression registry mega
   function sub_63E82A0 registers `get_remaining_ability_cooldown` = sub_6A56D80 and
   `get_initial_ability_cooldown` = sub_6A48520; both resolve the AbilityComponent via
   sub_60A31C0(Owner) then call VTABLE SLOT +0x648 (remaining) / +0x650 (initial) on it. The bar
   reaches the same natives through AAoCPlayerController::GetActionbarCooldownPercent and
   UActionBarSlotBase::HandleCooldown (BP side). The vtable bodies resolve at runtime.
3. Therefore: read the consumer IN PROCESS at the data it already holds — a HARDWARE READ
   breakpoint on the replicated element's End field. No hooks, no UE4SS, no Lua: pure debugger.

**SESSION (one manual x64dbg run; r107n/o operating pattern):**
1. `dotnet build AOC-ROTP-CS.sln` (ONE rebuild — stamp MUST read r111o).
2. Fresh console: `AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_REMOVE=0 dotnet run --project src/Aoc.Server`
   (default epoch-seconds domain: compact unique byte pattern; REMOVE suppression keeps the element
   in the replicated array for the whole session).
3. Client enters world normally, cast QuickWit ONCE. Copy the `endLE=` value from the server marker
   (16 hex chars = the little-endian double the client stored at element+0x18).
4. Attach x64dbg to AOCClient-Win64-Shipping.exe, PAUSE. Search all user memory for the hex
   pattern (bytes, e.g. `2E B8 9A CA 21 41` -8 bytes). Note ALL hit addresses (expect 1-5).
5. For each hit A: command `bphws A, r, 8` (hardware access breakpoint, 4 slots max — use them all).
6. Run. Cast QuickWit again a few times, HOVER the icon (the slot handler evaluates cooldown on
   hover), wait ~30 s (UI repaint ticks).
7. On EVERY hit record: RIP (and RIP minus module base), the 3 disassembled lines, the compared
   operand value (if `comisd xmm, [reg+disp]` read that qword; also note xmm0/xmm1), 8-frame call
   stack. Then Shift+F9 to continue. 3-5 hits are plenty.
8. Stop the client, paste the x64dbg log + the server output.
WHAT IT DECIDES: the RIP gives the comparator RVA (decompile it offline = the FULL law: expiry
comparison, bExpiredOnClient writer, remaining/percent math); the compared operand IS the client's
synchronized clock at that instant — its magnitude names the domain outright (1.8e9=s, 1.3e10=FT-s,
1.8e12=epoch-ms, 1.3e13=FT-ms, 7e12-2e15=QPC/TSC-since-boot, 1.3e17=ticks, 1.8e18=epoch-ns).
Caveats: hits inside netcode/copy paths (near sub_59D0030 / FastArray moves) are expected noise —
LOG THEM ANYWAY; UI-code RIPs repeating every tick are the consumer. UE4SS proxy stays active
(harmless, hooks all disabled — i4 proved a full clean session).
FALLBACK IF THE SESSION IS IMPOSSIBLE (last-resort env rung, NOT the ladder): bracket engage-detector
- add scale `bracket` = start 0, duration 1e19 units: the window contains EVERY finite wall clock,
so any sweep-at-all proves the doubles gate the bar; still-no-change proves they do not gate it at
all (semantics theory: the sweep = stamina/resource regen per the r111f max-froze-for-8s anomaly).


## r111o LIVE RUN + CRASH POST-MORTEM + r111p REDO (SOFTWARE-BP ONLY) - NEXT

WHAT r111o PROVED LIVE (before the debugger died): the heap scan found BOTH replicated arrays
(carrier components) at 0x1779A4B9F00 / 0x1779A4BC100 (that session; addresses move with heap ASLR),
elements at EXACT 0x38 stride with the full FCooldownInst layout verified field-by-field against the
SDK: guid 0x3EF01A9DF10F73BC at +0x10, bCooldownTriggered=1 at +0x18, InitialCooldown=8e7 at +0x1C,
start/end doubles at +0x20/+0x28, Charges=1 at +0x30. **bExpiredOnClient = 0 on every element ~20 min
after the casts** - the client NEVER ran an expiry verdict over our rows; PredictionState = 1 on the
PAWN component vs 0 on the ghost (local-prediction residue, per-carrier). THE CRASH: x64dbg.exe
itself aborted (WER dump: 0xC0000409 __fastfail code 1 = its own abort(), debugger main image);
the game died with the debugger on detach - our wire data is exonerated. Prime suspect: the four
hardware DR watchpoints + the MCP event path (x64dbg has a history with UE4SS VEH DR/TLS conflicts
from the NDA-watermark round). UE4SS INERTING IS NOW MANDATORY for debugger sessions (and closes the
dead probe program anyway): ren dwmapi.dll dwmapi.dll.EU4SS.

REDO r111p - NO HARDWARE BREAKPOINTS, NO LONG SCANS, software BPs only (stable path):
1. Inert UE4SS (ren above) -> fresh host (r111o env: AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_REMOVE=0,
   clock env UNSET or filetime_ticks - irrelevant) -> start game -> user attaches x64dbg (MCP plugin)
   -> ping me; I drive over the plugin HTTP endpoint (10.10.10.10:3000/mcp, driver Debugging/x64_http.py).
2. ANCHORS CORRECTED BY IDA VERIFICATION 2026-12-03 - the banked "call site 0x6A57481" was WRONG
   (that address = `mov rsp,r11` epilogue; sub_6A56D80 ends 0x6A57489). The REAL layout
   (AoCExpression::get_remaining_ability_cooldown = sub_6A56D80):
     0x6A56EFF mov rdi,[rcx+648h]   ; virtual fnptr (RDI survives - callee-saved)
     0x6A56F2C call rdi             ; CALL 1: rcx=component, rdx=LOOKUP KEY          <<< BP+harvest
     0x6A56F2E cvtss2sd xmm0,xmm0   ; right after: XMM0 = REMAINING as a FLOAT32     <<< BP+harvest
     0x6A56F41 call rdi             ; CALL 2 (cache-hit path, same registers)
   Mirror for get_initial_ability_cooldown (sub_6A48520): load 0x6A4869F, calls 0x6A486CC/0x6A486E1,
   result 0x6A486CE/0x6A486E3. ONE PAUSE at a call site captures EVERYTHING: RDI -> VIRTUAL RVA
   (its body is then statically decompilable in IDA - clock source + comparison + lookup), RDX ->
   dump 32 bytes = the KEY the client queries our Cooldowns array with (compare against our baked
   0x3EF01A9DF10F73BC - a key-domain mismatch is the prime suspect for bExpiredOnClient=0 +
   never-sweep), RCX -> component. A post-call hit captures XMM0 = the exact number the bar gets
   (0.0 while rows are resident = consumer never finds our elements).
3. NO need to BP the virtual for measurement (the RVA + IDA decompile replaces it). Only
   armvirtual <rva> if the decompiled body leaves a question that needs a live operand.
4. Fallback if NO anchor ever fires on cast+hover (the bar may skip the expression): software BP at
   module+0x59D0030 (the CooldownInst delta serializer) on a fresh cast.

DRIVER: `Debugging/r111p_drive.py` (companion `Debugging/x64_http.py`) does the whole flow:
`hello` (verify plugin tool names at attach), `base` (ASLR re-read), `arm` (software BPs on ALL 6
anchors, run), `wait`, `harvest` (dispatches on RIP: call-site -> RDI RVA + RDX key bytes + RCX;
post-call -> xmm0-3; then CLEARS all BPs and runs - one clean capture, no pause storm),
`armvirtual <rva>`, `run`/`clear`/`raw`.

## r111q-LIVE2 + DEBUG SESSION 2 (2026-12-04): THE BEHAVIOR MATRIX — cooldown looks CLIENT-LOCAL; emission looks like the poison (PIVOT, decisive A/B owed)

ONE NIGHT, four states, one variable that flips everything — **whether our server participated**:

| run | server saw trigger? | server emitted row? | client cooldown result |
|---|---|---|---|
| fresh world entry | YES (seq=958, QuickWit predicted press) | YES — clean EPOCH (start=1796440483.327, end=+8.000 exact, both carriers, REMOVE off) | NO cooldown; session later TIMED OUT to char select |
| full client restart, cast '1' | NO (no ServerTriggerAbility, no emission) | NO | cooldown appeared, STUCK at 8 s |
| char-select re-entry, cast '1' + mouse | NO | NO | cooldown appeared, PERFECT 8→0 sweep, usable again (x2) |

(An earlier pair of casts that night ran under leaked `bracket` env — server emitted [0,1e19) rows — and showed only the ~1 s flicker. Consistent with the same law.)

READ (hypothesis-grade until the clean A/B below):
1. The working sweep had ZERO server participation — the client neither sent the RPC nor received a row. **The Quick Wit sweep is client-local.**
2. The one run our row actually shipped showed NO sweep — consistent with a replicated Cooldowns row SUPPRESSING the client's local prediction. That retroactively explains r111i-r111q: every round we emitted a row; every round "no cooldown".
3. On the emitted runs the software BP at the CooldownInst delta serializer never tripped (see session forensics below) — in these sessions our deltas may not even reach the replicator (stale carriers after re-entry?) — so "row suppresses prediction" vs "row never lands + local state wobbles" is not yet separated. The A/B does it.
4. OPEN CONTRADICTION to keep honest: the pre-r111f baseline (no rows EVER emitted) reportedly showed NO sweep either — so client-locality alone doesn't explain November. Something in the current client/account state differs; unknown.

DEBUG SESSION 2 FORENSICS (all banked): live-byte verification matched IDA (call rdi @ module+0x6A56F2C etc. — the OLD banked 0x6A57481 anchor was epilogue, corrected). Software BPs at BOTH AoCExpression cooldown tails (remaining: calls 0x6A56F2C/0x6A56F41, f32 result at 0x6A56F2E; initial: 0x6A486CC/0x6A486E1, result 0x6A486CE) — 0 hits on cast+hover: the bar is NOT consuming via AoCExpression. Software BP at the CooldownInst delta serializer sub_59D0030 (thunk sub_59CBC60 = `lea rcx,[r8+108h]` → Cooldowns member @ component+0x108) — also 0 hits, even on a cast where the server emitted. x64dbg later closed by the user (endpoint dead; its breakpoints died with it).

SERVER BUG FOUND + FIXED (same build): the post-spawn keepalive loop `break`s on ANY exception — one transient fault (e.g. transport hiccup in the cooldown REMOVE drain) permanently stops keepalives → the client times out to char select (observed live this night). Now logs-and-continues; only cancellation exits.

DECISIVE A/B (NEXT, no debugger, fixed build): two runs, fresh server + fresh client each:
- A) GENERATIVE OFF (env unset): enter world, cast QuickWit. Client-local law predicts: 8→0 sweep anyway (no ServerTriggerAbility needed).
- B) GENERATIVE=1, no clock env (epoch): enter world, cast. Poison hypothesis predicts: NO sweep on the emitted cast.
Watch the raw `<< C→S bunch` console lines: a sweep-run cast with NO BC730FF1 trigger pattern arriving = the client stopped talking to the server about abilities at all = the clincher for full locality.

## r111q ALTERNATIVE INSTRUMENT — the BRACKET engage detector (NO debugger, env-only) - parallel with r111p

The r111o window-semantics law killed the point ladder, but a BRACKET converges because its verdict
is TWO-SIDED: `AOC_CH77_COOLDOWN_CLOCK=bracket` emits start=0.0, end=+1e19 (window [0, 1e19) CONTAINS
every finite candidate clock: QPC/TSC 7e12-2e15, FT-ms 1.344e13, FT-us 1.344e14, epoch-us 1.796e15,
FT-ns 1.344e18, epoch-ns 1.796e18 - all < 1e19; `double.IsFinite` pinned by
`Bracket_Mode_Is_A_Whole_Domain_Engage_Detector_r111q`).

PROCEDURE: fresh console -> `AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_REMOVE=0
AOC_CH77_COOLDOWN_CLOCK=bracket dotnet run --project src/Aoc.Server` -> STAMP MUST READ r111q ->
enter world, cast QuickWit once.
VERDICTS:
- BAR GRAYS / RING HOLDS AT MAX (does NOT need to sweep smoothly - InitialCooldown=1e19 units makes
  the percent ~1 by design; ENGAGEMENT is the datum) => the consumer DOES evaluate our replicated
  Cooldowns rows; the clock domain is merely unknown => bracket-halving (env variants TBD per
  magnitude: 5e18 / 2.5e18 ...) bounds "now" run by run, ~1 order of magnitude per run.
- BAR UNCHANGED (recast instantly, no gray) => combined with the r111o heap datum
  (bExpiredOnClient=0 ~20 min post-cast) this is the SECOND witness that NOTHING consults our rows
  => the cooldown sweep source is NOT the replicated Cooldowns array (resource/stamina theory from
  r111f stays banked; the r111p virtual-body read becomes DECISIVE, not merely convenient).
Either verdict is publishable; this run cannot be "accidentally inconclusive" the way a point rung was.

---
## r111n ladder (CLOSED: rung 1 epoch_ms dead-valid + rung 3 filetime_ticks ran by accident + dead; rung 2 filetime_ms never delivered — superseded by r111o above)

**RUNG 1 VERDICT (2026-12-02): EPOCH-MILLISECONDS DEAD, and this time the test was VALID.** The
marker sanity check passed exactly as designed: `start=1796235013594.002 end=1796235021594.002` ->
gap **8000.000** units = a true 8-second duration in ms (fresh r111n binary confirmed; both carriers
fired element 1/2, chSeqs 867/868 + 839/840, canonical guid). Behavior unchanged = no sweep =
**the client's sync-now EXCEEDS 1.796e12**. Five domains now dead live; the elimination floor is
1.796e12 and climbing. Two unsent scales remain (rung 2/3 below).

**r111m VOID (2026-12-01): the epoch_ms round delivered end = start + 8.0 UNITS = an 8-MILLISECOND
cooldown** (the marker showed start=1796193073048.295 end=1796193073056.295) -> instant-clear was
EXPECTED regardless of any domain truth. The epoch-ms hypothesis was NEVER tested. r111n fixes
duration scaling to the clock units (DurationInClockUnits: ms x1000, ticks x1e7; InitialCooldown
rides the same number) and adds the third unsent scale: filetime_ticks (FDateTime ticks since 1601
= 1.344e17). Pins: 9/9 (new Duration_Rides_The_Clock_Units_r111n). Rebuild REQUIRED once (stamp
r111n); all three rungs are then env-only on that build. (Rebuild was done 2026-12-02: rung 1 ran
on the r111n binary, gap verified 8000.)

RUNG 2 (NEXT): same build, fresh console,
`AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_CLOCK=filetime_ms dotnet run --project src/Aoc.Server`
Marker check: `start ~1.344e13` AND **end - start = 8000**. Enter, cast QuickWit 3x spaced, watch
the bar for a ~8 s sweep, ~10 s tail, exit; save client log + paste server output.
RUNG 3 (if rung 2 clears): `AOC_CH77_COOLDOWN_CLOCK=filetime_ticks` (start ~1.344e17, gap 8e7).
**ANY RUNG PASSES = sweep ~8 s + blocked-during + recastable-after** -> that domain IS the sync
clock -> flip the SyncNowSeconds/DurationInClockUnits defaults, bank the law, G2-4 close-out.
**ALL THREE DEAD =** wire-value space formally EXHAUSTED: offline IDA dig for the bExpiredOnClient
writer (anchor: the known Cooldowns delta serializer sub_59D0030 caller chain; no log-string
breadcrumbs exist for this path) + at most ONE user-operated x64dbg BP session at the pinned RVA.
NO fourth guessing round.

---
## r111m run (VOID - duration-in-clock-units bug above; epoch_ms was never actually tested) — procedure was: MILLISECONDS ladder, NO client-side tooling

**r111l verdict (RAN 2026-12-01): FILETIME-seconds (~1.337e10) delivered + instantly cleared ->
FOUR seconds-scale domains now ELIMINATED LIVE: session-~0, boot-seconds, epoch-seconds,
filetime-seconds. The client's "now" exceeds 1.337e10 — and every observation is EQUALLY consistent
with a MILLISECONDS domain (all four seconds-scales ARE ancient past at ms-now). The never-sent
family: epoch-ms (1.796e12; ICS/JS-flavored - the launcher web API is entirely ms-stamped) and
filetime-ms (1.337e13).**

Fresh console (leftover-env law), rebuild REQUIRED for r111m (stamp must read r111m), then:
`AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_CLOCK=epoch_ms dotnet run --project src/Aoc.Server`
COOLDOWN ADD lines must show start=/end= around **1.796 TRILLION** (epoch milliseconds). Enter,
cast QuickWit 3x spaced, watch the bar, ~10 s tail, exit; save the game log + paste server output.

**PASS =** bar sweeps ~8 s / blocks / recastable-after -> EPOCH-MILLISECONDS IS the sync domain ->
flip the SyncNowSeconds default (r111m close) + G2-4.
**STILL INSTANT-CLEARS =** rerun with `AOC_CH77_COOLDOWN_CLOCK=filetime_ms` (no rebuild; expect
start=~1.337e13 in the marker lines). Sweep there => FILETIME-ms domain, same close-out.
**BOTH ms rungs DEAD =** the wire-value hypothesis space is EXHAUSTED, formally. NOTHING further
ships on faith: offline IDA dig for the bExpiredOnClient writer (NO log-string breadcrumbs exist in
this build for the cooldown path - anchored via the known Cooldowns delta serializer sub_59D0030's
caller chain / FName-index hunt), then at most ONE user-operated x64dbg BP session at the IDA-pinned
RVA (r107n/o pattern). Ladder rounds stay zero-risk (client untouched); IDA sessions cost zero runs.

---
## r111l run (DONE 2026-12-01: FILETIME-seconds delivered + instant-cleared = FOUR seconds domains dead -> ms ladder r111m) — procedure was: FILETIME ladder, NO client-side tooling

**The UE4SS probe program is CLOSED-FAILED** (seven iterations today; full ledger in
docs/archive/PLAN - Gameplay Reply ch77.md). Do NOT re-enable the probe. Game tree state: probe mod
disabled in mods.txt (dir deletable at close-out), all UE4SS hooks 0. Optional belt: inert the proxy
again (`ren dwmapi.dll dwmapi.dll.EU4SS` in GameFiles/Game/AOC/Binaries/Win64) — with the probe off
UE4SS still loads and produces benign exit-dump pairs.

WHY A LADDER RUN WORKS WITHOUT THE PROBE: every candidate clock domain was already a hypothesis
this switch can select (`SyncNowSeconds` reads env `AOC_CH77_COOLDOWN_CLOCK`). session-~0 DEAD
(r111i live), boot-seconds DEAD (r111j live), epoch DELIVERED-but-cleared (r111k live) -> FILETIME
is the last named wall-clock candidate.

Fresh console (leftover-env law), same host procedure, PLUS one env var:
`AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_CLOCK=filetime dotnet run --project src/Aoc.Server`
(no rebuild needed — the stamp must still read r111k). Enter, cast QuickWit 3x spaced, watch the
bar, ~10 s tail, exit; save the game log AND paste server output. Server COOLDOWN ADD lines now
carry start=/end= around **13.37 BILLION** (FILETIME seconds since 1601).

**PASS =** the bar sweeps ~8 s, blocks during, recastable after -> FILETIME IS the sync domain ->
flip the default in SyncNowSeconds (r111l commit) + G2-4.
**STILL INSTANT-CLEARS =** ALL named domains eliminated live -> the client's consumer rejects our
elements regardless of the doubles. Then no wire-value guess burns another run: the next step is the
offline IDA dig for OnPostReplicatedCooldownAdd / the bExpiredOnClient writer (name strings are NOT
stripped in this build - verify with find_regex first), and, if needed, ONE user-operated x64dbg
BP session at the IDA-pinned RVAs (proven r107 pattern). The probe program stays dead either way.

## r111k run (DONE 2026-12-01: epoch delivered exactly, behavior unchanged; probe program attempted + CLOSED-FAILED below) — procedure was: epoch sync doubles + THE UE4SS CLOCK PROBE

**PROXY CHECK (the r111k gap — read first):** the Dec-1 r111k run NEVER LOADED UE4SS — the DLL
proxy was renamed inert and nothing injected: `UE4SS.log` stayed frozen at Nov 23 18:54 with zero
`[R111KP]` lines and no `ClientLogs/UE4SS-r111k.log` exists. The server side delivered epoch
doubles exactly (`start=1796151742.214`), so that run proved only "epoch produced no visible
change" — indistinguishable from the consumer never firing. THE FIX (user-side, one rename — it was
disabled after the Nov 23 stock-set crash; it re-arms injection into the game):

```
cd GameFiles/Game/AOC/Binaries/Win64
mv dwmapi.dll.EU4SS dwmapi.dll
```

(that file IS the UE4SS proxy — UE4SS strings verified inside; the 11:36 rerun confirmed the proxy
injects: dwmapi.dll + ue4ss/UE4SS.dll both loaded). Three v4.0.0 layout lessons from that rerun:
(a) the LIVE config+log dir is Win64/ue4ss/Game/ (UE4SS auto-detects the Game path segment) — the
log lands at ue4ss/Game/UE4SS.log and the effective ini is ue4ss/Game/UE4SS-settings.ini (the root
ue4ss/ copy is IGNORED); BOTH copies are now hardened: ConsoleEnabled=0 (the console window
opened and spammed on the 11:36 run), HookEngineTick/HookGameViewportClientTick/HookUStructLink=0.
(b) **v4.0.0 Lua mod layout = Mods/<ModName>/scripts/main.lua** — the v3 top-level mod.lua is
SILENTLY ignored (the docs guide states it plainly). That is why our probe never started across two
reruns, and why no Lua mod has EVER logged on this fork (R107TagProbe used the old layout too).
Probe restructured to scripts/main.lua; enabled.txt (an alternative for C++ mods) left in place
harmlessly. THE v3->v4 API BREAKAGE (run 3 then errored `RegisterTimerCallback = nil`): v4 REMOVED
RegisterTimerCallback + import(). RUN 3 (game-thread LoopInGameThreadWithDelay + EngineTick=1)
lived ~52 s and printed ARRAY lines, then the game AV'd DURING SPAWN-LOAD 2 ms after a probe line:
dump = 0xC0000005 reading UE4SS+0xB0C10E on the thread with engine frames -> UE4SS game-thread
machinery is the crash surface on this fork. PROBE v3 = HOOKLESS, entry-safe: LoopAsync only
(HookEngineTick back to 0 in both inis), NO UFunction calls (clock domain is DERIVED from
bExpiredOnClient flips stamped with os.time()), NO object iteration until 25 s after mod load AND
until an element actually exists in a PlayerPawn_C component (arm-on-data). Expected lines:
BEAT os=.. cooling-down -> BEAT wait-arm -> DATA os=.. elems=N {..EXPIRED=..PRED=..} -> GONE os=..
DERIVATION: first DATA right after an ADD (server end = S+8 epoch) shows EXPIRED=False and a flip
DATA ~8 s later -> epoch IS the domain (consumer bug elsewhere); EXPIRED=True immediately -> client
now > S+8 at delivery -> epoch dead, sync clock far ahead (FILETIME-scale). The console's "Tried to
install hook but hooking is disabled" + ProcessConsoleExec lines are BENIGN core Lua-lifecycle
noise, not failures.
(c) the two crash_2026_12_01_11_38_1*.dmp are a Wwise AkConvolutionReverb.dll AV at engine teardown
(dump triage: FAULT module, exception 0xC0000005 after "Game engine shut down") — benign, same
pattern as Nov 23's pair; nothing to do.
**PROBE CHECK:** the client logs the answer even if the cooldown still misbehaves. The
UE4SS mod `R111KCooldownProbe` is installed + enabled in
GameFiles/Game/AOC/Binaries/Win64/ue4ss/Mods/mods.txt AS ue4ss/Mods/R111KCooldownProbe/scripts/main.lua
(v4 layout; poll-only). i5 VERDICT: async FindAllOf COUNTING works (1->2->5 comps observed), but
every ASYNC property/method access Lua-errors (names AND Cooldowns) - async = enumeration only,
harmless otherwise (250+ failed accesses in a clean full session). i5 also exposed my beat-condition
bug (hb%30==1 never hits even work ticks). i6 (current): async SENTINEL counts comps (no property
touch; one captured async-error for the record) -> when count>=2 stable 5 ticks AND >=30 s after
load, RELEASES the game-thread worker (LoopInGameThreadWithDelay 2 s, registered at load but idle;
needs HookEngineTick=1 - re-armed in both inis; it never reads objects during spawn-load, the i3
crash window). GT worker = names + arrays + elements + CLOCKS (GetSynchronizedTimeSeconds,
srvWorld, world.TimeSeconds), first errors per kind printed WITH TEXT. Expected arc in
ue4ss/Game/UE4SS.log: loaded (i6 sentinel+GT-worker) -> SENTINEL os=.. comps=N stable=k ->
RELEASED -> CLOCKS os=.. sync=.. srvWorld=.. worldT=.. -> at first cast DATA {..EXPIRED=..PRED=..}
-> flip -> GONE.
If UE4SS itself faults
(never seen with the minimal set), delete the `R111KCooldownProbe : 1` line and run probe-less —
the epoch run is still valid, we just lose the measurement.

Fresh console (leftover-env law), rebuild, start with the gate: `AOC_CH77_GENERATIVE=1
dotnet run --project src/Aoc.Server`. **BUILD STAMP CHECK (law): the `[HOST] BUILD STAMP:` line
must read r111k** — if not, STOP and rebuild. Launch the client via the normal path; save the game
log to `ClientLogs/AOC-r111k-cooldown.log`; **after exiting, also copy
GameFiles/Game/AOC/Binaries/Win64/ue4ss/Game/UE4SS.log to `ClientLogs/UE4SS-r111k.log`** (the probe
lines live in THAT file — not the stale ue4ss/UE4SS.log). Enter the world, **wait ~15 s (a probe CLOCKS heartbeat), cast QuickWit 3+ times
spaced a few seconds, wait ~10 s after the last cast**, then exit cleanly.

Server output expectations: every `COOLDOWN ADD GENERATIVE r111k` line carries
`designGuid=0x3EF01A9DF10F73BC` and start=/end= around **1.76-1.77 BILLION** (epoch seconds —
up from the r111j thousands).

**PASS =** baseline profile (as r111j: no Mismatch, no fatal families) + TWO ADDs per cast + TWO
REMOVEs ~8 s later + **UX: the sweep RUNS ~8 s, QuickWit blocked during it, RECASTABLE after**.

**Triage (the probe makes every branch actionable):**
- **Still instant-clears:** read `ClientLogs/UE4SS-r111k.log`:
  `CLOCKS sync=X` -> the client's REAL synchronized clock. X ~1.7e9 = epoch-scale but something
  else rejects (check the `ARRAY` lines' `EXPIRED=`/`PRED=` per element); X ~1.3e10 = FILETIME
  domain -> rerun with `AOC_CH77_COOLDOWN_CLOCK=filetime` (no rebuild); X small/0 = the value is
  fed differently (per-element or per-actor) -> the ARRAY lines localize.
  `ARRAY comp=... elems=N {guid=... EXPIRED=True}` right after an ADD = the client's clock verdict
  on our end-time -> compute the domain offset from the two numbers and pin the law.
- **Frozen at max:** sync=X >> our end (X ~1.3e10 with epoch writes = FILETIME domain — use the
  filetime kill-switch rerun).
- **Sweep runs but press-during-it still casts:** prediction reconciliation; triage after the
  visual law is banked.
- **Zero `CLOCKS` lines / probe never loaded:** report UE4SS.log tail — the probe is pcall-wrapped,
  a silent module-load miss will say why.

**On PASS:** G2-4 flip `AOC_CH77_GENERATIVE` DEFAULT ON + close-out + RETIRE the probe (r108
hygiene precedent: delete the mod dir + the mods.txt line).

## r111j run (DONE 2026-12-01: canonical guid DELIVERED EXACTLY + boot-seconds start/end in the thousands — behavior UNCHANGED = boot AND world domains ELIMINATED; the clock is an absolute wall-clock -> r111k epoch + probe) — procedure was

**Result:** every ADD line carried `designGuid=0x3EF01A9DF10F73BC` (the CANONICAL-GUID LAW works —
no more phantoms, element + handle + carriers all good) and start/end ~740,630 (boot seconds) —
yet QuickWit stayed instantly recastable (4 presses in ~13 s). Deduction banked as the r111k
STATUS header + PLAN §2.11: the client's comparison "now" EXCEEDS boot-seconds and r111i proved it
exceeds... clears instead of freezes for ~0 values too — so it is an absolute epoch-scale clock.
Binary evidence found this round: `GetSynchronizedTimeSeconds` (`UAoCGameplayStatics`
BlueprintCallable) + engine `GetServerWorldTimeSeconds`/`ServerWorldTimeSeconds*` ack cvars; the
FCooldownInst struct carries client-local `bExpiredOnClient` + `PredictionState` (RepSkip).

## r111i run (DONE 2026-12-01: ELEMENT LAW CONFIRMED — 0 Mismatch reads, array kept all 6 generative elements; UX inverted to never-cooldown = the phantom-guid + near-zero-time defects; fixed r111j) — procedure was

**Result:** the user's run showed QuickWit castable repeatedly, never entering cooldown. Client
log: ZERO `Mismatch read` (element 257 exact on both carriers), `Recreating Items map. Struct:
CooldownInst, Items.Num: 5/6` = the replicated array genuinely held our elements. Server output:
confirmed presses arrive carrying the DESIGN guid, our blind-offset made them `0x5EF01B9D...`
phantoms, and the sync doubles rode near-zero session-relative seconds. Two payload-semantics
fixes shipped r111j (canonical guid + boot-seconds); the wire form itself is CLOSED.

## r111h run (DONE 2026-11-30: HANDLE + CARRIER LAWS CONFIRMED — CooldownInst consumed on both carriers; one residual = the 8-byte bool -> RePlayout `Mismatch read` rejected the write; fixed r111i) — procedure was

**Result:** `Received: Channel[19]. Seq 107` -> `FastArrayDeltaSerialize for CooldownInst` x2
(pawn + ghost), `Received [8/0]`, `Read NumChanged: 1`, `New. ID: 1. New Element!` — the window and
property targeting are EXACTLY right. But each write ended in
`LogNet Error: FRepLayout::ReceiveCustomDeltaProperty: NetDeltaSerialize - Mismatch read. Property:
Cooldowns, Object: AoCAbilityComponent` + `FieldCache->bIncompatible` = the consumer's element
serializer stopped 7 bits short of our window end (the ONLY variable-width type is the native bool:
1 bit, not 1 byte) so RePlayout rejected the property. r111i = 257-bit element (pinned window =
418 bits).


Fresh console (leftover-env law), rebuild, start with the gate: `AOC_CH77_GENERATIVE=1
dotnet run --project src/Aoc.Server`. **BUILD STAMP CHECK (law): the `[HOST] BUILD STAMP:` line
must read r111h** — if not, STOP and rebuild. Launch the client via the normal path; log to
`ClientLogs/AOC-r111h-cooldown.log`. Enter the world, **cast QuickWit 3+ times, each press spaced
a few seconds apart, and wait ~10 s after the last cast**, then exit cleanly. Do NOT set
`AOC_CH77_STAT_PULSE`.

**PASS =**
1. World entry + baseline behavior exactly as the r111e/r111f/r111g runs (no crash; 2 km ghost
   unchanged; ZERO `ReadContentBlockPayload FAILED`, `NetChecksumMismatch`, `ConnectionLost`,
   `Mismatch read`, `Invalid replicated field`; `Bunch.IsError` count-identical to baseline).
2. **TWO server lines per cast that reached the server** (after the existing
   `<< ** ServerTriggerAbility` detector line):
   `>> ch19 COOLDOWN ADD GENERATIVE r111h (designGuid=0x3EF01A9DF10F73BC element=N chSeq=M ...B)`
   (PRIMARY) and `>> ch77 COOLDOWN ADD GENERATIVE r111h (...)` (control).
3. **TWO expiry lines ~8 s after each ADD**: `>> ch19 cooldown REMOVE GENERATIVE r111h ...` +
   `>> ch77 cooldown REMOVE GENERATIVE r111h ...`.
4. **UX (the deliverable): the bar sweep RUNS ~8 s and QuickWit is RECASTABLE after it.** Positive
   client greps: `CooldownInst` (element type on the delta read lines — r111g showed
   `ReplicatedAbilityInfo`, r111h must show `CooldownInst` if the handle law holds), plus
   `New. ID:` / `OnPostReplicatedCooldown...` around a cast, and NO `Reader.IsError()` warning
   from `LogNetFastTArray` at cast time.

**Triage (report which line fired):**
- **`New. ID: N. New Element!` for CooldownInst + sweep STILL stuck** → neither component binds the
  display (predicted-state resolution may need the entry BEFORE the sweep or a RepNotify path we
  miss) — bank it and I trace the client's `OnPostReplicatedCooldownAdd` consumer offline.
- **`Reader.IsError()` warning again (element type now `CooldownInst`)** → ELEMENT LAYOUT: first
  suspect = the native-bool width (currently 1 byte; alternative = 1 bit) or a field-ordering
  surprise; the window stays contained — one rebuild to flip the bool, re-run.
- **Sweep clears INSTANTLY / frozen-forever but no error** → TIME BASIS wrong (epoch vs client
  world-seconds); tell me which artifact — the fix is the base constant.
- **FastArray truncation warnings (`exceeds`)** → SerializeInt bucket: bisect `OrdinalBound`
  24 → 28 → 32 (one rebuild each; contained by the SIP bound).
- **ch19 bunch = read error families on the pawn channel** (should not happen: the form is the
  r110b default-ON war-push shape) → I'll bisect pawn-channel vs block-targeting.
- **Zero ADD lines** → casts not reaching the server (input issue, same as r111f).

**On PASS:** model-(b) full loop (identity + working per-cast cooldown) is live -> G2-4: flip
`AOC_CH77_GENERATIVE` DEFAULT ON + close-out docs (and a follow-up trim of the unused control
carrier if only one drives the sweep).

## r111g run (DONE 2026-11-30: WHOLE MECHANICS CHAIN LIVE-PROVEN — CreateReplicator, window read, REMOVE arrival, contained error; but handle 4 = wrong array + ghost = non-binding carrier -> fixed in r111h) — procedure was

Fresh console (leftover-env law), rebuild, start with the gate: `AOC_CH77_GENERATIVE=1
dotnet run --project src/Aoc.Server`. **BUILD STAMP CHECK (law): the `[HOST] BUILD STAMP:` line
must read r111g** — if not, STOP and rebuild. Launch the client via the normal path; log to
`ClientLogs/AOC-r111g-cooldown.log`. Enter the world, **cast QuickWit 3+ times, each press spaced
a few seconds apart, and wait ~10 s after the last cast** (the expiry REMOVE rides the 1 Hz
keepalive drain ~8.2 s after each ADD), then exit cleanly. Do NOT set `AOC_CH77_STAT_PULSE`
(that's the retired r111f diagnostic; keep it off unless asked).

**PASS =**
1. World entry + baseline behavior exactly as the r111e/r111f runs (no crash; the 2 km ghost
   unchanged; error profile = baseline — ZERO `ReadContentBlockPayload FAILED`,
   `NetChecksumMismatch`, `ConnectionLost`, `Mismatch read`, `Invalid replicated field`;
   `Bunch.IsError` count-identical to baseline).
2. **ONE server line per cast that reached the server** (preceded by the existing
   `<< ** ServerTriggerAbility` detector line):
   `>> ch77 COOLDOWN ADD GENERATIVE r111g (designGuid=0x3EF01A9DF10F73BC element=N chSeq=M ...B)`.
3. **ONE expiry line ~8 s after each ADD**:
   `>> ch77 cooldown REMOVE GENERATIVE r111g (element=N chSeq=M')`.
4. **UX (the actual deliverable): the bar sweep RUNS and QuickWit becomes RECASTABLE ~8 s after
   each cast** instead of freezing at max. (Best-effort positive client greps: `Cooldowns` +
   `FastArrayDeltaSerialize` / `New. ID:` / `Changed. ID:` / `OnPostReplicatedCooldown` around a
   cast — the client's OWN Cooldowns delta deserializer consuming our window.)

**Triage (report which line fired; NEVER re-enable the replay):**
- **Zero ADD lines** → casts never reached the server (no `ServerTriggerAbility` detector line) —
  input-path issue, same as the r111f zero-pulse case; not a wire problem.
- **ADD lines + client consumed (`New. ID:` on the Cooldowns array) but the sweep still stuck** →
  the action bar binds the POSSESSED PAWN's AbilityComponent, not our ch77 design actor's — the
  carrier move r111g.2: host the same Cooldowns window on the ch19 pawn AbilityComponent walk
  dialect (the ch19 fast-array header precedent exists in `WriteAbilityBlock`/Owner block).
- **Sweep clears INSTANTLY** → the sync-double TIME BASIS is wrong (start/end landed in the client's
  past). Frozen-forever = future basis. The artifact self-reports; fix = rebase `Ch77EpochMs`
  semantics in `GameplayCooldownReplyEmitter`/the detector.
- **Client FastArray warnings (`NumChanged ... exceeds`, truncation) or a read error INSIDE the
  element window** → the SerializeInt bucket or the bool width: bisect `OrdinalBound` 24 → 28 → 32
  in `GameplayCooldownReplyEmitter.cs` (one offline rebuild each; the window is SIP-bounded so the
  failure stays contained to the Cooldowns property, never a stream desync).
- Anything else on ch77 → the pulse-revert fallback (comment the detector fire in
  `src/Aoc.GameServer/Net/GameServer.cs` 'r111g' block + keepalive drain, rebuild, confirm baseline
  returns) and report; the walk tests pin what the client SHOULD have seen.

**On PASS:** model-(b) full loop (identity + working per-cast cooldown) is live -> G2-4: flip
`AOC_CH77_GENERATIVE` DEFAULT ON + close-out docs.

## r111f run (DONE 2026-11-30: plumbing PASSED / semantics OVERTURNED — pulse retired to `AOC_CH77_STAT_PULSE`) — procedure was

**Result:** window identical to r111e; every pulse bunch parsed CLEAN client-side
(`LogNetFastTArray` `Received [25/0]`, first press `New. ID: 24`/`New. ID: 25`, later presses
`Changed. ID: 24 -> Idx: 0` = idempotent re-assert); error profile = baseline. BUT QuickWit was
usable once, then the bar froze at max 8 s: the 602 pair is the closer's SESSION-START SNAPSHOT
(plain stat rows), not a cast recipe — r104's snapshot-form lesson relived. The stuck sweep is the
client's PREDICTED cooldown awaiting a server Cooldowns entry that never came (full root-cause +
the cracked wire law: PLAN §2.11). r111g replaces the fire; the emitter + law tests are kept behind
`AOC_CH77_STAT_PULSE=1` as a diagnostic only.

Fresh console (leftover-env law), rebuild, start with the gate: `AOC_CH77_GENERATIVE=1
dotnet run --project src/Aoc.Server`. **BUILD STAMP CHECK (law): the `[HOST] BUILD STAMP:` line
must read r111f** — if not, STOP and rebuild. Launch the client via the normal path; log to
`ClientLogs/AOC-r111f-pulse.log`. Enter the world, stand ~30 s, then **perform 2-3 casts that the
client actually sends** (movement-adjacent triggers that reach the server — the r29f detector
fires on the `BC 73 0F F1` ability-guid family; from the r49/r52 evidence that means e.g. the
dodge/sprint-style input RPCs; a bar spell that never sends produces no pulse by design), then
exit cleanly.

**PASS =**
1. World entry + baseline behavior exactly as the r111e run (no crash; the 2 km ghost unchanged).
2. **ONE console line per cast** that reached the server:
   `>> ch77 stat-effect pulse GENERATIVE r111f (abilityGuid=0x... chSeq=N ...B stats=<mint>|<srv>)`.
3. ZERO occurrences of each in the client log: `ReadContentBlockPayload FAILED`,
   `NetChecksumMismatch`, `ConnectionLost`, `Mismatch read`, `Invalid replicated field`,
   `Bunch.IsError` count-identical to baseline (6).
4. The window markers still print (`ch77 design-actor window GENERATIVE r111f`, closer `Completed
   Partial Bunch ... Total: 1533`).
   (Best-effort positive: verbose client lines `StatFloatArray` / `New. ID:` around a pulse = the
   client's OWN h6 delta deserializer consuming it — not a hard gate.)

**On FAIL (read-error family on ch77, never a crash class):** the pulse is ONE self-contained
bunch — the window itself already passed at r111e, so bisect = disable the pulse (comment the
detector fire in `src/Aoc.GameServer/Net/GameServer.cs` 'r111f' block, rebuild, confirm baseline
returns) and report which line fired; the offline walk tests pin what the client SHOULD have seen,
so the diff localizes fast. If ZERO pulse lines appear, no cast reached the server that session —
retry with inputs proven to send (check the `<< ** ServerTriggerAbility` detector line precedes
each expected pulse).

**On PASS:** model-(b) full loop (identity + per-cast effect) is live -> G2-4: flip
`AOC_CH77_GENERATIVE` DEFAULT ON + close-out docs.

## r111e run (DONE: PASSED 2026-11-30 — G2-2 identity half CLOSED-STABLE) — procedure

Same flow as below (fresh console, rebuild, `AOC_CH77_GENERATIVE=1`, stamp **r111e**, world entry,
log to `ClientLogs/AOC-r111e.log`). This run REVERTS the r111d archetype flip: the SNA archetype is
the pawn CDO again and the design actor spawns 2 km above the spawn point with normal scale — the
**exact geometry the r111c run shipped and you already confirmed as "consistent with the expected
'normal' state"**. The BaseCharacter class-registration trio is gone from the INIT export section
(6 entries again). Treat this as a CONFIRMATION run: it should behave exactly like r111c.

**PASS =**
1. **World entry succeeds with NO client crash** (the r111d failure mode) and the usual baseline
   behavior (model, stat bar, action bar, nametag as the r110b/r111c baseline).
2. ZERO occurrences of each (same grep list): `NetChecksumMismatch`, `ReadContentBlockPayload FAILED`,
   `Bunch.IsError` count-identical (6 = baseline), `ConnectionLost`, `Unresolved Archetype`,
   `Mismatch read`, `Invalid replicated field`.
3. Server marker: `>> ch77 design-actor window GENERATIVE r111e`.
4. POSITIVE evidence (best-effort grep — the window completed and the pawn-CDO actor constructed):

```
grep -e "SerializeNewActor END" ClientLogs/AOC-r111e.log | grep "Channel: 77"
```

This should print `Actor: PlayerPawn_C_<number>` (the construct-proven archetype; the r111d crash
never reached this line). (If `SerializeNewActor END ... Channel: 77` is MISSING, the window didn't
complete — check the stamp is r111e.) Error-family counts identical to the r110b/r111 baseline
otherwise.

**On PASS:** the identity surface of model (b) is COMPLETE and stable (ghost parked 2 km up,
r111c-equivalent) -> G2-3 (per-cast 602 FastArray deltas off the live `ServerTriggerAbility`
detector) ships behind the same gate.

**On another CRASH** (should not happen — this is the proven geometry): grab the newest
`%LOCALAPPDATA%\AOC\.sentry-native\reports\*.dmp` and tell me; `Debugging/mp_triage.py` +
`Debugging/mp_stack.py` turn a dump into the faulting RVA in seconds and I'll diff it against the
r111d signature.

## What is shipped (all gate-OFF = today's byte-identical baseline)

- `src/Aoc.GameServer/World/GameplayActorRegistry.cs` — the mint table: design actor + six
  components at player-block slots +26..+38, our session ServerId, `RandomHash` randomizers,
  checksums 0 (the skip sentinel), and the archetype = the PAWN CDO (`Default__PlayerPawn_C`,
  static 0|0) — the only construct-proven class after the r111d BaseCharacter AV; ghost handled by
  `GhostAltitudeOffset` (2 km). The registry header carries the full ARCHETYPE SAGA — read it
  before touching the constant.
- `src/Aoc.GameServer/Protocol/Emit/GameplayActorEmitter.cs` — the two-bunch window on **ch77**:
  INIT = control+open+partial-initial+PME, content = the export section ONLY (the genuine initial
  was exactly that); CLOSER = partial-final, content = SNA (actor/archetype/level + the pawn's
  spawn-transform shape) + the 9-bit A1 actor-root empty changelist + six component blocks
  (5 stably + StatsComponent dynamic, all SIP(0)).
- Wiring: `NativeConnectSequencer` rides the window AFTER the ch3/ch19 post-init tracks; seqs
  from `NextReliableChSeq(77)`; console marker `ch77 design-actor window GENERATIVE r111`.
- Gate: **`AOC_CH77_GENERATIVE=1`** (default OFF). NEVER set `AOC_SEND_ABILITY_REPLY` (the dead
  r58-r63 replay — test-oracle only).
- `src/Aoc.GameServer/Protocol/Emit/GameplayCooldownReplyEmitter.cs` (r111g + r111h fix) — the
  per-cast COOLDOWN reply, DUAL CARRIER (ch19 PAWN primary + ch77 ghost control): ONE plain
  reliable bunch per carrier = the AbilityComponent block + the Cooldowns fast-array delta window
  (grammar pinned from the client's own reader clones `sub_1D43620`/`sub_59D6960` in IDA):
  `[SI(3,24)][SIP][1b][A=8][B=0][C deletes][D ops]` + ops
  `[u32 elementId][FCooldownInst: i64 designGuid | 1b Triggered | f32 InitialCooldown(8.0) |
  f64 SyncStart | f64 SyncEnd | u32 Charges] = 257 bits` (r111i: bool = 1 bit — the 8-byte form
  was r111h's `Mismatch read`). Handle 3 = net-decl order sans bReplicates (the
  r111g live probe consumed handle 4 as `ReplicatedActiveAbilities`). Design guid = predicted +
  `0x20000100 << 32` (the prediction law). Expiry REMOVE ~8.2 s later rides the post-spawn
  keepalive drain (fans out to both carriers). The emitter header carries the FULL cracked law —
  read it before touching the constants.
- Wiring: `ClientSession` gained `Ch77AbilityComponent` (closer mint, registry entry 4 of the
  design-actor block) + `Ch19PawnAbilityComponent` (r111h: the pawn's `block.AbilityComponent` =
  block+6 + `SpawnEmitters.RandomHash` — the exact triple the client resolves the cast RPC sender
  to) + `Ch77EpochMs` (window-arm instant = the sync-double time basis) + the element-id counter +
  the pending-removals queue (drained by the 1 Hz keepalive Task under `Ch77CooldownLock`, shared
  element ids); `GameServer`'s `BC 73 0F F1` detector now fires the cooldown ADD on BOTH carriers
  (the r111f stat pulse moved behind `AOC_CH77_STAT_PULSE=1`, default OFF).
- Offline arbitration already done: `GameplayActorEmitterTests` 3/3 walks the emitted stream with
  the production readers (header flags + export-section exact consumption + SNA + block walk to
  the EXACT bunch end, all mints, fragment cap held). Law pins: `Ch77GameplayReplyLawTests` 7/7,
  `GameplayActorRegistryTests` 4/4, `GameplayCooldownReplyEmitterTests` 4/4 (ADD/REMOVE walk to
  zero slack + full element re-parse + the prediction-law test).

## Run steps

> **Current procedure = the r111k run section at the top of this doc (stamp r111k,
> `ClientLogs/AOC-r111k-cooldown.log` + the UE4SS probe log).** The steps below are the ORIGINAL r111 identity-half
> procedure, kept for the trail.

1. **Fresh console** (leftover-env law) in `AOC-ROTP-CS`. Rebuild:
   `dotnet build AOC-ROTP-CS.sln`
2. Start the host with the gate: `AOC_CH77_GENERATIVE=1 dotnet run --project src/Aoc.Server`
   - **BUILD STAMP CHECK (law):** the `[HOST] BUILD STAMP:` line must read **r111**. If not, STOP
     and rebuild — never burn a client run on a stale host.
3. Launch the client via the normal path; log to `ClientLogs/AOC-r111-ch77-window.log`.
4. Enter the world with the usual test character; stand ~30 s; do 2-3 cosmetic casts (no
   arbitration value here — this run is identity-only); exit cleanly.

## PASS checklist (vs the r107p/r110b baseline profile)

1. World entry succeeds; model, stat bar, action bar, nametag — all as the r110b baseline.
2. ZERO occurrences of each (grep the client log): `NetChecksumMismatch`,
   `ReadContentBlockPayload FAILED`, `Bunch.IsError`, `ConnectionLost`,
   `Unresolved Archetype`, `Mismatch read`, `Invalid replicated field`.
3. The server console shows the marker: `>> ch77 design-actor window GENERATIVE r111 (2 bunches,
   chSeq N..N+1, ...) sent after the post-init tracks`.
4. POSITIVE registration evidence (best-effort grep, NOT a hard gate — the client logs these only
   at verbose levels): the six component paths resolving / NetGUID registrations on the new
   channel (`AlignmentComponent`, `InteractInfo`, `BaseCharacterInfo`, `CombatInfo`,
   `AbilityComponent`, `StatsComponent`); the client's `ReceiveNetGUIDBunch` covering the ch77
   bunches.
5. Error-family counts (corrupt-partial BitsLeft residuals, PVP, NodeAudio) IDENTICAL to the
   r110b baseline log — no new family, none removed either (identity-only run).

**PASS =** 1 + 2 + 3 (+5). Then G2-3 (per-cast 602 FastArray deltas off the live
`ServerTriggerAbility` detector) ships behind the same gate for the model-(b) run.

## If PARTIAL/FAIL — bisect order (report which line fired; do NOT re-enable the replay)

1. **`NetChecksumMismatch`** on a component path → the checksum-0 sentinel theory failed for the
   FLAG-SET form on this registration class → next cut = `HasChecksum=false` on the six leaves
   (one-line registry change; PLAN §4 Q-CHECK reopen).
2. **`Unresolved Archetype`** → swap the registry archetype to the MINTED pawn CDO pair
   (`SpawnEmitters.PawnClassCdoGuid`, the ch4-live form) + carry its export pair on the ch77 INIT.
3. **Window parks ("outdated bunch" flood on ch77)** → base-seq: confirm the marker chSeqs vs the
   client's ch77 `InSeq` lines.
4. **Block-level desync (`ReadContentBlockPayload FAILED`)** → the stably-form components: bisect
   to the 6-block stream's StatsComponent dynamic form (drop it first — the delta target can be
   created class-form later via the r61 class-chain append).
5. Any FATAL → capture the surrounding ±20 client-log lines + the server marker line; the offline
   walk tests pin what the client SHOULD have seen, so the diff localizes fast.
