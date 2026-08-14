path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
def read_bit(pos):
    byte_idx = pos // 8
    bit_idx = pos % 8
    return (data[byte_idx] >> bit_idx) & 1

# Block1 ends at 4266+2+16+88 = 4372
pos = 4372
# Next block header
b0 = read_bit(pos)
b1 = read_bit(pos+1)
print('header', b0, b1)
# Read SIP
# For [1][0] block, after header, we have full GUID 128 bits, then stably bit, then deleted bit, etc.
# Hard to parse manually.
