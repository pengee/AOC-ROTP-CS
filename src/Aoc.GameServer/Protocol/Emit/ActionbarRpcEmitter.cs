// ROUND 102 (2026-11-19): the generative ClientReceiveActionbarSlotPayload RPC-call
// block - the law-form that replaced the captured plain1 block2 of the ch3 post-init
// registry track (registry replay deleted at G5; see PcPostInitWindowEmitter).
//
// THE BLOCK IS THE CANONICAL [0][1] RPC FORM (PcPostOpenPropertyEmitter.WriteRpcBlock,
// live-proven since r63 - the v81d run confirmed the continuation archives use the
// IDENTICAL envelope; no extra fields):
//     [1b 0][1b 1]                                   the delta-block tags
//     [blockSIP: 8-bit group + final 7-bit chunk]    V = 10 + lenSipBits + valueBits
//     [11 bits: handle << 1]                         fixed CeilLog2(MaxPC=1032) = 11
//     [lenSIP: 8-bit groups]                         = valueBits
//     [valueBits]                                    the param stream (ActionbarSlotTable)
// TILING PROOF vs the probe: plain1 = block1 (2+8+7+11+16+483 = 527) + block2
// (2+8+7+11+16+2493 = 2537) = 3064 EXACT; plain2 = 2+8+7+11+16+5109 = 5153 EXACT.
//
// THE HANDLE: the wire field is the fixed 11-bit CeilLog2(1032) carry of handle << 1;
// the captured block2 carries 426 = 2 x 213 (top bit 0) - v81c's 213, re-verified
// bit-exact by v81d. The function IDENTITY is runtime-verified twice (fn FName 119250
// via the v81c/v81d dispatch BPs; v81d's ARRBEG/ARRCNT/ELEM events narrate exactly
// this block's params: Num=5 after 16 bits, 5 x 495-bit elements, trailing
// ReturnValue bit).
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class ActionbarRpcEmitter
{
    /// <summary>ClientReceiveActionbarSlotPayload's client-side RPC function index
    /// (wire value = 2 x 213 = 426 in the fixed 11-bit field, top bit 0; v81d re-verified
    /// the whole block bit-exact - v81c's 213 stands; fn FName 119250 runtime-named).</summary>
    public const uint FunctionIndex = 213;

    /// <summary>Value bits of the active profile's bar push (2493 for the default bard bar;
    /// r122: derived from ArchetypeProfile.Current - B-pinned to Bard).</summary>
    public static int ValueBits => ActionbarSlotTable.ValueBitsFor(ArchetypeProfile.Current.BarSlots.Count);

    /// <summary>Total bits of the whole single-block content stream (2537 for the default bar).</summary>
    public static int BlockBitsFor(int valueBits) => 2 + 8 + 7 + 11 + SipBits(valueBits) + valueBits;

    /// <summary>Write the whole single-block content stream of the replacement bunch.</summary>
    public static void WriteBlock(Ue5BitWriter w) =>
        PcPostOpenPropertyEmitter.WriteRpcBlock(w, FunctionIndex, static x => ActionbarSlotTable.WriteValue(x), ValueBits);

    /// <summary>8-bit-group SIP width (the WriteSip form: 7 value bits + cont per chunk).</summary>
    private static int SipBits(int value)
    {
        int bits = 8;
        while ((value >>= 7) > 0) { bits += 8; }
        return bits;
    }
}
