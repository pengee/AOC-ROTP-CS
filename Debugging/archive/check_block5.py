import sys
path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
# We know block1 starts at 4266, ends at 4266+106=4372
# Next blocks start at 4372
pos = 4372
# Let's just read a few bytes around there
# We'll try to find [0][1] pattern
def read_bit(pos):
    byte_idx = pos // 8
    bit_idx = pos % 8
    return (data[byte_idx] >> bit_idx) & 1

# Find next [0][1] after 4372
start = 4372
for i in range(2000):
    pos = start + i
    b0 = read_bit(pos)
    b1 = read_bit(pos+1)
    if b0==0 and b1==1:
        # found
        print('found at', pos)
        # read SIP
        # read first byte
        val = 0
        for b in range(8):
            bit = read_bit(pos+2+b)
            val |= bit << b
        print('first sip byte', hex(val))
        # read second byte
        val2 = 0
        for b in range(8):
            bit = read_bit(pos+10+b)
            val2 |= bit << b
        print('second sip byte', hex(val2))
        break
