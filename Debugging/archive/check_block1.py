path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
def read_bit(pos):
    byte_idx = pos // 8
    bit_idx = pos % 8
    return (data[byte_idx] >> bit_idx) & 1
pos = 4266
b0 = read_bit(pos)
b1 = read_bit(pos+1)
print('header', b0, b1)
val = 0
for b in range(8):
    bit = read_bit(pos+2+b)
    val |= bit << b
print('sip byte1', hex(val))
# decode sip
value = val >> 1
cont = val & 1
print('value', value, 'cont', cont)
