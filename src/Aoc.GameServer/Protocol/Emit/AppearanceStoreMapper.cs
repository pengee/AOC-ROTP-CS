// RUNG-3 (2026-10-20i): the per-character appearance source. The XClient CreateCharacter
// flow stores the client's own creator payload as Character.CustomizationJson - 41 keys
// (camelCase) that map FIELD-FOR-FIELD onto AppearanceCustomization, the synthesizer's
// semantic model: the ord-6..35 scalars (the color/design GUIDs as DECIMAL STRINGS), the
// ord-36/37 decal arrays, the ord-38/39/40 gender/race/class (as the game's NAME STRINGS
// -> the SDK enum indices), the ord-41 morph map (name -> weight), and the ord-42 body
// sections. This mapper translates that json into the model MorphBlockSynthesizer.Build
// consumes, so the ch19 morph block becomes per-character GENERATED emission instead of
// the rung-2 captured struct slice.
//
// The SDK enum indices (Dumper-7 GameSystemsPlugin_structs.hpp):
//   ECharacterGender:  Male=0, Female=1
//   ECharacterRace:    Kaelar=0, Vaelune=1, Vek=2, Renkai=3, Empyrean=4, Pyrai=5,
//                      Dunir=6, Nikua=7, Tulnar=8
//   ECharacterClass:   None=0, Ranger=1, Bard=2, Cleric=3, Fighter=4, Rogue=5,
//                      Summoner=6, Tank=7, Mage=8 (+ the *Stage variants 13..20)
//   EFCharacterCustomizationBodySections: none=0 .. racialGroup=28, cCount=29
//
// OPEN (the SharedAppearanceInfoGuid dig): the ord-4 record is NOT part of the creator
// payload - the mapper seeds it with the rung-2 captured value (the genuine's
// 0x5429E4D51CE60000) until the per-race values are decoded from the client's design
// tables (sub_61D99C0's skin-set resolution). If that guid turns out race-dependent,
// this constant is the thing the dig replaces.
using System.Text.Json;

namespace Aoc.GameServer.Protocol.Emit;

public static class AppearanceStoreMapper
{
    // The rung-2 captured SharedAppearanceInfoId (see the class doc).
    public const ulong CapturedSharedAppearanceInfoGuid = 0x5429E4D51CE60000;

    public static readonly Dictionary<string, int> GenderByName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Male"] = 0, ["Female"] = 1,
    };

    public static readonly Dictionary<string, int> RaceByName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Kaelar"] = 0, ["Vaelune"] = 1, ["Vek"] = 2, ["Renkai"] = 3, ["Empyrean"] = 4,
        ["Pyrai"] = 5, ["Dunir"] = 6, ["Nikua"] = 7, ["Tulnar"] = 8,
    };

    public static readonly Dictionary<string, int> ClassByName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["None"] = 0, ["Ranger"] = 1, ["Bard"] = 2, ["Cleric"] = 3, ["Fighter"] = 4,
        ["Rogue"] = 5, ["Summoner"] = 6, ["Tank"] = 7, ["Mage"] = 8, ["Assassin"] = 9,
        ["Weaponmaster"] = 10, ["Guardian"] = 11,
    };

    public static readonly Dictionary<string, int> SectionByName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["none"] = 0, ["lowerArms"] = 1, ["upperArms"] = 2, ["clavicle"] = 3, ["thigh"] = 4,
        ["calf"] = 5, ["neck"] = 6, ["lowerAbdomen"] = 7, ["abdomen"] = 8, ["chest"] = 9,
        ["hips"] = 10, ["size"] = 11, ["mouthGroup"] = 12, ["noseGroup"] = 13, ["eyeGroup"] = 14,
        ["browGroup"] = 15, ["earGroup"] = 16, ["jaw"] = 17, ["eyeSocketL"] = 18, ["eyeSocketR"] = 19,
        ["eyeInnerR"] = 20, ["eyeInnerL"] = 21, ["eyeOuterL"] = 22, ["eyeOuterR"] = 23,
        ["smilerL"] = 24, ["smilerR"] = 25, ["forehead"] = 26, ["cheeks"] = 27, ["racialGroup"] = 28,
        ["cCount"] = 29,
    };

    /// <summary>Parse the store's CustomizationJson into the synthesizer's model. Throws
    /// JsonException on malformed json; unknown enum names leave that member unset (the
    /// writer skips it - the client keeps its current value).</summary>
    public static AppearanceCustomization FromJson(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        AppearanceCustomization c = new()
        {
            SharedAppearanceInfoGuid = CapturedSharedAppearanceInfoGuid,
            PresetGuid = GetGuid(root, "presetGuid"),
            RandomSeed = GetInt(root, "randomSeed"),
            SkinColorHue = GetFloat(root, "skinColorHue"),
            SkinColorPigmentation = GetFloat(root, "skinColorPigmentation"),
            NormalDetailStrength01 = GetFloat(root, "normalDetailStrength01"),
            NormalDetailStrength02 = GetFloat(root, "normalDetailStrength02"),
            SkinSet = GetInt(root, "skinSet"),
            EyeColor = GetGuid(root, "eyeColor"),
            EyeShape = GetGuid(root, "eyeShape"),
            ScleraShape = GetGuid(root, "scleraShape"),
            Eyebrows = GetGuid(root, "eyebrows"),
            HeadHair = GetGuid(root, "headHair"),
            HeadHairRootColor = GetGuid(root, "headHairRootColor"),
            HeadHairTipColor = GetGuid(root, "headHairTipColor"),
            HeadHairLength = GetFloat(root, "headHairLength"),
            HeadHairContrast = GetFloat(root, "headHairContrast"),
            HeadHairGradient = GetFloat(root, "headHairGradient"),
            FacialHairLip = GetGuid(root, "facialHairLip"),
            FacialHairChin = GetGuid(root, "facialHairChin"),
            FacialHairCheek = GetGuid(root, "facialHairCheek"),
            FacialHairLipLength = GetFloat(root, "facialHairLipLength"),
            FacialHairChinLength = GetFloat(root, "facialHairChinLength"),
            FacialHairCheekLength = GetFloat(root, "facialHairCheekLength"),
            EyelashLength = GetFloat(root, "eyelashLength"),
            FacialHairRootColor = GetGuid(root, "facialHairRootColor"),
            FacialHairTipColor = GetGuid(root, "facialHairTipColor"),
            FacialHairContrast = GetFloat(root, "facialHairContrast"),
            FacialHairGradient = GetFloat(root, "facialHairGradient"),
            NailColor = GetGuid(root, "nailColor"),
            NailOpacity = GetFloat(root, "nailOpacity"),
            ForceHideHeldItems = GetBool(root, "bForceHideHeldItems"),
        };

        c.Gender = GetEnum(root, "gender", GenderByName);
        c.Race = GetEnum(root, "race", RaceByName);
        c.Class = GetEnum(root, "class", ClassByName);

        if (root.TryGetProperty("decalData", out JsonElement decals) && decals.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement d in decals.EnumerateArray())
            {
                c.Decals.Add(new DecalData(
                    Guid: ParseGuid(d, "guid"),
                    Strength: ParseFloat(d, "strength") ?? 0,
                    ScaleU: ParseFloat(d, "scaleU") ?? 0,
                    ScaleV: ParseFloat(d, "scaleV") ?? 0,
                    SlotIndex: (byte)(ParseFloat(d, "slotIndex") ?? 0),
                    MergeSectionMaterialBase: ParseGuid(d, "mergeSectionMaterialBase"),
                    OffsetU: ParseFloat(d, "offsetU") ?? 0,
                    OffsetV: ParseFloat(d, "offsetV") ?? 0,
                    Angle: ParseFloat(d, "angle") ?? 0,
                    Color: ParseGuid(d, "color"),
                    Discoloration: ParseFloat(d, "discoloration") ?? 0));
            }
        }

        if (root.TryGetProperty("decalBlendGroups", out JsonElement blends) && blends.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement b in blends.EnumerateArray())
            {
                c.DecalBlendGroups.Add(new DecalBlendGroup(
                    DecalAppearanceGuid: ParseGuid(b, "decalAppearanceGuid"),
                    ColorGuid: ParseGuid(b, "colorGuid"),
                    Intensity: ParseFloat(b, "intensity") ?? 0));
            }
        }

        if (root.TryGetProperty("faceMorphWeightMaps", out JsonElement morphs) && morphs.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty p in morphs.EnumerateObject())
            {
                // The creator serializes the slider's full FName as the key (the "_0"
                // suffixes are part of the morph name, not the FName disambiguation
                // number) and only the weight as the value; the wire's number = 0.
                c.FaceMorphWeightMaps.Add(new FaceMorphWeight(p.Name, 0, (float)p.Value.GetDouble()));
            }
        }

        if (root.TryGetProperty("sectionsValues", out JsonElement sections) && sections.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty p in sections.EnumerateObject())
            {
                if (!SectionByName.TryGetValue(p.Name, out int section)) { continue; }
                // The ord-42 wire form = three 64-bit DOUBLES per section (the SDK's
                // TMap<..., FVector> native form) - keep full double precision.
                c.SectionsValues.Add(new SectionValue(
                    section,
                    ParseDouble(p.Value, "x") ?? 0,
                    ParseDouble(p.Value, "y") ?? 0,
                    ParseDouble(p.Value, "z") ?? 0));
            }
        }

        return c;
    }

    private static ulong? GetGuid(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.String
           && ulong.TryParse(e.GetString(), out ulong v) ? v : null;

    private static int? GetInt(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.Number
           && e.TryGetInt32(out int v) ? v : null;

    private static float? GetFloat(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.Number
           ? (float)e.GetDouble() : null;

    private static bool? GetBool(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement e) && e.ValueKind is JsonValueKind.True or JsonValueKind.False
           ? e.GetBoolean() : null;

    private static int? GetEnum(JsonElement root, string name, Dictionary<string, int> table)
        => root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.String
           && table.TryGetValue(e.GetString()!, out int v) ? v : null;

    private static ulong ParseGuid(JsonElement e, string name)
        => e.TryGetProperty(name, out JsonElement g) && g.ValueKind == JsonValueKind.String
           && ulong.TryParse(g.GetString(), out ulong v) ? v : 0;

    private static float? ParseFloat(JsonElement e, string name)
        => e.TryGetProperty(name, out JsonElement g) && g.ValueKind == JsonValueKind.Number
           ? (float)g.GetDouble() : null;

    private static double? ParseDouble(JsonElement e, string name)
        => e.TryGetProperty(name, out JsonElement g) && g.ValueKind == JsonValueKind.Number
           ? g.GetDouble() : null;
}
