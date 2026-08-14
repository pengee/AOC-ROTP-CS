path = r'D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin'
data = open(path, 'rb').read()
def read_bit(pos):
    byte_idx = pos // 8
    bit_idx = pos % 8
    return (data[byte_idx] >> bit_idx) & 1

pos = 4126
print('starting at', pos)
# Let's walk blocks
for i in range(10):
    b0 = read_bit(pos)
    b1 = read_bit(pos+1)
    print(i, 'header', b0, b1)
    if b1 == 1:
        # actor-root, read SIP
        # read SIP
        val = 0
        shift = 0
        sip_bits = 0
        while True:
            byte_val = 0
            for b in range(8):
                bit = read_bit(pos+2+sip_bits+b)
                byte_val |= bit << b
            sip_bits += 8
            val |= ((byte_val >> 1) & 0x7F) << shift
            if (byte_val & 1) == 0:
                break
            shift += 7
        print(' sip value', val, 'sip bits', sip_bits)
        pos += 2 + sip_bits + val
    else:
        # sub-object
        # skip for now
        pos += 200 # rough
