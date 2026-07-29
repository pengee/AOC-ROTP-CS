"""
Exhaustively decode the full 110-bit block 10 payload, reading past the first
terminator to find any remaining properties.
"""
with open('src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin', 'rb') as f:
    data = f.read()

b10_start = 4162
b10_bits = []
for i in range(110):
    global_bit = b10_start + i
    byte_idx = global_bit // 8
    bit_idx = global_bit % 8
    bit = (data[byte_idx] >> bit_idx) & 1
    b10_bits.append(bit)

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
        if pos >= len(bits):
            return None, pos
        byte_val, pos = read_bits(bits, pos, 8)
        val |= (byte_val >> 1) << shift
        if (byte_val & 1) == 0:
            break
        shift += 7
    return val, pos

# Strategy: keep reading LEGACY properties past terminator until we exhaust bits
print('=== LEGACY decode (handle=6bits, SIP(valueBits), value) — NO early terminator ===')
pos = 0
prop_count = 0
while pos < 110:
    if pos + 6 > 110:
        print(f'  [{prop_count}] NOT ENOUGH BITS for handle at pos {pos}')
        break
    
    handle, pos = read_bits(b10_bits, pos, 6)
    if handle == 0:
        print(f'  [{prop_count}] pos={pos-6}: handle=0 (terminator)')
        prop_count += 1
        continue  # Don't stop on terminator, keep reading

    sip_val, pos = read_sip(b10_bits, pos)
    if sip_val is None:
        print(f'  [{prop_count}] pos={pos}: SIP failed')
        break
    
    if pos + sip_val > 110:
        print(f'  [{prop_count}] pos={pos}: SIP({sip_val}) overflows (only {110-pos} bits left)')
        break
    
    # Show value bits
    val_hex = ''
    if sip_val > 0:
        val_bits = b10_bits[pos:pos+sip_val]
        hex_out = []
        for j in range(0, len(val_bits), 8):
            byte_val = 0
            for k in range(8):
                if j + k < len(val_bits):
                    byte_val |= val_bits[j+k] << k
            hex_out.append(f'{byte_val:02X}')
        val_hex = ' '.join(hex_out)
    else:
        val_hex = '(empty)'
    
    print(f'  [{prop_count}] pos={pos-8-6}: handle={handle}, SIP({sip_val}), value={val_hex}')
    pos += sip_val
    prop_count += 1

print(f'  Consumed: {pos}/110 bits, {prop_count} properties')

# Now try treating the remaining data as a fresh MODERN stream
print()
print('=== After terminator: what remains? ===')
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
    print(f'  {remaining} bits at pos {pos}: {" ".join(hex_bytes)}')
    
    # Try reading it as raw handle + value (like rotation bytes)
    print()
    print('  Treating as raw data starting at that position:')
    
    # What if the format is: after LEGACY properties, there's a fixed-struct
    # like ReplicatedMovement (FRotator + FVector + FVector)?
    # FRotator in UE5: 1 bit + (1 bit + 16 bits)*3 = 52 bits
    # FVector: 3 floats = 96 bits (but quantized?)
    
    # Let's just dump what we have
    for offset in range(0, min(remaining, 96), 8):
        chunk = rem_bits[offset:offset+8]
        bit_str = ''.join(str(b) for b in chunk)
        byte_val = sum(b << j for j, b in enumerate(chunk))
        print(f'    raw[{offset:3d}]: {bit_str} = 0x{byte_val:02X}')
else:
    print('  Nothing remaining (perfect fit)')
