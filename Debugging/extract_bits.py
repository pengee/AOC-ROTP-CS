b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4126
out=[]
for i in range(0,200,8):
    val=0
    for j in range(8):
        idx=start+i+j
        byte=b[idx//8]
        bit=(byte>>(7-(idx%8)))&1
        val=(val<<1)|bit
    out.append(val)
print(' '.join(f'{x:02X}' for x in out[:25]))
