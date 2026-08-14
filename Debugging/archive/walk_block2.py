path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
def bit(i):
    return (data[i>>3] >> (i&7)) &1
pos=4372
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
bHasRep=read_bit()
bIsActor=read_bit()
print("header",bHasRep,bIsActor,pos-2)
if not bIsActor:
    # read subguid
    save=pos
    sub=read_sip()
    print("sip",sub)
    if sub>0xFFFF:
        pos=save
        # read full128
        guid=0
        for i in range(128):
            guid |= read_bit() << i
        print("full128 bits",guid)
    stably=read_bit()
    print("stably",stably)
    # continue
    print("pos",pos)
