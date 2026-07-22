"""Find which PropPointers run has a valid property at rep_index 221."""
import idc, idaapi, idautils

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

print("runs with L>=221 that have a valid prop at index 221:")
for L, start in runs:
    if L < 221:
        continue
    nm = name_of_fprop(idc.get_qword(start + 221 * 8))
    if nm:
        # also print first name to identify the class
        first = name_of_fprop(idc.get_qword(start))
        print(f"  L={L} @{hex(start)} first='{first}'  [221]={nm}")
