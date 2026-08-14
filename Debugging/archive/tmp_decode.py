"""
Decode V3 blocks from the captured PC spawn reassembled payload.
Trace the exact bit positions to determine whether block-level SIP exists.
"""
import struct
import sys

# Read the capture file
with open(r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\captured_pc_spawn_reassembled.bin", "rb") as f:
    data = f.read()

print(f"Capture file: {len(data)} bytes ({len(data)*8} bits)")

# Read bits helper
class BitReader:
    def __init__(self, data):
        self.data = data
        self.pos = 0  # bit position
    
    def read_bit(self):
        b = (self.data[self.pos >> 3] >> (self.pos & 7)) & 1
        self.pos += 1
        return b
    
    def read_bits(self, n):
        val = 0
        for i in range(n):
            val |= self.read_bit() << i
        return val
    
    def read_sip(self):
        """LSB-first SIP: continuation bit is LSB (0x01)"""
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
        """Skip exports + SNA to reach V3 block start"""
        self.read_bit()  # bHasRepLayoutExport
        num_guids = self.read_uint32()
        for i in range(num_guids):
            self.skip_export()
        
        # SNA: 3 IntrepidNetGUIDs
        self.read_intrepid_guid()  # actor
        self.read_intrepid_guid()  # archetype
        self.read_intrepid_guid()  # level
        
        # SNA tail
        has_loc = self.read_bit()
        if has_loc:
            quantize = self.read_bit()
            if quantize:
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
print(f"V3 block start @ bit {v3_start} (byte {v3_start//8}.{v3_start%8})")
print(f"Remaining bits: {len(data)*8 - v3_start}")
print()

# Decode all blocks
block_idx = 0
while r.pos + 4 <= len(data) * 8 and block_idx < 20:
    block_start = r.pos
    
    h0 = r.read_bit()  # first header bit
    h1 = r.read_bit()  # second header bit
    
    print(f"Block {block_idx:2} [{h0}][{h1}] @{block_start}: ", end="")
    
    if h1 == 0:  # isActor=0 → sub-object
        sip_start = r.pos
        sub_idx = r.read_sip()
        sip_end = r.pos
        sip_bits = sip_end - sip_start
        
        stably = r.read_bit()
        
        if h0 == 0:  # [0][0] dynamic sub-object
            if stably == 0:
                b_new = r.read_bit()
                class_type = None
                if b_new:
                    class_type = r.read_sip()
                has_payload = r.read_bit()
                payload_sip = None
                if has_payload:
                    payload_sip = r.read_sip()
                    r.read_bits(payload_sip)
                sub_path_end = r.pos
                print(f"[0][0] subIdx={sub_idx}({sip_bits}b) stably={stably} bNew={b_new} hasPayload={has_payload}", end="")
                if class_type is not None:
                    print(f" classType={class_type}", end="")
                # NOW check: what comes next? Is there a block-level SIP?
                # ReadContentBlockPayload reads SIP if h1 (isChannelActor) is 0
                # Here h1=0 (isActor=0) which means isChannelActor=... depends on bit naming
                # Let's check: the 8 raw bits after sub-path end
                if r.pos + 8 <= len(data) * 8:
                    # Peek at next 8 bits without consuming
                    save_pos = r.pos
                    raw8 = ''.join(str(r.read_bit()) for _ in range(8))
                    r.pos = save_pos
                    print(f" next8={raw8}", end="")
            else:  # stably=1
                sub_path_end = r.pos
                print(f"[0][0] subIdx={sub_idx}({sip_bits}b) stably=1", end="")
                if r.pos + 8 <= len(data) * 8:
                    save_pos = r.pos
                    raw8 = ''.join(str(r.read_bit()) for _ in range(8))
                    r.pos = save_pos
                    print(f" next8={raw8}", end="")
        else:  # [1][0] stably-named sub-object
            sub_path_end = r.pos
            print(f"[1][0] subIdx={sub_idx}({sip_bits}b) stably={stably}", end="")
            if r.pos + 8 <= len(data) * 8:
                save_pos = r.pos
                raw8 = ''.join(str(r.read_bit()) for _ in range(8))
                r.pos = save_pos
                print(f" next8={raw8}", end="")
    else:  # h1 == 1, isActor=1
        payload_sip = r.read_sip()
        if payload_sip > 0:
            r.read_bits(payload_sip)
        print(f"[0][1]/[1][1] payloadSip={payload_sip}", end="")
    
    consumed = r.pos - block_start
    print(f" total={consumed}b")
    block_idx += 1

print(f"\nRemaining: {len(data)*8 - r.pos}b, overflow: {r.pos > len(data)*8}")

# Now verify: for [0][0] blocks, is there a block-level SIP or not?
# The key question: after the sub-path ends, what are the next bits?
# If they are [0][0] (next block header), there's NO block-level SIP.
# If they are 0x00 (SIP(0)), there IS a block-level SIP.

print("\n\n=== DETAILED VERIFICATION ===")
# Re-decode and check the 8 bits after sub-path for first 8 blocks
r2 = BitReader(data)
r2.pos = v3_start
for bi in range(12):
    bs = r2.pos
    h0 = r2.read_bit()
    h1 = r2.read_bit()
    
    if h1 == 0:  # sub-object
        sub_idx = r2.read_sip()
        stably = r2.read_bit()
        
        if h0 == 0:  # [0][0]
            if stably == 0:
                b_new = r2.read_bit()
                if b_new:
                    r2.read_sip()
                has_payload = r2.read_bit()
                if has_payload:
                    ps = r2.read_sip()
                    r2.read_bits(ps)
            sub_path_end = r2.pos
            
            # PEEK: next 8 raw bits
            save = r2.pos
            raw8_bits = []
            for i in range(min(24, len(data)*8 - r2.pos)):
                raw8_bits.append(r2.read_bit())
            r2.pos = save
            
            raw8_str = ''.join(str(b) for b in raw8_bits[:8])
            raw16_str = ''.join(str(b) for b in raw8_bits[:16])
            raw24_str = ''.join(str(b) for b in raw8_bits[:24])
            
            # Check: do these bits look like a new block header?
            # A new block starts with 2-bit header pattern
            next2 = ''.join(str(b) for b in raw8_bits[:2])
            
            print(f"Block {bi:2} [0][0] subEnd={sub_path_end:5}: next8={raw8_str} next2=[{next2[0]}][{next2[1]}]")
            
            # If next8 starts with [0][0], it's probably the next block header
            # If next8 is all zeros (00000000), it could be SIP(0)
            if next2 == "00":
                print(f"         → Looks like next block header [0][0] (NO block-level SIP)")
            elif raw8_str == "00000000":
                print(f"         → Could be SIP(0) (block-level SIP PRESENT)")
            else:
                print(f"         → Other pattern = {raw8_str}")
                # Print more context
                print(f"         →   first 16: {raw16_str}")
                print(f"         →   first 24: {raw24_str}")
        else:  # [1][0]
            # After sub-path: is there SIP(0)?
            save = r2.pos
            raw8 = ''.join(str(r2.read_bit()) for _ in range(min(16, len(data)*8 - r2.pos)))
            r2.pos = save
            print(f"Block {bi:2} [1][0] subEnd={r2.pos:5}: next bits={raw8}")
    else:  # actor-root
        ps = r2.read_sip()
        if ps > 0:
            r2.read_bits(ps)
        # For actor-root, the payload includes its own SIP
        # So the SIP IS the payload size
    
    if r2.overflowed or r2.pos >= len(data)*8:
        break
