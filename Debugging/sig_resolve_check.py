"""
sig_resolve_check.py  -- verify UE-Dumper GObjects/GNames signature resolution.

Run against the AOCClient IDB in IDA (File > Script > Run). Prints where each
sig pattern matches and what pointer address the tool's PtrOffset/PtrExtra
convention resolves to, so we can confirm it equals the known-good targets:

  GObjects  target = 0xD6D20F0   (GUObjectArray + 0x10, from UE5CEDumper)
  GNames   target = 0xD5EDEC0   (GNames pool, confirmed via FName::ToString)

If the resolved address != the expected target, the PtrOffset/PtrExtra (or the
pattern) is wrong -- that is the most likely cause of the dumper's
"Total names: 5 / Total objects: 0 / zero packages" failure.

The tool stores GNames via  `48 89 1D <disp32>` (MOV [rip+disp], RBX) at the end
of an init function (epilogue 48 8B 5C 24 20 / 48 83 C4 28). The MOV writes the
pointer into a global SLOT; the dumper then dereferences that slot. So for
GNames we report the SLOT address, then read the qword stored there and check it
== 0xD5EDEC0.
"""
import ida_bytes, ida_segment, struct as _s

TEXT_START, TEXT_END = 0x1000, 0x9d43000
DATA_START, DATA_END = 0xD1F7000, 0xD1F7000 + 0x8432B4  # .data VA range

GOBJ_EXPECT = 0xD6D20F0
GNAM_EXPECT = 0xD5EDEC0

# Tool convention (games.ini): PtrOffset = byte index of rel32 within the match;
# PtrExtra = bytes added after the rel32 end before adding the rel32.
# Resolved = match + PtrOffset + PtrExtra + 4 + rel32   (UE4SS-style)
GOBJ = dict(sig=b"\x48\x8d\x0d", poff=3, pext=3, expect=GOBJ_EXPECT, name="GObjects")
GNAM = dict(sig=b"\x48\x89\x1d", poff=4, pext=3, expect=GNAM_EXPECT, name="GNames")


def scan(spec):
    op = spec["sig"]
    poff, pext, expect = spec["poff"], spec["pext"], spec["expect"]
    print("\n=== %s  (op=%s PtrOffset=%d PtrExtra=%d, expect target 0x%X) ==="
          % (spec["name"], op.hex(), poff, pext, expect))
    CH = 0x400000
    start = TEXT_START
    prev = b""
    while start < TEXT_END:
        n = min(CH, TEXT_END - start)
        data = ida_bytes.get_bytes(start, n)
        if not data:
            start += n
            continue
        blob = prev + data
        base = start - len(prev)
        idx = 0
        while True:
            i = blob.find(op, idx)
            if i < 0:
                break
            if i + 7 <= len(blob):
                disp = _s.unpack("<i", blob[i+3:i+7])[0]
                # instruction end = match + 7
                resolved = (base + i) + poff + pext + 4 + disp
                print("  match RVA 0x%X -> resolved 0x%X %s"
                      % (base + i, resolved, "(OK)" if resolved == expect else "(MISMATCH)"))
                if spec["name"] == "GNames":
                    # resolved is the SLOT; read the qword stored there
                    slot = resolved
                    if DATA_START <= slot < DATA_END:
                        q = ida_bytes.get_qword(slot)
                        print("      GNames global slot 0x%X holds qword 0x%X %s"
                              % (slot, q, "(==pool OK)" if q == GNAM_EXPECT else "(pool MISMATCH)"))
            idx = i + 1
        prev = blob[-8:]
        start += n


scan(GOBJ)
scan(GNAM)
print("\ndone")
