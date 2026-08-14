import sys
path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
def read_bit(pos):
    byte_idx = pos // 8
    bit_idx = pos % 8
    return (data[byte_idx] >> bit_idx) & 1

# Let's find the block at 4706 according to memory: actor-root 129b @4706
pos = 4706
b0 = read_bit(pos)
b1 = read_bit(pos+1)
print('header', b0, b1)
# read sip
val = 0
for b in range(8):
    bit = read_bit(pos+2+b)
    val |= bit << b
print('sip byte1', hex(val))
# second byte
val2 = 0
for b in range(8):
    bit = read_bit(pos+10+b)
    val2 |= bit << b
print('sip byte2', hex(val2))
