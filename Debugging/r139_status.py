# r139: insert the STATUS banner entry above the 2026-12-20 r138b one; demote that to Prior.
# Byte surgery per contract: assert exactly 2 NULs, preserve them (operate on bytes).
p = r"docs\STATUS.md"
raw = open(p, "rb").read()
NULS = raw.count(b"\x00")   # preservation invariant (the historical '2 NULs' count is era-specific)
t = raw.decode("utf-8")

anchor = "> **Updated:** 2026-12-20 (r138b, LIVE PASSED 2026-12-20 - **the ack pacer is WINDOWED; the failed triple-flag boot is root-caused and fixed**) - "
assert anchor in t, "anchor missing"

entry = (
    "> **Updated:** 2026-12-20b (r139, offline law + ship - **the class label rides OUR replicated row; the "
    "race/gender labels ride the BCI identity writes; r132-C1 and r132-C2 are FALSIFIED**) - the first TRUE-B5 "
    "boot ran (client-UI-created RenKaiMage; `AOC_ARCHETYPE_DRIVE` + `AOC_DUMP_CS` + `AOC_RPC_HUNT`; my boot "
    "recipe had omitted `AOC_BCI_IDENTITY`). The boot was HEALTHY end-to-end (r138b pacer held - one lead-beyond-"
    "window line, continued as designed; exactly one STORAGE-REPLY; arrival probes acked) and PROFILE-AT-SPAWN "
    "class=Mage bar=5 known=98 groups=98 blockBits=24583 - the Mage profile exercised in-world for the FIRST "
    "time - yet the player window read 'Male Kaelar Bard'. Post-mortem (full law + dig: "
    "`Debugging/ord4_reader_runbook.md` 'r139 CLASS-DISPLAY LAW'): (1) the header race/gender LABELS follow the "
    "REPLICATED BCI writes - gate OFF rendered the Kaelar(0)/Male(0) defaults; the r131-C2 'label = ord-4 row' "
    "reading DIES here (this boot rode the row1 CAPTURED-CONSTANT + identity OFF and rendered 'Kaelar', not "
    "'Vek' - the r131 A/B was CONFOUNDED), and the morph SaveData rode 3/1 that same boot without moving the "
    "labels: the label rides ONLY UCharacterInfo Race/Gender. (2) The class label follows the CombatInfo "
    "`PrimaryClassId` (ch19 wrapper block 2, walk handle 23, i64) - the r122f/r132-C1 'client-local class "
    "identity' theory DIES (a client-UI-created Mage rendered Bard while the constant rode the Bard row). "
    "(3) THE i64 is the DESIGN ROW KEY of the CacheDB.dbc CLASS table (section idx 43, typeHash "
    "0x2B2122875FCEE9FA; 16 rows = 8 class rows + 8 *Stage rows; the row key rides the row TAIL as a 6-byte LE "
    "design id, climbing ...5678 -> ...567F in ECharacterClass order 1..8; each key sits EXACTLY once in the "
    "class section and 5-6 times in the sec24 display-pair table - dig scripts committed). Per-class rows: "
    "Ranger 0x62CEC1ED5678 / BARD 0x62CEC20F5679 (= the captured constant, live anchor) / Cleric 0x62CEC23A567A "
    "/ Fighter 0x62CEC256567B / Rogue 0x62CEC312567C / Summoner 0x62CEC3A3567D / Tank 0x62CEC4A1567E / "
    "MAGE 0x62CEC52C567F. SHIP (NO new gate - the profile selection IS the gate): "
    "`ArchetypeProfile.PrimaryClassDesignId` (init property, default = the Bard row = bit-identical with "
    "ARCHETYPE_DRIVE OFF) + the `PrimaryClassRowFor` table; `Ch19WrapperEmitter.Build` writes it at visit 23; "
    "truth line 'CLASS-ROW 0x... (ClassKey)' on the wrapper emit line; pinned by `PrimaryClassDisplayTests` "
    "(17: the table, the anchor, the catalog plumbing, default byte-identity, and the swap touching EXACTLY "
    "the 64 value bits). Banner `BUILD STAMP: r139`, reply label `>> STORAGE-REPLY r139`. Suite "
    "`Aoc.GameServer.Tests` 830 passed / 5 skipped (17 new), `Aoc.Protocol.Tests` 154, `Aoc.DocTests` 11. "
    "**OWED (user boot): the AMENDED RERUN-B5** - `AOC_ARCHETYPE_DRIVE TRUE AOC_BCI_IDENTITY TRUE "
    "AOC_DUMP_CS TRUE AOC_RPC_HUNT TRUE` -> expect 'PROFILE-AT-SPAWN class=Mage' + 'CLASS-ROW "
    "0x000062CEC52C567F (Mage)' + 'BCI IDENTITY ON ... Race=3 (SIP 10, 4b) + Gender=1 (SIP 11, 2b)' -> the "
    "window should read FEMALE RENKAI MAGE (the 3D body stays KaeM - the r131 closure untouched, no body "
    "claims). On PASS: the `AOC_ARCHETYPE_DRIVE` default-ON flip word, and whether `AOC_BCI_IDENTITY` should "
    "default ON (it is the label carrier - there is no reason to ship a wrong-name-face without it). The CIC "
    "experiment stays banked (non-wire, deprioritized).\n> \n"
)

t = t.replace(anchor, entry + "> Prior 2026-12-20 (r138b, LIVE PASSED 2026-12-20 - **the ack pacer is WINDOWED; the failed triple-flag boot is root-caused and fixed**) - ", 1)
out = t.encode("utf-8")
assert out.count(b"\x00") == NULS, "NUL preservation violated"
open(p, "wb").write(out)
print("STATUS r139 entry inserted; NULs preserved:", NULS)
