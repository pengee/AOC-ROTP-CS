// RUNG-3 (2026-10-20i; the wire law = M1, 2026-11-20): the per-character appearance
// source. The XClient CreateCharacter flow stores the client's own creator payload as
// Character.CustomizationJson - keys (camelCase) that map FIELD-FOR-FIELD onto
// AppearanceCustomization, the synthesizer's semantic model: the scalars (the color/design
// GUIDs as DECIMAL STRINGS), the racialHorns/racialHornsLength pair (live struct members
// the stale Dumper-7 dump lacks), the decal arrays, the gender/race/class (as the game's
// NAME STRINGS -> the SDK enum indices - RepSkip, memory-only, never emitted), the morph
// map (display key -> wire FName + number, see ToWireFaceMorph), and the body sections.
// bIsHelmetVisible/bIsCapeVisible are READ but NEVER EMITTED (r104 live: the present form
// is unobserved and a fabricated one desynced the client; TRUE/TRUE = template default).
// This mapper translates that json into the model
// MorphBlockSynthesizer.Build consumes and sets GenerativeStruct, so the ch19 morph
// block's ord-7 struct value = the M1-law emission (WriteStructValue) instead of the
// rung-2 captured struct slice.
//
// The SDK enum indices (Dumper-7 GameSystemsPlugin_structs.hpp):
//   ECharacterGender:  Male=0, Female=1
//   ECharacterRace:    Kaelar=0, Vaelune=1, Vek=2, Renkai=3, Empyrean=4, Pyrai=5,
//                      Dunir=6, Nikua=7, Tulnar=8
//   ECharacterClass:   None=0, Ranger=1, Bard=2, Cleric=3, Fighter=4, Rogue=5,
//                      Summoner=6, Tank=7, Mage=8 (+ the *Stage variants 13..20)
//   EFCharacterCustomizationBodySections: none=0 .. racialGroup=28, cCount=29
//
// THE SharedAppearanceInfoGuid DIG (r122g status): the ord-4 record is NOT part of the creator
// payload (verified: FemalVekMage's json has no appearance/shared key) and NOT resolvable from
// the shipped client dbc (the 16 Humanoid_*_SharedAppearanceInfo names sit in a key-only string
// chain - no ids, no Vek row; design ids are 48-bit LE, the wire form is id << 16). The genuine
// capture's single Chain-A morph guid = 0x5429E4D3D50D0000 (bit-level verified: flag0 + sip(4)
// head, sip(7) struct tail, x8 retransmits) while the v31 client-memory pawn value =
// 0x5429E4D51CE60000 - two GENUINE per-character ids, proving ord-4 is the base-body selector
// the B5 "prior data set" pointed at. Per-race ids must be read from the client's RUNTIME design
// provider - the SDK makes it readable: ACharacterCreatorActor.SharedAppearanceInfo @0x460 and
// UBaseModularAppearanceComponent.SharedAppearanceInfoId @0x6E8, both FDesignDataObjectId
// {Guid, TypeId, Name}; the UE4SS Ord4ReaderMod prints them (Debugging/ord4_reader_runbook.md;
// the IDA lead is the provider singleton sub_61D99C0). Filled below; until then the constant stands.
using System.Text.Json;

namespace Aoc.GameServer.Protocol.Emit;

public static class AppearanceStoreMapper
{
    // The rung-2 captured SharedAppearanceInfoId (see the class doc). v31-era in-memory value of
    // the captured account's pawn; the fixture's own Chain-A value is 0x5429E4D3D50D0000.
    public const ulong CapturedSharedAppearanceInfoGuid = 0x5429E4D51CE60000;

    /// <summary>r122g: the per-(race, gender) ord-4 wire ids, keyed on the SDK enums above
    /// (ECharacterRace x {Male=0, Female=1}). EMPTY until the UE4SS Ord4ReaderMod readout fills it
    /// (Debugging/ord4_reader_runbook.md); a miss = the captured constant (r122f behavior).
    /// Consumers go through AppearanceChainEmitter.ApplyOrd4Policy (OVERRIDE > table > constant).</summary>
    public static readonly Dictionary<(int Race, int Gender), ulong> RaceGenderOrd4 = [];

    public static bool TryRaceGenderOrd4(int? race, int? gender, out ulong wireId)
    {
        wireId = 0;
        return race is not null && gender is not null
            && RaceGenderOrd4.TryGetValue((race.Value, gender.Value), out wireId);
    }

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
            // The r104 LIVE lesson: presence = "OVERRIDES the client template" (the genuine
            // server writes a DIFF, not the full state). presetGuid "0" = no preset = the
            // template default - the genuine wire never rode it present; emit only a real
            // (nonzero) preset guid.
            PresetGuid = GetGuid(root, "presetGuid") is { } preset && preset != 0 ? preset : null,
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
            RacialHorns = GetGuid(root, "racialHorns"),
            RacialHornsLength = GetFloat(root, "racialHornsLength"),
            NailColor = GetGuid(root, "nailColor"),
            NailOpacity = GetFloat(root, "nailOpacity"),
            // bIsHelmetVisible/bIsCapeVisible are DELIBERATELY NEVER EMITTED (the r104 live
            // A/B proved why): the fixture rode both presence bits 0 because TRUE is the
            // client template default - the PRESENT form (the value bits after the presence
            // bit) was never observed, and the fabricated [1][1b] desynced the client's
            // struct reader mid-value (ch19 ReceiveProperties_r BunchIsError, Cmd=8
            // ReadHandle=7 -> ReceivedBunch FAILED -> ConnectionLost). Every observed
            // creator payload carries TRUE/TRUE = the default = pres 0, so omitting is
            // semantically exact too. Re-enable only after a v81e/IDA pin of the present
            // form; the model fields + writer support stay for that day.
            ForceHideHeldItems = GetBool(root, "bForceHideHeldItems"),
            // RUNG-3 (2026-11-20): the store path rides the generative M1 struct writer —
            // no captured window. The rung-2 replay path survives only in the default
            // model (AppearanceChainEmitter.DefaultCustomization) until the live A/B.
            GenerativeStruct = true,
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
                c.FaceMorphWeightMaps.Add(ToWireFaceMorph(p.Name, (float)p.Value.GetDouble()));
            }
        }

        if (root.TryGetProperty("sectionsValues", out JsonElement sections) && sections.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty p in sections.EnumerateObject())
            {
                if (!SectionByName.TryGetValue(p.Name, out int section)) { continue; }
                // The M1 sections entry = [u8 key][three 64-bit DOUBLES] (the SDK's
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

    private static readonly System.Text.RegularExpressions.Regex FNameNumberSuffix =
        new(@"^(.+)_(\d+)$", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Creator json key -> the wire FName (the r104 fixture pairing, replacing the
    /// pre-r104 "number is always 0" reading). The json keys are the creator's display
    /// strings; the wire carries the asset FName: first letter capitalized, and a trailing
    /// "_N" suffix rides the FName NUMBER N+1. Fixture-proven across 78/79 shared keys:
    /// temples_Sharp_0 -> (Temples_Sharp, 1), eyebrows_Shape1_0 -> (Eyebrows_Shape1, 1),
    /// racial_1 -> (Racial, 2), temples_Width -> (Temples_Width, 0).</summary>
    public static FaceMorphWeight ToWireFaceMorph(string key, float weight)
    {
        string name = key;
        int number = 0;
        System.Text.RegularExpressions.Match m = FNameNumberSuffix.Match(key);
        if (m.Success)
        {
            name = m.Groups[1].Value;
            number = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) + 1;
        }
        if (name.Length > 0 && char.IsAscii(name[0]) && char.IsLower(name[0]))
        {
            name = char.ToUpperInvariant(name[0]) + name[1..];
        }
        return new FaceMorphWeight(name, number, weight);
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
