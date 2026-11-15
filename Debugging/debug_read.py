b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4266
for i in range(10):
    idx=start+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    print(i,idx,idx//8,idx%8,hex(byte),bit)
