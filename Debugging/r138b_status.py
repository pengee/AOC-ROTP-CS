# Insert the r138b LIVE-PASSED STATUS entry above the 2026-12-19e entry; demote that one to Prior.
p = r"docs\STATUS.md"
t = open(p, encoding="utf-8").read()

anchor = "> **Updated:** 2026-12-19e (r137 FINAL, offline - "
assert anchor in t, "anchor missing"

entry = (
    "> **Updated:** 2026-12-20 (r138b, LIVE PASSED 2026-12-20 - **the ack pacer is WINDOWED; the failed "
    "triple-flag boot is root-caused and fixed**) - the 12-19 triple-flag boot (BCI identity + CIC probe 173 + "
    "archetype drive) FAILED with a rollback to character select, yet the client log proved the WIRE GRAMMAR WAS "
    "FULLY EXONERATED: zero `Mismatch read`/`BunchIsError`/`bIncompatible`/`NetFaultState` (every flag payload "
    "parsed), and the ServerUpdateLevelVisibility flood (h3218/h390) is normal Verra WP streaming - IDENTICAL in "
    "the PASS-era logs `ClientLogs/AOC_5429E4D3D50D0000.log` + `ClientLogs/AOC_5429E4DE51B1008D.log`. The killer "
    "was server-side: the strict per-bunch `SendAckPaced` (wait for the client's cumulative ack to cover EACH "
    "carrier before the next send) serialized the ch19 reliable stream at 2s x 20 bunches during a normal load "
    "hitch (`!! ack-paced send timeout ch19 seq=318..337`); the client then saw `USOCK_Closed` 18ms after cleanly "
    "parsing the ch19 GUID bunch - the close came from OUTSIDE the emission logic (the server has no per-session "
    "close path; the console tail was not captured, external kill/crash suspected but moot). FIX (r138b): window "
    "pacing - `NativeConnectSequencer.AckWindowClear(carrier, ack)` returns true unless the carrier leads the "
    "ack by more than `AckPaceWindow=16` packets (in-flight bounded under the 2026-10-10c full-freeze overflow "
    "ceiling; healthy acks cost ZERO time), 2s valve kept; math pinned by `SequencerAckPacingTests` (6 facts "
    "incl. wrap). Banner `BUILD STAMP: r138b`, reply label `>> STORAGE-REPLY r138b`. **LIVE VERDICT (2026-12-20 "
    "isolation boot, `AOC_BCI_IDENTITY=1` only, no CIC probe, no ARCHETYPE_DRIVE): PASS** - banner confirmed, "
    "10,048-line session: flow Welcomed -> IntrepidInitialize -> RequestInitializeCharacter -> "
    "InitializeHUDModeForInGame -> ch19 GUID bunch ~500ms later, ZERO bad tokens (no Mismatch read/BunchIsError/"
    "USOCK_Closed/NET_ERROR), exactly ONE 'Welcomed by server' = NO rollback - the client then spent ~94 healthy "
    "in-world seconds (goblin/guard actor channels replicated) and the 269 `CleanupWorld for Verra_World_Master` "
    "lines all sit inside the final 500ms as session-END teardown (`bSessionEnded=true`) when the client exited, "
    "NOT the failed boot's mid-load rollback burst. THE BCI IDENTITY BLOCK (race/gender ordinals on the "
    "ch3 BCI chain) IS VALIDATED LIVE. Suite `Aoc.GameServer.Tests` 813 passed / 5 skipped (6 new), "
    "`Aoc.Protocol.Tests` 154, `Aoc.DocTests` 11. STILL OWED: the TRUE B5 boot (client-CREATED Mage + "
    "`AOC_ARCHETYPE_DRIVE=1` - the Mage profile blockBits=24583 has never been exercised; every boot to date "
    "entered the existing Bard), and the CIC experiment proper (banked default handle vs 173 probe - the probe is "
    "non-wire and deprioritized).\n> \n"
)

t = t.replace(anchor, entry + "> Prior 2026-12-19e (r137 FINAL, offline - ", 1)
open(p, "w", encoding="utf-8", newline="\n").write(t)
print("STATUS entry inserted")
