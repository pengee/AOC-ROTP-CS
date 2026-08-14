#!/usr/bin/env python
import sys
sys.path.insert(0, '.')
# Re-use logic from walk_capture_blocks
def bit(data, i):
    return (data[i >> 3] >> (i & 7)) & 1

class Reader:
    def __init__(self, data):
        self.data = data
        self.pos = 0
    def read_bit(self):
        b = bit(self.data, self.pos); self.pos += 1; return b
    def read_uint8(self):
        v=0
        for i in range(8):
            v |= self.read_bit() << i
        return v
    def read_sip(self):
        v=0; shift=0
        while True:
            byte=self.read_uint8()
            v |= (byte >> 1) << shift
            if not (byte & 1): break
            shift +=7
        return v
    def read_guid128(self):
        obj_lo=self.read_bits(32); obj_hi=self.read_bits(32); srv=self.read_bits(32); rnd=self.read_bits(32)
        return (obj_lo | (obj_hi << 32), srv, rnd)
    def read_bits(self, n):
        out=0
        for i in range(n):
            out |= self.read_bit() << i
        return out
    def read_subguid(self):
        save=self.pos
        sub=self.read_sip()
        if sub>0xFFFF:
            self.pos=save
            return ("full128",)+self.read_guid128()
        return ("sip", sub)

def walk(data, start, end, label):
    r=Reader(data)
    r.pos=start
    idx=0
    while r.pos<end and idx<20:
        block_start=r.pos
        if end - r.pos <2:
            break
        bHasRep=r.read_bit()
        bIsActor=r.read_bit()
        guid=None
        if not bIsActor:
            guid=r.read_subguid()
            stably=r.read_bit()
            deleted=False
            close_reason=None
            class_guid=None
            if not stably:
                bDeleted=r.read_bit()
                if bDeleted:
                    close_reason=r.read_uint8()
                    deleted=True
                else:
                    class_guid=r.read_subguid()
                if not deleted:
                    bOuterIsActor=r.read_bit()
                    if not bOuterIsActor:
                        outer=r.read_subguid()
            if not deleted:
                num=r.read_sip()
                r.pos+=num
            kind="ActorRoot" if bIsActor else ("StablyNamed" if stably else ("Deleted" if deleted else "Dynamic"))
        else:
            num=r.read_sip()
            r.pos+=num
            kind="ActorRoot"
        print(f"{label} start={start} block {idx} @{block_start}: [{bHasRep}][{bIsActor}] kind={kind} guid={guid} pos={r.pos}")
        idx+=1
        # stop after first few
        if idx>=5:
            break

path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
total=len(data)*8
for start in [4126,4140,4142,4144]:
    print("="*80)
    walk(data,start,total,f"offset")
