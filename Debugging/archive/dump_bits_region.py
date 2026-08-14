path="D:\\DEV\\AOC\\AOC-ROTP-CS\\src\\Aoc.Server\\Resources\\captured_pc_spawn_reassembled.bin"
with open(path,"rb") as f:
    data=f.read()
def bits(data, start, length):
    out=[]
    for i in range(start, start+length):
        b = (data[i>>3] >> (i&7)) &1
        out.append(str(b))
    return ''.join(out)
start=4120
for i in range(0,200,8):
    chunk=bits(data,start+i,8)
    print(f"{start+i:04d}-{start+i+7:04d}: {chunk} {int(chunk[::-1],2) if len(chunk)==8 else ''}")
