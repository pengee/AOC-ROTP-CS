"""
Dump block 10 payload bits from the capture file and attempt LEGACY decode.
"""
import sys

with open('src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin', 'rb') as f:
    data = f.read()

b10_start_global = 4162
b10_bits = []

for i in range(110):
    global_bit = b10_start_global + i
    byte_idx = global_bit // 8
    bit_idx = global_bit % 8
    bit = (data[byte_idx] >> bit_idx) & 1
    b10_bits.append(bit)

print('Block 10 payload (110 bits):')
for i in range(0, 110, 8):
    chunk = b10_bits[i:i+8]
    bit_str = ''.join(str(b) for b in chunk)
    hex_val = 0
    for j, b in enumerate(chunk):
        hex_val |= b << j
    print(f'  pos {i:3d}-{i+7:3d}: {bit_str} = 0x{hex_val:02X}')

print()

def read_bits(bits, pos, n):
    val = 0
    for i in range(n):
        if pos + i < len(bits):
            val |= bits[pos + i] << i
    return val, pos + n

def read_sip(bits, pos):
    val = 0
    shift = 0
    for _ in range(10):
        byte_val, pos = read_bits(bits, pos, 8)
        val |= (byte_val >> 1) << shift
        if (byte_val & 1) == 0:
            break
        shift += 7
    return val, pos

# LEGACY: [handle(6bits)] [SIP(valueBits)] [value]
print('--- LEGACY decode (handle=6bits, SIP(valueBits), value) ---')
pos = 0
while pos < 110:
    if pos + 6 > 110:
        break
    handle, pos = read_bits(bits=b10_bits, pos=pos, n=6)
    if handle == 0:
        print(f'  pos {pos-6}: terminator (handle=0)')
        break
    sip_pos_before = pos
    sip_val, pos = read_sip(b10_bits, pos)
    print(f'  pos={pos-8-sip_val}: handle={handle}, SIP(valueBits)={sip_val}')
    if sip_val > 0:
        # Show value bits as hex
        val_bits = b10_bits[pos:pos+sip_val]
        hex_out = []
        for j in range(0, len(val_bits), 8):
            byte_val = 0
            for k in range(8):
                if j + k < len(val_bits):
                    byte_val |= val_bits[j+k] << k
            hex_out.append(f'{byte_val:02X}')
        print(f'    value ({sip_val} bits): {" ".join(hex_out)}')
        pos += sip_val
    else:
        print(f'    value: (empty)')

print(f'  Final position: {pos}/110')

# Show remaining bits if any
if pos < 110:
    remaining = 110 - pos
    rem_bits = b10_bits[pos:]
    hex_bytes = []
    for i in range(0, len(rem_bits), 8):
        byte_val = 0
        for j in range(8):
            if i + j < len(rem_bits):
                byte_val |= rem_bits[i+j] << j
        hex_bytes.append(f'{byte_val:02X}')
    print(f'  Unconsumed: {remaining} bits, hex: {" ".join(hex_bytes)}')

print()
print('--- Full payload hex (repacked bytes) ---')
hex_bytes = []
for i in range(0, 110, 8):
    byte_val = 0
    for j in range(8):
        if i + j < 110:
            byte_val |= b10_bits[i+j] << j
    hex_bytes.append(f'{byte_val:02X}')
print(' '.join(hex_bytes))
