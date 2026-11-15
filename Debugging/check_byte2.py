b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
for idx in [533,534,535]:
    print(idx,hex(b[idx]),[(b[idx]>>(i))&1 for i in range(8)])
