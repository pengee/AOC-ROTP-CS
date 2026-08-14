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
def read_guid128():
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
    return obj_lo| (obj_hi<<32), srv, rnd

for idx in range(10):
    start=pos
    if pos>=len(data)*8:
        break
    bHasRep=read_bit()
    bIsActor=read_bit()
    print(f"Block {idx} start {start} header [{bHasRep}][{bIsActor}]")
    if bIsActor:
        num=read_sip()
        print(f"  ActorRoot payload SIP {num}")
        pos+=num
        print(f"  ends {pos}")
    else:
        # subguid
        save=pos
        sub=read_sip()
        if sub>0xFFFF:
            pos=save
            guid=read_guid128()
            print(f"  SubObj full128 GUID obj={guid[0]} srv={guid[1]} rnd={guid[2]}")
        else:
            print(f"  SubObj SIP index {sub}")
        stably=read_bit()
        print(f"  stably {stably}")
        if not stably:
            bDeleted=read_bit()
            print(f"  bDeleted {bDeleted}")
            if bDeleted:
                close=read_uint8()
                print(f"  closeReason {close}")
            else:
                class_sub=read_sip()
                print(f"  class SIP {class_sub}")
                bOuterIsActor=read_bit()
                if not bOuterIsActor:
                    outer_sub=read_sip()
                    print(f"  outer SIP {outer_sub}")
        num=read_sip()
        print(f"  payload SIP {num}")
        pos+=num
        print(f"  ends {pos}")
    print("---")
