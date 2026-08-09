#!/usr/bin/env python3
"""A1: Pin EngineNetVer — decompile the accessor at vtable slot 9 (offset 0x72).

RESOLVED (2026-08-08): bunch vtable = off_A8A13A8; slot 9 (+0x48) = sub_3F20F00 =
sub_4236CB0(*(a1+208), &{0xFF x4} GUID key) — a custom-version LOOKUP, not GetBitsLeft.
The vector reader (sub_42618D0) calls slot 9 for the EngineNetworkVersion gate
(force-quantize <13; SMALL <23 || ==26; else MAIN).  The old "slot 9 = GetBitsLeft"
assumption and the 8 tiny Num-Pos funcs (disp8 form) are red herrings — real accessors
use disp32 (NumBits@+0xA0 / Pos@+0xA8).  Kept for provenance.

From T2.5: EngineNetVer = (*(a2->vt+72))(a2) — virtual call, slot 9.
The vector reader also uses slot 9 at +0x48 — for the version lookup (corrected).

Plan:
1. Find the bunch vtable by looking at the EngineNetVer comparison site in sub_3F2C340
2. Extract the actual function at slot 9
3. Decompile it to understand the field access
4. Try to find where the field is initialized
"""
import idaapi
import ida_bytes
import ida_funcs
import ida_kernwin
import ida_name

def hexrays_decompile(ea, timeout=5):
    """Decompile a function."""
    func = ida_funcs.get_func(ea)
    if not func:
        return None
    try:
        cfunc = idaapi.decompile(func.start_ea(), idaapi.DEFUNC_WAIT if hasattr(idaapi, 'DEFUNC_WAIT') else 0)
        if cfunc:
            return cfunc.get_pseudocode()
    except Exception as e:
        pass
    return None

def find_enginenetver_site():
    """Find the EngineNetVer comparison in sub_3F2C340.
    
    Look for the virtual call pattern: mov rax, [reg+8] (load vtable), 
    mov rax, [rax+72] (load slot 9), call rax
    followed by cmp with 0x1E or 0x12.
    """
    func_ea = idaapi.get_name_ea("sub_3F2C340")
    if not func_ea:
        func_ea = 0x3F2C340  # Direct RVA
    
    func = ida_funcs.get_func(func_ea)
    if not func:
        print(f"ERROR: No function at 0x{func_ea:X}")
        return None, None
    
    print(f"Searching {func.name()} @ 0x{func.start_ea():X}..0x{func.end_ea():X}")
    
    # Look for mov rax, [rax+72] pattern (load vtable slot 9)
    vt9_sites = []
    ea = func.start_ea()
    while ea < func.end_ea():
        disasm = ida_kernwin.generate_disasm_line(ea)
        if "72" in disasm and ("rax" in disasm.lower() or "rcx" in disasm.lower()):
            # Check if it's mov reg, [reg+72]
            if "[rax+72]" in disasm or "[rcx+72]" in disasm:
                vt9_sites.append((ea, disasm))
        
        # Also look for cmp with 0x1E or 0x12
        if "1Eh" in disasm or "12h" in disasm:
            imm_match = False
            for i in range(max(0, ea-0x20), ea+1):
                if ida_bytes.is_code(ida_bytes.get_flags(i)):
                    d = ida_kernwin.generate_disasm_line(i)
                    if ("1Eh" in d or "12h" in d or " 30" in d or " 18" in d):
                        vt9_sites.append((i, f"  <<< IMM: {d}")))
        
        ea = idaapi.next_head(ea)
    
    print(f"\nFound {len(vt9_sites)} sites with offset 0x72 or immediates 0x1E/0x12:")
    for ea, disasm in vt9_sites[:20]:
        print(f"  0x{ea:X}: {disasm}")
    
    # Now try to decompile the function
    print("\n--- Attempting decompile around EngineNetVer comparison ---")
    
    # Find the virtual call target at slot 9
    # Pattern: mov rax, [rsi+8] (or similar) then mov rax, [rax+72] then call rax
    for ea, disasm in vt9_sites:
        if "call" in disasm.lower():
            lines = []
            for offset in range(-5, 6):
                check_ea = ea + offset * 8
                if func.start_ea() <= check_ea < func.end_ea() and ida_bytes.is_code(ida_bytes.get_flags(check_ea)):
                    lines.append(f"  0x{check_ea:X}: {ida_kernwin.generate_disasm_line(check_ea)}")
            print(f"\nContext around 0x{ea:X}:")
            for line in lines:
                print(line)
    
    return func_ea, vt9_sites

def find_slot9_function():
    """Try to find what function lives at vtable slot 9 of FInBunch.
    
    From the vector reader assembly, slot 9 is at +0x48 for FBitReader.
    For FInBunch, the T2.5 doc says +0x72.
    
    Both are slot 9 (0x48/8 = 9, 0x72/8 = 11.25... wait, 0x72 = 114, 114/8 = 14.25).
    Hmm, 0x72 is NOT a clean slot boundary for 8-byte pointers.
    
    Let me recalculate: 0x72 = 114 decimal. 114/8 = 14.25. That's NOT slot-aligned.
    So it might be reading a DATA field at offset 0x72, not a vtable slot.
    
    Actually re-reading the T2.5 notation: (*(a2->vt+72))(a2) could mean:
    - a2->vtable is at some offset within a2
    - Then vt+72 is the slot within the vtable
    OR:
    - a2+0x72 is a direct field access (the EngineNetVer value stored inline)
    
    Need to disambiguate.
    """
    # Check if 0x72 is slot-aligned
    print(f"\n0x72 / 8 = {0x72/8} (slot {'9' if 0x72 == 0x48 else 'NOT 9'})")
    print(f"0x72 = {0x72} decimal, {'slot-aligned' if 0x72 % 8 == 0 else 'NOT slot-aligned'}")
    print(f"0x48 / 8 = {0x48/8} (slot 9 for FBitReader)")
    
    # So 0x72 = 114, 114 % 8 = 6 — NOT aligned. This means it's NOT a vtable slot.
    # It's more likely a direct field read: [reader+0x72] or [bunch+0x72]
    # OR the decompile notation was imprecise and it's actually [a2+8]->vtable then [vtable+70] or similar
    
    return None

if __name__ == "__main__":
    print("=" * 60)
    print("A1: EngineNetVer Pinning")
    print("=" * 60)
    find_enginenetver_site()
    find_slot9_function()
