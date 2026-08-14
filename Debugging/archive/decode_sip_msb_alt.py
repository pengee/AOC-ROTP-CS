path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
pos=4128
def read_bit():
    global pos
    b=(data[pos>>3] >> (pos&7)) &1
    pos+=1
    return b
def read_uint8_msb():
    v=0
    for i in range(8):
        v = (v<<1) | read_bit()
    return v
v=0
shift=0
while True:
    byte=read_uint8_msb()
    cont=(byte>>7)&1
    val=byte &0x7F
    print("byte",byte,"cont",cont,"val",val)
    v |= val << shift
    if not cont:
        break
    shift+=7
print("SIP msb alt",v)
