#!/usr/bin/env python -I
"""P5 increment i1 offline decoder: the ch6 GameState join window (127,314b).

Input: Debugging/output/p5_ch6_archive.bin (the merged GameStateChainRegionProbe.Content,
CRC 0xA941AE81, extraction of r23; LSB-first bits).

Window-absolute geometry (r78/r79b CONFIRMED):
  [0, 3473)      export trio (Default__AoCGameStateBP_C + Verra chain + AoCGameModeBaseBP_C)
  [3473, 3861)   SNA 388b (start anchor 3475; actor 4608|60|1860730596)
  [3861, 127314) ONE ActorRootRepLayout block: [1 bHasRepLayout][1 bIsActor][SIP 123427]
                 header 26b, payload [3887..127314), exact flush.

Payload grammar = the FRepLayout walk chain (same family as the nine ch19 972-983 blocks,
IDA sub_44E6570):  [flag 0][SIP visit-ordinal][FProperty::SerializeItem]...[SIP 0]
Wire SIP: continuation bit FIRST, then 7 value bits (r91 law). NON-MINIMAL SIPs exist.

Handle map (v79 x64dbg capture, Debugging/output/v78_gamestate_handles.txt; field-space
Max >= 34) + SDK types (AAoCGameStateBase @ GameSystemsPlugin_classes.hpp:11692 + BP):
  18 MaxNumberOfSiegeTeamParticipants  int32?  (BP - siege participants config)
  19 GlobalPvpState                    EGlobalPvpState (byte enum)
  20 bAllowCombatSprint                bool
  21 bEnableCombatABTesting            bool
  22 GameTimeScalar                    float (=6.0)
  23 GameTimeNightAccelerationScalar   float
  24 CombatSettings                    FGameCombatSettings (struct 0x8B0, RepNotify)
  25 EstateIDToOwnerGuid               FFMap<int64, FGuid> (BP)
  26 NodeIDToClientNodeData            FFMap<int64, FClientNodeData> (RepNotify)
  27 bVassalshipProtectionEnabled      bool
  28 NodePercentLevelCompleteFastMap   FFMap (uint8,uint8? BP)
  29 NodeNumberOfCitizensFastMap       FFMap (uint8,uint32? BP)
  30 GuildWarRewards                   FLightweightWarRewardArray (0x160)
  31 CityNodeWarRewards                FLightweightWarRewardArray (0x160)
  32 ReplicatedGlobalQuestCache        BP (GlobalNarrativeInstance elements)
  33 ServiceConnectionFlags            uint16 (RepNotify)

Note the C++ base also declares SiegeStartFlags/SiegeSignupFlags/SiegeStopFlags/
SiegeStartConfigurations/bSiegesEnabled/CurrentSieges (Net) - ABSENT from the v79 read
map, i.e. NOT WRITTEN in this window (their entries only exist if the writer touched
them). Visit order on the wire is rep-layout order; the chain skips unwritten handles.

Strategy (anchor-free first pass):
  1. walk entries while they resolve as typed scalars (h18..h23 region);
  2. dump hex around every stop; 3. tail-inspect for the terminator;
  4. container interiors are NOT required for SPARSE emission - boundaries suffice.
"""
import sys, os, struct

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
raw = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
bits = bytearray()
for i in range(127_314):
    bits.append((raw[i >> 3] >> (i & 7)) & 1)
print("bits:", len(bits))

class BR:
    def __init__(self, pos=0):
        self.p = pos
    def bit(self):
        v = bits[self.p]; self.p += 1; return v
    def bits(self, n):
        v = 0
        for i in range(n):
            v |= self.bit() << i
        return v
    def u16(self): return self.bits(16)
    def u32(self): return self.bits(32)
    def u64(self): return self.bits(64)
    def f32(self):
        return struct.unpack("<f", struct.pack("<I", self.u32()))[0]
    def sip(self):
        v = 0; sh = 0
        while True:
            grp = self.bits(8)
            v |= ((grp >> 1) & 0x7F) << sh
            sh += 7
            if (grp & 1) == 0: return v

def hexwin(start, count):
    out = []
    for i in range(0, count, 8):
        v = 0
        for j in range(8):
            p = start + i + j
            if p < len(bits) and bits[p]: v |= 1 << j
        out.append("%02x" % v)
    return " ".join(out)

# ---------------- exports + SNA confirmation ----------------
r = BR(0)
hrl = r.bit(); cnt = r.u32()
print("exports: bHasRepLayoutExport=%d count=%d -> body@%d" % (hrl, cnt, r.p))
# (deep export walk already pinned by GameStateCh6WindowTests; head ends at 3473.)
SNA = 3473
s = BR(SNA)
obj = s.u64(); srv = s.u32(); rnd = s.u32()
print("SNA@%d: actor=%d|%d|%d" % (SNA, obj, srv, rnd))
assert obj == 4608, (SNA, obj, srv, rnd)
print("  SNA raw 48B:", hexwin(SNA, 48))

# ---------------- the block header ----------------
BLK = 3861
PAY_END = 127_314
h = BR(BLK)
bHasRepLayout = h.bit(); bIsActor = h.bit()
npay = h.sip()
print("\nblock@%d hrl=%d isActor=%d SIP payload=%d hdr=%d bits -> payload [%d..%d) (declared end %d) %s"
      % (BLK, bHasRepLayout, bIsActor, npay, h.p - BLK, h.p, h.p + npay, PAY_END,
         "FLUSH-OK" if h.p + npay == PAY_END else "MISMATCH"))
PAY = h.p

print("payload head 96B:", hexwin(PAY, 96))
print("payload tail 64B:", hexwin(PAY_END - 64, 64))

# ---------------- chain walk (scalar-preferring) ----------------
TYPES = {  # handle -> (name, kind) per v78 map + SDK; kind drives the value reader below
    18: ("MaxNumberOfSiegeTeamParticipants", "probe32"),
    19: ("GlobalPvpState", "u8"),
    20: ("bAllowCombatSprint", "bit"),
    21: ("bEnableCombatABTesting", "bit"),
    22: ("GameTimeScalar", "f32"),
    23: ("GameTimeNightAccelerationScalar", "f32"),
    24: ("CombatSettings", "OPAQUE-STRUCT"),
    25: ("EstateIDToOwnerGuid", "OPAQUE-FFMap"),
    26: ("NodeIDToClientNodeData", "OPAQUE-FFMap"),
    27: ("bVassalshipProtectionEnabled", "bit"),
    28: ("NodePercentLevelCompleteFastMap", "OPAQUE-FFMap"),
    29: ("NodeNumberOfCitizensFastMap", "OPAQUE-FFMap"),
    30: ("GuildWarRewards", "OPAQUE-STRUCT"),
    31: ("CityNodeWarRewards", "OPAQUE-STRUCT"),
    32: ("ReplicatedGlobalQuestCache", "OPAQUE-BP"),
    33: ("ServiceConnectionFlags", "u16"),
}

def sip_candidates(end, want):
    """SIP widths ending exactly at `end` whose decoded value == want (anchor-method core)."""
    out = []
    for groups in range(1, 5):
        st = end - groups * 8
        if st < 0: break
        rr = BR(st)
        got = rr.sip()
        if rr.p == end and got == want:
            out.append((st, groups))
    return out

r = BR(PAY)
flag = r.bit()
print("\nchain flag=%d (expect 0)" % flag)
entries = []
while True:
    opos = r.p
    if r.p + 8 > PAY_END:
        print("!! out of bits at", r.p); break
    o = r.sip()
    vp = r.p
    name, kind = TYPES.get(o, ("UNKNOWN", "?"))
    rem = PAY_END - vp
    extra = ""
    if kind == "bit":
        v = BR(vp).bit(); extra = " bool=%d" % v
        r.p = vp + 1
    elif kind == "u8":
        v = BR(vp).u8() if hasattr(BR(vp), "u8") else BR(vp).bits(8); extra = " u8=%d" % v
        r.p = vp + 8
    elif kind == "u16":
        v = BR(vp).u16(); extra = " u16=0x%04x(%d)" % (v, v)
        r.p = vp + 16
    elif kind == "f32":
        v = BR(vp).f32(); extra = " f32=%.9g" % v
        r.p = vp + 32
    elif kind == "probe32":
        v = BR(vp).u32(); f = struct.unpack("<f", struct.pack("<I", v))[0]
        extra = " u32=%d f32=%.6g" % (v, f)
        # do NOT advance - decide form after inspection
        r.p = vp + 32
    else:
        rr = BR(vp)
        a = rr.u32(); m = rr.u64(); c = rr.u32()
        extra = " [hdr? alloc=%d mid=%d changed=%d]" % (a, m, c)
    print("  ord=%-3d %-30s ord@%-6d val@%-6d rem=%-7d%s" % (o, name, opos, vp, rem, extra))
    print("      16B: " + hexwin(vp, 16))
    entries.append((o, name, opos, vp))
    if o == 0:
        print("  TERMINATOR reached; end=%d expect=%d residue=%d" % (r.p, PAY_END, PAY_END - r.p))
        break
    if kind.startswith("OPAQUE") or kind == "probe32" and o == 18:
        print("  (inspection stop at ord=%d - tiling strategy below)" % o)
        break
    if o not in TYPES:
        print("  (unknown ordinal %d - stop)" % o)
        break

# ---------------- tail backward probe ----------------
print("\n=== backward terminator candidates (SIP value 0 endings) ===")
for end in (PAY_END, PAY_END - 8):
    print("  endings@%d for 0:" % end, sip_candidates(end, 0))
print("  last 8 bits:", "".join(str(b) for b in bits[PAY_END - 8:PAY_END]))
print("  last 64 bits:", "".join(str(b) for b in bits[PAY_END - 64:PAY_END]))
