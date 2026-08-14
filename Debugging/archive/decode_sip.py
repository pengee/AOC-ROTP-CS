path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
pos=4128
def read_bit():
    global pos
    b=(data[pos>>3] >> (pos&7)) &1
    pos+=1
    return b
def read_uint8():
    v=0
    for i in range(8):
        v |= read_bit() << i
    return v
v=0
shift=0
i=0
while True:
    byte=read_uint8()
    print(f"byte {i}: {byte} cont={byte&1} val={(byte>>1)&0x7F}")
    v |= ((byte>>1)&0x7F) << shift
    if not (byte &1):
        break
    shift+=7
    i+=1
print("SIP value",v)
