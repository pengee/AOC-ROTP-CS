path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
def read_bit(pos):
    byte_idx = pos // 8
    bit_idx = pos % 8
    return (data[byte_idx] >> bit_idx) & 1

# Find block starting at 4706
pos = 4706
b0 = read_bit(pos)
b1 = read_bit(pos+1)
print('header', b0, b1)
# read SIP bytes
# first byte
b = 0
for i in range(8):
    b |= read_bit(pos+2+i) << i
print('first byte', hex(b))
cont = b & 1
val = b >> 1
print('val', val, 'cont', cont)
if cont:
    # read second byte
    b2 = 0
    for i in range(8):
        b2 |= read_bit(pos+10+i) << i
    print('second byte', hex(b2))
    val2 = b2 >> 1
    cont2 = b2 & 1
    print('val2', val2, 'cont2', cont2)
