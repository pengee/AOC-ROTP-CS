path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
def bit(data,i):
    return (data[i>>3] >> (i&7)) &1
class R:
    def __init__(self,data,pos):
        self.data=data
        self.pos=pos
    def read_bit(self):
        b=bit(self.data,self.pos)
        self.pos+=1
        return b
    def read_uint8(self):
        v=0
        for i in range(8):
            v |= self.read_bit() << i
        return v
    def read_sip(self):
        v=0
        shift=0
        while True:
            byte=self.read_uint8()
            v |= ((byte>>1)&0x7F) << shift
            if not (byte &1):
                break
            shift+=7
        return v
    def read_guid128(self):
        obj_lo=self.read_bits(32)
        obj_hi=self.read_bits(32)
        srv=self.read_bits(32)
        rnd=self.read_bits(32)
        return (obj_lo | (obj_hi<<32), srv, rnd)
    def read_bits(self,n):
        v=0
        for i in range(n):
            v |= self.read_bit() << i
        return v
    def read_subguid(self):
        save=self.pos
        sub=self.read_sip()
        if sub>0xFFFF:
            self.pos=save
            return ("full128",)+self.read_guid128()
        return ("sip",sub)
r=R(data,4140)
for idx in range(10):
    start=r.pos
    if r.pos>=len(data)*8:
        break
    bHasRep=r.read_bit()
    bIsActor=r.read_bit()
    print(f"Block {idx} start {start} header [{bHasRep}][{bIsActor}]")
    if bIsActor:
        num=r.read_sip()
        print(f"  ActorRoot payload SIP {num} -> pos {r.pos+num}")
        r.pos+=num
    else:
        guid=r.read_subguid()
        stably=r.read_bit()
        print(f"  guid {guid} stably {stably} pos {r.pos}")
        if not stably:
            bDeleted=r.read_bit()
            print(f"   bDeleted {bDeleted}")
            if bDeleted:
                close=r.read_uint8()
                print(f"    closeReason {close}")
            else:
                class_guid=r.read_subguid()
                print(f"    class_guid {class_guid}")
                bOuterIsActor=r.read_bit()
                print(f"    bOuterIsActor {bOuterIsActor}")
                if not bOuterIsActor:
                    outer=r.read_subguid()
                    print(f"     outer {outer}")
        if not (bIsActor and False): # not deleted? simplified
            # Check if deleted
            # Re-parse to know if deleted
            pass
        # For simplicity, read payload sip
        num=r.read_sip()
        print(f"  payload SIP {num} -> pos {r.pos+num}")
        r.pos+=num
    print(f"  next start {r.pos}")
