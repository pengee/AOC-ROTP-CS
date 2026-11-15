b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4266
out=[]
for i in range(0,64,8):
    val=0
    for j in range(8):
        idx=start+i+j
        byte=b[idx//8]
        bit=(byte>>(idx%8))&1
        val |= bit << j
    out.append(val)
print(' '.join(f'{x:02X}' for x in out))
# Also print bits first 20
bits=[]
for i in range(20):
    idx=start+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    bits.append(bit)
print('bits:',bits)
