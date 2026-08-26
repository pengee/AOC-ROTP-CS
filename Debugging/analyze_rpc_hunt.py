"""Analyze live_rpc_hunt_<ts>.log from an AOC_RPC_HUNT=1 run.

Calibration logic:
  1. Identify inbound ServerUpdateLevelVisibility RPC bunches by their FString cells
     ("/Verr_World_Master..." visible under some 0..7 bit shift).
  2. For each, brute-parse the LEADING [full-width SI(handle, max)][SIP] fields and collect
     candidate first-field handles.
  3. offset = H_sulv - 132   (engine own-array ordinal of ServerUpdateLevelVisibility)
     => predicted RequestInitializeCharacter = 941 + offset
        predicted ClientInitializeCharacter = 181 + offset
  4. Cross-check TINY (<=64-bit) ch3 bunches against the predicted RIC handle.

Usage: python analyze_rpc_hunt.py [path-to-log]
"""
import glob
import sys

LOGS = sorted(glob.glob(r"D:\DEV\AOC\AOC-ROTP-CS\Debugging\output\live_rpc_hunt_*.log"))

ORD_SULV = 132          # APlayerController array (165 fns)
ORD_RIC = 941           # AAoCPlayerController array (1935 fns)
ORD_CIC = 181


def bits_of(b):
    return [(byte >> i) & 1 for byte in b for i in range(8)]


def bits_to_int(bits, pos, n):
    if pos + n > len(bits):
        return None
    v = 0
    for k in range(n):
        v |= bits[pos + k] << k
    return v


def read_sip(bits, pos):
    value, shift = 0, 0
    while True:
        if pos + 8 > len(bits):
            return None, pos
        g = bits_to_int(bits, pos, 8)
        pos += 8
        value |= (g & 0x7F) << shift
        if not (g & 0x80):
            return value, pos
        shift += 7


def has_verr_string(b):
    """True if '/Ver' appears at ANY bit shift (LSB-first stream, ascii<<shift)."""
    bits = bits_of(b)
    target = [ord(c) for c in "/Ver"]
    n = len(bits)
    for s in range(8):
        ok = False
        for pos in range(0, max(1, n - 40)):
            good = True
            for ci, ch in enumerate(target):
                base = pos + ci * 8 + s
                v = 0
                for k in range(7):
                    if base + k < n and bits[base + k]:
                        v |= 1 << k
                if v != ch:
                    good = False
                    break
            if good:
                ok = True
                break
        if ok:
            return True
    return False


def leading_handle_candidates(payload):
    """Brute (off,width) parses returning (off,width,handle,sip,consumed)."""
    bits = bits_of(payload)
    out = []
    for off in range(0, 6):
        for w in range(6, 15):
            h = bits_to_int(bits, off, w)
            if h is None:
                continue
            sip, p2 = read_sip(bits, off + w)
            if sip is None:
                continue
            out.append((off, w, h, sip, p2))
    return out


def main():
    if len(sys.argv) > 1:
        logs = [sys.argv[1]]
    else:
        logs = LOGS
    if not logs:
        print("no live_rpc_hunt_*.log found")
        return
    path = logs[-1]
    print(f"analyzing {path}")

    sulv_cands = {}
    tiny_ch3 = []
    total = 0
    for line in open(path):
        line = line.strip()
        if not line.startswith("ch="):
            continue
        total += 1
        fields = dict(kv.split("=", 1) for kv in line.split(" ") if "=" in kv)
        ch = int(fields["ch"])
        bits = int(fields["bits"])
        hx = fields["hex"].rstrip()
        payload = bytes.fromhex(hx[: len(hx) // 2 * 2]) if hx else b""
        if ch == 3 and bits <= 64:
            tiny_ch3.append((fields["seq"], bits, payload))
        if has_verr_string(payload):
            # strict grammar read: content starts at bit 0; [SI(handle,w)][SIP(len)][payload]
            # requires len>0 and len to FIT in the remaining bits.
            b = bits_of(payload)
            for w in range(6, 15):
                h = bits_to_int(b, 0, w)
                if h is None:
                    continue
                sip, p2 = read_sip(b, w)
                if sip is None or sip <= 0 or p2 + sip > bits:
                    continue
                sulv_cands[h] = sulv_cands.get(h, 0) + 1

    print(f"bunches: {total}; SULV-shaped: see below; tiny ch3: {len(tiny_ch3)}")

    print("\n-- candidate SULV first-field handles (count) --")
    ranked = sorted(sulv_cands.items(), key=lambda kv: -kv[1])[:15]
    for h, c in ranked:
        off = h - ORD_SULV
        print(f"  H={h:5d} x{c:3d}  => offset={off:+5d}  RIC~{ORD_RIC + off}  CIC~{ORD_CIC + off}")

    print("\n-- tiny ch3 bunches (RequestInitializeCharacter candidates) --")
    for seq, bits, payload in tiny_ch3[:20]:
        print(f"  seq={seq} bits={bits} hex={payload.hex()}")
        for (o, w, h, sip, consumed) in leading_handle_candidates(payload):
            mark = ""
            if sip == 0:
                mark = "   <<< parameterless"
            print(f"    off={o} w={w} handle={h} sip={sip} consumed={consumed}{mark}")


if __name__ == "__main__":
    main()
