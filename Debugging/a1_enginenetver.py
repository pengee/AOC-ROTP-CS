#!/usr/bin/env python3
"""A1: Pin EngineNetVer value from IDA.

Strategy:
1. Find the comparison instructions at immediate values 0x1E (30) and 0x12 (18)
   within ReadContentBlockHeader (sub_3F2C340) to identify the EngineNetVer field offset.
2. Trace what accessor produces this value.
3. Recover the actual runtime value for this build.
"""
import idaapi
import ida_bytes
import ida_funcs
import ida_kernwin

def find_enginenetver_offset():
    """Find the offset within the bunch/connection struct that holds EngineNetVer.
    
    Look for cmp/cmpx instructions with immediates 0x1E and 0x12 in sub_3F2C340.
    These compare the same register (holding the field value) against both constants.
    """
    func_ea = idaapi.get_name_ea("sub_3F2C340")
    if not func_ea:
        # Try alternate naming
        for name in ["ReadContentBlockHeader", "sub_143F2C340"]:
            func_ea = idaapi.get_name_ea(name)
            if func_ea:
                break
    
    if not func_ea:
        print("ERROR: Could not find ReadContentBlockHeader function")
        return None
    
    func = ida_funcs.get_func(func_ea)
    if not func:
        print("ERROR: Not a valid function")
        return None
    
    print(f"Searching {func.name()} @ 0x{func.start_e():X} .. 0x{func.end_ea():X}")
    
    # Find all cmp instructions with immediates 0x1E or 0x12
    targets = []
    ea = func.start_ea()
    while ea < func.end_ea():
        # Look for cmp reg, imm8/imm32 with values 0x1E or 0x12
        opcode = ida_bytes.get_byte(ea)
        if opcode in (0x83, 0x81):  # cmp r32, imm / cmp r64, imm
            imm = ida_bytes.get_wide_dword(ea + 3) if opcode == 0x81 else (ida_bytes.get_byte(ea + 3) if ida_bytes.get_byte(ea + 3) < 128 else ida_bytes.get_byte(ea + 3) - 256)
            if imm in (0x1E, 0x12, 30, 18):
                targets.append((ea, imm, ida_kernwin.generate_disasm_line(ea)))
        elif opcode == 0x3b:  # cmp reg, reg - skip but note
            pass
        ea = idaapi.next_head(ea)
    
    print(f"\nFound {len(targets)} cmp instructions with EngineNetVer-related immediates:")
    for ea, imm, disasm in targets:
        print(f"  0x{ea:X}: cmp immediate=0x{imm:X} ({imm}) | {disasm}")
    
    # Also search callee chain
    print("\n--- Searching callee chain ---")
    callers_set = set()
    # Get function calls within sub_3F2C340
    ea = func.start_ea()
    while ea < func.end_ea():
        for attr in idaapi.cmd.Operands:
            pass
        fl = ida_bytes.get_flags(ea)
        if ida_bytes.is_code(fl) and ida_bytes.get_operand_type(ea, 0) == idaapi.o_near:
            target = ida_bytes.get_operand_value(ea, 0)
            if target and 0x4000000 <= target <= 0xFFFFFFFF0:
                callers_set.add(target)
        ea = idaapi.next_head(ea)
    
    print(f"Callees: {len(callers_set)}")
    for ca in sorted(callers_set):
        cf = ida_funcs.get_func(ca)
        if cf:
            print(f"  0x{ca:X}: {cf.name()}")
    
    return targets

def find_enginenetver_in_bunch_reader():
    """Also search sub_4230D50 (FInBunch header reader) for EngineNetVer comparisons."""
    func_ea = idaapi.get_name_ea("sub_4230D50")
    if not func_ea:
        print("\nWARNING: Could not find sub_4230D50")
        return
    
    func = ida_funcs.get_func(func_ea)
    if not func:
        return
    
    print(f"\n--- Searching sub_4230D50 @ 0x{func.start_ea():X} ---")
    ea = func.start_ea()
    count = 0
    while ea < func.end_ea() and count < 2000:  # limit iterations
        opcode = ida_bytes.get_byte(ea)
        if opcode in (0x83,):  # cmp r32, imm8
            imm_byte = ida_bytes.get_byte(ea + 3)
            imm = imm_byte if imm_byte < 128 else imm_byte - 256
            if 0x10 <= imm <= 0x40:  # reasonable version range
                print(f"  0x{ea:X}: imm=0x{imm:X} ({imm}) | {ida_kernwin.generate_disasm_line(ea)}")
        ea = idaapi.next_head(ea)
        count += 1

if __name__ == "__main__":
    print("=" * 60)
    print("A1: EngineNetVer Pinning Script")
    print("=" * 60)
    targets = find_enginenetver_offset()
    find_enginenetver_in_bunch_reader()
    
    if targets:
        print("\n--- SUMMARY ---")
        print(f"Found {len(targets)} cmp-immediate instructions in ReadContentBlockHeader")
        print("If these compare the SAME register against 0x1E and 0x12,")
        print("that register holds the EngineNetVer field value.")
    else:
        print("\n--- SUMMARY ---")
        print("No direct cmp-immediate matches found. May need to check callees.")
