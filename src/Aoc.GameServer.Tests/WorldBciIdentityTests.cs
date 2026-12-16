// r123 W5 - THE WORLD BCI IDENTITY CARRIER (D4.1/D4.2 BASE BODY LAW; Debugging/ord4_reader_runbook.md).
// The identity ordinals must ride the pawn's BOUND ch19 region-955 BaseCharacterInfo block (the
// object whose Race/Gender the appearance-component construction-time seed reads - W1), with the
// IDENTICAL sparse-ascending grammar of the proven r122h ch3 route, and the gate-OFF path must be
// bit-identical to the pre-r123 emission (the genuine fixture carries NEITHER ordinal: default-race
// pawn, UE initial state skips CDO defaults - v81b region-955 table: BCI leaves = guid x4, name,
// breathing ONLY).
//
// Verification shape: the block-1 HEADER SIP window-length also grows with the insertion (the
// window length encodes it), so raw whole-stream bit-diffs are structurally wrong; instead we
// (a) walk the stream with ContentBlockReader (the client-mirrored block grammar) to isolate the
// BCI block's payload window, (b) walk the inner chain exactly (ordinal loop to the SIP 0
// terminator) asserting the sparse-ascending sequence + values, and (c) prove every bit AFTER the
// BCI window is untouched (ON == OFF shifted by exactly the inserted width).
//
//  T1: gate-OFF defaults == explicit nulls (byte-identity).
//  T2: race+gender ON: chain = [0][3,4,5,6 guid][8 name][10 race 4b][11 gender 2b][61 breath][0];
//      total delta = sip(10)+4+sip(11)+2; post-block suffix identical.
//  T3: race-only sparse: chain [...][8][10][61][0]; delta = sip(10)+4.
//  T4: ordinal knobs flow to the world chain (12/13).
//  T5: gate-ON stream walks exact through the 10-block reader.
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class WorldBciIdentityTests
{
    private static byte[] Rung2MorphPayload(out int bits)
    {
        byte[] window = OracleMorph.ExtractGenuineStructBits(out int structLen);
        AppearanceCustomization rung2 = MorphBlockSynthesizer.ReadStructValue(window, structLen);
        rung2.SharedAppearanceInfoGuid = 0x5429E4D51CE60000;
        rung2.GenerativeStruct = true;
        return MorphBlockSynthesizer.Build(rung2, out bits);
    }

    private static PlayerNetGuidBlock SessionBlock() => new()
    {
        PlayerController = 20000001, PlayerState = 20000002, Pawn = 20000003,
        BaseCharacterInfo = 20000004, CombatComponent = 20000005, Appearance = 20000006,
        AlignmentComponent = 20000007, AbilityComponent = 20000008, StatsComponent = 20000009,
        BackpackComponent = 20000010, EquipmentComponent = 20000011, QuestStorageComponent = 20000012,
    };

    private static int Bit(byte[] data, int index) => (data[index >> 3] >> (index & 7)) & 1;

    private static int SipBits(ulong value)
    {
        Ue5BitWriter t = new(8);
        t.WriteSip(value);
        return (int)t.BitPosition;
    }

    private static void AssertBitsEqual(byte[] a, int aStart, byte[] b, int bStart, int len, string what)
    {
        for (int i = 0; i < len; i++)
            Assert.True(Bit(a, aStart + i) == Bit(b, bStart + i),
                $"{what}: bit {i} differs (a@{aStart + i}={Bit(a, aStart + i)} b@{bStart + i}={Bit(b, bStart + i)})");
    }

    /// <summary>Walk the region-955 stream with the block reader to ISOLATE the BaseCharacterInfo
    /// block: returns (bits, windowStart, windowEnd, firstBitAfterWindow).</summary>
    private static (int Bits, int WinStart, int WinEnd) LocateBciWindow(byte[] stream, int bits,
        PlayerNetGuidBlock block)
    {
        Ue5BitReader r = new(stream, bits);
        r.SetBunchEnd(bits);
        SpawnHeaderReader.ReadSerializeNewActor(ref r);
        int startPos = -1;
        for (int i = 0; i < 10; i++)
        {
            startPos = r.Position;
            var b = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);
            Assert.NotNull(b);
            Assert.False(b!.Value.HardOverflow);
            if (b.Value.SubGuid.ObjectId == block.BaseCharacterInfo)
                return (bits, startPos + 0, r.Position);   // windowEnd = absolute end of the block
            if (i == 1) Assert.Fail("block 1 is not the BCI block");
        }
        throw new Xunit.Sdk.XunitException("BCI block not found");
    }

    /// <summary>Walk the BCI block's INNER chain (the payload window: [flag=0] then
    /// [SIP ordinal][value...] until SIP 0) and return the ordinals + the race/gender values.
    /// Known widths: 3..6 u32, 8 FString (u32 len incl NUL + ascii + NUL), 10 = 4b, 11 = 2b,
    /// 61 = f32 raw.</summary>
    private static (List<ulong> Ords, int? Race, int? Gender, string Name) WalkBciChain(byte[] stream,
        int bits, PlayerNetGuidBlock block, int raceOrd = 10, int genderOrd = 11)
    {
        var (_, _, winEnd) = LocateBciWindow(stream, bits, block);
        // re-walk to find window START: the block header is [1][0][guid(72)][stably=1][SIP len];
        // simplest: window length came from the block read; recover it by block1 payload bits.
        Ue5BitReader hdr = new(stream, bits);
        hdr.SetBunchEnd(bits);
        SpawnHeaderReader.ReadSerializeNewActor(ref hdr);
        int bciStart = -1, payloadBits = -1;
        for (int i = 0; i < 10; i++)
        {
            int s = hdr.Position;
            var b = ContentBlockReader.ReadBlock(ref hdr, capturePayload: false, forceUnconditionalGuid: true);
            if (b!.Value.SubGuid.ObjectId == block.BaseCharacterInfo)
            { bciStart = s; payloadBits = (int)b.Value.PayloadBits; winEnd = hdr.Position; break; }
        }
        Assert.True(bciStart >= 0);
        int winStart = winEnd - payloadBits;

        Ue5BitReader r = new(stream, bits);
        r.SetBunchEnd(bits);
        r.Position = winStart;
        Assert.Equal(0UL, r.ReadBits(1));                    // walk-chain flag
        var ords = new List<ulong>();
        int? race = null, gender = null;
        string name = string.Empty;
        while (true)
        {
            ulong ord = r.ReadSip() ?? throw new Xunit.Sdk.XunitException($"chain SIP ended at {r.Position}");
            ords.Add(ord);
            switch ((int)ord)
            {
                case 0: return (ords, race, gender, name);
                case 3: case 4: case 5: case 6: r.ReadBits(32); break;
                case 8:
                    uint len = (uint)r.ReadBits(32);         // FString incl NUL
                    byte[] chars = new byte[len];
                    for (int i = 0; i < len; i++) chars[i] = (byte)r.ReadBits(8);
                    name = System.Text.Encoding.ASCII.GetString(chars, 0, (int)len - 1);
                    break;
                case var o when o == raceOrd: race = (int)r.ReadBits(4); break;
                case var o when o == genderOrd: gender = (int)r.ReadBits(2); break;
                case 61: r.ReadBits(32); break;
                default: throw new Xunit.Sdk.XunitException($"unexpected BCI ordinal {ord}");
            }
        }
    }

    [Fact]
    public void T1_GateOff_Defaults_Are_ByteIdentical_To_ExplicitNulls()
    {
        byte[] morph = Rung2MorphPayload(out int morphBits);
        PlayerNetGuidBlock block = SessionBlock();
        byte[] a = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int bitsA);
        byte[] b = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int bitsB,
            bciRace: null, bciGender: null);
        Assert.Equal(bitsA, bitsB);
        AssertBitsEqual(a, 0, b, 0, bitsA, "gate-OFF vs explicit nulls");

        // the gate-OFF chain is the pre-r123 name-only form (the fixture leaf set)
        var (ords, race, gender, name) = WalkBciChain(a, bitsA, block);
        Assert.Equal(new ulong[] { 3, 4, 5, 6, 8, 61, 0 }, ords);
        Assert.Null(race); Assert.Null(gender); Assert.Equal("boonthug", name);
    }

    [Fact]
    public void T2_WorldIdentity_Inserts_Race_And_Gender_Between_Name_And_Breathing()
    {
        byte[] morph = Rung2MorphPayload(out int morphBits);
        PlayerNetGuidBlock block = SessionBlock();
        byte[] off = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int offBits);
        byte[] on = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int onBits,
            bciRace: 6, bciGender: 1);

        int delta = SipBits(10) + 4 + SipBits(11) + 2;
        Assert.Equal(offBits + delta, onBits);

        var (ords, race, gender, name) = WalkBciChain(on, onBits, block);
        Assert.Equal(new ulong[] { 3, 4, 5, 6, 8, 10, 11, 61, 0 }, ords);
        Assert.Equal(6, race); Assert.Equal(1, gender); Assert.Equal("boonthug", name);

        // every bit AFTER the BCI block is the untouched OFF content, shifted by the delta
        var (_, _, winEndOff) = LocateBciWindow(off, offBits, block);
        var (_, _, winEndOn) = LocateBciWindow(on, onBits, block);
        Assert.Equal(winEndOff + delta, winEndOn);
        AssertBitsEqual(on, winEndOn, off, winEndOff, offBits - winEndOff, "post-BCI suffix");
    }

    [Fact]
    public void T3_WorldIdentity_RaceOnly_Skips_Gender_Sparse()
    {
        byte[] morph = Rung2MorphPayload(out int morphBits);
        PlayerNetGuidBlock block = SessionBlock();
        byte[] off = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int offBits);
        byte[] on = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int onBits,
            bciRace: 3, bciGender: null);

        int delta = SipBits(10) + 4;
        Assert.Equal(offBits + delta, onBits);
        var (ords, race, gender, _) = WalkBciChain(on, onBits, block);
        Assert.Equal(new ulong[] { 3, 4, 5, 6, 8, 10, 61, 0 }, ords);
        Assert.Equal(3, race); Assert.Null(gender);

        var (_, _, winEndOff) = LocateBciWindow(off, offBits, block);
        var (_, _, winEndOn) = LocateBciWindow(on, onBits, block);
        Assert.Equal(winEndOff + delta, winEndOn);
        AssertBitsEqual(on, winEndOn, off, winEndOff, offBits - winEndOff, "post-BCI suffix");
    }

    [Fact]
    public void T4_WorldIdentity_Respects_Ordinal_Knobs()
    {
        byte[] morph = Rung2MorphPayload(out int morphBits);
        PlayerNetGuidBlock block = SessionBlock();
        byte[] on = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int onBits,
            bciRace: 6, bciGender: 1, raceOrdinal: 12, genderOrdinal: 13);
        var (ords, race, gender, _) = WalkBciChain(on, onBits, block, raceOrd: 12, genderOrd: 13);
        Assert.Equal(new ulong[] { 3, 4, 5, 6, 8, 12, 13, 61, 0 }, ords);
        Assert.Equal(6, race); Assert.Equal(1, gender);
    }

    [Fact]
    public void T5_GateOn_Stream_Walks_Exact_Through_The_Block_Reader()
    {
        byte[] morph = Rung2MorphPayload(out int morphBits);
        PlayerNetGuidBlock block = SessionBlock();
        byte[] c = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int bits,
            bciRace: 6, bciGender: 1);

        Ue5BitReader r = new(c, bits);
        r.SetBunchEnd(bits);
        var sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
        Assert.Equal(487, r.Position);
        Assert.True(SpawnHeaderReader.IsValidSpawnHeader(sna));

        int walked = 0;
        while (r.Position < bits)
        {
            var b = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);
            Assert.NotNull(b);
            Assert.False(b!.Value.HardOverflow);
            walked++;
        }
        Assert.Equal(bits, r.Position);  // exact consumption - the extended BCI chain framed clean
        Assert.Equal(10, walked);        // root, BCI, Combat, 5 markers, bind, morph
    }
}
