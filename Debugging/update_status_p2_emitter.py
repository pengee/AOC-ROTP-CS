# -*- coding: utf-8 -*-
# Insert the 2026-10-05 P2 emitter-shipped line at the top of the "> Updated:" stack in STATUS.md.
import os

p = r"D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md"
with open(p, "rb") as f:
    text = f.read().decode("latin-1")

assert "> Updated: 2026-10-05" in text, "expected a 2026-10-05 line present"

entry = """> Updated: 2026-10-05b (P2 EMITTER SHIPPED - the Character Appearance block + the 7th export leaf + the multi-fragment pawn open; suite 393/0/5) - (1) THE GRAMMAR VALIDATED END-TO-END on a COMPLETE region: the chSeq-972 chain (78235b, the weapon-appearance data) walks with the IDA-confirmed block grammar to the EXACT end (78235/78235) with every guid passing the session invariant (sid=60, rnd=1860730596); the guids = the stride-2 range 0x9DCCA4..0x9DCCBE (the same range as the appearance block's 0x9DCCA2); the big payloads = the multi-chunk SIPs (147b/155b = 3-4 chunks) exactly as sub_14F5750 reads them (AppearanceEnvelopeWalk -> p2_appearance_envelope.txt). (2) THE EMITTER SHIPPED: AppearanceMorphTable.cs = the Option-2 synthetic table of the capture character's 83 face morphs (name + weight, entry grammar [u32 len][name+NUL][u32 0][f32 w][1 bit] = 32+8*len+65b; RandomChar's entry wraps the opaque numeric zone and is omitted from v1); PawnV3BlockGenerator.WriteAppearanceBlock = the 8th/FINAL content block [1][0][full128 pawn+18][bStablyNamed=1][SIP(payloadBits)][payload] (the IDA stably early-return form); SpawnEmitters.BuildPawnExportEntries + the 7th leaf ("Character Appearance", the run-6 actor-outer + HasChecksum shape, checksum 0 like the 6 proven components); BuildPawnSpawnFragments extended to the N-fragment partial chain (initial + conts + final, each <= 8191-bit BunchDataBits, the bit-wise non-aligned split, ChName on every reliable fragment). CLI: AOC_SEND_PAWN_APPEARANCE (DEFAULT-ON; OFF = the byte-exact run-16 2-fragment shape). Wiring: NativeConnectSequencer -> PlayerPawnSplicer.Assemble(block, profile, includeAppearance). (3) TESTS: PawnAppearanceEmitterTests 4/4 (the 7th leaf form; the 8-block stream round-trips through ContentBlockReader with the morph payload self-decoding all 83 names+weights; the 4-fragment split under the cap reassembling to the identical 8-block stream; the OFF path = the 2-fragment run-16 shape). Full suite 393/0/5. The Aoc.Server host REBUILT explicitly (the binary timestamp verified). (4) LIVE RUN ORACLE (user): the client binds CharacterAppearanceComponent ("Character Appearance" in AOC.log), the mesh-set recreation lines fire at spawn (the REN_M/KAE_M signature), and the pawn body renders; zero new warnings / zero RepIndex errors. RISK (named): the payload's property envelope is the morph array only (v1) - if the client's CharacterCustomization deserialization rejects it the A/B flag isolates the change and the decode informs v2.

"""

idx = text.index("> Updated: 2026-10-05")
new_text = text[:idx] + entry + text[idx:]

assert "?" not in entry, "insert text must be ASCII-only (found '?')"

tmp = p + ".tmp"
with open(tmp, "wb") as f:
    f.write(new_text.encode("latin-1"))
os.replace(tmp, p)
print("STATUS.md updated, 2026-10-05b emitter line inserted")
