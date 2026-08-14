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
# alt decode: continuation = bit7, value = bits0-6
v=0
shift=0
while True:
    byte=read_uint8()
    cont=(byte>>7)&1
    val=byte &0x7F
    print("byte",byte,"cont",cont,"val",val)
    v |= val << shift
    if not cont:
        break
    shift+=7
print("SIP alt",v)
