#!/usr/bin/env python3
"""Decode Block 10 payload from captured PC spawn to understand the 90 extra bits."""

import sys
import os

proj = r"D:\DEV\AOC\AOC-ROTP-CS"
cap_path = os.path.join(proj, "src", "Aoc.GameServer.Tests", "Resources", "captured_pc_spawn_reassembled.bin")

with open(cap_path, "rb") as f:
    capture = f.read()

print(f"Capture size: {len(capture)} bytes ({len(capture)*8} bits)")
assert len(capture) == 608

# Block 10 payload starts at bit 4162
b10_start_byte = 520
b10_start_bit = 2
b10_payload_bits = 110

# Extract 110 bits from capture
bits = []
for i in range(b10_payload_bits):
    bit_pos = b10_start_byte * 8 + b10_start_bit + i
    byte_idx = bit_pos // 8
    bit_idx = bit_pos % 8
    bit = (capture[byte_idx] >> bit_idx) & 1
    bits.append(bit)

print("\n=== BLOCK 10 PAYLOAD (110 bits) ===")
print("Bits in groups of 8:")
for i in range(0, len(bits), 8):
    byte_val = 0
    for j in range(8):
        if i + j < len(bits):
            byte_val |= bits[i + j] << j
    bit_str = ''.join(str(b) for b in bits[i:i+8])
    print(f"  [{i:3d}-{i + min(7, len(bits) - i - 1):3d}]: 0x{byte_val:02X} ({bit_str})")

print()
print("Raw bit stream:")
print(''.join(str(b) for b in bits))
print()

# Parse RepLayout
print("=== RepLayout Parse ===")
pos = 0
prop_num = 0
while pos < len(bits):
    handle = 0
    handle_bits = 0
    for bit_idx in range(6):
        if pos + bit_idx >= len(bits):
            break
        if bits[pos + bit_idx] == 1:
            handle |= 1 << bit_idx
        handle_bits += 1
    pos += handle_bits

    if pos > len(bits):
        break

    print(f"  Prop {prop_num}: handle={handle} (bits {pos - handle_bits}-{pos - 1})")

    if handle == 0:
        print(f"    TERMINATOR at bit {pos}")
        remaining = len(bits) - pos
        print(f"    REMAINING BITS AFTER TERMINATOR: {remaining} bits")
        if remaining > 0:
            # Show as bytes
            rem_bytes = []
            for i in range(0, remaining, 8):
                bv = 0
                for j in range(8):
                    if pos + i + j < len(bits):
                        bv |= bits[pos + i + j] << j
                rem_bytes.append(bv)
            print(f"    Remaining bits as bytes: {' '.join(f'0x{x:02X}' for x in rem_bytes)}")
            # Also show as hex dump
            for row in range(0, len(rem_bytes), 16):
                row_bytes = rem_bytes[row:row+16]
                hex_str = ' '.join(f'{b:02X}' for b in row_bytes)
                ascii_str = ''.join(chr(b) if 32 <= b < 127 else '.' for b in row_bytes)
                print(f"      {row:04X}: {hex_str:<48s} {ascii_str}")
        break

    if handle > 36:
        print(f"    INVALID handle {handle} at bit {pos}")
        break

    sip_val = 0
    sip_bits = 0
    sip_start = pos
    while pos < len(bits):
        byte_val = 0
        for bit_idx in range(8):
            if pos >= len(bits):
                break
            byte_val |= bits[pos] << bit_idx
            pos += 1
            sip_bits += 1
        if (byte_val & 1) == 0:
            sip_val = byte_val >> 1
            break

    print(f"    SIP(valueBits)={sip_val} (bits {sip_start}-{pos - 1}, {sip_bits} bits)")

    value_bits = min(sip_val, len(bits) - pos)
    if value_bits > 0:
        value_bytes = []
        for i in range(0, value_bits, 8):
            byte_val = 0
            for j in range(8):
                if i + j < value_bits and pos < len(bits):
                    byte_val |= bits[pos] << j
                    pos += 1
            value_bytes.append(byte_val)
        print(f"    Value: {value_bits} bits = {', '.join(f'0x{b:X2}' for b in value_bytes)}")
    else:
        print(f"    Value: 0 bits")

    prop_num += 1
    if prop_num > 10:
        print("    ...stopping after 10 props")
        break

print()
print(f"Total bits consumed: {pos} / {len(bits)}")

# Now let's try to understand what those 90 remaining bits are.
# They're at bits 20-109 of Block 10 payload.
# Let's see what they look like in the context of the full capture.

print()
print("=" * 60)
print("CONTEXT: What follows Block 10 in the capture?")
print("=" * 60)

# Block 10 payload ends at bit 4162 + 110 = 4272
b10_end_bit = 4162 + 110
print(f"Block 10 payload ends at bit {b10_end_bit} = byte {b10_end_bit // 8}, bit {b10_end_bit % 8}")

# Show the bytes around where Block 10 payload ends
end_byte = b10_end_bit // 8
print(f"\nBytes {max(0, end_byte-2)} to {min(len(capture)-1, end_byte+10)}:")
for i in range(max(0, end_byte-2), min(len(capture), end_byte+10)):
    byte_val = capture[i]
    print(f"  [{i:3d}]: 0x{byte_val:02X} ({byte_val:3d}) {'<' if i == end_byte else ''}")

# The remaining 90 bits after handle=0 terminator are:
# bits 20-109 of Block 10 payload = capture bits 4162+20 to 4162+110 = capture bits 4182 to 4272
# That's capture bytes 522 to 534 (4182/8=522.75, 4272/8=534)
print(f"\nBytes containing remaining 90 bits (capture bits 4182-4272):")
for i in range(522, min(535, len(capture))):
    byte_val = capture[i]
    print(f"  [{i:3d}]: 0x{byte_val:02X} ({byte_val:3d})")

# Now let's try to decode the remaining 90 bits as additional RepLayout properties
# starting from bit 20 of Block 10 payload
print()
print("=" * 60)
print("TRYING TO PARSE REMAINING 90 BITS AS ADDITIONAL PROPS")
print("=" * 60)

rem_bits = bits[20:]  # 90 bits
pos = 0
prop_num = 0
while pos < len(rem_bits):
    handle = 0
    handle_bits = 0
    for bit_idx in range(6):
        if pos + bit_idx >= len(rem_bits):
            break
        if rem_bits[pos + bit_idx] == 1:
            handle |= 1 << bit_idx
        handle_bits += 1
    pos += handle_bits

    if pos > len(rem_bits):
        break

    print(f"  Rem Prop {prop_num}: handle={handle} (bits {pos - handle_bits}-{pos - 1})")

    if handle == 0:
        print(f"    TERMINATOR at bit {pos}")
        break

    if handle > 36:
        print(f"    INVALID handle {handle} at bit {pos}")
        break

    sip_val = 0
    sip_bits = 0
    sip_start = pos
    while pos < len(rem_bits):
        byte_val = 0
        for bit_idx in range(8):
            if pos >= len(rem_bits):
                break
            byte_val |= rem_bits[pos] << bit_idx
            pos += 1
            sip_bits += 1
        if (byte_val & 1) == 0:
            sip_val = byte_val >> 1
            break

    print(f"    SIP(valueBits)={sip_val} (bits {sip_start}-{pos - 1}, {sip_bits} bits)")

    value_bits = min(sip_val, len(rem_bits) - pos)
    if value_bits > 0:
        value_bytes = []
        for i in range(0, value_bits, 8):
            byte_val = 0
            for j in range(8):
                if i + j < value_bits and pos < len(rem_bits):
                    byte_val |= rem_bits[pos] << j
                    pos += 1
            value_bytes.append(byte_val)
        print(f"    Value: {value_bits} bits = {', '.join(f'0x{b:X2}' for b in value_bytes)}")
    else:
        print(f"    Value: 0 bits")

    prop_num += 1
    if prop_num > 10:
        print("    ...stopping after 10 props")
        break

print()
print(f"Total remaining bits consumed: {pos} / {len(rem_bits)}")
