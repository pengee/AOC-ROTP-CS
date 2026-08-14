import sys
path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
pos = 4266
bits = []
for i in range(16):
    byte_idx = pos // 8
    bit_idx = pos % 8
    bits.append((data[byte_idx] >> bit_idx) & 1)
    pos += 1
print('bits:', bits)
# read first UInt8 after 2 bits
pos = 4266 + 2
val = 0
for i in range(8):
    byte_idx = pos // 8
    bit_idx = pos % 8
    bit = (data[byte_idx] >> bit_idx) & 1
    val |= bit << i
    pos += 1
print('first uint8:', hex(val))
pos = 4266 + 2 + 8
val2 = 0
for i in range(8):
    byte_idx = pos // 8
    bit_idx = pos % 8
    bit = (data[byte_idx] >> bit_idx) & 1
    val2 |= bit << i
    pos += 1
print('second uint8:', hex(val2))
