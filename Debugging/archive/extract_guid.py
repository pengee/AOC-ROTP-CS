path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
def read_bits(data,pos,n):
    v=0
    for i in range(n):
        b=(data[(pos+i)>>3] >> ((pos+i)&7)) &1
        v |= b << i
    return v
start=4128
obj_lo=read_bits(data,start,32)
obj_hi=read_bits(data,start+32,32)
srv=read_bits(data,start+64,32)
rnd=read_bits(data,start+96,32)
print("GUID at 4128:")
print("obj_lo",obj_lo)
print("obj_hi",obj_hi)
print("srv",srv)
print("rnd",rnd)
# Also compute at 4142
start2=4142
obj_lo2=read_bits(data,start2,32)
obj_hi2=read_bits(data,start2+32,32)
srv2=read_bits(data,start2+64,32)
rnd2=read_bits(data,start2+96,32)
print("\nGUID at 4142:")
print("obj_lo",obj_lo2)
print("obj_hi",obj_hi2)
print("srv",srv2)
print("rnd",rnd2)
