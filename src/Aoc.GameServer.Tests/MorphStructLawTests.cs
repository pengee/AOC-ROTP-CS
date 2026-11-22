using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// RUNG-3 (2026-11-20): THE M1 STRUCT LAW. The ord-7 0x202 struct-bulk value of
/// FCharacterCustomizationSaveData, written generatively from the semantic model
/// (MorphBlockSynthesizer.WriteStructValue) instead of the rung-2 captured window.
/// The law (record: Debugging/output/G3-header-law-2026-11-19.txt): per scalar
/// [1b presence][raw value] (u64 64b / f32 32b raw LE / i32 32b; RandomSeed = 48 bits),
/// presence = "OVERRIDES the client template default" (fixture skips Sclera/Eyebrows/
/// HeadHair/... and rides PRESENT-ZERO Contrast/ChinLen/...); arrays
/// [1b pres][u32 count][per element [1b pres][native bits]] with the all-zero element
/// riding pres 0 (fixture blend[0]); then [1b helmet][1b cape] presence bits; sections
/// [1b pres][u32 count][count x ([u8 key][3 f64])] ending @8170 exactly; morph map
/// [1b pres][u32 count][count x ([1b leading 0][u32 len][chars NUL][i32 number][f32
/// weight])] ending @26942 exactly (= window end).
/// </summary>
public class MorphStructLawTests(ITestOutputHelper output)
{
    /// <summary>The fixture's ch19 morph block payload (0x9DCCB2, 26950b).</summary>
    private static (byte[] Payload, int Bits) FixtureMorphBlock()
    {
        byte[] region = AppearanceChainRegionProbe.Content;
        Ue5BitReader r = new(region, AppearanceChainRegionProbe.ContentBits);
        r.SetBunchEnd(AppearanceChainRegionProbe.ContentBits);
        r.Position = 487;                       // the SNA (487 bits) precedes the block stream
        while (r.Position < AppearanceChainRegionProbe.ContentBits)
        {
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj)
            {
                Assert.NotNull(nb.Value.PayloadBytes);
                return (nb.Value.PayloadBytes!, nb.Value.PayloadBits);
            }
        }
        throw new InvalidOperationException("the morph block was not found in the region content");
    }

    private static void AssertBitsEqual(byte[] a, byte[] b, int bits, string what)
    {
        for (int i = 0; i < bits; i++)
        {
            int x = (a[i >> 3] >> (i & 7)) & 1;
            int y = (b[i >> 3] >> (i & 7)) & 1;
            Assert.True(x == y, $"{what}: bit {i}: {x} vs {y}");
        }
    }

    [Fact]
    public void FixtureStructWindowRoundTripsBitExactThroughTheLaw()
    {
        // THE linchpin: decode the genuine fixture window [81..26942) with the M1 reader,
        // re-encode with the M1 writer — identical 26,861 bits. Any law divergence (a
        // swapped order, a wrong width, a presence-rule miss) fails here with a bit index.
        byte[] window = OracleMorph.ExtractGenuineStructBits(out int len);
        Assert.Equal(26950 - 81 - 8, len);

        AppearanceCustomization c = MorphBlockSynthesizer.ReadStructValue(window, len);

        Ue5BitWriter w = new(4096);
        MorphBlockSynthesizer.WriteStructValue(w, c);
        Assert.Equal(len, w.BitPosition);       // the law tiles the window with zero slack
        AssertBitsEqual(w.ToArray(), window, len, "struct window re-encode");
    }

    [Fact]
    public void FixtureDecodeMatchesTheMemoryDumpOracle()
    {
        // The decoded values vs the v31 in-memory dump of the fixture character
        // (Debugging/output/Appearance/Generated/Character Customization.txt).
        byte[] window = OracleMorph.ExtractGenuineStructBits(out int len);
        AppearanceCustomization c = MorphBlockSynthesizer.ReadStructValue(window, len);

        // Skipped (template default): the pres-0 set.
        Assert.Null(c.PresetGuid);
        Assert.Null(c.ScleraShape);
        Assert.Null(c.Eyebrows);
        Assert.Null(c.HeadHair);
        Assert.Null(c.FacialHairChin);
        Assert.Null(c.EyelashLength);
        Assert.Null(c.RacialHorns);
        Assert.Null(c.NailColor);
        Assert.Null(c.NailOpacity);

        // Present-ZERO (pres 1 + zero bits) — presence = override, NOT non-zeroness.
        Assert.Equal(0.0f, Assert.NotNull(c.HeadHairContrast));
        Assert.Equal(0.0f, Assert.NotNull(c.FacialHairChinLength));
        Assert.Equal(0.0f, Assert.NotNull(c.FacialHairCheekLength));
        Assert.Equal(0.0f, Assert.NotNull(c.FacialHairContrast));
        Assert.Equal(0.0f, Assert.NotNull(c.RacialHornsLength));

        // Scalars (memory-dump values; the floats at 1e-6 tolerance, the ids exact).
        Assert.Equal(1454, c.RandomSeed);
        Assert.Equal(0.9068386555f, Assert.NotNull(c.SkinColorHue), 6);
        Assert.Equal(0.7126605511f, Assert.NotNull(c.SkinColorPigmentation), 6);
        Assert.Equal(2, c.SkinSet);
        Assert.Equal(108238840485496UL, c.EyeColor);       // 0x627151A35678 (NOT the 0x5429 family)
        Assert.Equal(108136968836729UL, c.EyeShape);
        Assert.Equal(6064630707203407875UL, c.HeadHairRootColor);
        Assert.Equal(6064630707191808000UL, c.HeadHairTipColor);
        Assert.Equal(0.4242168665f, Assert.NotNull(c.HeadHairLength), 6);
        Assert.Equal(0.6938892603f, Assert.NotNull(c.HeadHairGradient), 6);
        Assert.Equal(6064630961557209093UL, c.FacialHairLip);
        Assert.Equal(6064630961557340186UL, c.FacialHairCheek);
        Assert.Equal(0.6637607813f, Assert.NotNull(c.FacialHairLipLength), 6);
        Assert.Equal(6064630707191808000UL, c.FacialHairRootColor);
        Assert.Equal(6064630707203407875UL, c.FacialHairTipColor);
        Assert.Equal(-0.3065648079f, Assert.NotNull(c.FacialHairGradient), 6);

        // Decals: 2 elements (guids + the round-9 values verbatim).
        Assert.Equal(2, c.Decals.Count);
        Assert.Equal(0x5429E5CF58CC0008UL, c.Decals[0].Guid);
        Assert.Equal(0x5429E49AF82400ADUL, c.Decals[0].MergeSectionMaterialBase);
        Assert.Equal(0.405182f, c.Decals[0].OffsetU, 6);
        Assert.Equal(0.607257f, c.Decals[0].OffsetV, 6);
        Assert.Equal(0x5429E6B4963C000CUL, c.Decals[0].Color);
        Assert.Equal(0x5429E5CF584C0006UL, c.Decals[1].Guid);

        // Blends: count 2, element 0 ALL-ZERO (the fixture rode it pres 0 @1973).
        Assert.Equal(2, c.DecalBlendGroups.Count);
        Assert.Equal(0UL, c.DecalBlendGroups[0].DecalAppearanceGuid);
        Assert.Equal(0UL, c.DecalBlendGroups[0].ColorGuid);
        Assert.Equal(0f, c.DecalBlendGroups[0].Intensity);
        Assert.Equal(0x5429E5CB79A30002UL, c.DecalBlendGroups[1].DecalAppearanceGuid);
        Assert.Equal(0.7553543f, c.DecalBlendGroups[1].Intensity, 6);

        // Helmet/cape: fixture rides both pres 0 (memory TRUE/TRUE = template default).
        Assert.Null(c.HelmetVisible);
        Assert.Null(c.CapeVisible);

        // Sections: 30 entries, keys 0..29 in order, ends the region @8170 exactly.
        Assert.Equal(30, c.SectionsValues.Count);
        for (int i = 0; i < 30; i++)
        {
            Assert.Equal(i, c.SectionsValues[i].Section);
        }
        Assert.Equal(0.689637, c.SectionsValues[0].X, 5);
        Assert.Equal(0.306562, c.SectionsValues[0].Y, 5);
        Assert.Equal(0.371806, c.SectionsValues[0].Z, 5);
        Assert.Equal(0.5, c.SectionsValues[29].X);
        Assert.Equal(0.5, c.SectionsValues[29].Y);
        Assert.Equal(0.5, c.SectionsValues[29].Z);

        // FaceMorphWeightMaps: 83 wire entries (memory shows 84 — one default omitted).
        Assert.Equal(83, c.FaceMorphWeightMaps.Count);
        Assert.Equal("Nose_Bridge_Hooked", c.FaceMorphWeightMaps[0].Name);
        Assert.Equal(1, c.FaceMorphWeightMaps[0].Number);
        Assert.Equal("Eyebrows_Shape2", c.FaceMorphWeightMaps[^1].Name);
        foreach (FaceMorphWeight m in c.FaceMorphWeightMaps)
        {
            Assert.False(float.IsNaN(m.Weight) || float.IsInfinity(m.Weight), $"wild weight for {m.Name}");
            Assert.DoesNotContain('\0', m.Name);
        }
        output.WriteLine($"decoded: seed={c.RandomSeed} decals={c.Decals.Count} blends={c.DecalBlendGroups.Count} " +
                         $"sections={c.SectionsValues.Count} morphs={c.FaceMorphWeightMaps.Count}");
    }

    [Fact]
    public void GenerativeBuildOfTheDecodedModelMatchesTheFixtureBitExact()
    {
        // RUNG-3 PROVES ITSELF: a model carrying NO captured bits (read out of the fixture
        // window by the law reader, then re-emitted by the law writer) reproduces the
        // genuine 26,950-bit payload end to end — chain head, struct value, and ord-0.
        // This is the rung-2 gate (Rung2ReconstructsTheGenuinePayloadBitExact) re-run with
        // GenerativeStruct instead of GenuineStructBits.
        byte[] window = OracleMorph.ExtractGenuineStructBits(out int len);
        AppearanceCustomization c = MorphBlockSynthesizer.ReadStructValue(window, len);
        c.SharedAppearanceInfoGuid = 0x5429E4D51CE60000;
        c.GenerativeStruct = true;

        byte[] payload = MorphBlockSynthesizer.Build(c, out int bits);
        (byte[] fx, int fxBits) = FixtureMorphBlock();
        Assert.Equal(fxBits, bits);
        Assert.Equal(26950, bits);
        AssertBitsEqual(payload, fx, bits, "generative full build");
    }

    [Fact]
    public void StoreModelStructRoundTripsAndUsesOnlyObservedForms()
    {
        // r104b: the store-mapper model (the path the r104 live run died on) must (a)
        // round-trip through the law reader/writer and (b) ride NO unobserved form - no
        // helmet/cape pres bits, no presetGuid-0 override. The FName mapping lands every
        // entry on the fixture-pairing (name, number) space.
        const string json = """
        {
          "presetGuid": "0",
          "randomSeed": 0,
          "skinColorHue": 1,
          "skinColorPigmentation": 0.5299948453903198,
          "skinSet": 1,
          "eyeColor": "108136963200632",
          "eyeShape": "108136968836729",
          "scleraShape": "0",
          "eyebrows": "6064632064376963081",
          "headHair": "6064633538407825408",
          "headHairRootColor": "6064631035946401792",
          "headHairTipColor": "6064631035946401792",
          "headHairLength": 0.21512405574321747,
          "headHairContrast": 0,
          "headHairGradient": -0.6283329129219055,
          "facialHairLip": "6064632019650478080",
          "facialHairChin": "6064632019650478080",
          "facialHairCheek": "6064633565589143552",
          "facialHairLipLength": 0,
          "facialHairChinLength": 0,
          "facialHairCheekLength": 1,
          "eyelashLength": 0,
          "facialHairRootColor": "6064631035946401792",
          "facialHairTipColor": "6064631035946401792",
          "facialHairContrast": 0,
          "facialHairGradient": 0,
          "racialHorns": "0",
          "racialHornsLength": 0,
          "nailColor": "0",
          "nailOpacity": 0,
          "decalData": [
            { "guid": "6064634211337043968", "strength": 1, "scaleU": 0.3957480490207672, "scaleV": 0.3957480490207672, "slotIndex": 0, "mergeSectionMaterialBase": "6064629727470289066", "offsetU": 0.5, "offsetV": 0.5, "angle": 0, "color": "0", "discoloration": 0 }
          ],
          "decalBlendGroups": [],
          "bIsHelmetVisible": true,
          "bIsCapeVisible": true,
          "gender": "Male",
          "race": "Renkai",
          "class": "Bard",
          "faceMorphWeightMaps": {
            "temples_Sharp_0": 0.5,
            "racial_1": 0.7,
            "temples_Width": 0.1
          },
          "sectionsValues": { "none": { "x": 0.5, "y": 0.5, "z": 0.5 } }
        }
        """;
        AppearanceCustomization c = AppearanceStoreMapper.FromJson(json);
        Assert.True(c.GenerativeStruct);
        Assert.Null(c.HelmetVisible);          // never emitted (r104 live fatal)
        Assert.Null(c.CapeVisible);
        Assert.Null(c.PresetGuid);             // "0" = template default = skip

        Ue5BitWriter w = new(4096);
        MorphBlockSynthesizer.WriteStructValue(w, c);
        AppearanceCustomization back = MorphBlockSynthesizer.ReadStructValue(w.ToArray(), w.BitPosition);

        // Hair guids the creator actually chose DO ride presence (the genuine server
        // would write them too - nonzero overrides of the template):
        Assert.Equal(6064632064376963081UL, back.Eyebrows);
        Assert.Equal(6064633538407825408UL, back.HeadHair);
        Assert.Equal(6064632019650478080UL, back.FacialHairChin);
        // And the FName mapping survives the wire form:
        Assert.Contains(back.FaceMorphWeightMaps, m => m.Name == "Temples_Sharp" && m.Number == 1);
        Assert.Contains(back.FaceMorphWeightMaps, m => m.Name == "Racial" && m.Number == 2);
        Assert.Contains(back.FaceMorphWeightMaps, m => m.Name == "Temples_Width" && m.Number == 0);
    }

    [Fact]
    public void StoreModelOmitsEverythingUnsetAndSurvivesParse()
    {
        // The live-path shape (mapper output with sparse json): GenerativeStruct with no
        // captured fields → the chain still walks and Parse still hands back the guid;
        // the sparse model = the 81-bit chain head + a pres-0-only struct window + ord-0.
        AppearanceCustomization c = new()
        {
            SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
            GenerativeStruct = true,
            SkinColorHue = 0.5f,                 // the only override
        };
        byte[] payload = MorphBlockSynthesizer.Build(c, out int bits);

        AppearanceCustomization back = MorphBlockSynthesizer.Parse(payload, bits);
        Assert.Equal(0x5429E4D51CE60000UL, back.SharedAppearanceInfoGuid);
        // G5: Parse no longer retains a raw window (the rung-2 twin retired) - extract the
        // struct window from the built chain itself.
        (byte[] win, int winBits) = OracleMorph.StructWindowOfChain(payload, bits);

        // The struct window itself round-trips through the law reader.
        AppearanceCustomization s = MorphBlockSynthesizer.ReadStructValue(win, winBits);
        Assert.Equal(0.5f, s.SkinColorHue);
        Assert.Null(s.PresetGuid);
        Assert.Empty(s.Decals);
        Assert.Empty(s.FaceMorphWeightMaps);

        // Bit layout of the minimal window: 32 scalar pres bits (one with the 32-bit
        // f32 hue value) + the decal/blend/helmet/cape/sections/map pres-0 bits =
        // 32 + 32 + 6 = 70 bits (full chain = 81 + 70 + 8 = 159).
        Assert.Equal(70, winBits);
    }
}
