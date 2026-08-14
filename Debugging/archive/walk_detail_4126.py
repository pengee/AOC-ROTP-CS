path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
def bit(i):
    return (data[i>>3] >> (i&7)) &1
pos=4126
def read_bit():
    global pos
    b=bit(pos)
    pos+=1
    return b
def read_uint8():
    v=0
    for i in range(8):
        v |= read_bit() << i
    return v
def read_sip():
    v=0
    shift=0
    while True:
        byte=read_uint8()
        v |= ((byte>>1)&0x7F) << shift
        if not (byte &1):
            break
        shift+=7
    return v
print("start",pos)
bHasRep=read_bit()
bIsActor=read_bit()
print("header",bHasRep,bIsActor)
# read subguid
save=pos
sub=read_sip()
print("sip",sub,"pos",pos)
if sub>0xFFFF:
    pos=save
    obj_lo=0
    for i in range(32):
        obj_lo |= read_bit() << i
    obj_hi=0
    for i in range(32):
        obj_hi |= read_bit() << i
    srv=0
    for i in range(32):
        srv |= read_bit() << i
    rnd=0
    for i in range(32):
        rnd |= read_bit() << i
    print("full128", obj_lo| (obj_hi<<32), srv, rnd)
    print("pos after guid",pos)
else:
    print("sip index",sub)
stably=read_bit()
print("stably",stably)
bDeleted=read_bit()
print("bDeleted",bDeleted)
if bDeleted:
    close=read_uint8()
    print("closeReason",close)
    print("pos",pos)
