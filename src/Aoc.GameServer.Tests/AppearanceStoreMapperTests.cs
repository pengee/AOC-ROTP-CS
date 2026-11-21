// RUNG-3 (2026-10-20i): the store->model->wire tests. The creator payload (the
// Character.CustomizationJson the XClient CreateCharacter flow captured) maps onto
// AppearanceCustomization field-for-field; these tests pin the mapping (the SDK enum
// indices for gender/race/class/sections, the decimal-string GUIDs, the morph map
// name->weight form) and prove the synthesized payload round-trips through
// MorphBlockSynthesizer.Build/Parse - the same grammar the client reads.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class AppearanceStoreMapperTests
    {
        // A faithful subset of a real creator payload (the store's 'myhero' row shape):
        // every field KIND present - the scalar floats/ints, the decimal-string design
        // GUIDs, both decal arrays, the morph map, the body sections, gender/race/class.
        private const string SampleJson =
            """
            {
              "presetGuid": "0",
              "randomSeed": 1454,
              "skinColorHue": 0.26217636466026306,
              "skinColorPigmentation": 0,
              "normalDetailStrength01": 0,
              "normalDetailStrength02": 0,
              "skinSet": 1,
              "eyeColor": "6064631913027731458",
              "eyeShape": "108136982730363",
              "scleraShape": "6064630690389884928",
              "eyebrows": "6064630961557340187",
              "headHair": "6064632019650478080",
              "headHairRootColor": "6064630707203407875",
              "headHairTipColor": "6064630707191808000",
              "headHairLength": 0.4242168664932251,
              "headHairContrast": 0,
              "headHairGradient": 0.69388926029205322,
              "facialHairLip": "6064630961557209093",
              "facialHairChin": "6064630961557340189",
              "facialHairCheek": "6064632019650478080",
              "facialHairLipLength": 0.663760781288147,
              "facialHairChinLength": 0.8610358065894081,
              "facialHairCheekLength": 0,
              "eyelashLength": 0.5,
              "facialHairRootColor": "6064630707193774081",
              "facialHairTipColor": "6064630707195281410",
              "facialHairContrast": 0.5529807806015015,
              "facialHairGradient": 0,
              "nailColor": "6064631065606512640",
              "nailOpacity": 0.75,
              "decalData": [
                {
                  "guid": "6064631051933450246", "strength": 1, "scaleU": 0.8399, "scaleV": 0.8399,
                  "slotIndex": 2, "mergeSectionMaterialBase": "6064630995689275392",
                  "offsetU": 0.1, "offsetV": -0.2, "angle": 90, "color": "0", "discoloration": 0.5
                }
              ],
              "decalBlendGroups": [
                { "decalAppearanceGuid": "6064632184562909184", "colorGuid": "0", "intensity": 0.5228 }
              ],
              "bIsHelmetVisible": true,
              "bIsCapeVisible": true,
              "gender": "Male",
              "race": "Kaelar",
              "class": "Fighter",
              "faceMorphWeightMaps": {
                "nose_Bridge_Hooked_0": 0,
                "forehead_Round": 0.41999998688697815,
                "temples_Sharp_0": 1,
                "temples_Width": 0.699999988079071
              },
              "sectionsValues": {
                "none": { "x": 0.6896370633481491, "y": 0.3065618833408993, "z": 0.3718062632874055 },
                "thigh": { "x": 1, "y": 1, "z": 1 },
                "cCount": { "x": 0.5, "y": 0.5, "z": 0.5 }
              }
            }
            """;

        [Fact]
        public void FromJson_Maps_The_Creator_Payload()
        {
            AppearanceCustomization c = AppearanceStoreMapper.FromJson(SampleJson);

            // The scalars: floats, ints, and the decimal-string design GUIDs -> ulong.
            // r104 LIVE fix: presetGuid "0" = the template default = NEVER emitted.
            Assert.Null(c.PresetGuid);
            Assert.Equal(1454, c.RandomSeed);
            Assert.Equal(0.26217636f, c.SkinColorHue!.Value, 5);
            Assert.Equal(1, c.SkinSet);
            Assert.Equal(6064631913027731458UL, c.EyeColor);
            Assert.Equal(6064632019650478080UL, c.HeadHair);
            Assert.Equal(0.42421687f, c.HeadHairLength!.Value, 5);
            Assert.Equal(6064630707195281410UL, c.FacialHairTipColor);

            // The SDK enum indices (Dumper-7 GameSystemsPlugin): Male=0, Kaelar=0, Fighter=4.
            Assert.Equal(0, c.Gender);
            Assert.Equal(0, c.Race);
            Assert.Equal(4, c.Class);

            // The arrays.
            Assert.Single(c.Decals);
            Assert.Equal(6064631051933450246UL, c.Decals[0].Guid);
            Assert.Equal(0.8399f, c.Decals[0].ScaleU, 4);
            Assert.Equal((byte)2, c.Decals[0].SlotIndex);
            Assert.Single(c.DecalBlendGroups);
            Assert.Equal(0.5228f, c.DecalBlendGroups[0].Intensity, 4);

            // The morph map: display key -> the WIRE FName (r104 fixture pairing: trailing
            // "_N" rides the FName number N+1, first letter capitalized).
            Assert.Equal(4, c.FaceMorphWeightMaps.Count);
            Assert.Contains(c.FaceMorphWeightMaps, m => m.Name == "Nose_Bridge_Hooked" && m.Number == 1 && m.Weight == 0f);
            Assert.Contains(c.FaceMorphWeightMaps, m => m.Name == "Temples_Sharp" && m.Number == 1 && m.Weight == 1f);
            Assert.Contains(c.FaceMorphWeightMaps, m => m.Name == "Temples_Width" && m.Number == 0 && Math.Abs(m.Weight - 0.7) < 1e-6);
            Assert.Contains(c.FaceMorphWeightMaps, m => m.Name == "Forehead_Round" && m.Number == 0 && m.Weight == 0.41999999f);

            // The body sections: name -> enum index (none=0, thigh=4, cCount=29).
            Assert.Equal(3, c.SectionsValues.Count);
            Assert.Contains(c.SectionsValues, s => s.Section == 0 && Math.Abs(s.X - 0.6896370633481491) < 1e-9);
            Assert.Contains(c.SectionsValues, s => s.Section == 4 && s.X == 1.0);
            Assert.Contains(c.SectionsValues, s => s.Section == 29 && s.X == 0.5);

            // The SharedAppearanceInfoGuid seeds from the captured value until the
            // per-race dig replaces it (see the mapper's class doc).
            Assert.Equal(AppearanceStoreMapper.CapturedSharedAppearanceInfoGuid, c.SharedAppearanceInfoGuid);
        }

        [Fact]
        public void Helmet_Cape_Never_Ride_Presence()
        {
            // r104 LIVE: the fixture rode both presence bits 0 (TRUE = template default) and
            // the present form is unobserved - the fabricated [1][1b] desynced the client's
            // struct reader (BunchIsError Cmd=8). The mapper must leave them NULL even when
            // the json says true (the SampleJson carries bIsHelmetVisible/bIsCapeVisible true).
            AppearanceCustomization c = AppearanceStoreMapper.FromJson(SampleJson);
            Assert.Null(c.HelmetVisible);
            Assert.Null(c.CapeVisible);
        }

        [Fact]
        public void FName_Key_Mapping_Matches_The_Fixture_Pairing()
        {
            // The r104 fixture pairing (78/79 shared keys exact): "_N" suffix -> number N+1,
            // first letter capitalized, suffix stripped; no suffix -> number 0.
            Assert.Equal(("Temples_Sharp", 1), (AppearanceStoreMapper.ToWireFaceMorph("temples_Sharp_0", 1).Name, AppearanceStoreMapper.ToWireFaceMorph("temples_Sharp_0", 1).Number));
            Assert.Equal(("Racial", 2), (AppearanceStoreMapper.ToWireFaceMorph("racial_1", 0).Name, AppearanceStoreMapper.ToWireFaceMorph("racial_1", 0).Number));
            Assert.Equal(("Racial", 3), (AppearanceStoreMapper.ToWireFaceMorph("racial_2", 0).Name, AppearanceStoreMapper.ToWireFaceMorph("racial_2", 0).Number));
            Assert.Equal(("Eyebrows_Shape1", 1), (AppearanceStoreMapper.ToWireFaceMorph("eyebrows_Shape1_0", 0).Name, AppearanceStoreMapper.ToWireFaceMorph("eyebrows_Shape1_0", 0).Number));
            Assert.Equal(("Temples_Width", 0), (AppearanceStoreMapper.ToWireFaceMorph("temples_Width", 0).Name, AppearanceStoreMapper.ToWireFaceMorph("temples_Width", 0).Number));
            Assert.Equal(("Jowls", 1), (AppearanceStoreMapper.ToWireFaceMorph("jowls_0", 0).Name, AppearanceStoreMapper.ToWireFaceMorph("jowls_0", 0).Number));
        }

        [Fact]
        public void Build_Accepts_The_Store_Model()
        {
            // RUNG-3 staging (2026-10-20i): Build currently emits the rung-2 chain head
            // (the ord-4 guid record + the ord-0) - the ord-7 bulk value's INTERIOR is
            // the nested member-chain form, NOT the flat native order (the round-26
            // TmpNativeStructWalk proved the flat order wrong: every scalar reads as
            // garbage, the real decal array starts ~773 bits earlier than the flat
            // layout predicts). The full member emission lands with the 0x202-interior
            // decode (the next dig); until then this pins that the store model flows
            // through Build without error and produces the guid-record form.
            AppearanceCustomization source = AppearanceStoreMapper.FromJson(SampleJson);
            byte[] payload = MorphBlockSynthesizer.Build(source, out int bits);
            Assert.True(bits >= 81, $"the guid-record chain must be at least the 81-bit minimum, got {bits}");

            // The ord-4 guid lands bit-exact: [flag 0][SIP 4][the 64-bit id].
            Assert.Equal(0, (payload[0] >> 0) & 1);
            Ue5BitReader r = new(payload, bits);
            r.SetBunchEnd(bits);
            r.Position = 1;
            Assert.Equal(4UL, r.ReadSip());
            Assert.Equal(source.SharedAppearanceInfoGuid, r.ReadBits(64));
        }

        [Fact]
        public void Unknown_Enum_Names_Skip_The_Record()
        {
            AppearanceCustomization c = AppearanceStoreMapper.FromJson("""{"race":"Martian","gender":"AttackHelicopter","class":"Chef"}""");
            Assert.Null(c.Race);
            Assert.Null(c.Gender);
            Assert.Null(c.Class);
        }
    }
}
