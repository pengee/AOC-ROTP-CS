"""
Properly decode Block 10 (110-bit RepLayout property stream) and Block 14 (96-bit actor-root)
from the captured PC spawn payload, extracting bits at correct bit-level positions.

Block 10 starts at bit 4162, 110 bits
Block 14 starts at bit 4309, 96 bits

The C# hex dump was BYTE-ALIGNED (reading bytes at bit positions 4162, 4170, 4178...)
which is WRONG since the payload starts at bit 4162 (byte 520, bit offset 2).
"""

import struct
import sys

# Force UTF-8 output
if sys.stdout.encoding != 'utf-8':
    sys.stdout.reconfigure(encoding='utf-8')

# ── PC Schema (handles 1-36 from PcSchema.cs) ──────────────────────────────
PC_SCHEMA = {
    1:  ("AuthServerIDReplicated",   "UInt32"),
    2:  ("bReplicateMovement",       "Bool"),
    3:  ("bHidden",                  "Bool"),
    4:  ("bTearOff",                 "Bool"),
    5:  ("bCanBeDamaged",            "Bool"),
    6:  ("bReplicates",              "Bool"),
    7:  ("ReplicatedMovement",       "ByteArray"),
    8:  ("Instigator",               "NetGUID"),
    9:  ("AttachmentReplication",    "ByteArray"),
    10: ("Owner",                    "NetGUID"),
    11: ("bOnlyRelevantToOwner",     "Bool"),
    12: ("bAlwaysRelevant",          "Bool"),
    13: ("NetDormancy",              "UInt8"),
    14: ("PlayerState",              "NetGUID"),
    15: ("Pawn",                     "NetGUID"),
    16: ("TargetViewRotation",       "FRotator"),
    17: ("SpawnLocation",            "FVector"),
    18: ("bRegisteredForDamageMeter","Bool"),
    19: ("CaravanLaunchNode",        "NetGUID"),
    20: ("SocketDebugData",          "ByteArray"),
    21: ("CurrentSurveyingScanResults", "ByteArray"),
    22: ("CurrentSurveyingSearchResults", "ByteArray"),
    23: ("bEnableVehicleRecovery",   "Bool"),
    24: ("VehicleRecoveryTransform", "ByteArray"),
    25: ("ControllersOriginalPawn",  "NetGUID"),
    26: ("ControlledExternalPawn",   "NetGUID"),
    27: ("CharacterLoadTracker",     "ByteArray"),
    28: ("SummonCooldownTimer",      "Float"),
    29: ("DefaultRespawnInfo",       "ByteArray"),
    30: ("CurrentCommissionBoard",   "ByteArray"),
    31: ("PuppetComponentReference", "NetGUID"),
    32: ("CharacterInGameSettings",  "ByteArray"),
    33: ("MarkedTargets",            "ByteArray"),
    34: ("CalloutQueueReplication",  "ByteArray"),
    35: ("CurrentDialogueInstance",  "NetGUID"),
}

# ── Bit stream helpers (LSB-first, matching C# Ue5BitReader) ───────────────

def bits_from_bytes(data):
    bits = []
    for byte_val in data:
        for i in range(8):
            bits.append((byte_val >> i) & 1)
    return bits

def read_bits(bits, pos, count):
    val = 0
    for i in range(count):
        if pos + i < len(bits):
            val |= bits[pos + i] << i
    return val, pos + count

def read_bit(bits, pos):
    return bits[pos] if pos < len(bits) else 0, pos + 1

def ceil_log2(n):
    if n <= 1:
        return 0
    k = 0
    v = n - 1
    while v:
        v >>= 1
        k += 1
    return k

def bits_to_hex(bits):
    out = []
    for i in range(0, len(bits), 8):
        byte_val = 0
        for j in range(8):
            if i + j < len(bits):
                byte_val |= bits[i + j] << j
        out.append(f"{byte_val:02X}")
    return " ".join(out)

def print_bits(bits, pos, count):
    out = []
    for i in range(min(count, 64)):
        if pos + i < len(bits):
            out.append(str(bits[pos + i]))
    return ",".join(out)

# ── Format decoders ────────────────────────────────────────────────────────

def read_serialize_int(bits, pos, max_val):
    if max_val <= 1:
        return 0, pos
    num_bits = ceil_log2(max_val)
    val, pos = read_bits(bits, pos, num_bits)
    return val, pos

def read_sip(bits, pos):
    value = 0
    shift = 0
    for _ in range(10):
        if pos >= len(bits):
            return None, pos
        byte_val, pos = read_bits(bits, pos, 8)
        value |= (byte_val >> 1) << shift
        if (byte_val & 1) == 0:
            break
        shift += 7
        if shift >= 64:
            break
    return value, pos

def decode_property_value(bits, pos, prop_type):
    saved = pos
    if prop_type == "Bool":
        val, pos = read_bit(bits, pos)
        return bool(val), pos, pos - saved
    elif prop_type == "UInt8":
        val, pos = read_bits(bits, pos, 8)
        return val, pos, pos - saved
    elif prop_type == "Float":
        val, pos = read_bits(bits, pos, 32)
        f = struct.unpack('f', struct.pack('I', val))[0]
        return f, pos, pos - saved
    elif prop_type == "Int32":
        val, pos = read_bits(bits, pos, 32)
        if val >= 0x80000000:
            val = val - 0x100000000
        return val, pos, pos - saved
    elif prop_type == "FVector":
        x, pos = read_bits(bits, pos, 32)
        y, pos = read_bits(bits, pos, 32)
        z, pos = read_bits(bits, pos, 32)
        fx = struct.unpack('f', struct.pack('I', x))[0]
        fy = struct.unpack('f', struct.pack('I', y))[0]
        fz = struct.unpack('f', struct.pack('I', z))[0]
        return (fx, fy, fz), pos, pos - saved
    elif prop_type == "NetGUID":
        obj_id_lo, pos = read_bits(bits, pos, 32)
        obj_id_hi, pos = read_bits(bits, pos, 32)
        server_id, pos = read_bits(bits, pos, 32)
        randomizer, pos = read_bits(bits, pos, 32)
        obj_id = obj_id_lo | (obj_id_hi << 32)
        return (obj_id, server_id, randomizer), pos, pos - saved
    elif prop_type == "FRotator":
        has_rot, pos = read_bit(bits, pos)
        if has_rot:
            pitch, pos = read_bits(bits, pos, 16)
            yaw, pos = read_bits(bits, pos, 16)
            roll, pos = read_bits(bits, pos, 16)
            if pitch >= 0x8000: pitch -= 0x10000
            if yaw >= 0x8000: yaw -= 0x10000
            if roll >= 0x8000: roll -= 0x10000
            return (pitch, yaw, roll), pos, pos - saved
        return (0, 0, 0), pos, pos - saved
    elif prop_type in ("ByteArray", "CustomDelta"):
        count, pos = read_bits(bits, pos, 16)
        if count > 1000:
            return f"invalid_count={count}", pos, pos - saved
        payload, pos = read_bits(bits, pos, count * 8)
        pb = []
        for i in range(min(count, 4)):
            pb.append(f"{(payload >> (i*8)) & 0xFF:02X}")
        return f"B[{count}] [{','.join(pb)}]", pos, pos - saved
    elif prop_type == "FString":
        length, pos = read_bits(bits, pos, 32)
        if length > 100:
            return f"str_len={length}", pos, pos - saved
        str_bits, pos = read_bits(bits, pos, (length + 1) * 8)
        chars = []
        for i in range(min(length, 32)):
            chars.append(chr((str_bits >> (i * 8)) & 0xFF))
        return f"str(\"{''.join(chars)}\")", pos, pos - saved
    elif prop_type == "FName":
        val, pos = read_sip(bits, pos)
        return val, pos, pos - saved
    elif prop_type == "Double":
        lo, pos = read_bits(bits, pos, 32)
        hi, pos = read_bits(bits, pos, 32)
        d = struct.unpack('d', struct.pack('II', lo, hi))[0]
        return d, pos, pos - saved
    elif prop_type == "Enum":
        val, pos = read_bits(bits, pos, 8)
        return val, pos, pos - saved
    else:
        return f"UNKNOWN_{prop_type}", pos, pos - saved


# ── Block 10 decoders ─────────────────────────────────────────────────────

def decode_block10_modern(bits, total_bits, max_val):
    """MODERN: SerializeInt(handle, MAX) + type-known value bits."""
    results = []
    pos = 0
    prop_count = 0
    
    while pos < total_bits:
        num_bits = ceil_log2(max_val)
        if pos + num_bits > total_bits:
            break
        
        handle, pos = read_bits(bits, pos, num_bits)
        
        if handle == 0:
            break
        
        if handle not in PC_SCHEMA:
            results.append((handle, f"UNKNOWN({handle})", "", 0, f"out-of-range"))
            pos += num_bits
            prop_count += 1
            continue
        
        prop_name, prop_type = PC_SCHEMA[handle]
        val, new_pos, bits_consumed = decode_property_value(bits, pos, prop_type)
        
        if new_pos > total_bits and prop_type not in ("ByteArray", "FString", "CustomDelta"):
            results.append((handle, prop_name, prop_type, bits_consumed, f"OVERFLOW"))
            break
        
        results.append((handle, prop_name, prop_type, bits_consumed, val))
        pos = new_pos
        prop_count += 1
        
        if prop_count > 30:
            break
    
    return results, pos


def decode_block10_legacy(bits, total_bits, max_val):
    """LEGACY: SerializeInt(handle, MAX) + SIP(NumBits) + NumBits value bits."""
    results = []
    pos = 0
    prop_count = 0
    
    while pos < total_bits:
        num_bits = ceil_log2(max_val)
        if pos + num_bits > total_bits:
            break
        
        handle, pos = read_bits(bits, pos, num_bits)
        
        if handle == 0:
            break
        
        if handle not in PC_SCHEMA:
            results.append((handle, f"UNKNOWN({handle})", "", 0, f"out-of-range"))
            pos += num_bits
            prop_count += 1
            continue
        
        prop_name, prop_type = PC_SCHEMA[handle]
        
        sip_bits, pos = read_sip(bits, pos)
        if sip_bits is None:
            results.append((handle, prop_name, prop_type, 0, f"sip_numbits=NONE"))
            break
        
        val, new_pos, bits_consumed = decode_property_value(bits, pos, prop_type)
        
        if new_pos > total_bits and prop_type not in ("ByteArray", "FString", "CustomDelta"):
            results.append((handle, prop_name, prop_type, sip_bits, f"OVERFLOW"))
            break
        
        results.append((handle, prop_name, prop_type, bits_consumed, val))
        pos = new_pos
        prop_count += 1
        
        if prop_count > 30:
            break
    
    return results, pos


def decode_block10_sip_handle(bits, total_bits):
    """SIP handle: SIP(handle) + SIP(NumBits) + value."""
    results = []
    pos = 0
    prop_count = 0
    
    while pos < total_bits:
        handle, pos = read_sip(bits, pos)
        if handle is None:
            break
        
        if handle == 0:
            break
        
        if handle not in PC_SCHEMA:
            results.append((handle, f"UNKNOWN({handle})", "", 0, f"out-of-range"))
            prop_count += 1
            continue
        
        prop_name, prop_type = PC_SCHEMA[handle]
        
        sip_bits, pos = read_sip(bits, pos)
        if sip_bits is None:
            results.append((handle, prop_name, prop_type, 0, f"sip_numbits=NONE"))
            break
        
        val, new_pos, bits_consumed = decode_property_value(bits, pos, prop_type)
        
        if new_pos > total_bits and prop_type not in ("ByteArray", "FString", "CustomDelta"):
            results.append((handle, prop_name, prop_type, sip_bits, f"OVERFLOW"))
            break
        
        results.append((handle, prop_name, prop_type, bits_consumed, val))
        pos = new_pos
        prop_count += 1
        
        if prop_count > 30:
            break
    
    return results, pos


# ── Block 14 decoder ──────────────────────────────────────────────────────

def decode_block14_32bit(bits, total_bits):
    """Actor-root: 32-bit handle + type-known value."""
    results = []
    pos = 0
    prop_count = 0
    
    while pos + 32 <= total_bits:
        handle, pos = read_bits(bits, pos, 32)
        
        if handle == 0:
            break
        
        if handle not in PC_SCHEMA:
            results.append((handle, f"UNKNOWN({handle})", "", 0, f"out-of-range"))
            remaining = total_bits - pos
            results.append((0, f"   (value): {remaining} bits", "", remaining, f"raw"))
            break
        
        prop_name, prop_type = PC_SCHEMA[handle]
        val, new_pos, bits_consumed = decode_property_value(bits, pos, prop_type)
        
        if new_pos > total_bits and prop_type not in ("ByteArray", "FString", "CustomDelta"):
            results.append((handle, prop_name, prop_type, bits_consumed, f"OVERFLOW"))
            break
        
        results.append((handle, prop_name, prop_type, bits_consumed, val))
        pos = new_pos
        prop_count += 1
        
        if prop_count > 30:
            break
    
    return results, pos


# ── Output ─────────────────────────────────────────────────────────────────

def print_decoded(label, results, pos, total_bits, max_val="N/A"):
    print(f"\n{'='*80}")
    print(f"  {label}")
    print(f"{'='*80}")
    print(f"  Max handle: {max_val} | Properties: {len(results)} | Consumed: {pos}/{total_bits} | Remainder: {total_bits - pos}")
    print(f"  {'='*76}")
    for i, r in enumerate(results):
        if len(r) >= 5:
            h, n, t, b, v = r[0], r[1], r[2], r[3], r[4]
        else:
            h, n, b, v = r[0], r[1], r[2] if len(r) > 2 else 0, ""
            t = ""
        vs = str(v) if v else ""
        if len(vs) > 55:
            vs = vs[:52] + "..."
        print(f"  [{i:2d}] h={h:4d} {n:45s} {str(t):15s} bits={b:4d}  v={vs}")
    print(f"  {'='*76}")
    rem = total_bits - pos
    if rem < 0:
        print(f"  *** OVERFLOW: {abs(rem)} bits past end ***")
    elif rem == 0:
        print(f"  *** PERFECT FIT ***")
    else:
        print(f"  {rem} bits unconsumed")


def main():
    # Load full capture file
    full_path = r"src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin"
    with open(full_path, "rb") as f:
        full_data = f.read()
    
    full_bits = bits_from_bytes(full_data)
    print(f"Full capture: {len(full_data)} bytes = {len(full_bits)} bits")
    print()
    
    # ── Block 10: starts at bit 4162, 110 bits ───────────────────────────
    b10_start = 4162
    b10_bits = full_bits[b10_start:b10_start+110]
    
    print("="*80)
    print("BLOCK 10 - 110-bit RepLayout Property Stream")
    print("="*80)
    print(f"  Starts at bit {b10_start} (byte {b10_start//8}, offset {b10_start%8})")
    print(f"  Raw bytes (bit-aligned): {bits_to_hex(b10_bits)}")
    print(f"  First 16 bits: {print_bits(b10_bits, 0, 16)}")
    print()
    
    # Show what the C# byte-aligned hex dump was (for comparison)
    csharp_hex_bytes = full_data[b10_start//8 : b10_start//8 + 14]
    print(f"  C# byte-aligned dump (WRONG - reads bytes at bit positions):")
    print(f"    {' '.join(f'{b:02X}' for b in csharp_hex_bytes)}")
    print()
    
    # MODERN format with various MAX values
    print("--- MODERN format: SerializeInt(handle, MAX) + value ---")
    for max_val in [36, 37, 40, 64, 128, 256]:
        results, pos = decode_block10_modern(b10_bits, 110, max_val)
        print_decoded(f"MODERN MAX={max_val}", results, pos, 110, max_val)
        if pos == 110:
            print(f"  >>> PERFECT FIT at MAX={max_val}!")
        elif pos > 0 and pos <= 110:
            pass  # Show all results
    print()
    
    # LEGACY format
    print("--- LEGACY format: SerializeInt(handle, MAX) + SIP(NumBits) + value ---")
    for max_val in [36, 37, 40, 64, 128, 256]:
        results, pos = decode_block10_legacy(b10_bits, 110, max_val)
        print_decoded(f"LEGACY MAX={max_val}", results, pos, 110, max_val)
        if pos == 110:
            print(f"  >>> PERFECT FIT at MAX={max_val}!")
    print()
    
    # SIP handle format
    print("--- SIP handle format: SIP(handle) + SIP(NumBits) + value ---")
    results, pos = decode_block10_sip_handle(b10_bits, 110)
    print_decoded("SIP HANDLE", results, pos, 110, "N/A")
    print()
    
    # ── Block 14: starts at bit 4309, 96 bits ────────────────────────────
    b14_start = 4309
    b14_bits = full_bits[b14_start:b14_start+96]
    
    print("="*80)
    print("BLOCK 14 - 96-bit Actor-Root Property Stream")
    print("="*80)
    print(f"  Starts at bit {b14_start} (byte {b14_start//8}, offset {b14_start%8})")
    print(f"  Raw bytes (bit-aligned): {bits_to_hex(b14_bits)}")
    print(f"  First 32 bits: {print_bits(b14_bits, 0, 32)}")
    print()
    
    results, pos = decode_block14_32bit(b14_bits, 96)
    print_decoded("32-BIT HANDLE", results, pos, 96, "N/A")
    print()
    
    # ── Summary ───────────────────────────────────────────────────────────
    print("="*80)
    print("SUMMARY")
    print("="*80)
    print("  Block 10: RepLayout property stream (flat, not nested V3 blocks)")
    print("  Block 14: Actor-root property stream (32-bit handles)")
    print()
    print("  Key question: Which format (MODERN/LEGACY/SIP) produces valid decodes")
    print("  where handles map to known PC schema properties?")


if __name__ == "__main__":
    main()
