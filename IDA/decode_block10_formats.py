"""
Systematic decode of Block 10 (110 bits) and Block 14 (96 bits) from captured PC spawn.
Tries multiple handle encodings and value formats to find the one that consumes ALL bits.
"""
import struct, sys
sys.stdout.reconfigure(encoding='utf-8')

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
    if n <= 1: return 0
    k = 0
    v = n - 1
    while v:
        v >>= 1
        k += 1
    return k


def read_sip(bits, pos):
    value = 0
    shift = 0
    for _ in range(10):
        if pos + 8 > len(bits):
            return None, pos
        byte_val, pos = read_bits(bits, pos, 8)
        value |= (byte_val >> 1) << shift
        if (byte_val & 1) == 0:
            break
        shift += 7
        if shift >= 64:
            break
    return value, pos


def bits_to_hex(bit_slice):
    out = []
    for i in range(0, len(bit_slice), 8):
        byte_val = 0
        for j in range(8):
            if i + j < len(bit_slice):
                byte_val |= bit_slice[i + j] << j
        out.append(f"{byte_val:02X}")
    return " ".join(out)


def read_handle(bits, pos, encoding, max_val=None):
    if encoding == "sip":
        return read_sip(bits, pos)
    elif encoding == "uint16":
        return read_bits(bits, pos, 16)
    elif encoding == "uint32":
        return read_bits(bits, pos, 32)
    elif encoding == "si36":
        return read_bits(bits, pos, ceil_log2(36))
    elif encoding == "si37":
        return read_bits(bits, pos, ceil_log2(37))
    elif encoding == "si40":
        return read_bits(bits, pos, ceil_log2(40))
    elif encoding == "si256":
        return read_bits(bits, pos, ceil_log2(256))
    return None, pos


def skip_value(bits, pos, ptype, ba_encoding, end):
    """Skip a property value, return new position or None on failure."""
    if ptype == "Bool":
        return pos + 1 if pos < end else None
    elif ptype == "UInt8":
        return pos + 8 if pos + 8 <= end else None
    elif ptype == "UInt16":
        return pos + 16 if pos + 16 <= end else None
    elif ptype in ("UInt32", "Float", "Int32"):
        return pos + 32 if pos + 32 <= end else None
    elif ptype == "NetGUID":
        return pos + 128 if pos + 128 <= end else None
    elif ptype == "FVector":
        return pos + 96 if pos + 96 <= end else None
    elif ptype == "FRotator":
        if pos >= end: return None
        has, pos = read_bit(bits, pos)
        if has:
            pos += 48
        return pos if pos <= end else None
    elif ptype == "ByteArray":
        if ba_encoding == "sip":
            slen, pos = read_sip(bits, pos)
            if slen is None: return None
            return pos + slen * 8 if pos + slen * 8 <= end else None
        elif ba_encoding == "uint16":
            if pos + 16 > end: return None
            count, pos = read_bits(bits, pos, 16)
            return pos + count * 8 if pos + count * 8 <= end else None
    elif ptype == "CustomDelta":
        if pos + 32 > end: return None
        count, pos = read_bits(bits, pos, 32)
        return pos + count * 8 if pos + count * 8 <= end else None
    elif ptype == "FString":
        if pos + 32 > end: return None
        length, pos = read_bits(bits, pos, 32)
        return pos + (length + 1) * 8
    elif ptype == "FName":
        _, pos = read_sip(bits, pos)
        return pos
    elif ptype == "Double":
        return pos + 64 if pos + 64 <= end else None
    elif ptype == "Enum":
        return pos + 8 if pos + 8 <= end else None
    return None


def try_format(bits, total_bits, handle_enc, ba_enc, max_val=None):
    """Try a specific combination. Returns (results, pos, perfect_fit)."""
    pos = 0
    results = []
    while pos < total_bits:
        handle, pos = read_handle(bits, pos, handle_enc, max_val)
        if handle is None:
            return results, pos, False
        if handle == 0:
            results.append(("TERM", 0, "terminator"))
            return results, pos, (pos == total_bits)
        if handle not in PC_SCHEMA:
            return results, pos, False
        name, ptype = PC_SCHEMA[handle]
        val_start = pos
        new_pos = skip_value(bits, pos, ptype, ba_enc, total_bits)
        if new_pos is None or new_pos > total_bits:
            return results, pos, False
        results.append((handle, name, ptype, new_pos - val_start))
        pos = new_pos
    return results, pos, False


def dump_block(bits, total_bits, label, formats):
    print(f"{'='*80}")
    print(f"  {label}: {total_bits} bits")
    print(f"{'='*80}")
    print(f"  Hex: {bits_to_hex(bits)}")
    print()
    
    best = None
    for handle_enc, ba_enc, max_val, desc in formats:
        results, pos, perfect = try_format(bits, total_bits, handle_enc, ba_enc, max_val)
        status = "PERFECT" if perfect else f"pos={pos}/{total_bits}"
        marker = " <<<" if perfect else ""
        print(f"  {desc:35s} -> {status}{marker}")
        for h, n, t, *rest in results:
            b = rest[0] if rest else 0
            if h == "TERM":
                print(f"    TERM @ pos={pos} [{b}b]")
            else:
                print(f"    h={h:3d} {n:30s} {t:12s} [{b}b]")
        if perfect:
            best = (desc, results, pos)
        print()
    
    if best:
        print(f"  >>> BEST FIT: {best[0]} ({len(best[1])-1} properties + terminator, {best[2]}/{total_bits}b)")
    else:
        print(f"  >>> NO PERFECT FIT FOUND")
    print()
    return best


def main():
    with open(r"..\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin", "rb") as f:
        data = f.read()
    all_bits = bits_from_bytes(data)
    print(f"Capture: {len(data)}B = {len(all_bits)} bits\n")
    
    # Block 10: 110 bits at bit 4162
    b10 = all_bits[4162:4162+110]
    dump_block(b10, 110, "BLOCK 10 ([1][1] RepLayout)", [
        ("si36",  "sip",    None, "SerializeInt(h,36) + SIP(BA)"),
        ("si37",  "sip",    None, "SerializeInt(h,37) + SIP(BA)"),
        ("si40",  "sip",    None, "SerializeInt(h,40) + SIP(BA)"),
        ("si256", "sip",    None, "SerializeInt(h,256) + SIP(BA)"),
        ("si36",  "uint16", None, "SerializeInt(h,36) + UInt16(BA)"),
        ("si37",  "uint16", None, "SerializeInt(h,37) + UInt16(BA)"),
        ("si40",  "uint16", None, "SerializeInt(h,40) + UInt16(BA)"),
        ("si256", "uint16", None, "SerializeInt(h,256) + UInt16(BA)"),
        ("sip",   "sip",    None, "SIP(h) + SIP(BA)"),
        ("sip",   "uint16", None, "SIP(h) + UInt16(BA)"),
        ("uint32","uint16", None, "UInt32(h) + UInt16(BA)"),
        ("uint32","sip",    None, "UInt32(h) + SIP(BA)"),
    ])
    
    # Block 14: 96 bits at bit 4309
    b14 = all_bits[4309:4309+96]
    dump_block(b14, 96, "BLOCK 14 ([0][1] actor-root)", [
        ("si36",  "sip",    None, "SerializeInt(h,36) + SIP(BA)"),
        ("si37",  "sip",    None, "SerializeInt(h,37) + SIP(BA)"),
        ("si36",  "uint16", None, "SerializeInt(h,36) + UInt16(BA)"),
        ("si37",  "uint16", None, "SerializeInt(h,37) + UInt16(BA)"),
        ("sip",   "sip",    None, "SIP(h) + SIP(BA)"),
        ("sip",   "uint16", None, "SIP(h) + UInt16(BA)"),
        ("uint32","uint16", None, "UInt32(h) + UInt16(BA)"),
        ("uint32","sip",    None, "UInt32(h) + SIP(BA)"),
    ])
    
    # Block 8: 8 bits at bit 4123
    b8 = all_bits[4123:4123+8]
    print(f"{'='*80}")
    print(f"  BLOCK 8: 8 bits at bit 4123")
    print(f"{'='*80}")
    print(f"  Hex: {bits_to_hex(b8)}")
    print(f"  Raw: {','.join(str(b) for b in b8)}")
    print(f"  As UInt8: {b8[0] + b8[1]*2 + b8[2]*4 + b8[3]*8 + b8[4]*16 + b8[5]*32 + b8[6]*64 + b8[7]*128}")
    print()
    
    # Block 11: 1 bit at bit 4282
    b11 = all_bits[4282:4282+1]
    print(f"{'='*80}")
    print(f"  BLOCK 11: 1 bit at bit 4282")
    print(f"{'='*80}")
    print(f"  Value: {b11[0]}")
    print()


if __name__ == "__main__":
    main()
