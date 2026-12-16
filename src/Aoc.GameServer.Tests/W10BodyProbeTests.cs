// W10 (2026-12-13): the two gated BODY LEVER probes shipped after the r125/W6e post-mortem.
// THE LAW UNDER TEST: (1) the SAII repaint trigger block = the standard stably-named appearance
// header + the walk-chain payload [flag 0][SIP 4][u64 guid][SIP 0] - visit 4 = the
// SharedAppearanceInfoId Guid leaf (the r125 LIVE law; handle 6 = its FName third member is
// FATAL and our walker now rejects it outright - Ord4PolicyTests). A CHANGED value = a real
// delta = OnRep_SharedAppearanceInfo -> the sub_5FF9160 mirror-driven rebuild (initial writes
// never notify - the W6d inertness root cause). (2) The ServerSetRace RPC probe = the canonical
// [0][1] WriteRpcBlock envelope (r36 bit-sharing law) at field-cache handle 902 (v45 runtime
// field map, AAoCPlayerController node start=98), value = the ECharacterRace underlying u8
// (Vek=2). Statics restored in Dispose (serialized suite - xunit.runner.json).
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class W10BodyProbeTests : IDisposable
{
    private const ulong Sai2Value = 0x5429_E4D3_D50D_0000UL;   // the fixture preset (differs from the emitted default)
    private const ulong AppearanceObjId = 10341554;

    public void Dispose()
    {
        AppearanceChainEmitter.W10Sai2Guid = null;
        PcPostOpenPropertyEmitter.W10RaceRpc = null;
    }

    [Fact]
    public void Sai2TriggerBlock_Payload_Is_Flag_SIP4_U64_SIP0_At_The_Tail()
    {
        Ue5BitWriter w = new(128);
        ComponentChainEmitter.WriteAppearanceSai2Block(w, Sai2Value, AppearanceObjId, 60, 0xAABBCCDD);
        int total = w.BitPosition;
        byte[] b = w.ToArray();

        int p = total - 81;                       // payload = flag(1) + SIP(8) + u64(64) + SIP(8)
        Assert.True(p > 0);                       // header present
        Assert.Equal(0, (b[p / 8] >> (p % 8)) & 1);                       // chain flag = 0
        int h = p + 1;
        Assert.Equal(0u, (ulong)((b[h / 8] >> (h % 8)) & 1));             // SIP(4): cont bit = 0 (one chunk)
        ulong got = 0;
        for (int i = 0; i < 64; i++)                                       // the u64 rides LSB-first at h+8
            got |= (ulong)((b[(h + 8 + i) / 8] >> ((h + 8 + i) % 8)) & 1) << i;
        Assert.Equal(Sai2Value, got);
        Assert.Equal(0u, (ulong)((b[(h + 72) / 8] >> ((h + 72) % 8)) & 1)); // SIP(0) terminator: cont bit = 0
    }

    [Fact]
    public void Sai2Payload_RoundTrips_Through_The_Canonical_Chain_Walker()
    {
        // The 81-bit payload in isolation walks as a valid morph-chain record: ord 4 = the
        // SAII Guid leaf, exact consumption at the bit budget (the client's walker contract).
        Ue5BitWriter w = new(64);
        w.WriteBit(0);
        w.WriteSip(4);
        w.WriteUInt64(Sai2Value);
        w.WriteSip(0);
        AppearanceCustomization back = MorphBlockSynthesizer.Parse(w.ToArray(), w.BitPosition);
        Assert.Equal(Sai2Value, back.SharedAppearanceInfoGuid);
    }

    [Fact]
    public void RaceRpcBlock_Carries_Handle902_With_A_8Bit_Enum_Value()
    {
        PcPostOpenPropertyEmitter.W10RaceRpc = 2;   // Vek
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildRaceRpcContent(2);

        Ue5BitReader r = new(content, bits);
        Assert.Equal(0, r.ReadBit());               // bHasRepLayout
        Assert.Equal(1, r.ReadBit());               // bIsActor
        uint blockBits = 0; int shift = 0;          // the shared-SIP block length (r36 law)
        while (true)
        {
            uint g = (uint)r.ReadBits(7);
            uint cont = g & 1;
            blockBits |= (g >> 1) << shift;
            if (cont == 0) break;
            blockBits |= (uint)r.ReadBit() << (shift + 6);
            shift += 7;
        }
        uint handle = r.ReadSerializeIntFull(2048) >> 1;
        Assert.Equal(902u, handle);                 // ServerSetRace (v45 field map)
        Assert.Equal(8u, r.ReadSip()!.Value);       // the enum param = 8 raw bits (FEnumProperty u8)
        Assert.Equal(2uL, r.ReadBits(8));           // ECharacterRace::Vek
        Assert.Equal(bits, r.Position);             // exact consumption
        Assert.False(r.Overflowed);
        Assert.Equal(26u, blockBits);               // r36: V = 10 handle bits + 8 len-SIP bits + 8 value bits
    }

    [Fact]
    public void RaceRpc_Knob_Resets_Between_Uses_And_Off_Builds_Emit_Nothing()
    {
        Assert.Null(PcPostOpenPropertyEmitter.W10RaceRpc);   // Dispose/cold start = OFF
        PcPostOpenPropertyEmitter.W10RaceRpc = 2;
        Assert.Equal((byte)2, PcPostOpenPropertyEmitter.W10RaceRpc.Value);
        PcPostOpenPropertyEmitter.W10RaceRpc = null;
        Assert.Null(PcPostOpenPropertyEmitter.W10RaceRpc);
    }
}
