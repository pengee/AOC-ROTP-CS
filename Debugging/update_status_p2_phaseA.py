# -*- coding: utf-8 -*-
# Insert the 2026-10-04i P2 Phase A entry at the top of STATUS.md (after the header line).
# Repo-doc rule: read -> compute -> assert -> write temp -> os.replace; latin-1 in/out;
# ASCII-only insert text (scan for '?' which would mark a degraded em-dash/arrow).
import os

p = r"D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md"
with open(p, "rb") as f:
    raw = f.read()
text = raw.decode("latin-1")

assert "> Updated: 2026-10-04h" in text, "expected 2026-10-04h line present"

entry = """> Updated: 2026-10-04i (P2 PHASE A: THE APPEARANCE-PAYLOAD DECODE - the morph table extracted; the entry grammar pinned) - P2 (player completeness, the visible pawn) started per the approved plan; morph values = the capture's decoded table (user-confirmed; per-character mapping = M4, deferred). Phase A shipped `src/Aoc.GameServer.Tests/PawnAppearanceDecode.cs` (4 diagnostics -> p2_appearance_decode.txt / p2_appearance_structure.txt / p2_appearance_ch19.txt / p2_appearance_morphs.txt). (1) THE APPEARANCE OPEN = region#49: ch19, the partial chain chSeq 955->958 (4 fragments 7616+7616+7616+6502), reassembles to 29350 bits (3669B) = EXACTLY the 2026-08-10 memory's appearance-open total (that memory's offsets/CRC came from a gone capture; the size was right); the 2026-09-01 "ch114 pawn open" identification is PROVEN WRONG (ch114 ChSeq 954 = the terrain cell, decoded in Ch114OpenDecode). (2) THE MORPH-ENTRY GRAMMAR PINNED: [u32 len][name+NUL][f32 w1][f32 w2][1 bit] = 32 + 8*len + 65 bits = EXACTLY 249 bits for an 18-char name (the 2026-08-10 model confirmed); w1 = 0.0 constant, w2 = the morph weight, the trailing bit = 0; validated across 80+ consecutive entries. (3) THE MORPH TABLE = 84 entries extracted (RandomChar + Nose_Bridge_Hooked..Eyebrows_Shape2, weights Temples_Width=-0.7 / Cheekbone_UpDown=0.74 / Chin_Jutt=0.455 / Lips_Top_Thickness=0.845 / Nose_Broken_Left=0.469 / ...) + a separate weapon-appearance entry ("Weapon_1H_Scepter") in the chSeq-972 region (78235b) = the weapon-appearance sub-object's data. (4) THE CANDIDATE PAYLOADS CONTAIN NO FSTRINGS OUTSIDE THE MORPH ENTRIES (the FString locator = 0 hits in the census candidates) - consistent with the SDK shape: CharacterAppearanceComponent's net props = AppearanceIDs (TArray<FAppearanceId>), SharedAppearanceInfoId, CharacterCustomization (FCharacterCustomizationSaveData), bForceHideHeldItems (SDK/GameSystemsPlugin_classes.hpp:17811); the client's mesh-set assignment keys on record GUIDs (the DecalScale/MeshSet log lookups). (5) REMAINING (THE ENVELOPE): the property-stream structure wrapping the morph array is NOT pinned - the region's block walks desync at the block after blk2 (SIP garbage); the 1153-bit prefix reads like the AppearanceIDs (6x24B entries, first GUID 0x9DCCA2 near the pawn's range); the "RandomChar" entry (the first, @bit1153) carries a 9331-bit non-FString tail that does NOT match the SDK decal arrays at that position. NEXT: the IDA dig on the client's read of the appearance payload (the RepLayout + the property-loop max), then the Phase-B emitter (the 8th/final stably block + the 7th export entry + the multi-fragment chain + AOC_SEND_PAWN_APPEARANCE).

"""

marker = "> Updated: 2026-10-04h"
idx = text.index(marker)
new_text = text[:idx] + entry + text[idx:]

assert "?" not in entry, "insert text must be ASCII-only (found '?')"

tmp = p + ".tmp"
with open(tmp, "wb") as f:
    f.write(new_text.encode("latin-1"))
os.replace(tmp, p)
print("STATUS.md updated, line 2026-10-04i inserted before 2026-10-04h")
