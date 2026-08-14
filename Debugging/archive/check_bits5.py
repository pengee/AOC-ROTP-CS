path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
pos = 4706+2
bits = []
for i in range(16):
    byte_idx = pos // 8
    bit_idx = pos % 8
    bits.append((data[byte_idx] >> bit_idx) & 1)
    pos += 1
print(bits[:8])
