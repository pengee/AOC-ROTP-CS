b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4266
bits=[]
for i in range(30):
    idx=start+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    bits.append(bit)
print(bits[10:18])
