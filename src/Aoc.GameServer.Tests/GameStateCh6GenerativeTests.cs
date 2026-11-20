// r98/r99 (P5) oracles: the generative ch6 GameState join window (GameStateChainEmitter.BuildGenerative).
// The captured window (127,314b) = export trio [0,3473) + SNA [3473,3861) + ONE ActorRootRepLayout
// block [3861,127314). The generative path rebuilds the head geometry bit-identically (so the
// client's guid registration + actor spawn land exactly) and replaces the block with the ENGINE-HEAD
// walk chain (r99: AuthServerID/RemoteRole/Role/GameMode/begunPlay/world-clock/scalars at wire
// ordinals 1..30, v81b-anchored - the r98 live A/B proved the sparse cut left the client inert).
// These oracles:
//   (1) the export head + SNA are base64-IDENTICAL to the capture (the head must land exactly);
//   (2) the generative block decodes field-by-field to its exact end (header 1,1 + SIP 368 +
//       chain flag 0 + ordinals 1,8,16,19,21,23,28,30 with our values + terminator 0);
//   (2b) the CAPTURE's own head decodes through the same grammar to the documented wire map
//        (the v81b anchor oracle: ordinals + widths + values, RWTSD = the capture session clock);
//   (3) the whole generative window walks clean through our readers (re-merge == the built buffer,
//       block region decodes, no residue) and the bunch topology is the 2-bunch pInit+final;
//   (4) NO captured session-family guid survives except the GameState actor's own 4608|60|... (the
//       G5 no-captured-guid scan);
//   (5) the verbatim capture path is UNCHANGED (Build = the live-proven 18-bunch replay).
using System;
using System.Collections.Generic;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class GameStateCh6GenerativeTests
{
    private const int CaptureBits = GameStateChainRegionProbe.ContentBits;   // 127,314
    private const int HeadBits = 3_473;
    private const int SnaBits = GameStateChainEmitter.GameStateSnaBits;       // 388
    private const double TestClock = 123.5;                                   // fixed world clock
    private const ulong TestClockBits = 0x405EE00000000000UL;                 // BitConverter(123.5)
    private const ulong CaptureRwtsdBits = 0x41385076766C3EE0UL;              // 1,593,462.4625891969

    /// <summary>Bit-extract [startBit, startBit+lenBits) into a fresh bit-packed byte[].</summary>
    private static byte[] CopyBits(byte[] src, int startBit, int lenBits)
    {
        byte[] dst = new byte[(lenBits + 7) / 8];
        for (int i = 0; i < lenBits; i++)
        {
            if (((src[(startBit + i) >> 3] >> ((startBit + i) & 7)) & 1) != 0)
                dst[i >> 3] |= (byte)(1 << (i & 7));
        }
        return dst;
    }

    // Ue5BitReader is a STRUCT - take by ref (the r93 frozen-position trap).
    private static ulong ReadChainSip(ref Ue5BitReader r)
    {
        ulong v = 0;
        int sh = 0;
        while (true)
        {
            ulong grp = r.ReadBits(8);
            v |= ((grp >> 1) & 0x7F) << sh;
            sh += 7;
            if ((grp & 1) == 0) return v;
        }
    }

    private static float ReadF32(ref Ue5BitReader r)
        => BitConverter.Int32BitsToSingle(unchecked((int)r.ReadBits(32)));

    /// <summary>Decode the engine-head chain (flag + ordinals 1..30 + trailing SIP) from a reader
    /// positioned right after the block header SIP. <paramref name="expectRwtsdBits"/> lets the
    /// generative test pin its own clock and the capture test pin the fixture's clock;
    /// <paramref name="expectTrailingSip"/> = 0 for our terminated chain, 33 for the capture
    /// (which walks on into the CombatSettings interior the sparse policy omits).</summary>
    private static void ReadHeadChain(ref Ue5BitReader r, ulong expectRwtsdBits, ulong expectTrailingSip)
    {
        Assert.Equal(0, r.ReadBit());   // chain flag (chain start only)

        Assert.Equal(GameStateRootBlockEmitter.OrdAuthServerId, ReadChainSip(ref r));
        Assert.Equal(0UL, r.ReadBits(32));                                    // unset online id

        Assert.Equal(GameStateRootBlockEmitter.OrdRemoteRole, ReadChainSip(ref r));
        Assert.Equal((ulong)GameStateRootBlockEmitter.RemoteRoleValue, r.ReadBits(3));

        Assert.Equal(GameStateRootBlockEmitter.OrdRole, ReadChainSip(ref r));
        Assert.Equal((ulong)GameStateRootBlockEmitter.RoleValue, r.ReadBits(3));

        Assert.Equal(GameStateRootBlockEmitter.OrdGameMode, ReadChainSip(ref r));
        ulong gm = r.ReadBits(32) | (r.ReadBits(32) << 32);
        Assert.Equal(GameStateRootBlockEmitter.GameModeObj, gm);
        Assert.Equal(0UL, r.ReadBits(32));                                    // static ref: ServerId
        Assert.Equal(0UL, r.ReadBits(32));                                    // static ref: Randomizer

        Assert.Equal(GameStateRootBlockEmitter.OrdBegunPlay, ReadChainSip(ref r));
        Assert.Equal(1, r.ReadBit());

        Assert.Equal(GameStateRootBlockEmitter.OrdWorldTimeDouble, ReadChainSip(ref r));
        Assert.Equal(expectRwtsdBits, r.ReadBits(64));

        Assert.Equal(GameStateRootBlockEmitter.OrdGameTimeScalar, ReadChainSip(ref r));
        Assert.Equal(GameStateRootBlockEmitter.GameTimeScalarValue, ReadF32(ref r));

        Assert.Equal(GameStateRootBlockEmitter.OrdNightScalar, ReadChainSip(ref r));
        Assert.Equal(GameStateRootBlockEmitter.GameTimeNightScalarValue, ReadF32(ref r));

        Assert.Equal(expectTrailingSip, ReadChainSip(ref r));                 // ours: terminator; capture: ord 33
    }

    private static (bool HasPme, bool IsOpen, bool PartialInitial, bool PartialFinal, bool IsPartial, uint Bits) Parse(byte[] bunch)
    {
        var r = new Ue5BitReader(bunch, bunch.Length * 8);
        ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(b);
        return (b!.HasPackageMapExports, b.IsOpen, b.PartialInitial, b.PartialFinal, b.IsPartial, b.BunchDataBits);
    }

    [Fact]
    public void GenerativeExportHead_IsBitIdenticalToCapture()
    {
        byte[] gen = GameStateChainEmitter.BuildGenerativeContent(out _, TestClock);
        byte[] capture = GameStateChainRegionProbe.Content;
        Assert.Equal(
            Convert.ToBase64String(CopyBits(capture, 0, HeadBits)),
            Convert.ToBase64String(CopyBits(gen, 0, HeadBits)));
    }

    [Fact]
    public void GenerativeSna_IsBitIdenticalToCapture()
    {
        byte[] gen = GameStateChainEmitter.BuildGenerativeContent(out _, TestClock);
        byte[] capture = GameStateChainRegionProbe.Content;
        Assert.Equal(
            Convert.ToBase64String(CopyBits(capture, HeadBits, SnaBits)),
            Convert.ToBase64String(CopyBits(gen, HeadBits, SnaBits)));
    }

    [Fact]
    public void GenerativeRootBlock_DecodesFieldByField_ToTheExactEnd()
    {
        var w = new Ue5BitWriter(64);
        GameStateRootBlockEmitter.WriteGameStateRootBlock(w, TestClock);
        Assert.Equal(GameStateRootBlockEmitter.BlockBits, w.BitPosition);   // 386
        Assert.Equal(386, w.BitPosition);

        byte[] bytes = w.ToArray();
        var r = new Ue5BitReader(bytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);

        Assert.Equal(1, r.ReadBit());   // bHasRepLayout
        Assert.Equal(1, r.ReadBit());   // bIsActor (channel actor root)
        Assert.Equal((ulong)GameStateRootBlockEmitter.PayloadBits, ReadChainSip(ref r));   // 368

        ReadHeadChain(ref r, TestClockBits, 0UL);
        Assert.Equal(w.BitPosition, r.Position);   // consumed EXACTLY
    }

    [Fact]
    public void CaptureHead_DecodesThroughTheDocumentedWireMap()
    {
        // The v81b anchor oracle (p5_ch6_head_verify2.py + p5_ch6_head_roundtrip.py): the
        // capture's chain head through our grammar. Beyond the head the capture walks on
        // into the CombatSettings interior (omitted by the sparse policy) - ord 33.
        byte[] capture = GameStateChainRegionProbe.Content;
        var r = new Ue5BitReader(capture, CaptureBits);
        r.SetBunchEnd(CaptureBits);
        r.Position = HeadBits + SnaBits;   // 3,861 - block start
        Assert.Equal(1, r.ReadBit());      // bHasRepLayout
        Assert.Equal(1, r.ReadBit());      // bIsActor
        Assert.Equal(123_427UL, ReadChainSip(ref r));   // the captured chain payload size

        ReadHeadChain(ref r, CaptureRwtsdBits, 33UL);   // capture continues: ord 33 (CombatSettings interior)
    }

    [Fact]
    public void GenerativeWindow_WalksClean_AndReMergesToTheBuiltBuffer()
    {
        byte[] gen = GameStateChainEmitter.BuildGenerativeContent(out int totalBits, TestClock);
        Assert.Equal(GameStateChainEmitter.GenerativeContentBits, totalBits);   // 4,247

        // Bunch topology: the 2-bunch pInit-initial + partial-final collapse.
        var bunches = GameStateChainEmitter.BuildGenerative((ushort)300, TestClock);
        Assert.Equal(2, bunches.Count);

        var b0 = Parse(bunches[0]);
        Assert.True(b0.IsOpen);
        Assert.True(b0.IsPartial && b0.PartialInitial && !b0.PartialFinal);
        Assert.True(b0.HasPme);
        Assert.Equal((uint)HeadBits, b0.Bits);   // 3,473 export head only

        var b1 = Parse(bunches[1]);
        Assert.False(b1.IsOpen);
        Assert.True(b1.IsPartial && b1.PartialFinal);
        Assert.False(b1.HasPme);
        Assert.Equal((uint)(totalBits - HeadBits), b1.Bits);   // 774 = SNA + block

        // Re-merge the bunch payloads (plain bit concatenation = the client's partial merge).
        byte[] remerged = new byte[gen.Length];
        int dst = 0;
        foreach (byte[] bunch in bunches)
        {
            var r = new Ue5BitReader(bunch, bunch.Length * 8);
            ParsedBunch? pb = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
            int dataStart = pb!.DataStartBit;
            for (int k = 0; k < (int)pb.BunchDataBits; k++)
            {
                int bit = (bunch[(dataStart + k) >> 3] >> ((dataStart + k) & 7)) & 1;
                if (bit != 0) remerged[(dst + k) >> 3] |= (byte)(1 << ((dst + k) & 7));
            }
            dst += (int)pb.BunchDataBits;
        }
        Assert.Equal(totalBits, dst);
        for (int i = 0; i < totalBits; i++)
        {
            int a = (gen[i >> 3] >> (i & 7)) & 1;
            int b = (remerged[i >> 3] >> (i & 7)) & 1;
            Assert.Equal(a, b);
        }

        // Walk the block region inside the merged content: header + engine-head chain, exact end.
        var br = new Ue5BitReader(gen, totalBits);
        br.SetBunchEnd(totalBits);
        br.Position = HeadBits + SnaBits;   // 3,861
        Assert.Equal(1, br.ReadBit());      // bHasRepLayout
        Assert.Equal(1, br.ReadBit());      // bIsActor
        Assert.Equal((ulong)GameStateRootBlockEmitter.PayloadBits, ReadChainSip(ref br));
        ReadHeadChain(ref br, TestClockBits, 0UL);
        Assert.Equal(totalBits, br.Position);   // the block flushes the window exactly
    }

    [Fact]
    public void GenerativeWindow_NoCapturedSessionGuids_ExceptTheActorItself()
    {
        byte[] gen = GameStateChainEmitter.BuildGenerativeContent(out int totalBits, TestClock);
        int matches = 0, actor = 0;
        for (int p = 0; p + 128 <= totalBits; p++)
        {
            var r = new Ue5BitReader(gen, totalBits) { Position = p };
            r.SetBunchEnd(totalBits);
            ulong obj = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
            uint srv = r.ReadUInt32();
            uint rnd = r.ReadUInt32();
            if (srv != 60 || rnd != 1_860_730_596) continue;   // not the capture session family
            matches++;
            if (obj == 4608) { actor++; continue; }             // the GameState actor's own guid - intended
            Assert.Fail($"unexpected captured session-family guid {obj}|{srv}|{rnd} at bit {p}");
        }
        Assert.Equal(1, actor);   // exactly the actor's triple, once (in the SNA)
        Assert.Equal(1, matches); // and nothing else carries the family
    }

    [Fact]
    public void VerbatimBuild_PathRemainsThe18BunchReplay_WhenGateOff()
    {
        // The default (capturedContent=true) route is UNCHANGED by the r98/r99 addition.
        var bunches = GameStateChainEmitter.Build(954);
        Assert.Equal(18, bunches.Count);
        Assert.Equal((uint)HeadBits, Parse(bunches[0]).Bits);
        Assert.Equal(7616u, Parse(bunches[1]).Bits);
        Assert.Equal(1985u, Parse(bunches[17]).Bits);
    }
}
