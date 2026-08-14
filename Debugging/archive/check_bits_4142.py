path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
def read_bits(data,pos,n):
    v=0
    for i in range(n):
        b=(data[(pos+i)>>3] >> ((pos+i)&7)) &1
        v |= b << i
    return v
print("32 bits at 4142:", read_bits(data,4142,32))
print("hex", hex(read_bits(data,4142,32)))
