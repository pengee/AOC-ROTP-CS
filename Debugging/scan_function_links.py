"""Scan AOCClient-Win64-Shipping.exe .rdata for UE5 FClassFunctionLinkInfo arrays.

Link entry layout (16 bytes): { UFunction* (*CreateFunctionPtr)(); const char* Name; }
=> name-pointer qwords appear every 16 bytes. A long consecutive chain of such
qwords = one class's UFunction registration array, in ORDINAL ORDER.

Goal: ordinals of RequestInitializeCharacter / ClientInitializeCharacter /
ServerAcknowledgePossession / ClientRestart inside AAoCPlayerController's array
(relative distances fingerprint both wire directions even without base offsets).

Output: Debugging/function_link_scan.json
"""
import json
import struct
import sys

EXE = r"D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe"
OUT = r"D:\DEV\AOC\AOC-ROTP-CS\Debugging\function_link_scan.json"

TARGETS = {
    "RequestInitializeCharacter",
    "ClientInitializeCharacter",
    "ServerAcknowledgePossession",
    "ClientRestart",
    "ClientRetryClientRestart",
    "ServerCheckClientPossession",
    "ServerRestartPlayer",
    "ServerSetSpectator",
}

data = open(EXE, "rb").read()
print(f"exe: {len(data)/1e6:.1f} MB", file=sys.stderr)

# ---- PE parse ----
pe_off = struct.unpack_from("<I", data, 0x3C)[0]
assert data[pe_off:pe_off + 4] == b"PE\0\0"
coff = pe_off + 4
num_sec = struct.unpack_from("<H", data, coff + 2)[0]
opt_size = struct.unpack_from("<H", data, coff + 16)[0]
magic = struct.unpack_from("<H", data, coff + 20)[0]
assert magic == 0x20B, f"not PE32+: {magic:#x}"  # PE32+: ImageBase is qword at opt+24
image_base = struct.unpack_from("<Q", data, coff + 20 + 24)[0]
sec_tab = coff + 20 + opt_size

sections = []
for i in range(num_sec):
    o = sec_tab + i * 40
    name = data[o:o + 8].rstrip(b"\0").decode()
    vsize, va, rsize, roff = struct.unpack_from("<IIII", data, o + 8)
    sections.append((name, va, vsize, roff, rsize))
    print(f"  {name:8s} va={va:#x} vs={vsize:#x} ro={roff:#x} rs={rsize:#x}", file=sys.stderr)

def va_to_off(va):
    rva = va - image_base
    for name, sva, svs, roff, rsz in sections:
        if sva <= rva < sva + max(svs, rsz):
            d = rva - sva
            if d < rsz:
                return roff + d
    return None

rd = next(s for s in sections if s[0] == ".rdata")
rd_va_start = image_base + rd[1]
rd_va_end = rd_va_start + rd[3]
rd_bytes_start, rd_len = rd[3], rd[4]

# ---- pass 1: qwords in .rdata that point at plausible ASCII strings ----
# name_ptr_qwords: list of VAs
name_vas = []
off = rd_bytes_start
end = rd_bytes_start + rd_len - 8
mv = memoryview(data)
while off < end:
    q = struct.unpack_from("<Q", data, off)[0]
    if rd_va_start <= q < rd_va_end:
        toff = va_to_off(q)
        if toff is not None:
            b0 = data[toff]
            if 32 <= b0 < 127:
                raw = data[toff:toff + 80]
                nul = raw.find(0)
                if 2 <= nul <= 60:
                    try:
                        s = raw[:nul].decode("ascii")
                    except UnicodeDecodeError:
                        off += 8
                        continue
                    if all(32 <= ord(c) < 127 for c in s):
                        name_vas.append((image_base + off, s))
    off += 8
print(f"name-pointer qwords found: {len(name_vas)}", file=sys.stderr)

# ---- pass 2: chains of name-ptrs spaced exactly 16 bytes (link arrays) ----
by_va = dict(name_vas)
chains = []
cur_start = None
prev_va = None
count = 0
for va, s in name_vas:
    if prev_va is not None and va - prev_va == 16:
        count += 1
    else:
        if count >= 12:
            chains.append((cur_start, count))
        cur_start, count = va, 1
    prev_va = va
if count >= 12:
    chains.append((cur_start, count))
print(f"link-array chains (>=12): {len(chains)}", file=sys.stderr)

# ---- pass 3: report chains containing targets ----
result = {"image_base": hex(image_base), "chains": []}
for start_va, n in chains:
    names = []
    va = start_va
    for i in range(n):
        names.append(by_va[va])
        va += 16
    hits = {t: i for i, t in enumerate(names) if t in TARGETS}
    if hits:
        result["chains"].append({
            "array_ea": hex(start_va),
            "count": n,
            "first5": names[:5],
            "targets": {k: {"ordinal": v} for k, v in hits.items()},
            "names_around_targets": {
                t: names[max(0, i - 3):i + 4]
                for t, i in hits.items()
            },
        })

for ch in result["chains"]:
    print(f"\nchain @ {ch['array_ea']} len={ch['count']}")
    print(f"  first: {ch['first5']}")
    for t, info in sorted(ch["targets"].items(), key=lambda kv: kv[1]["ordinal"]):
        print(f"  {t}: ordinal {info['ordinal']}")
        print(f"    ctx: {ch['names_around_targets'][t]}")

# persist FULL name lists for every chain (calibration lookups without rescanning)
result["all_chains"] = [
    {"array_ea": hex(start_va), "count": n,
     "names": [by_va[start_va + 16 * i] for i in range(n)]}
    for start_va, n in chains]
json.dump(result, open(OUT.replace(".json", "_full.json"), "w"), indent=0)
print(f"\n-> {OUT} + {OUT.replace('.json', '_full.json')}", file=sys.stderr)
