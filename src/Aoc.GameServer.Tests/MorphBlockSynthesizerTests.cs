using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// E-C (2026-10-12): the synthetic morph-block emitter. The wire grammar = the IDA-decoded
/// chain form (see MorphBlockSynthesizer's doc comment); the tests prove (1) the build→parse
/// round-trip over every member, (2) the head-chain layout equals the fixture's validated
/// chain-1 shape bit-for-bit at the same offsets, and (3) the FaceMorph pair-0 form reproduces
/// the fixture's own bits exactly (the name/number/weight/pad form is byte-identical).
/// </summary>
public class MorphBlockSynthesizerTests(ITestOutputHelper output)
{
    private static ulong Bits64(byte[] d, int p)
    {
        ulong v = 0;
        for (int i = 0; i < 64; i++) v |= (ulong)((d[(p + i) >> 3] >> ((p + i) & 7)) & 1) << i;
        return v;
    }

    private static uint Bits32(byte[] d, int p)
    {
        uint v = 0;
        for (int i = 0; i < 32; i++) v |= (uint)((d[(p + i) >> 3] >> ((p + i) & 7)) & 1) << i;
        return v;
    }

    private static int SipAt(byte[] d, int p)
    {
        int v = 0, shift = 0;
        while (true)
        {
            int b = 0;
            for (int i = 0; i < 8; i++) b |= ((d[(p + i) >> 3] >> ((p + i) & 7)) & 1) << i;
            v |= (b >> 1) << shift;
            if ((b & 1) == 0) return v;
            p += 8;
            shift += 7;
            if (shift > 28) return int.MinValue;
        }
    }

    /// <summary>The fixture's ch19 morph block (0x9DCCB2, 26950b) — walked out of the
    /// captured region-955 content the emitter already ships.</summary>
    private static (byte[] Payload, int Bits) FixtureMorphBlock()
    {
        byte[] region = AppearanceChainRegionProbe.Content;
        Ue5BitReader r = new(region, AppearanceChainRegionProbe.ContentBits);
        r.SetBunchEnd(AppearanceChainRegionProbe.ContentBits);
        r.Position = 487;                       // the SNA (487 bits) precedes the block stream
        for (int i = 0; i < 16; i++)
        {
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            Assert.NotNull(nb);
            ContentBlockReader.ContentBlock b = nb.Value;
            if (b.SubGuid.ObjectId == 10341554)  // 0x9DCCB2 = "Character Appearance"
            {
                Assert.NotNull(b.PayloadBytes);
                return (b.PayloadBytes!, b.PayloadBits);
            }
        }
        throw new InvalidOperationException("the morph block was not found in the region content");
    }

    [Fact]
    public void DumpFixtureMorphPayload()
    {
        // A one-shot analysis dump (the memory's Debugging/output convention): the fixture
        // payload bits for offline tail/struct-boundary analysis.
        (byte[] fx, int bits) = FixtureMorphBlock();
        System.IO.Directory.CreateDirectory("Debugging/output");
        System.IO.File.WriteAllBytes("Debugging/output/morph_fixture_payload.bin", fx);
        output.WriteLine($"dumped {bits} bits ({fx.Length} bytes)");
    }

    private static AppearanceCustomization FullSample() => new()
    {
        SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
        SharedAppearanceInfoTypeId = 0xA40000000016BA0E,
        PresetGuid = 0x5429E6F8B7FF0E43,
        RandomSeed = -12345,
        SkinColorHue = 0.25f,
        SkinColorPigmentation = 0.5f,
        NormalDetailStrength01 = 0.75f,
        NormalDetailStrength02 = 1.0f,
        SkinSet = 3,
        EyeColor = 0x1111111111111111,
        EyeShape = 0x2222222222222222,
        ScleraShape = 0x3333333333333333,
        Eyebrows = 0xC000189C5468D59E,
        HeadHair = 0x4444444444444444,
        HeadHairRootColor = 0xC0000550A795FC53,
        HeadHairTipColor = 0x5555555555555555,
        HeadHairLength = 0.5f,
        HeadHairContrast = 0.6f,
        HeadHairGradient = 0.7f,
        FacialHairLip = 0x6666666666666666,
        FacialHairChin = 0x7777777777777777,
        FacialHairCheek = 0x8888888888888888,
        FacialHairLipLength = 0.75f,
        FacialHairChinLength = 0.85f,
        FacialHairCheekLength = 0.95f,
        EyelashLength = 1.0f,
        FacialHairRootColor = 0x9999999999999999,
        FacialHairTipColor = 0xAAAAAAAAAAAAAAAA,
        FacialHairContrast = 0.35f,
        FacialHairGradient = 0.45f,
        NailColor = 0xBBBBBBBBBBBBBBBB,
        NailOpacity = 0.65f,
        Decals =
        [
            new DecalData(0x5429E5CF58CC0008, 1.0f, 0.1f, 0.1f, 0, 0x5429E49AF82400AD, 0.405182f, 0.607257f, 0f, 0x5429E6B4963C000C, 1.0f),
            new DecalData(0x003FDE4E64C00000, 0.9f, 0.2f, 0.3f, 7, 0x003FDE4E64C00002, 0.5f, 0.5f, 45f, 0x003FDE4E64C00003, 0.5f),
        ],
        DecalBlendGroups = [new DecalBlendGroup(0x5429E57F14C90000, 0x5429E5BA4D74000, 0.8f)],
        Gender = 1,
        Race = 3,
        Class = 5,
        FaceMorphWeightMaps =
        [
            new FaceMorphWeight("Nose_Bridge_Hooked", 1, 0f),
            new FaceMorphWeight("Cheekbone_UpDown", 0, 0.74f),
            new FaceMorphWeight("Jaw_Corners_UpDown", 0, 0.4417398f),
        ],
        SectionsValues =
        [
            new SectionValue(0, 0.0, 0.0, 100.0),
            new SectionValue(1, -12.5, 3.25, 0.0),
        ],
        ForceHideHeldItems = true,
    };

    [Fact]
    public void RoundTrip()
    {
        // 2026-10-19: the scalar/array/map model members are RETIRED from the wire (the
        // v46 trace proved ords 4..8 = id.Guid/id.TypeId/id.Name/THE WHOLE CC STRUCT/
        // bForceHide — the members live INSIDE the ord-7 struct value, grammar = rung-3).
        // The round-trip = the guid + the ord-7 struct blob.
        byte[] structBits = MorphBlockSynthesizer.ExtractGenuineStructBits(out int structLen);
        output.WriteLine($"genuine struct window: {structLen} bits");
        AppearanceCustomization src = new()
        {
            SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
            GenuineStructBits = structBits,
            GenuineStructBitsLen = structLen,
        };
        byte[] payload = MorphBlockSynthesizer.Build(src, out int bits);
        output.WriteLine($"built {bits} bits ({(bits + 7) / 8} bytes)");

        AppearanceCustomization dst = MorphBlockSynthesizer.Parse(payload, bits);

        Assert.Equal(src.SharedAppearanceInfoGuid, dst.SharedAppearanceInfoGuid);
        Assert.Equal(structLen, dst.GenuineStructBitsLen);
        Assert.Equal(structBits, dst.GenuineStructBits);
        // The semantic member fields are never emitted in rung-2.
        Assert.Null(dst.PresetGuid);
        Assert.Empty(dst.Decals);
        Assert.Null(dst.Gender);
    }

    [Fact]
    public void HeadChainLayoutMatchesTheFixtureChain1()
    {
        // THE 2026-10-18c CORRECTED READING (live-proven by run-3's client log): the
        // ord-4 record = THE 64-BIT GUID ONLY. The fixture's own bits: [flag@0=0]
        // [ord4 varint @1..9][the guid 64b @9..73][ord 7 varint @73..81] — the client's
        // walker read the next ord at bit 73 (its "ReadHandle=7" print names the value
        // the varint there decodes to), which pins the ord-4 value at exactly 64 bits.
        // The old 128-bit {Guid,TypeId} reading is refuted: the TypeId u64 bytes
        // (@73..137) are the ord-7 record's bits, and the [ord26 @137][float @145]
        // [ord0 @209] tail was a misparse of the record region, never chain ords.
        // Our minimal default chain = [flag 0][ord 4][guid 64b][ord 0] = 81 bits.
        AppearanceCustomization c = new()
        {
            SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
        };
        byte[] payload = MorphBlockSynthesizer.Build(c, out int bits);
        Assert.Equal(81, bits);

        (byte[] fx, int fxBits) = FixtureMorphBlock();
        Assert.Equal(0, (fx[0] & 1));                       // the fixture's flag bit @0
        Assert.Equal(4, SipAt(fx, 1));                      // its first ord
        Assert.Equal(0x5429E4D51CE60000UL, Bits64(fx, 9));  // the ord-4 record = the guid
        Assert.Equal(7, SipAt(fx, 73));                     // LIVE-PROVEN: the next ord read @9+64

        // Our chain: the guid record alone, terminated at 81.
        Assert.Equal(0, (payload[0] & 1));
        Assert.Equal(4, SipAt(payload, 1));
        Assert.Equal(0x5429E4D51CE60000UL, Bits64(payload, 9));
        Assert.Equal(0, SipAt(payload, 73));                // the ord-0 terminator @73..81

        // Byte-exact through the guid record (the first 73 bits = the fixture's own).
        for (int i = 0; i < 73; i++)
        {
            int a = (payload[i >> 3] >> (i & 7)) & 1;
            int b = (fx[i >> 3] >> (i & 7)) & 1;
            Assert.True(a == b, $"bit {i}: synthetic {a} vs fixture {b}");
        }
    }

    [Fact]
    public void Rung2ReconstructsTheGenuinePayloadBitExact()
    {
        // RUNG-2: [flag0][ord4][guid 64b][ord7][the genuine struct window][ord0] must be
        // a BIT-EXACT reconstruction of the fixture's whole 26950-bit payload — the same
        // bytes the genuine client parsed (the r12-era verbatim runs walked this payload
        // with 2 matches = the ord-4 guid + the ord-7 struct, and the r12 scrape showed
        // the customization fully applied). Any bit divergence = an emitter bug.
        byte[] structBits = MorphBlockSynthesizer.ExtractGenuineStructBits(out int structLen);
        Assert.Equal(26950 - 81 - 8, structLen);   // [81..26942)
        AppearanceCustomization c = new()
        {
            SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
            GenuineStructBits = structBits,
            GenuineStructBitsLen = structLen,
        };
        byte[] payload = MorphBlockSynthesizer.Build(c, out int bits);

        (byte[] fx, int fxBits) = FixtureMorphBlock();
        Assert.Equal(fxBits, bits);
        for (int i = 0; i < bits; i++)
        {
            int a = (payload[i >> 3] >> (i & 7)) & 1;
            int b = (fx[i >> 3] >> (i & 7)) & 1;
            Assert.True(a == b, $"bit {i}: synthetic {a} vs fixture {b}");
        }
    }

    private static int SipLen(byte[] d, int p)
    {
        int n = 0;
        while (n < 40)
        {
            int b = 0;
            for (int i = 0; i < 8; i++) b |= ((d[(p + n + i) >> 3] >> ((p + n + i) & 7)) & 1) << i;
            n += 8;
            if ((b & 1) == 0) return n;
        }
        return 8;
    }

    [Fact]
    public void PartialBuildOmitsUnsetMembers()
    {
        // 2026-10-19: only the ord-4 guid (+ the optional ord-7 struct window) is emitted;
        // every semantic member field is ignored in rung-2 (the members live inside the
        // struct value — grammar = rung-3), so a sample with only members set builds the
        // EMPTY chain head and nothing comes back.
        AppearanceCustomization c = new() { Eyebrows = 0xC000189C5468D59E };
        byte[] payload = MorphBlockSynthesizer.Build(c, out int bits);
        Assert.Equal(81, bits);
        AppearanceCustomization dst = MorphBlockSynthesizer.Parse(payload, bits);
        Assert.Null(dst.Eyebrows);
        Assert.Null(dst.PresetGuid);
        Assert.Null(dst.HeadHairRootColor);
        Assert.Empty(dst.Decals);
        Assert.Empty(dst.FaceMorphWeightMaps);
        Assert.Null(dst.Gender);
    }

    [Fact]
    public void SplicedRegionWalksAndParses()
    {
        // The E-C wiring path: replace the morph block's payload inside the region-955
        // content, then re-walk the spliced stream — the same 9 blocks must appear, the
        // morph block's payload must be OUR synthesized bits, and it must round-trip.
        (byte[] orig, int origBits) = FixtureMorphBlock();
        AppearanceCustomization synth = new()
        {
            SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
        };
        byte[] synthPayload = MorphBlockSynthesizer.Build(synth, out int synthBits);
        byte[] spliced = MorphBlockSynthesizer.ReplaceMorphBlockPayload(
            AppearanceChainRegionProbe.Content, AppearanceChainRegionProbe.ContentBits,
            synthPayload, synthBits, out int splicedBits);
        output.WriteLine($"region {AppearanceChainRegionProbe.ContentBits}b -> spliced {splicedBits}b (the morph payload {origBits}b -> {synthBits}b)");

        // The spliced stream walks to the same 9 blocks.
        Ue5BitReader r = new(spliced, splicedBits);
        r.SetBunchEnd(splicedBits);
        r.Position = 487;
        var seen = new List<ulong>();
        ContentBlockReader.ContentBlock? morph = null;
        while (r.Position < splicedBits)
        {
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            seen.Add(nb.Value.SubGuid.ObjectId);
            if (nb.Value.SubGuid.ObjectId == 10341554) morph = nb;
        }
        Assert.Equal(0ul, seen[0]);                      // the actor-root block carries no sub-guid
        Assert.Contains(10341554ul, seen);
        // The splice must not perturb the walk: the ORIGINAL region yields the same count
        // (the stream's own trailing bits may parse as extra degenerate blocks — that is a
        // property of the capture, not of the splice).
        Ue5BitReader ro = new(AppearanceChainRegionProbe.Content, AppearanceChainRegionProbe.ContentBits);
        ro.SetBunchEnd(AppearanceChainRegionProbe.ContentBits);
        ro.Position = 487;
        int origCount = 0;
        var origSeen = new System.Collections.Generic.List<ulong>();
        while (ro.Position < AppearanceChainRegionProbe.ContentBits)
        {
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref ro, capturePayload: false, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            origCount++;
            origSeen.Add(nb.Value.SubGuid.ObjectId);
        }
        output.WriteLine("orig walk: " + string.Join(", ", origSeen.Select(x => x.ToString())));
        output.WriteLine("spliced walk: " + string.Join(", ", seen.Select(x => x.ToString())));
        Assert.Equal(origCount, seen.Count);
        Assert.NotNull(morph);

        // The morph block's payload = OUR bits and they round-trip.
        Assert.Equal(synthBits, morph!.Value.PayloadBits);
        Assert.Equal(synthPayload, morph.Value.PayloadBytes);
        AppearanceCustomization back = MorphBlockSynthesizer.Parse(morph.Value.PayloadBytes!, morph.Value.PayloadBits);
        Assert.Equal(0x5429E4D51CE60000UL, back.SharedAppearanceInfoGuid);
        Assert.Null(back.GenuineStructBits);
        Assert.Empty(back.Decals);
        Assert.Empty(back.SectionsValues);
    }

    [Fact]
    public void FixtureMorphBlockIsReadable()
    {
        // The extraction helper itself: the region content must still walk to the
        // 26950-bit morph block (guards the byte-exact comparisons above).
        (byte[] payload, int payloadBits) = FixtureMorphBlock();
        Assert.Equal(26950, payloadBits);
        output.WriteLine($"fixture morph block: {payloadBits} bits, {payload.Length} bytes");
    }
}
