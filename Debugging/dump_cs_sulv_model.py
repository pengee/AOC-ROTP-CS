#!/usr/bin/env python3
"""
Dump the FULL structured model for all 11 captured C->S ServerUpdateLevelVisibility
(SULV) fixtures: transport header fields + C->S bunch header + per-cell payload
(49-bit header, flag@46, 32-bit len, 89-char path, 41-bit footer) + trailing bits.

Output: JSON (machine) + a human-readable summary. This JSON is the exact input
model the C# ClientSulvEmitter consumes, so the re-encode is byte-faithful.

Grammar (pinned by sulv_full_model.py / sulv_130b.py):
  transport (152 bits, pktinfo=0):
    magic(32)=0x500c7696, session(2), client(3), handshake(1),
    packed(32) = (seq&0x3FFF)<<18 | (acked&0x3FFF)<<4 | (histCount-1)&0x0F,
    histCount x 32, custom(48), hasPktInfo(1)=0, hasFrameTime(1)
  bunch header (45 bits, NO IsPaused, 152 -> 197):
    isControl(1), isReliable(1), ch SIP,
    hasPkgMapExports(1), hasMustMapGuids(1), isPartial(1),
    [checkSeq ser_int(1024) if reliable],
    nameIsHardcoded(1), nameIdx SIP, bdb ser_int(8192)
  payload: N cells x 834 bits, N = bdb // 834 (no explicit count field)
    cell = header(49) [0x02d1703186 + flag<<46] + len(32)=89 + chars(89*8) + footer(41)=0
  trailing: sentinel(1)=1 + termination(1)=1 + pad-to-byte
"""
import json, os, sys

RES = os.path.join(os.path.dirname(__file__), "..", "src",
                   "Aoc.GameServer.Tests", "Resources")

FIXTURES = [
    "cs_sulv_pkt19_964.bin", "cs_sulv_pkt21_964.bin", "cs_sulv_pkt23_964.bin",
    "cs_sulv_pkt25_964.bin", "cs_sulv_pkt27_964.bin", "cs_sulv_pkt29_964.bin",
    "cs_sulv_pkt20_130.bin", "cs_sulv_pkt22_130.bin", "cs_sulv_pkt24_130.bin",
    "cs_sulv_pkt26_130.bin", "cs_sulv_pkt28_130.bin",
]
MAGIC = 0x500C7696
CELL_BITS = 834


class R:
    def __init__(self, data, pos=0):
        self.d = data; self.pos = pos
        self.eff = len(data) * 8
    def bits(self, n):
        v = 0
        for i in range(n):
            bi = self.pos + i
            if bi >= self.eff: return None
            if (self.d[bi >> 3] >> (bi & 7)) & 1: v |= 1 << i
        self.pos += n
        return v
    def bit(self):
        v = self.bits(1)
        return None if v is None else v == 1
    def ser_int(self, mx):            # AoC SerializeInt, acc=0 mask=1
        if mx <= 1:
            self.pos += 1; return 0
        acc = 0; mask = 1
        while mask + acc < mx:
            b = self.bit()
            if b is None: return None
            if b: acc |= mask
            mask <<= 1
        return acc
    def sip(self):                    # AoC SIP, LSB-first, cont = LSB
        val = 0; shift = 0
        for _ in range(12):
            bv = self.bits(8)
            if bv is None: return None
            val |= (bv >> 1 & 0x7F) << shift
            if (bv & 1) == 0: break
            shift += 7
        return val
    def raw_bytes(self, n):           # n bytes, LSB-first 8-bit groups
        out = bytearray()
        for _ in range(n):
            b = self.bits(8)
            if b is None: return None
            out.append(b)
        return bytes(out)


def parse_packet(path):
    data = open(path, "rb").read()
    r = R(data)

    # --- transport ---
    magic = r.bits(32)
    assert magic == MAGIC, f"{path}: bad magic {magic:#x}"
    session = r.bits(2); client = r.bits(3); handshake = r.bits(1)
    packed = r.bits(32)
    seq = (packed >> 18) & 0x3FFF
    acked = (packed >> 4) & 0x3FFF
    hc = (packed & 0x0F) + 1
    hist = [r.bits(32) for _ in range(hc)]
    custom = r.bits(48)
    has_pi = r.bit()
    jitter = r.ser_int(1024) if has_pi else None
    has_ft = r.bit()
    transport_end = r.pos

    # --- bunch header (NO IsPaused) ---
    is_ctrl = r.bit(); is_rel = r.bit(); ch = r.sip()
    has_pme = r.bit(); has_mmg = r.bit(); is_partial = r.bit()
    check_seq = r.ser_int(1024) if is_rel else None
    name_hard = r.bit(); name_idx = r.sip() if name_hard else None
    bdb = r.ser_int(8192)
    data_start = r.pos

    ncells = bdb // CELL_BITS
    assert bdb % CELL_BITS == 0, f"{path}: bdb {bdb} not multiple of 834"

    # --- cells ---
    cells = []
    for i in range(ncells):
        hdr = r.bits(49)
        flag = (hdr >> 46) & 1
        hdr_other = hdr & 0x3FFFFFFFFF       # bits 0..45
        ln = r.bits(32)
        chars = r.raw_bytes(ln)
        foot = r.bits(CELL_BITS - 49 - 32 - ln * 8)
        cells.append(dict(hdr=hdr, flag=flag, hdr_other=hdr_other,
                          len=ln, n_chars=len(chars),
                          path=chars.rstrip(b"\x00").decode("latin-1"),
                          nul_trailing=chars.endswith(b"\x00"),
                          footer=foot))

    # --- trailing bits to byte boundary ---
    remaining = len(data) * 8 - r.pos
    trail = r.bits(remaining)

    return dict(
        file=os.path.basename(path), nbytes=len(data),
        transport=dict(session=session, client=client, handshake=handshake,
                       seq=seq, acked=acked, hist_count=hc, hist=hist,
                       custom=custom, has_pkt_info=has_pi, jitter=jitter,
                       has_frame_time=has_ft, transport_end_bit=transport_end),
        bunch=dict(is_control=is_ctrl, is_reliable=is_rel, ch=ch,
                   has_pkg_map_exports=has_pme, has_must_map_guids=has_mmg,
                   is_partial=is_partial, check_seq=check_seq,
                   name_is_hardcoded=name_hard, name_idx=name_idx,
                   bdb=bdb, data_start_bit=data_start),
        ncells=ncells, cells=cells,
        trailing_bits=remaining, trailing_val=trail,
    )


def main():
    allp = [parse_packet(os.path.join(RES, f)) for f in FIXTURES]

    # consistency checks
    for p in allp:
        b = p["bunch"]
        assert b["ch"] == 3 and b["is_reliable"] and not b["is_control"]
        assert b["has_pkg_map_exports"] == 0 and b["has_must_map_guids"] == 0
        assert b["is_partial"] == 0 and b["name_is_hardcoded"] == 1
        assert b["name_idx"] == 102
        assert b["data_start_bit"] == 197, f"{p['file']}: ds={b['data_start_bit']}"
        for c in p["cells"]:
            assert c["len"] == 89 and c["nul_trailing"] and c["footer"] == 0
            assert c["hdr_other"] == 0x02D1703186, f"hdr_other={c['hdr_other']:#x}"
        assert p["trailing_val"] is not None

    # constant transport fields across packets?
    sessions = {(p["transport"]["session"], p["transport"]["client"],
                 p["transport"]["handshake"]) for p in allp}
    customs = {p["transport"]["custom"] for p in allp}
    hcs = {p["transport"]["hist_count"] for p in allp}

    print("=== CONSISTENCY ===")
    print(f"all 11 packets: ch=3, reliable, non-control, name_idx=102, "
          f"data_start=197, len=89, NUL-trailing, footer=0, "
          f"hdr_other=0x30C2D1703186  [OK]")
    print(f"(session,client,handshake) values: {sessions}")
    print(f"hist_count values: {hcs}")
    print(f"custom(48) distinct values: {len(customs)}")

    # flag pattern per packet
    print("\n=== FLAG@46 PATTERN (per cell) ===")
    for p in allp:
        flags = [c["flag"] for c in p["cells"]]
        print(f"  {p['file']}: N={p['ncells']} seq={p['bunch']['check_seq']} "
              f"acked={p['transport']['acked']} trail={p['trailing_val']} flags={flags}")

    # per-packet path IDs (the variable 25-char tail)
    PREFIX = "/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/"
    print("\n=== PATHS ===")
    for p in allp:
        for c in p["cells"]:
            path = c["path"]
            assert path.startswith(PREFIX), f"bad prefix: {path!r}"
            tid = path[len(PREFIX):]
            print(f"  {p['file']}: [{c['flag']}] {tid}  (total {len(path)} chars, "
                  f"tail {len(tid)})")

    # write JSON model
    out = os.path.join(os.path.dirname(__file__), "output")
    os.makedirs(out, exist_ok=True)
    jpath = os.path.join(out, "cs_sulv_model.json")
    with open(jpath, "w") as f:
        json.dump(allp, f, indent=2)
    print(f"\nWrote {jpath}")


if __name__ == "__main__":
    main()
