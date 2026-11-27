# r107 docs round: STATUS.md open-items row rewrite + round-107 entry insert.
# STATUS.md has exactly 2 NULs (byte-level law) - verify after. Skip-guarded (idempotent).
import sys
sys.stdout.reconfigure(encoding='utf-8')

P = 'docs/STATUS.md'
b = open(P, 'rb').read()
assert b.count(b'\x00') == 2, 'pre NUL count changed'
t = b.decode('utf-8', errors='replace')

# ---- 1. open-items row rewrite -----------------------------------------------
if 'r107 IMPLEMENTED gate-OFF' in t:
    print('SKIP: row already rewritten')
else:
    i0 = t.find('| **Pawn 3D nametag shows \'player\'**')
    assert i0 >= 0, 'row head not found'
    j0 = t.find('\n| **ch77 ability reply**', i0)
    assert j0 > i0, 'row end not found'
    row = ("| **Pawn 3D nametag shows 'player'** (the UI tag shows the character name; the floating "
           "tag reads the client-LOCAL `PS.PlayerName`) | r52 | `Protocol/Emit/PcRootChainEmitter.cs` "
           "(WritePsNameChain) + `Protocol/Emit/PlayerStateV3BlockGenerator.cs` | **r107 IMPLEMENTED "
           "gate-OFF (2026-11-22); ORDINAL A/B RUN OWED**: the v81d fixture-replay trace (11.12) decoded "
           "CLEAN - the genuine PS open (client ch193, NetGUID 10341528/60/1860730596, merge = 1,177b "
           "exports + 1,453b SNA) fired ZERO ReadContentBlockHeader/PAY/property-narration events (the "
           "co-ar 1,453b Goblin ch169 open 1.6s earlier shows the full PAY+HDR+root-walk pattern), and "
           "the ENTIRE 7.77MB capture contains the character name in ZERO encodings (ASCII/UTF-16/+/-1 "
           "shifts) - H2 CONFIRMED: the genuine sets PS.PlayerName purely client-side, never on the "
           "gamewire (the old ch129 'PS carve' was a REMOTE player's PS - SNA actor 7638104968020412622, "
           "not the session guid). Fix = INTRODUCED write: AOC_PS_NAME=1 appends a [1][1] actor-root "
           "block on our PS open carrying the proven wB walk chain [flag0][SIP visit-ord][FString "
           "SpawnProfile.CharacterName][SIP0] (PlayerNamePrivate IS CPF_Net - r43 gate satisfied; "
           "law-form tests PlayerStateNameChainTests 7/7). A/B the visit ordinal 23 (jsonl net-prop "
           "count; the shipped default) vs 24 (PlayerStateSchema handle) per "
           "docs/RUNBOOK-trace-r107-ps.md Run-2; wrong ordinal = restartable desync, LogRep/AddPropertyCmd "
           "names it; flip default ON on PASS (r107b) |")
    t = t[:i0] + row + t[j0:]
    print('row rewritten')

# ---- 2. round-107 entry -------------------------------------------------------
if 'round 107 (THE r107 TRACE DECODED' in t:
    print('SKIP: round entry present')
else:
    j = t.find('### 2026-11-21 - round 106')
    assert j >= 0, 'round 106 heading not found'
    k = t.find('\n### ', j + 10)
    assert k > j, 'no section end after round 106'
    entry = """
### 2026-11-22 - round 107 (THE r107 TRACE DECODED: H2 CONFIRMED - THE NAME NEVER RODE THE GENUINE WIRE AT ALL; the PS root-block name write SHIPPED gate-OFF)

THE USER'S r107 FIXTURE-REPLAY TRACE (v81d property-narration BP set, replay mode, world entry reached) is decoded and
the nametag question is ANSWERED. The client's own events: our PS open rode the capture's own channel identity (ChIndex 193,
NetGUID 10341528/60/1860730596, bunches seq 954 exports-only 1,177b + seq 955 merged 1,453b) and the client read it as
exports + SerializeNewActor and NOTHING MORE - inside the 21:49:24..30 window the trace holds 58 HDR/PAY events (surrounding
NPC/interactable opens) and NONE carries the PS's 1,453b stream; the decisive CONTRAST is the Goblin_Gravehide_C ch169 open
at 21:49:23.548 - SAME archive pointer (0x...104200), SAME merged size (tot=1453): PAY@468 + HDR@468 + the full [1][1] root
WALK/CNTB chain. The PS fired zero of that pattern. Corroborated by the CAPTURE-WIDE scan: 'boonthug' in ASCII, UTF-16LE,
+1/-1 shift and capitalized variants = ZERO hits across all 7,774,313 bytes of replay_data.bin. The r107-recon 'genuine PS
window' (ch129 carve) was ALSO corrected: its SNA actor 7638104968020412622 is a REMOTE player's PlayerState, not ours - the
Blk0..Blk7 offline block parse was never client-validated (the v81d window decode proves OUR PS open has no blocks at all).
VERDICT = H2: the genuine's tag name is set purely CLIENT-SIDE; the introduced write is the only path.
CAVEAT ON THE READ PATH (banked): ch194 NodeLayoutReplicator's open at 25.158 registered AddPropertyCmd property names with
NO HDR/WALK events - the command-tree initial-state form (sub_3F2DC60 property loop, NOT sub_3F2C340) exists on this build;
the introduced write uses the CNTB walk form which is LIVE-PROVEN on THIS connection (wB chain r72b), so the A/B run also
arbitrates the path (if the walk chain is refused, the failure is a restartable desync, LogRep-named).

IMPLEMENTED (gate DEFAULT OFF, stamp r107): SpawnProfile.PsNameWrite + PsNameVisitOrdinal (CommandLineArgs AOC_PS_NAME,
AOC_PS_NAME_ORD - sequencer arming line prints the ordinal + name); PlayerStateV3BlockGenerator.Build appends, after the
SNA, one [1][1] actor-root block (ActorBuilder.WriteV3ChannelActorBlock) whose payload is PcRootChainEmitter.WritePsNameChain
= [flag0][SIP visit-ord][FString SpawnProfile.CharacterName][SIP0] - the proven wB grammar, no per-entry lengths.
New PlayerStateNameChainTests (7): gate-OFF payload = exports+SNA exactly (388b SNA decoded at the export boundary);
gate-ON prefix bit-identical + exact appended size; chain round-trips ordinal/magic/FString/terminator with zero residue
(23/24/130 - the two-byte SIP continuation path); long-name ride; empty-name guard. Suite: GameServer.Tests 657 passed /
5 skipped (baseline 650+7), DocTests 9/9, Protocol 154, Services 37, Store 6, Tether 19; the only failure is the
live-env-only ClearTextGrpcTests (needs the plaintext h2c host on :5001). NEXT = RUNBOOK-trace-r107-ps.md Run-2:
live A/B ordinal 23 -> (if needed) 24, no debugger needed; PASS = the 3D tag shows the character name + no new error
family -> FLIP DEFAULT ON (r107b).

"""
    t = t[:k] + entry + t[k:]
    print('round entry inserted at', k)

out = t.encode('utf-8')
assert out.count(0) == 2, 'NUL count drifted: %d' % out.count(0)
open(P, 'wb').write(out)
print('written; NULs == 2 verified')
