"""
ida_find_playerstate_handle.py  (IDA 9.1 / Python)
===================================================

Run this in IDA Pro's Python console (or via File > Script File).
Finds AAoCPlayerControllerBP_C's RepLayout and prints the wire handle
for the PlayerState property.

Strategy:
  1. Find the "PlayerState" string in .rdata
  2. Find the FProperty struct that points to it (its `Name` field)
  3. Walk that FProperty's container (UClass.PropertyLink chain)
  4. Walk PropertyLinkNext through every CPF_Net property
  5. Count cumulative replicated count -> that's PlayerState's wire handle

NOTE: IDA 9.1 removed `idaapi.bin_search3` / `idaapi.parse_binpat_str`.
This script uses `idautils.Strings()` (modern, robust) to locate string
literals, with a `ida_search.find_binary` fallback.

If the script can't auto-find PropertyLink, it will print candidate UClass
addresses for the user to inspect manually.
"""
import idaapi, idautils, idc

# ─── UE5 5.6 constants ───────────────────────────────────────────────────
CPF_Net = 0x20

# UProperty / FProperty struct field offsets (UE 5.6 -- verify in your build)
FPROP_OFFSET_NAME       = 0x10   # FName Name (8 bytes index + 4 bytes number)
FPROP_OFFSET_PROPLINK   = 0x40   # FProperty* PropertyLinkNext
FPROP_OFFSET_FLAGS      = 0x28   # uint64 PropertyFlags
FPROP_OFFSET_REPINDEX   = 0x36   # uint16 RepIndex (set by URepLayout::InitFromClass)

UCLASS_OFFSET_PROPERTYLINK = 0xC8  # UClass.PropertyLink (first FProperty in chain)
                                  # NOTE: this offset varies per UE version!
                                  # In 5.6 it's around 0xC0-0x110 -- verify.


def find_string_addr(s):
    """Return all addresses where ASCII string `s` appears as a literal.

    Uses idautils.Strings() (works in IDA 9.1).  Falls back to a byte
    search via ida_search.find_binary if Strings() returns nothing.
    """
    results = []
    for st in idautils.Strings():
        try:
            if str(st) == s:
                results.append(st.ea)
        except Exception:
            continue
    if results:
        return results

    pat = ' '.join(f'{b:02X}' for b in s.encode('ascii') + b'\x00')
    try:
        import ida_search
        ea = ida_search.find_binary(
            0, idaapi.BADADDR, pat, 16,
            ida_search.SEARCH_DOWN | ida_search.SEARCH_CASE)
        while ea != idaapi.BADADDR:
            results.append(ea)
            ea = ida_search.find_binary(
                ea + 1, idaapi.BADADDR, pat, 16,
                ida_search.SEARCH_DOWN | ida_search.SEARCH_CASE)
    except Exception:
        pass
    return results


def find_xrefs_to(ea):
    return [x.frm for x in idautils.XrefsTo(ea, 0)]


def read_qword(ea):
    return idc.get_qword(ea)


def read_uint16(ea):
    return idc.get_wide_word(ea)


def read_string_at(ea, max_len=128):
    """Read ANSI string at ea."""
    out = []
    for i in range(max_len):
        b = idc.get_wide_byte(ea + i)
        if b == 0 or b > 127:
            break
        out.append(chr(b))
    return ''.join(out)


def get_fname_string(name_index):
    """Resolve a UE5 FName index to its string. UE5 stores names in a global
    pool (FName::ResolveString).  This is approximate -- IDA may need to
    have a script that knows the pool address."""
    return f"FName#{name_index}"


def walk_property_chain(start_prop):
    """Walk a PropertyLink chain starting at start_prop, yield each property."""
    cur = start_prop
    visited = set()
    n = 0
    while cur and cur != idaapi.BADADDR and n < 500:
        if cur in visited:
            break
        visited.add(cur)
        yield cur, n
        cur = read_qword(cur + FPROP_OFFSET_PROPLINK)
        n += 1


def main():
    import os
    import json

    HERE = os.path.dirname(os.path.abspath(__file__))
    repindex_path = os.path.join(HERE, "pc_repindex_map.json")

    print("=" * 70)
    print("Finding PlayerState's wire handle in AOCClient-Win64-Shipping.exe")
    print("=" * 70)

    # Step 1: Find the string "PlayerState" (sanity check the binary has it)
    ps_addrs = find_string_addr("PlayerState")
    print(f"\nFound 'PlayerState' string at {len(ps_addrs)} address(es):")
    for a in ps_addrs[:10]:
        print(f"  0x{a:016X}")
    if not ps_addrs:
        print("FAILED -- couldn't find 'PlayerState' string")
        return

    # Step 2: Load the recovered RepIndex map (produced by
    # ida_recover_pc_repindex.py).  No auto-named class symbols exist in
    # this IDB, so we cannot walk PropertyLink directly.
    if not os.path.exists(repindex_path):
        print("\nERROR: pc_repindex_map.json not found.")
        print("Run ida_recover_pc_repindex.py first (File -> Script File).")
        return

    with open(repindex_path, "r", encoding="utf-8") as f:
        repmap = json.load(f)

    props = repmap.get("properties", [])
    print(f"\nLoaded {len(props)} replicated properties from pc_repindex_map.json")

    # Step 3: locate PlayerState (or any name containing it)
    matches = [p for p in props if "PlayerState" in p["name"]]
    if matches:
        print("\nPlayerState (or substring) found in replicated properties:")
        for m in matches:
            print(f"  rep_index={m['rep_index']:3d}  {m['name']}  "
                  f"(func {m['func_ea']})")
    else:
        print("\n'PlayerState' is NOT a direct AAoCPlayerController replicated "
              "property.")
        print("It is likely owned by a subobject (e.g. APawn::PlayerState or "
              "AoCPlayerStateBP).")
        # Show nearby candidates for manual inspection
        print("\nReplicated properties containing 'Player' (candidates):")
        for p in props:
            if "Player" in p["name"]:
                print(f"  rep_index={p['rep_index']:3d}  {p['name']}")

    print("\n" + "=" * 70)
    print("Next steps:")
    print("=" * 70)
    print("""
- If PlayerState shows a rep_index above, that is its wire handle on the PC
  channel. Block 13's 'PlayerState link (handle 13)' hypothesis is confirmed
  only if rep_index == 13; otherwise the captured handle 13 is a different
  property and the block-13 label needs revisiting.

- If PlayerState is absent, it lives on a subobject channel; the PC payload
  references it by NetGUID, not by a PC RepIndex.
""")


if __name__ == '__main__':
    main()
