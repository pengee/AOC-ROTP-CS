#!/usr/bin/env python3
"""S2 v22 follow-up: decode the PC's replicated-field cmd table from the two raw memory
dumps taken at the v22-trace anchors (2026-10-02).

Anchors (x64dbg_TraceExecLogger_v22_field_table.txt):
  possession (handle 45): cmd = 0x23D2088A360, field = 0x7FF451C4C051 (tagged function,
                          NamePrivate = 49046 = ClientRetryClientRestart), npb=129
  our ack (handle 7):     cmd = 0x23CC305F6A8, field = 0x23AD6CD8F00 (EVEN = a hole ->
                          "Invalid replicated field 7"), npb=306 (envelope re-verified)

Cmd layout (IDA sub_3F2F820 + sub_3F2DC60 Mode-B): 24 bytes per entry,
  [+0x00] ?            [+0x08] handle (u32; the invalid-field log prints [cmd+8])
  [+0x0C] ?            [+0x18] field pointer (bit0 set = tagged UFunction)

Inputs (raw little-endian binaries, saved by the live memory reader):
  Debugging/output/PC/v22_cmds.bin    - dump A: start 0x23D20889460, length 0x1E00
                                        (cmd45 sits at offset 0xF00)
  Debugging/output/PC/v22_funcs.bin   - dump D: start 0x7FF451C4B000, length 0x4000
                                        (the static UFunction cluster; field45&~1 =
                                        0x7FF451C4C050 lives at offset 0x1050)
Optional:
  Debugging/output/PC/v22_node.bin    - dump B: start 0x23AE84E8F00, length 0x300
  Debugging/output/PC/v22_hole.bin    - dump C: start 0x23CC305F5A8, length 0x400

Output: Debugging/output/s2_field_table.txt - the full handle -> field -> FName map with the
resolved ClientAckUpdateLevelVisibility (48745 = 0xBE69) handle, if present in the dump.
"""
import json
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
OUTDIR = ROOT / "output"
PCDIR = OUTDIR / "PC"
DICT = ROOT.parent / "docs" / "reference" / "fname_dictionary.json"

CMD45 = 0x23D2088A360
FIELD45 = 0x7FF451C4C051
ACK_FNAME = 48745  # ClientAckUpdateLevelVisibility

DUMP_A = (PCDIR / "v22_cmds.bin", 0x23D20889460)
DUMP_D = (PCDIR / "v22_funcs.bin", 0x7FF451C4B000)
DUMP_B = (PCDIR / "v22_node.bin", 0x23AE84E8F00)
DUMP_C = (PCDIR / "v22_hole.bin", 0x23CC305F5A8)


def load(path):
    if not path.exists():
        return None
    return path.read_bytes()


def main():
    lines = []
    cmds, cmds_base = load(DUMP_A[0]), DUMP_A[1]
    funcs, funcs_base = load(DUMP_D[0]), DUMP_D[1]
    if cmds is None or funcs is None:
        print("missing dumps: need v22_cmds.bin and v22_funcs.bin under Debugging/output/PC/")
        return 1

    # sanity: locate the possession cmd
    off45 = CMD45 - cmds_base
    h45, f45 = struct.unpack_from("<IQ", cmds, off45 + 8)[0], struct.unpack_from("<Q", cmds, off45 + 0x18)[0]
    lines.append(f"anchor check @+0x{off45:X}: handle={h45} field=0x{f45:X} (expect 45 / 0x{FIELD45:X})")
    if h45 != 45 or f45 != FIELD45:
        lines.append("ANCHOR MISMATCH - the dump base/offsets are off; aborting")
        (OUTDIR / "s2_field_table.txt").write_text("\n".join(lines), encoding="utf-8")
        print("\n".join(lines))
        return 1

    # dictionary
    index_to_name = {}
    if DICT.exists():
        raw = json.loads(DICT.read_text())
        # the dictionary may be {index: name} or a list of entries; normalize
        if isinstance(raw, dict):
            for k, v in raw.items():
                try:
                    index_to_name[int(k)] = v if isinstance(v, str) else v.get("name", f"?{k}")
                except (TypeError, ValueError):
                    pass
        elif isinstance(raw, list):
            for e in raw:
                if isinstance(e, dict) and "index" in e and "name" in e:
                    index_to_name[int(e["index"])] = e["name"]

    def resolve(idx):
        return index_to_name.get(idx, f"FName[{idx}]")

    def name_for_field(field):
        addr = field & ~1
        o = addr - funcs_base
        if o < 0 or o + 0x20 > len(funcs):
            return None, None
        fname_idx = struct.unpack_from("<I", funcs, o + 0x18)[0]
        return fname_idx, resolve(fname_idx)

    lines.append("")
    lines.append("=== handle -> field -> name map (24B entries over dump A) ===")
    ack_handle = None
    n_entries = len(cmds) // 24
    for i in range(n_entries):
        o = i * 24
        handle = struct.unpack_from("<I", cmds, o + 8)[0]
        field = struct.unpack_from("<Q", cmds, o + 0x18)[0]
        if field == 0:
            continue
        tag = "FUNC" if (field & 1) else "prop"
        fname_idx, name = (None, None)
        if field & 1:
            fname_idx, name = name_for_field(field)
            label = name if name else f"(name outside dump D: field=0x{field:X})"
        else:
            label = f"heap/static obj 0x{field:X}"
        if fname_idx == ACK_FNAME:
            ack_handle = handle
            lines.append(f"  >>> ACK FOUND: handle={handle} name={label} (entry #{i}, cmd=0x{cmds_base + o:X})")
        lines.append(f"  cmd=0x{cmds_base + o:X} handle={handle:5d} {tag:4s} field=0x{field:012X} name={label}")

    lines.append("")
    if ack_handle is not None:
        lines.append(f"RESULT: ClientAckUpdateLevelVisibility handle = {ack_handle}")
    else:
        lines.append("RESULT: ack function NOT in this dump window - widen DUMP A around cmd45 "
                     "(or check whether its FName index differs from 48745 in this build).")

    # optional dumps: structure notes only
    for label, spec in (("node", DUMP_B), ("hole", DUMP_C)):
        data, base = spec
        raw = load(data)
        if raw is None:
            continue
        lines.append("")
        lines.append(f"=== optional dump {label} (base 0x{base:X}, {len(raw)} bytes) - first qwords ===")
        for j in range(0, min(len(raw), 0x80), 8):
            (q,) = struct.unpack_from("<Q", raw, j)
            lines.append(f"  +0x{j:03X}: 0x{q:016X}")

    (OUTDIR / "s2_field_table.txt").write_text("\n".join(lines), encoding="utf-8")
    print("\n".join(lines[-5:]))
    print(f"full map -> {OUTDIR / 's2_field_table.txt'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
