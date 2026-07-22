"""Diagnostic: find .rdata PropPointers runs containing distinctive AoC markers
and dump their first names, to identify the PlayerState / Character classes."""
import idc, idaapi, idautils, os

HERE = os.path.dirname(os.path.abspath(__file__))

def name_of_fprop(ea):
    if ea == 0 or idc.get_segm_name(ea) != ".rdata":
        return None
    np = idc.get_qword(ea)
    if np == 0 or idc.get_segm_name(np) != ".rdata":
        return None
    raw = idc.get_bytes(np, 48)
    if not raw or raw[0] == 0 or not (32 <= raw[0] < 127):
        return None
    n = raw.split(b"\x00")[0].decode("ascii", "replace")
    if len(n) > 60 or not any(c.isalnum() for c in n):
        return None
    return n

def find_runs():
    runs = []
    for seg_ea in idautils.Segments():
        if idc.get_segm_name(seg_ea) != ".rdata":
            continue
        end = idc.get_segm_end(seg_ea)
        ea = seg_ea
        rs = None
        rl = 0
        while ea + 8 <= end:
            nm = name_of_fprop(idc.get_qword(ea))
            if nm is not None:
                if rs is None:
                    rs = ea
                rl += 1
            else:
                if rl >= 3:
                    runs.append((rl, rs))
                rs = None
                rl = 0
            ea += 8
        if rl >= 3:
            runs.append((rl, rs))
    return runs

markers = {"bIsGM", "bIsDev", "CharacterName", "CharacterRace",
           "CharacterArchetype", "CombatSettings", "PrimaryArchetype",
           "CharacterGuildName", "CharacterCitizenNodeId", "PlayerIndex"}

runs = find_runs()
print("total runs:", len(runs))
# For each marker, find runs containing it
for mk in sorted(markers):
    hits = []
    for L, start in runs:
        names = [name_of_fprop(idc.get_qword(start + i * 8)) for i in range(L)]
        if mk in names:
            hits.append((L, start, names))
    print(f"\n=== marker '{mk}' in {len(hits)} runs ===")
    for L, start, names in sorted(hits, reverse=True)[:4]:
        # print first 12 names
        head = ", ".join(n for n in names[:12] if n)
        print(f"  L={L} @{hex(start)}: {head}")
