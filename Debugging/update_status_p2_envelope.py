# -*- coding: utf-8 -*-
# Insert the 2026-10-05 P2 envelope IDA-dig line at the top of the "> Updated:" stack in STATUS.md.
import os

p = r"D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md"
with open(p, "rb") as f:
    text = f.read().decode("latin-1")

assert "> Updated: 2026-10-04i" in text, "expected 2026-10-04i line present"

entry = """> Updated: 2026-10-05 (P2 ENVELOPE IDA DIG COMPLETE - the client's appearance-payload read grammar fully pinned; the missing-initial mystery solved) - (1) THE CLIENT READ GRAMMAR (IDA, RVA, imagebase 0): ReadContentBlockHeader sub_3F2C340 = [bit bOutHasRepLayout][bit bIsActor][SubObjNetGUID = ALWAYS the full 128-bit IntrepidNetGuid via sub_42740F0/sub_141E960 (NO SIP-index form on the wire; guid ObjectId==1 = the path-follows sentinel: 1 flags byte + recursive outer guid + path FString + optional u32 checksum; guid==0 = null)][bit bStablyNamed] -> stably=1 RETURNS immediately (no bDeleted/class/outer); stably=0 -> version-gated bDeleted+CloseReason byte (ver>=30) + class guid + bOuterIsActor+outer (ver>=18). ReadContentBlockPayload sub_3F2DA40 = channel-actor -> 0-bit sub-reader, else slot-51 SIP(NumPayloadBits) (sub_14F5750 = the LSB-continuation chunked varint, 8-bit chunks, 7 data bits, max 5 chunks) then sub_14F5CB0 = the sub-reader with the payload bits copied BIT-WISE from the parent's current position (no byte alignment). The property loop sub_3F2DC60 (ReadFieldHeaderAndPayload) = [bounded handle][slot-51 varint payloadBits][value sub-reader] x k; the flag (*(context)+240)&1 = the MODE A/B selector (Mode A = the named handle->FProperty hash map with Max=mapCount; Mode B = the range-based bounded handle with Max=rangeStart+1+count) - this REFINES the 2.6 nested-prelude interpretation: that bit is the handle-mode selector, not a separate prelude flag. (2) THE MISSING-INITIAL MYSTERY SOLVED: ch19's chSeq-954 initial fragment is GENUINELY ABSENT from the whole capture (a dropped UDP packet) - ch17 and ch18 pawn opens are 2-fragment chains [954,955-final], ch19 = the LOCAL player's pawn = a 5-fragment chain [954(absent),955,956,957,958-final] = the 2026-08-10 memory's "5 partial fragments" count EXACT; ch17/ch18 = distant players = the CDO-shell opens (no appearance data), ch19 carries the appearance. The region#49 (955-958, 29350b) = the TAIL of the appearance block's payload; the appearance block's guid = 10342562|60|1860730596 (byte-aligned at the region's bit0, the session's ServerId+randomizer byte-exact) with its [1][0] header bits ending the absent initial. (3) THE MORPH ARRAY = contiguous 10604..29343 (84 entries, the strides verified across every candidate block boundary), entries = [u32 len][name+NUL][f32 w1=0.0][f32 w2=weight][1 bit] = 32+8*len+65 bits. (4) REMAINING FOR THE EMITTER: the payload's property envelope - the CharacterCustomization property's handle number and the exact TMap serialization form (the FName-as-FString key form + the 2-float+1-bit value vs TMap<FName,float>) - one more focused decode pass on the FName/TMap SerializeItem, then the Phase-B emitter (the 8th/final stably block + the 7th export entry + the multi-fragment chain + AOC_SEND_PAWN_APPEARANCE).

"""

idx = text.index("> Updated: 2026-10-04i")
new_text = text[:idx] + entry + text[idx:]

assert "?" not in entry, "insert text must be ASCII-only (found '?')"

tmp = p + ".tmp"
with open(tmp, "wb") as f:
    f.write(new_text.encode("latin-1"))
os.replace(tmp, p)
print("STATUS.md updated, 2026-10-05 envelope dig line inserted")
