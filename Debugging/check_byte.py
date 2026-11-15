b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
idx=533
print('byte',hex(b[idx]))
# print bits
bits=[(b[idx]>>(i))&1 for i in range(8)]
print(bits)
