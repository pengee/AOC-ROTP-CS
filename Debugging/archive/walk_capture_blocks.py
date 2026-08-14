#!/usr/bin/env python
"""
Walk the captured PC spawn fixture's content-block region (bits 4126..EOF) with the
IDA-grounded ContentBlockReader grammar (ContentBlockReader.cs). Settles whether the
emitter's 2-block truncation (PcV3BlockGenerator.WriteV3Blocks stops at 4372) matches
the capture or whether blocks 3-6 exist (memory v3-region-start-4126: 6 blocks @4126..4835).

Grammar (sub_143F2C340 ReadContentBlockHeader + sub_143F2DA40 ReadContentBlockPayload):
  bit0 = bHasRepLayout, bit1 = bIsActor
  if bIsActor:  actor-root (no sub-guid/stably/class/outer)
  else:
    SubObjNetGUID = SerializeObject (SIP index, or 128-bit GUID when SIP > 0xFFFF)
    bStablyNamed  = bit
    if !bStablyNamed:
      (EngineNetVer >= 30) bDeleted = bit
        if bDeleted: CloseReason = UInt8; objectDeleted=true; return (NO payload)
        else:        ClassNetGUID = SerializeObject
      if !objectDeleted && EngineNetVer >= 18:
        bOuterIsActor = bit
        if !bOuterIsActor: OuterNetGUID = SerializeObject
  if !objectDeleted: NumPayloadBits = SIP; SetData(NumPayloadBits)
"""
import sys

CONTENT_BLOCK_START = 4126  # SpawnHeaderReader.ContentBlockStart

def bit(data, i):
    return (data[i >> 3] >> (i & 7)) & 1

class Reader:
    def __init__(self, data):
        self.data = data
        self.pos = 0
    def read_bit(self):
        b = bit(self.data, self.pos); self.pos += 1; return b
    def read_bits(self, n):
        v = 0
        for _ in range(n):
            v |= self.read_bit() << (self.pos - 1 - (self.pos - n - 1))
        # simpler: accumulate
        out = 0
        for i in range(n):
            out |= bit(self.data, self.pos - n + i) << i
        return out
    def read_uint8(self):
        return self.read_bits(8)
    def read_sip(self):
        """Byte-granular SIP: 7 value bits per byte (bits 1-7), continuation = bit 0."""
        v = 0; shift = 0
        while True:
            byte = self.read_uint8()
            v |= (byte >> 1) << shift
            if not (byte & 1): break
            shift += 7
        return v
    def read_guid128(self):
        obj_lo = self.read_bits(32); obj_hi = self.read_bits(32)
        srv = self.read_bits(32); rnd = self.read_bits(32)
        return (obj_lo | (obj_hi << 32), srv, rnd)
    def read_subguid(self):
        """SIP index, or 128-bit GUID when SIP value > 0xFFFF (rewind+full)."""
        save = self.pos
        sub = self.read_sip()
        if sub > 0xFFFF:
            self.pos = save
            return ("full128",) + self.read_guid128()
        return ("sip", sub)

def walk(data, start, end, label):
    r = Reader(data)
    r.pos = start
    idx = 0
    while r.pos < end:
        block_start = r.pos
        if end - r.pos < 2:
            print(f"{label} block {idx} @{block_start}: <2 bits left ({end - r.pos}) — stream end")
            break
        bHasRep = r.read_bit()
        bIsActor = r.read_bit()
        if bIsActor:
            kind = f"ActorRoot{'RepLayout' if bHasRep else 'NoRepLayout'}"
            # payload: SIP + data
            num = r.read_sip()
            payload = r.pos
            r.pos += num
            print(f"{label} block {idx} @{block_start}: [{bHasRep}][{bIsActor}] {kind} payloadSIP={num} bits {payload}..{r.pos} consumed={r.pos-block_start}")
        else:
            guid = r.read_subguid()
            stably = r.read_bit()
            deleted = False
            close_reason = None
            class_guid = None
            if not stably:
                bDeleted = r.read_bit()
                if bDeleted:
                    close_reason = r.read_uint8()
                    deleted = True
                else:
                    class_guid = r.read_subguid()
                if not deleted:
                    bOuterIsActor = r.read_bit()
                    outer = None
                    if not bOuterIsActor:
                        outer = r.read_subguid()
            kind = "StablyNamed" if stably else ("Deleted" if deleted else "Dynamic")
            extra = ""
            if deleted:
                extra = f" closeReason=0x{close_reason:02X}"
            elif stably:
                extra = ""
            if not deleted:
                num = r.read_sip()
                payload = r.pos
                r.pos += num
                extra += f" payloadSIP={num} bits {payload}..{r.pos}"
            print(f"{label} block {idx} @{block_start}: [{bHasRep}][{bIsActor}] {kind} guid={guid} stably={stably}{extra} consumed={r.pos-block_start}")
        idx += 1
    print(f"{label}: {idx} blocks walked, final pos {r.pos} of {end}")

def main():
    path = sys.argv[1] if len(sys.argv) > 1 else "src/Aoc.Server/Resources/captured_pc_spawn_reassembled.bin"
    with open(path, "rb") as fh:
        data = fh.read()
    total_bits = len(data) * 8
    print(f"fixture {path}: {len(data)} bytes = {total_bits} bits; walking {CONTENT_BLOCK_START}..{total_bits}")
    walk(data, CONTENT_BLOCK_START, total_bits, "capture")

if __name__ == "__main__":
    main()
