#!/usr/bin/env python3
# Decode emitted PC bunch #0 from the spawn dump and locate the content-block start.
import re

DUMP = r"C:\Users\penge\AppData\Local\Temp\aoc_spawn_dump.txt"

def parse_raw_section(text, marker):
    lines = text.splitlines()
    out = bytearray(); started = False
    for ln in lines:
        if marker in ln and "RAW" in ln:
            started = True; continue
        if started:
            if ln.strip() == "" or ln.startswith("---"):
                break
            m = re.match(r"\s*[\da-fA-F]+:\s*([0-9a-fA-F ]+)", ln)
            if not m: break
            for tok in m.group(1).split():
                out.append(int(tok, 16))
    return bytes(out)

data = open(DUMP, "r", encoding="latin-1").read()
raw = parse_raw_section(data, "bunch #0")
print(f"raw bunch #0 length = {len(raw)} bytes = {len(raw)*8} bits")

class BR:
    def __init__(self, buf): self.b = buf; self.p = 0
    def bit(self):
        v = (self.b[self.p >> 3] >> (self.p & 7)) & 1; self.p += 1; return v
    def bits(self, n):
        v = 0
        for i in range(n): v |= self.bit() << i
        return v
    def uint32(self): return self.bits(32)
    def guid(self):
        lo = self.uint32(); hi = self.uint32(); srv = self.uint32(); rnd = self.uint32()
        return (lo | (hi << 32), srv, rnd)
    def serialize_int(self, maxval):
        if maxval <= 1: return 0
        accum = 0; mask = 1
        while mask + accum < maxval:
            if self.bit(): accum |= mask
            mask <<= 1
        return accum
    def sip(self):
        value = 0; shift = 0
        for _ in range(10):
            byte = self.bits(8)
            value |= ((byte >> 1) & 0x7F) << shift
            if (byte & 1) == 0: break
            shift += 7
        return value

def parse_header(r):
    r.bit(); r.bit(); r.bit()               # bControl,bOpen,bClose
    if True: pass
    r.bit()                                  # bReplicationPaused
    r.bit()                                  # bReliable
    r.sip()                                  # ChIndex
    r.bit(); r.bit(); r.bit()                # hasPme,hasMbg,isPartial
    if True: r.serialize_int(1024)           # ChSequence
    r.bit(); r.sip()                         # chName hardcoded + EName idx
    return r.serialize_int(8192)             # BunchDataBits

def parse_sna(r):
    r.guid(); r.guid(); r.guid()             # actor, archetype, level
    if r.bit():                              # has loc
        if r.bit():                          # quantize
            prefix = r.serialize_int(128)
            num = prefix & 0x3F
            r.bits(num); r.bits(num); r.bits(num)
    r.bit(); r.bit(); r.bit()                # hasRot,hasScale,hasVel

def decode_blocks(r, label, limit=12):
    print(f"\n--- {label} ---")
    n = 0
    while r.p < bunchDataBits and n < limit:
        pos0 = r.p
        if pos0 + 4 >= bunchDataBits: break
        bhr = r.bit(); bia = r.bit()
        tag = f"[{bhr}{bia}]"
        if bia:
            npb = r.sip()
            print(f"  block@{pos0} {tag} ACTOR-ROOT NumPayloadBits(SIP)={npb}")
            r.p += npb
        else:
            sub = r.guid()
            bsn = r.bit()
            bdel = 0
            if bsn == 0:
                bdel = r.bit()
                if bdel == 0:
                    r.guid()                 # class GUID
            boa = r.bit()
            npb = r.sip()
            print(f"  block@{pos0} {tag} SUBOBJ obj={sub[0]} srv={sub[1]} rnd={sub[2]} stable={bsn} del={bdel} outerIsActor={boa} Npb={npb}")
            r.p += npb
        n += 1
        if r.p >= bunchDataBits: break

bunchDataBits = parse_header(BR(raw))  # placeholder; recompute below properly
# Re-run cleanly capturing positions
r = BR(raw)
bunchDataBits = parse_header(r)
hdr_end = r.p
parse_sna(r)
sna_end = r.p
print(f"BunchDataBits={bunchDataBits}  header ends @ {hdr_end}  SNA ends @ {sna_end}")
print(f"EMITTER content blocks start @ {sna_end}")
print(f"CLIENT content blocks start @ {sna_end + 127}  (after 127-bit SNA residual)")
print(f">>> ALIGNMENT GAP = 127 bits (emitter omits SpawnTailResidual) <<<")

decode_blocks(r, "EMITTER position (no residual) — what the bytes actually contain")

r2 = BR(raw)
parse_header(r2); parse_sna(r2)
r2.p = sna_end + 127
decode_blocks(r2, "CLIENT position (shifted +127)")
