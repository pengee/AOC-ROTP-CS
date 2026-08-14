"""
Decode the bit structure around capture block 9's post-stably area
to determine whether it uses compact (<30 bits) or full (>=30 bits) path.
"""
import struct

with open(r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin", "rb") as f:
    data = f.read()

class BitReader:
    def __init__(self, data):
        self.data = data
        self.pos = 0
    
    def read_bit(self):
        v = (self.data[self.pos >> 3] >> (self.pos & 7)) & 1
        self.pos += 1
        return v
    
    def read_bits(self, n):
        val = 0
        for i in range(n):
            val |= self.read_bit() << i
        return val
    
    def read_sip(self):
        value = 0
        shift = 0
        for i in range(10):
            byte_val = self.read_bits(8)
            value |= ((byte_val >> 1) & 0x7F) << shift
            if (byte_val & 1) == 0:
                break
            shift += 7
        return value
    
    def read_uint32(self):
        return self.read_bits(32)
    
    def read_serialize_int(self, max_val):
        if max_val <= 1:
            return 0
        value = 0
        mask = 1
        while value + mask < max_val and mask != 0:
            if self.read_bit():
                value |= mask
            mask <<= 1
        return value
    
    def read_intrepid_guid(self):
        obj_lo = self.read_bits(32)
        obj_hi = self.read_bits(32)
        srv = self.read_bits(32)
        rnd = self.read_bits(32)
        return obj_lo | (obj_hi << 32), srv, rnd
    
    def skip_to_v3(self):
        self.read_bit()
        num_guids = self.read_uint32()
        for i in range(num_guids):
            self.skip_export()
        # SNA: 3 GUIDs
        self.read_intrepid_guid()
        self.read_intrepid_guid()
        self.read_intrepid_guid()
        # SNA tail
        has_loc = self.read_bit()
        if has_loc:
            if self.read_bit():
                bits = self.read_serialize_int(25)
                self.read_bits(bits * 3)
        self.read_bit()  # hasRot
        self.read_bit()  # hasScale
        self.read_bit()  # hasVel
        return self.pos
    
    def skip_export(self):
        g = self.read_intrepid_guid()
        if g[0] == 0:
            return
        flags = self.read_bits(8)
        if flags & 1:
            self.skip_export()
            fstr_len = self.read_uint32()
            self.read_bits(fstr_len * 8)
            if flags & 4:
                self.read_bits(32)

r = BitReader(data)
v3_start = r.skip_to_v3()
print(f"V3 start @ bit {v3_start}")

# Walk blocks 0-7 to reach block 8
for bi in range(8):
    h0 = r.read_bit()
    h1 = r.read_bit()
    assert h0 == 0 and h1 == 0, f"Block {bi}: expected [0][0], got [{h0}][{h1}]"
    sub_idx = r.read_sip()
    stably = r.read_bit()
    if stably == 0:
        b_new = r.read_bit()
        if b_new:
            r.read_sip()
        has_payload = r.read_bit()
        if has_payload:
            r.read_sip()
    print(f"Block {bi}: [{h0}][{h1}] subIdx={sub_idx} stably={stably} pos={r.pos}")

# Block 8
h0b8 = r.read_bit()
h1b8 = r.read_bit()
print(f"\nBlock 8: [{h0b8}][{h1b8}] @{r.pos-2}")
if h0b8 == 0 and h1b8 == 0:
    sub_idx_b8 = r.read_sip()
    stably_b8 = r.read_bit()
    print(f"  subIdx={sub_idx_b8} stably={stably_b8}")
    if stably_b8 == 0:
        b_new_b8 = r.read_bit()
        print(f"  bNew={b_new_b8}")
        if b_new_b8:
            cls = r.read_sip()
            print(f"  classType={cls}")
        has_pay_b8 = r.read_bit()
        print(f"  hasPayload={has_pay_b8}")
        if has_pay_b8:
            ps = r.read_sip()
            print(f"  payloadSIP={ps}")
# Block 8 ends at r.pos = 4126 in capture
print(f"Block 8 ends @{r.pos}")

# Block 9
h0b9 = r.read_bit()
h1b9 = r.read_bit()
print(f"\nBlock 9: [{h0b9}][{h1b9}] @{r.pos-2}")

# Read the sub-object GUID (SIP or full)
before_guid = r.pos
sub_obj = r.read_intrepid_guid()  # Try reading full GUID first
guid_bits = r.pos - before_guid
print(f"  full GUID read: {guid_bits}b Obj={sub_obj[0]} Srv={sub_obj[1]} Rnd={sub_obj[2]}")

# Stably bit
stably_b9 = r.read_bit()
print(f"  stably={stably_b9} @{r.pos-1}")

# NOW: what's at the position after stably?
print(f"\n  After stably @ bit {r.pos}")
print(f"  Remaining bits in file: {len(data)*8 - r.pos}")

# Dump the next 24 bits
save = r.pos
next_bits = [r.read_bit() for _ in range(24)]
r.pos = save
print(f"  Next 24 bits: {''.join(str(b) for b in next_bits)}")

# Interpreting as < 30 path: read 1 bit bNew + optional SIP class type + hasPayload
print(f"\n  --- Compact interpretation (< 30 bits path) ---")
b_new = r.read_bit()
print(f"  bNew = {b_new}")
if b_new:
    cls_type = r.read_sip()
    has_pay = r.read_bit()
    print(f"  classType = SIP({cls_type})")
    print(f"  hasPayload = {has_pay}")
    print(f"  Position after: {r.pos}")

# Restore and try full >= 30 path
r.pos = save
print(f"\n  --- Full interpretation (>= 30 bits path) ---")
second_guid = r.read_intrepid_guid()
print(f"  Second GUID: Obj={second_guid[0]} Srv={second_guid[1]} Rnd={second_guid[2]}")
b_new_from_guid = (second_guid[0] == 0)
print(f"  bNew = (ObjId==0) = {b_new_from_guid}")

# After that in the >=30 path: hasPayload? 
# IDA shows: after bNew determination, then v134 = actor replicator, then hasPayload check
save2 = r.pos
has_payload_bits = [r.read_bit() for _ in range(10)]
r.pos = save2
print(f"  Next bits after GUID: {''.join(str(b) for b in has_payload_bits)}")

print(f"\n=== CONCLUSION ===")
if b_new_from_guid == 0:
    print(f"Full path: bNew=0 (ObjId != 0), *a3 set to 1, 0-bit sub-reader")
else:
    print(f"Full path: bNew=1 (ObjId == 0), would need class validation")
print(f"Compact path: bNew={b_new}")
