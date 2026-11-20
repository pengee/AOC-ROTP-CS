#!/usr/bin/env python -I
"""P5-i1 solver v2: walk the ch6 GameState ActorRootRepLayout chain [3887..127314).

Grammar (r53/r93-verified ch19 root family, WritePawnRootBlock):
  [flag 0][SIP ord][value][SIP ord]...[SIP 0]   -- ascending visit ordinals, SIP self-delimiting.
Visit ord 1 = the 52-bit AActor state constant (pawn capture: 0x0004210600000000,
five one-bits at 33/34/40/45/50). GameState node handles = 18..33 (v79/v78 map; the
GameState class's node starts at nstart=18 - AActor+AGameStateBase own 0..17).

The solver: DFS over entry-landing positions.
  - scalars (bool 1b / enum 8b / int 16/32/64 / float 32b): fixed candidate widths;
  - opaque entries (structs/FFMaps): the value region runs to a position p whose SIP
    decodes to the NEXT expected ordinal; when the next entry is an FFMap we additionally
    require the r69 delta-header signature [u32 alloc][u64==0][u32 changed] at p+width(p);
  - the LAST entry must leave SIP(0) ending EXACTLY at 127,314.
Every complete tiling is recorded (multiple solutions are reported, not silently chosen).
"""
import sys, os, struct, json

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
raw = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
N = 127_314
bits = bytearray((raw[i >> 3] >> (i & 7)) & 1 for i in range(N))
PAY = 3887
PAY_END = N

def bit(p): return bits[p]
def rd(p, n):
    v = 0
    for i in range(n):
        if p + i < N: v |= bits[p + i] << i
    return v
def sip_at(p):
    """decode a SIP at p; return (value, width_bits) or None if runs off."""
    v = 0; sh = 0
    while p + sh < N:
        grp = rd(p + sh, 8)
        v |= ((grp >> 1) & 0x7F) << sh
        sh += 8
        if (grp & 1) == 0:
            return (v, sh)
    return None

f32 = lambda p: struct.unpack("<f", struct.pack("<I", rd(p, 32)))[0]

# ---- entry plan ----
FLAG = 0
flag = bit(PAY); assert flag == 0, flag
s1 = sip_at(PAY + 1); assert s1 and s1[0] == 1, s1
A52 = rd(PAY + 1 + s1[1], 52)
ROOT1 = 0x0004210600000000
print("flag=%d ord1@%d(+%d) 52-bit state=0x%013x  pawn-capture=%s"
      % (flag, PAY + 1, s1[1], A52, "SAME" if A52 == ROOT1 else "DIFFERS"))
POS0 = PAY + 1 + s1[1] + 52
print("first GameState-ordinal entry starts at", POS0)
ORD1_VS = PAY + 1 + s1[1]   # ord=1 value start; width UNKNOWN (pawn 52, GS ~57 - conditional struct)

# ordinal -> (name, class, width-candidates or opaque spec)
SCALARS = {
    18: ("MaxNumberOfSiegeTeamParticipants", [8, 16, 32, 64]),
    19: ("GlobalPvpState",                    [8, 32]),
    20: ("bAllowCombatSprint",                [1]),
    21: ("bEnableCombatABTesting",            [1]),
    22: ("GameTimeScalar",                    [32]),   # float 6.0 anchor
    23: ("GameTimeNightAccelerationScalar",   [32]),   # float
    27: ("bVassalshipProtectionEnabled",       [1]),
    33: ("ServiceConnectionFlags",             [16]),
}
FFMAPS  = {25: "EstateIDToOwnerGuid", 26: "NodeIDToClientNodeData",
           28: "NodePercentLevelCompleteFastMap", 29: "NodeNumberOfCitizensFastMap"}
STRUCTS = {24: "CombatSettings(FGameCombatSettings)", 30: "GuildWarRewards",
           31: "CityNodeWarRewards", 32: "ReplicatedGlobalQuestCache"}

ORDS = list(range(18, 34))

def hdr_sig_ok(p):
    """r69 FFMap delta header at p: [u32 alloc][u64==0][u32 changed] sanity."""
    if p + 96 > N: return None
    alloc = rd(p, 32); mid = rd(p + 32, 64); ch = rd(p + 96, 32)
    if mid == 0 and alloc <= 200_000 and ch <= 200_000:
        return (alloc, ch)
    return None

def expect_class(o):
    if o in SCALARS: return "scalar"
    if o in FFMAPS:  return "ffmap"
    return "opaque"

sols = []
nodes = [0]
MAX_NODES = 3_000_000

def dfs(idx, pos, trail):
    """idx = index into ORDS we are about to read; pos = bit position of its SIP."""
    nodes[0] += 1
    if nodes[0] > MAX_NODES: return
    if idx == len(ORDS):
        t = sip_at(pos)
        if t and t[0] == 0 and pos + t[1] == PAY_END:
            sols.append(list(trail) + [("TERM", pos, t[1], None)])
        return
    o = ORDS[idx]
    nxt = ORDS[idx + 1] if idx + 1 < len(ORDS) else 0
    t = sip_at(pos)
    if not t or t[0] != o:
        return
    vs = pos + t[1]                      # value start
    if o in SCALARS:
        name, widths = SCALARS[o]
        for w in widths:
            val = rd(vs, w)
            fv = f32(vs) if w == 32 else None
            if o == 22 and not (abs(fv - 6.0) < 1e-4):  continue
            if o == 23 and fv is not None and not (0.01 < fv < 1000.0): continue
            if w >= 8 and val == 0xFFFFFFFF: continue
            dfs(idx + 1, vs + w, trail + [(o, pos, t[1], (w, val, fv))])
    else:
        # opaque: land on the next ordinal
        kind = expect_class(o)
        for p in range(vs + 1, min(vs + 130_000, PAY_END - 8)):
            t2 = sip_at(p)
            if t2 is None or t2[0] != nxt: continue
            vlen = p - vs
            if kind == "opaque" and vlen > 40_000: continue
            if idx + 1 < len(ORDS):
                nx = ORDS[idx + 1]
                if expect_class(nx) == "ffmap":
                    h = hdr_sig_ok(p + t2[1])
                    if h is None: continue
            dfs(idx + 1, p + t2[1], trail + [(o, pos, t[1], ("OPAQUE", vlen, None))])
            # keep searching: the FFMap header may recur; multiple landings allowed

for w in range(8, 200):                    # ord=1 unknown width; next ordinal must be 18
    t = sip_at(ORD1_VS + w)
    if t and t[0] == 18:
        dfs(0, ORD1_VS + w, [("1", PAY + 1, s1[1], ("OPAQUE-ord1", w, None))])
print("\nsolutions found:", len(sols), " (dfs nodes %d)" % nodes[0])
for k, sol in enumerate(sols[:4]):
    print("\n==== SOLUTION %d ====" % k)
    for (o, spos, sw, vinfo) in sol:
        if o == "TERM":
            print("  TERM SIP0 @%d -> end=%d" % (spos, spos + sw)); continue
        nm = SCALARS[o][0] if o in SCALARS else FFMAPS.get(o, STRUCTS.get(o, o))
        if vinfo[0].startswith("OPAQUE"):
            print("  ord=%-3s %-34s SIP@%-6d val@%-6d bits=%-7d OPAQUE" % (o, nm, spos, spos + sw, vinfo[1]))
        else:
            w, val, fv = vinfo
            s = "w=%-2d val=%d" % (w, val)
            if fv is not None: s += " (f32=%.9g)" % fv
            print("  ord=%2d %-34s SIP@%-6d val@%-6d %s" % (o, nm, spos, spos + sw, s))
if not sols:
    print("NO COMPLETE TILING - scalar-prefix partial:")
    # greedy forward to first failure
    pos = POS0
    for idx, o in enumerate(ORDS):
        t = sip_at(pos)
        if not t or t[0] != o:
            print("  stuck at ord=%d pos=%d got=%s" % (o, pos, t)); break
        vs = pos + t[1]
        if o in SCALARS:
            w = SCALARS[o][1][0] if len(SCALARS[o][1]) == 1 else SCALARS[o][1][-1]
            print("  ord=%d val@%d w%d=%d f32=%s" % (o, vs, w, rd(vs, w), f32(vs) if w == 32 else ""))
            pos = vs + w
        else:
            print("  ord=%d (opaque) val@%d" % (o, vs)); break
