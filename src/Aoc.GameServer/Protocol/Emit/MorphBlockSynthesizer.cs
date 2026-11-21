using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>One FCharacterCustomizationDecalData (SDK GameSystemsPlugin, 0x50). Serialized
/// in the array-as-leaf NATIVE form: 424 bits, 32-bit LE floats (E-B round 9: the
/// FArrayProperty serializer sub_16D55F0 calls the inner property's vtable+176, the
/// native serializer — NOT the chain form's vtable+200 8-byte reader; value-confirmed by
/// the fixture's decal[1] at bit 1091: every field sane).</summary>
public sealed record DecalData(
    ulong Guid,
    float Strength,
    float ScaleU,
    float ScaleV,
    byte SlotIndex,
    ulong MergeSectionMaterialBase,
    float OffsetU,
    float OffsetV,
    float Angle,
    ulong Color,
    float Discoloration);

/// <summary>One FCharacterDecalBlendGroup (0x18): 160 bits native.</summary>
public sealed record DecalBlendGroup(ulong DecalAppearanceGuid, ulong ColorGuid, float Intensity);

/// <summary>One TMap<FName, float> FaceMorphWeightMaps pair. The fixture form
/// (extent-validated across all 83 pairs): [i32 len][chars+NUL][i32 number][i32 weight][1 pad].</summary>
public sealed record FaceMorphWeight(string Name, int Number, float Weight);

/// <summary>One TMap<EFCharacterCustomizationBodySections, FVector> SectionsValues pair.
/// FVector = three doubles (the sub_44E6B90 three-double data-kind, 192 bits).</summary>
public sealed record SectionValue(int Section, double X, double Y, double Z);

/// <summary>The semantic content of the ch19 "Character Appearance" customization block.
/// Null members are simply not emitted (the receiver leaves its current value untouched).
/// THE 2026-10-18c RECORD MODEL (SDK-verified, the Dumper-7 dump): the component has SIX
/// CPF_Net properties = the walker's records — 0 bReplicates, 1 bIsActive, 2 AppearanceIDs
/// (TArray<AppearanceId>), 3 SharedAppearanceInfoId (FDesignDataObjectId = {Guid i64,
/// TypeId i64, Name FName}), 4 CharacterCustomization (FCharacterCustomizationSaveData,
/// the 37 members), 5 bForceHideHeldItems. The wire ORDS = the walker's per-visit counter
/// over the flattened cmd tree (NOT the record indices): live-proven ord 4 = the id's
/// Guid member as a single 64-bit leaf. The old 43-slot ord table (one ord per property)
/// is REFUTED — the member ords await the v46 walk trace.</summary>
public sealed class AppearanceCustomization
{
    public ulong SharedAppearanceInfoGuid;   // ord 4, 64b (LIVE-PROVEN 2026-10-18c)
    public ulong SharedAppearanceInfoTypeId;  // a separate cmd (the ord UNRESOLVED — do not emit)

    public ulong? PresetGuid;                // ord 6
    public int? RandomSeed;                  // ord 7
    public float? SkinColorHue;              // ord 8
    public float? SkinColorPigmentation;     // ord 9
    public float? NormalDetailStrength01;    // ord 10
    public float? NormalDetailStrength02;    // ord 11
    public int? SkinSet;                     // ord 12
    public ulong? EyeColor;                 // ord 13
    public ulong? EyeShape;                 // ord 14
    public ulong? ScleraShape;               // ord 15
    public ulong? Eyebrows;                 // ord 16
    public ulong? HeadHair;                 // ord 17
    public ulong? HeadHairRootColor;        // ord 18
    public ulong? HeadHairTipColor;         // ord 19
    public float? HeadHairLength;           // ord 20
    public float? HeadHairContrast;         // ord 21
    public float? HeadHairGradient;         // ord 22
    public ulong? FacialHairLip;            // ord 23
    public ulong? FacialHairChin;           // ord 24
    public ulong? FacialHairCheek;          // ord 25
    public float? FacialHairLipLength;      // ord 26
    public float? FacialHairChinLength;     // ord 27
    public float? FacialHairCheekLength;    // ord 28
    public float? EyelashLength;            // ord 29
    public ulong? FacialHairRootColor;      // ord 30
    public ulong? FacialHairTipColor;       // ord 31
    public float? FacialHairContrast;       // ord 32
    public float? FacialHairGradient;      // ord 33
    public ulong? NailColor;                // ord 34
    public float? NailOpacity;              // ord 35

    // RUNG-3 (2026-11-20, the M1 struct law): the live struct carries two more scalars
    // the stale Dumper-7 dump lacks - the v31 in-memory dump shows them between
    // FacialHairGradient and NailColor (memory 0xB0/0xB8), and the wire walk tiles the
    // pres-slots @1021 (skipped) / @1022 (present-zero f32). The creator json's
    // racialHorns / racialHornsLength keys land here.
    public ulong? RacialHorns;
    public float? RacialHornsLength;

    /// <summary>bIsHelmetVisible / bIsCapeVisible (the M1 law: two bare presence bits
    /// after the blend array, @2135/@2136 in the fixture - memory TRUE/TRUE = the
    /// template default = pres 0). THE PRESENT FORM IS UNOBSERVED AND MUST NOT BE EMITTED
    /// (r104 LIVE): the fabricated [1][1b] desynced the client's struct reader mid-value
    /// (BunchIsError at Cmd=8 ReadHandle=7 -> ConnectionLost). The store mapper therefore
    /// leaves these null (the creator's TRUE/TRUE = the default = pres 0 anyway); a writer
    /// that may ride them waits for a v81e/IDA pin.</summary>
    public bool? HelmetVisible;
    public bool? CapeVisible;

    public List<DecalData> Decals = [];              // ord 36 (array-as-leaf, [u32 count])
    public List<DecalBlendGroup> DecalBlendGroups = [];  // ord 37 (array-as-leaf, [u32 count])
    public int? Gender;                     // ord 38, 1 bit
    public int? Race;                        // ord 39, 4 bits
    public int? Class;                       // ord 40, 5 bits
    public List<FaceMorphWeight> FaceMorphWeightMaps = [];  // ord 41
    public List<SectionValue> SectionsValues = [];          // ord 42
    public bool? ForceHideHeldItems;        // ord 43, 1 bit

    /// <summary>RUNG-2 (2026-10-19): the ord-7 record's raw value — the WHOLE
    /// FCharacterCustomizationSaveData struct serialized as ONE 0x202 bulk-leaf value
    /// (the v46 live trace proved cmd 8 = the CC property, kind 0x202 = a struct-bulk
    /// leaf at ord 7). When set, Build emits [flag0][ord4][guid 64b][ord7][these bits]
    /// [ord0]. The struct's interior grammar (the native member forms) = the rung-3
    /// target; until then these bits come from the genuine fixture slice [81..26942).</summary>
    public byte[]? GenuineStructBits;
    public int GenuineStructBitsLen;

    /// <summary>RUNG-3 (2026-11-20): when true, Build writes the ord-7 struct value with
    /// <see cref="WriteStructValue"/> (the M1 law - the store mapper sets this) instead
    /// of slicing <see cref="GenuineStructBits"/>. Takes precedence when both are set.</summary>
    public bool GenerativeStruct;
}

/// <summary>
/// E-C (2026-10-12; the grammar corrected live 2026-10-19, v46): synthesizes the ch19
/// appearance-customization content-block payload from the semantic model — replacing
/// the captured-verbatim emission. THE V46-MEASURED GRAMMAR (the live walk trace):
///
///   The component's cmd list = 11 CMDS: [0]bReplicates(0x103) [1]bIsActive(0x103)
///   [2]AppearanceIDs(a 0x000 PARENT, end=5: the element template = cmds [3,5)) [5]id.Guid
///   (0x102, 64b) [6]id.TypeId (0x102, 64b) [7]id.Name (0x107 FName) [8]CharacterCustomization
///   (0x202 = a STRUCT-BULK leaf: the WHOLE FCharacterCustomizationSaveData as ONE value!)
///   [9]bForceHideHeldItems(0x103). The wire ORDS = the walker's per-visit counter:
///   1/2 = the bools, 3 = the AppearanceIDs parent (one slot), 4/5/6 = the id's
///   Guid/TypeId/Name, 7 = THE WHOLE CharacterCustomization struct, 8 = bForceHide.
///
///   sub_44E4A40 (the chain driver): [1 flag bit = the +32-discard gate][slot-51 varint =
///   the first ord] then the walker sub_44E6570 over [0, cmdCount-1) with counter=0; the
///   chain SUCCEEDS iff the walker's LAST ord read = 0. The v46 trace proved EVERY block's
///   initial chain consumes its ENTIRE payload (the ord-0 lands exactly at the limit in all
///   14 traced walks — the changelist loop then finds the reader at the limit = its clean
///   exit; the changelist records = the DELTA-bunch form, not the initial).
///   A leaf record = [value][slot-51 varint: the next ord]; the ords must climb with the
///   visit counter. LIVE-MEASURED leaf widths: 0x102 i64 = 64b, 0x103 bool = 1b, 0x104/0x105
///   = 32b, 0x106 = 8b, 0x008 object = 128b, 0x30A 3-double = 192b, 0x115 = 1b; the 0x107
///   FName and the 0x202 struct = VARIABLE (the struct = its full native serialization).
/// </summary>
public static class MorphBlockSynthesizer
{
    /// <summary>Build the content-block payload bits for the semantic appearance.</summary>
    public static byte[] Build(AppearanceCustomization c, out int bits)
    {
        Ue5BitWriter w = new(4096);

        // Chain A. THE 2026-10-19 RUNG-2: [flag 0][ord 4][the 64-bit guid][ord 7][the
        // CharacterCustomization STRUCT-BULK value][ord 0]. The v46 live trace proved the
        // ord-7 record = cmd 8 = the CC property (kind 0x202 = a struct-bulk leaf reading
        // the WHOLE FCharacterCustomizationSaveData as one native value) — and that every
        // traced block's initial chain consumes its ENTIRE payload (the ord-0 lands at
        // the limit). With GenuineStructBits set, the output = a bit-exact reconstruction
        // of the genuine 26950-bit payload: [81..26942) = the genuine struct value (the
        // fixture slice), the trailing [26942..26950) = the ord-0. The rung-3 target =
        // replacing these bits with the synthesized struct (the native member forms).
        // Without struct bits the chain = the 81-bit minimum (the guid record alone).
        WriteChainHead(w, 4);
        w.WriteUInt64(c.SharedAppearanceInfoGuid);
        if (c.GenerativeStruct)
        {
            // RUNG-3 (2026-11-20): the ord-7 struct value written by the M1 law (see
            // WriteStructValue) from the semantic model - no captured window involved.
            w.WriteSip(7);
            WriteStructValue(w, c);
            w.WriteSip(0);
        }
        else if (c.GenuineStructBits is { } structBits)
        {
            w.WriteSip(7);
            w.WriteBitWindow(structBits, 0, c.GenuineStructBitsLen);
            w.WriteSip(0);
        }
        else
        {
            w.WriteSip(0);
        }

        // The changelist-record emitters (the [slot-50 handle][slot-51 NumPayloadBits]
        // [payload] form) = the DELTA-bunch channel per the v46 trace (the INITIAL chain
        // consumes the whole payload).

        bits = w.BitPosition;
        return w.ToArray();
    }

    private static void WriteChainHead(Ue5BitWriter w, int firstOrd)
    {
        w.WriteBit(0);                 // the flag bit: no +32 discards after the ords
        w.WriteSip((ulong)firstOrd);
    }

    private static void WriteF32(Ue5BitWriter w, float v) =>
        w.WriteBits(unchecked((ulong)BitConverter.SingleToInt32Bits(v)), 32);

    // ==================== RUNG-3: THE M1 STRUCT LAW (2026-11-19/20) ====================
    // The ord-7 0x202 struct-bulk value of FCharacterCustomizationSaveData, decoded
    // end-to-end against the fresh Dumper-7 member order + the v31 in-memory dump of the
    // fixture character (authoritative record: Debugging/output/G3-header-law-2026-11-19.txt;
    // solvers Debugging/g3_header_{walk,dp,tail}.py). THE LAW, over the struct window
    // (fixture bits [81..26942), i.e. the window written here starts at member 1):
    //
    //   scalar      [1b presence][raw value if present]   u64 = 64b, f32 = 32b raw LE,
    //                                                     i32 = 32b
    //   RandomSeed  [1b presence][48 raw bits]            the one width exception
    //   array       [1b presence][u32 count][per element [1b element presence][native bits]]
    //   vis bools   [1b presence][1b value]               present form never observed
    //   sections    [1b presence][u32 count][count x ([u8 key][f64 X][f64 Y][f64 Z])]
    //                                                     200b/entry, NO per-entry flag
    //   morph map   [1b presence][u32 count][count x ([1b leading][u32 len incl NUL]
    //                                                     [chars NUL][i32 number][f32 weight])]
    //
    // PRESENCE = "the value OVERRIDES the client's template default" — NOT non-zeroness.
    // Fixture evidence: HeadHairContrast / FacialHairChinLength / FacialHairCheekLength /
    // FacialHairContrast / RacialHornsLength ride PRESENT-ZERO (pres 1 + 32 zero bits,
    // @529/@759/@792/@956/@1023) while ScleraShape/Eyebrows/HeadHair/FacialHairChin/
    // EyelashLength/RacialHorns/NailColor/NailOpacity ride PRESENCE 0 (@362-364/@659/@824/
    // @1021/@1055/@1056) — values identical (zero), presence decided by the template. In
    // the model: null = skip (client keeps its default), non-null (even 0.0/0) = override.
    // Array elements are the exception: element-presence = "element differs from all-zero"
    // (fixture blend[0] = {0,0,0} rides pres 0 @1973 while el1 @1974 rides pres 1).
    // Empty list -> array pres 0 (unobserved, documented assumption). The struct value
    // ends EXACTLY with the last member bit — the fixture's map entries end @26942 = the
    // window end; the trailing 8 bits [26942..26950) are the chain's ord-0, written by
    // Build, NOT part of this window. Gender/Race/Class are RepSkip: NEVER on the wire.
    // The 424b decal / 160b blend element forms keep the E-B round-9 native layout
    // (vtable+176 leaf serializer, 32-bit LE floats; decal[0] @1091 value-verbatim).

    /// <summary>Write the ord-7 struct value (the M1 law) for a semantic appearance.
    /// Field order = the FCharacterCustomizationSaveData declaration order of the LIVE
    /// struct (v31 dump; the stale Dumper-7 lacks the RacialHorns pair).</summary>
    public static void WriteStructValue(Ue5BitWriter w, AppearanceCustomization c)
    {
        WritePresU64(w, c.PresetGuid);
        w.WriteBit(c.RandomSeed is not null ? 1 : 0);
        if (c.RandomSeed is { } seed) w.WriteBits((ulong)(uint)seed, 48);   // u48 (u32 + u16 = 0)
        WritePresF32(w, c.SkinColorHue);
        WritePresF32(w, c.SkinColorPigmentation);
        WritePresF32(w, c.NormalDetailStrength01);
        WritePresF32(w, c.NormalDetailStrength02);
        WritePresI32(w, c.SkinSet);
        WritePresU64(w, c.EyeColor);
        WritePresU64(w, c.EyeShape);
        WritePresU64(w, c.ScleraShape);
        WritePresU64(w, c.Eyebrows);
        WritePresU64(w, c.HeadHair);
        WritePresU64(w, c.HeadHairRootColor);
        WritePresU64(w, c.HeadHairTipColor);
        WritePresF32(w, c.HeadHairLength);
        WritePresF32(w, c.HeadHairContrast);
        WritePresF32(w, c.HeadHairGradient);
        WritePresU64(w, c.FacialHairLip);
        WritePresU64(w, c.FacialHairChin);
        WritePresU64(w, c.FacialHairCheek);
        WritePresF32(w, c.FacialHairLipLength);
        WritePresF32(w, c.FacialHairChinLength);
        WritePresF32(w, c.FacialHairCheekLength);
        WritePresF32(w, c.EyelashLength);
        WritePresU64(w, c.FacialHairRootColor);
        WritePresU64(w, c.FacialHairTipColor);
        WritePresF32(w, c.FacialHairContrast);
        WritePresF32(w, c.FacialHairGradient);
        WritePresU64(w, c.RacialHorns);
        WritePresF32(w, c.RacialHornsLength);
        WritePresU64(w, c.NailColor);
        WritePresF32(w, c.NailOpacity);

        // TArray<FCharacterCustomizationDecalData> (pres @1057, count @1058, elements @1091/@1516).
        WriteDecalArray(w, c.Decals);
        // TArray<FCharacterDecalBlendGroup> (pres @1940, count @1941, elements @1973-pres/@1975).
        WriteBlendArray(w, c.DecalBlendGroups);

        // bIsHelmetVisible @2135 / bIsCapeVisible @2136: fixture both pres 0 (memory TRUE/
        // TRUE = the template default). The present-form value bit was never observed.
        w.WriteBit(c.HelmetVisible is not null ? 1 : 0);
        if (c.HelmetVisible is { } helmet) w.WriteBit(helmet ? 1 : 0);
        w.WriteBit(c.CapeVisible is not null ? 1 : 0);
        if (c.CapeVisible is { } cape) w.WriteBit(cape ? 1 : 0);

        // TMap<EFCharacterCustomizationBodySections, FVector> (pres @2137, count @2138 = 30,
        // entries @2170+200i, end @8170 exactly).
        WriteSectionsMap(w, c.SectionsValues);

        // TMap<FName, float> FaceMorphWeightMaps (pres @8170, count @8171 = 83, first
        // entry's leading bit @8203, entries end @26942 exactly).
        WriteMorphMap(w, c.FaceMorphWeightMaps);
    }

    private static void WritePresU64(Ue5BitWriter w, ulong? v)
    {
        if (v is null) { w.WriteBit(0); return; }
        w.WriteBit(1);
        w.WriteUInt64(v.Value);
    }

    private static void WritePresF32(Ue5BitWriter w, float? v)
    {
        if (v is null) { w.WriteBit(0); return; }
        w.WriteBit(1);
        WriteF32(w, v.Value);
    }

    private static void WritePresI32(Ue5BitWriter w, int? v)
    {
        if (v is null) { w.WriteBit(0); return; }
        w.WriteBit(1);
        w.WriteBits(unchecked((ulong)(uint)v.Value), 32);
    }

    // The M1 element-presence rule: an element rides pres 0 iff EVERY field is zero
    // (fixture blend[0] = {0,0,0} @1973). Records are reference types, so "the all-zero
    // element" is this constant, never `default` (null).
    private static readonly DecalData ZeroDecal = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    private static readonly DecalBlendGroup ZeroBlend = new(0, 0, 0);
    private static bool IsZero(DecalData d) => d.Equals(ZeroDecal);
    private static bool IsZero(DecalBlendGroup b) => b.Equals(ZeroBlend);

    /// <summary>sub_16D55F0 = [1b pres][u32 count] then per element [1b element-presence]
    /// + the inner FStructProperty's vtable+176 native serializer (424-bit flat decal,
    /// 32-bit LE floats; E-B round 9 + the M1 fixture tiling @1090..1515).</summary>
    private static void WriteDecalArray(Ue5BitWriter w, List<DecalData> decals)
    {
        if (decals.Count == 0) { w.WriteBit(0); return; }
        w.WriteBit(1);
        w.WriteBits((uint)decals.Count, 32);
        foreach (DecalData d in decals)
        {
            bool present = !IsZero(d);                   // all-zero element rides pres 0
            w.WriteBit(present ? 1 : 0);
            if (!present) continue;
            w.WriteUInt64(d.Guid);
            WriteF32(w, d.Strength);
            WriteF32(w, d.ScaleU);
            WriteF32(w, d.ScaleV);
            w.WriteBits(d.SlotIndex, 8);
            w.WriteUInt64(d.MergeSectionMaterialBase);
            WriteF32(w, d.OffsetU);
            WriteF32(w, d.OffsetV);
            WriteF32(w, d.Angle);
            w.WriteUInt64(d.Color);
            WriteF32(w, d.Discoloration);
        }
    }

    /// <summary>The blends array under the same M1 array form (160-bit native elements;
    /// the fixture's all-zero blend[0] rides pres 0 — the rule this encodes).</summary>
    private static void WriteBlendArray(Ue5BitWriter w, List<DecalBlendGroup> blends)
    {
        if (blends.Count == 0) { w.WriteBit(0); return; }
        w.WriteBit(1);
        w.WriteBits((uint)blends.Count, 32);
        foreach (DecalBlendGroup b in blends)
        {
            bool present = !IsZero(b);
            w.WriteBit(present ? 1 : 0);
            if (!present) continue;
            w.WriteUInt64(b.DecalAppearanceGuid);
            w.WriteUInt64(b.ColorGuid);
            WriteF32(w, b.Intensity);
        }
    }

    /// <summary>SectionsValues: [1b pres][u32 count][count x ([u8 section key][f64 X]
    /// [f64 Y][f64 Z])] — 200b/entry, NO per-entry presence flag (keys 0..29 verified
    /// one-by-one against the fixture; entry 29 ends the region @8170 exactly).</summary>
    private static void WriteSectionsMap(Ue5BitWriter w, List<SectionValue> sections)
    {
        if (sections.Count == 0) { w.WriteBit(0); return; }
        w.WriteBit(1);
        w.WriteBits((uint)sections.Count, 32);
        foreach (SectionValue s in sections)
        {
            w.WriteBits((ulong)s.Section, 8);
            w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(s.X)));
            w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(s.Y)));
            w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(s.Z)));
        }
    }

    /// <summary>FaceMorphWeightMaps: [1b pres][u32 count][count x ([1b leading][u32 len
    /// incl NUL][chars NUL][i32 number][f32 weight])]. The leading bit is 0 for all 83
    /// fixture entries (meaning unobserved — the writer emits 0, the reader asserts 0).
    /// NO trailing per-entry bit: the old "trailing 1b" was the NEXT entry's leading bit.</summary>
    private static void WriteMorphMap(Ue5BitWriter w, List<FaceMorphWeight> morphs)
    {
        if (morphs.Count == 0) { w.WriteBit(0); return; }
        w.WriteBit(1);
        w.WriteBits((uint)morphs.Count, 32);
        foreach (FaceMorphWeight m in morphs)
        {
            w.WriteBit(0);
            byte[] chars = [.. System.Text.Encoding.ASCII.GetBytes(m.Name), 0];
            w.WriteBits((uint)chars.Length, 32);
            foreach (byte ch in chars) w.WriteBits(ch, 8);
            w.WriteBits(unchecked((ulong)(uint)m.Number), 32);
            WriteF32(w, m.Weight);
        }
    }

    /// <summary>The ch19 morph block's sub-object guid (0x9DCCB2 "Character Appearance").</summary>
    public const ulong MorphBlockSubObj = 10341554;

    /// <summary>
    /// The ch19 BaseCharacterInfo block's capture-form sub-object guid (0x9DCCA4 - the
    /// r17 "RandomChar" 337b block; the emitter remaps it onto the per-spawn pawn's
    /// block.BaseCharacterInfo AFTER this patch runs).
    /// </summary>
    public const ulong BaseCharacterInfoSubObj = 10341540;

    /// <summary>
    /// RUNG-2: the genuine morph block's ord-7 struct value, sliced out of the captured
    /// region-955 content. The v46 live trace proved the block payload =
    /// [flag 0][ord 4][the guid 64b][ord 7][THE WHOLE FCharacterCustomizationSaveData as
    /// one 0x202 bulk-leaf value][ord 0], with the ord-0 ending exactly at the payload
    /// limit — so the struct window = [after the ord-7 varint .. payloadBits-8). The
    /// returned buffer + len feed AppearanceCustomization.GenuineStructBits.
    /// </summary>
    public static byte[] ExtractGenuineStructBits(out int len)
    {
        byte[] region = AppearanceChainRegionProbe.Content;
        int regionBits = AppearanceChainRegionProbe.ContentBits;
        Ue5BitReader r = new(region, regionBits);
        r.SetBunchEnd(regionBits);
        r.Position = 487;
        int payloadBits = -1;
        while (r.Position < regionBits)
        {
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == MorphBlockSubObj)
            {
                payloadBits = nb.Value.PayloadBits;
                if (nb.Value.PayloadBytes is not { } payload) break;
                int BitAt(int p) => (payload[p >> 3] >> (p & 7)) & 1;
                int SipLen(int p)
                {
                    int n = 0;
                    while (n < 64 && p + n + 8 <= payloadBits)
                    {
                        if ((BitAt(p + n) & 1) == 0) return n + 8;
                        n += 8;
                    }
                    return 8;
                }
                // [flag 1][SIP ord4][guid 64][SIP ord7] — then the struct value.
                int structStart = 1 + SipLen(1) + 64 + SipLen(1 + SipLen(1) + 64);
                int structEnd = payloadBits - 8;      // the trailing ord-0 chunk
                len = structEnd - structStart;
                byte[] window = new byte[(len + 7) / 8];
                for (int i = 0; i < len; i++)
                {
                    if (BitAt(structStart + i) != 0) window[i >> 3] |= (byte)(1 << (i & 7));
                }
                return window;
            }
        }
        throw new InvalidOperationException("the morph block was not found in the region content");
    }

    /// <summary>
    /// E-C wiring: replace the morph block's payload inside a captured region-955 content
    /// stream (the emitter's verbatim bytes) with a synthesized payload — the block-level
    /// splice. The block stream starts after the 487-bit SNA. The block's
    /// [start..start+ConsumedBits) extent comes from the reader; the payload = its last
    /// PayloadBits; the header's NumPayloadBits SIP = the chunks immediately before the
    /// payload (the terminator chunk has bit0=0, the preceding ones bit0=1). The rebuild:
    /// [prefix][the new SIP][the new payload][the stream tail].
    /// </summary>
    public static byte[] ReplaceMorphBlockPayload(byte[] content, int contentBits,
        byte[] newPayload, int newBits, out int newContentBits)
    {
        Ue5BitReader r = new(content, contentBits);
        r.SetBunchEnd(contentBits);
        r.Position = 487;                       // the SNA precedes the block stream
        int start = -1, consumed = 0, payloadBits = 0;
        while (r.Position < contentBits)
        {
            int s = r.Position;
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == MorphBlockSubObj)
            {
                start = s;
                consumed = nb.Value.ConsumedBits;
                payloadBits = nb.Value.PayloadBits;
                break;
            }
        }
        if (start < 0)
        {
            throw new InvalidOperationException("the morph block was not found in the region content");
        }
        int payloadStart = start + consumed - payloadBits;

        // The old SIP length: try each candidate width ending at payloadStart and accept
        // the one whose chunks decode back to the known PayloadBits (the terminator chunk
        // has bit0 = 0). A bare backward bit0-scan overshoots when the byte before the SIP
        // happens to have bit0 = 1 (it ate 8 guid bits in the first wiring test).
        int BitAt(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;
        int ByteAt(byte[] d, int pos)
        {
            int v = 0;
            for (int i = 0; i < 8; i++) v |= BitAt(d, pos + i) << i;
            return v;
        }
        int sipLen = 0;
        for (int len = 8; len <= 64; len += 8)
        {
            if (payloadStart - len < start) break;
            ulong v = 0;
            int shift = 0;
            for (int q = 0; q < len / 8; q++)
            {
                v |= (ulong)(ByteAt(content, payloadStart - len + 8 * q) >> 1) << shift;
                shift += 7;
            }
            if (v == (ulong)payloadBits) { sipLen = len; break; }
        }
        if (sipLen == 0)
        {
            throw new InvalidOperationException("the morph block's NumPayloadBits SIP did not decode");
        }

        Ue5BitWriter w = new(content.Length + 1024);
        for (int i = 0; i < payloadStart - sipLen; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        w.WriteSip((ulong)newBits);
        for (int i = 0; i < newBits; i++) w.WriteBit((newPayload[i >> 3] >> (i & 7)) & 1);
        for (int i = start + consumed; i < contentBits; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        newContentBits = w.BitPosition;
        return w.ToArray();
    }

    /// <summary>
    /// 2026-10-20 (round 24): the region-955 BaseCharacterInfo block (SubGuid
    /// 0x9DCCA4, the r17 "RandomChar" 337b block) carries the CAPTURED player's name as
    /// a raw-archive FString field [i32 len incl NUL][len bytes], MEASURED at the
    /// block's payload offset +169 (region bit 1153; the first 169 payload bits are other
    /// fields). The 2026-10-20 live run proved the client's nameplate displays THIS
    /// field - the session showed "RandomChar" while the PC's Name property delta
    /// (NameUpdateBunch) carried the configured name - so the emulated session must
    /// patch it to the spawn profile's CharacterName. Same block-walk + SIP-back-decode
    /// surgery as <see cref="ReplaceMorphBlockPayload"/>, one level deeper: the field is
    /// located by scanning the block's payload for the exact captured pattern
    /// [i32 11]["RandomChar\0], then replaced by the new [len][bytes] form; the payload
    /// tail shifts and the block's NumPayloadBits SIP re-encodes. On ANY mismatch (the
    /// block missing, the pattern absent, the SIP not decoding) the content returns
    /// UNCHANGED with patched=false instead of throwing, so a moved anchor degrades to
    /// the verbatim captured name rather than killing the spawn.
    /// </summary>
    public static byte[] ReplaceCharacterName(byte[] content, int contentBits, string name,
        out int newContentBits, out bool patched)
    {
        patched = false;
        newContentBits = contentBits;
        Ue5BitReader r = new(content, contentBits);
        r.SetBunchEnd(contentBits);
        r.Position = 487;                       // the SNA precedes the block stream
        int start = -1, consumed = 0, payloadBits = 0;
        while (r.Position < contentBits)
        {
            int s = r.Position;
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == BaseCharacterInfoSubObj)
            {
                start = s;
                consumed = nb.Value.ConsumedBits;
                payloadBits = nb.Value.PayloadBits;
                break;
            }
        }
        if (start < 0) { return content; }

        int payloadStart = start + consumed - payloadBits;

        // The name field: the raw-archive FString [i32 11]["RandomChar\0] (120 bits),
        // MEASURED at payload+169 in the captured region (region bit 1153 - the r17
        // pin; the first 169 payload bits are other fields). Locate it by scanning the
        // block's payload for the exact captured pattern rather than assuming a field
        // position - the anchor is the pattern itself, so a moved field means "no
        // patch", never a corrupting write.
        byte[] want = new byte[4 + 11];
        want[0] = 11;
        System.Text.Encoding.ASCII.GetBytes("RandomChar\0").AsSpan().CopyTo(want.AsSpan(4));
        int fieldBit = -1;
        for (int shift = payloadStart; shift + 120 <= payloadStart + payloadBits; shift++)
        {
            bool match = true;
            for (int i = 0; i < 120; i++)
            {
                if (((want[i >> 3] >> (i & 7)) & 1) != ((content[(shift + i) >> 3] >> ((shift + i) & 7)) & 1))
                {
                    match = false;
                    break;
                }
            }
            if (match) { fieldBit = shift; break; }
        }
        if (fieldBit < 0) { return content; }
        const int oldNameBits = 32 + 11 * 8;     // the matched [i32 11]["RandomChar\0] width

        // The old SIP length: the same verified candidate-width back-decode as
        // ReplaceMorphBlockPayload (the terminator chunk has bit0 = 0).
        int BitAt(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;
        int ByteAt(byte[] d, int pos)
        {
            int v = 0;
            for (int i = 0; i < 8; i++) v |= BitAt(d, pos + i) << i;
            return v;
        }
        int sipLen = 0;
        for (int len = 8; len <= 64; len += 8)
        {
            if (payloadStart - len < start) break;
            ulong v = 0;
            int shift = 0;
            for (int q = 0; q < len / 8; q++)
            {
                v |= (ulong)(ByteAt(content, payloadStart - len + 8 * q) >> 1) << shift;
                shift += 7;
            }
            if (v == (ulong)payloadBits) { sipLen = len; break; }
        }
        if (sipLen == 0) { return content; }

        // The rebuild: [stream prefix][the re-encoded block SIP][the payload head up to
        // the name field][the new FString][the payload tail after the old field][the
        // stream tail after the block].
        byte[] nameAscii = System.Text.Encoding.ASCII.GetBytes(name);
        int newLen = nameAscii.Length + 1;      // incl the NUL
        int newNameBits = 32 + newLen * 8;
        int newPayloadBits = payloadBits - oldNameBits + newNameBits;
        int headBits = fieldBit - payloadStart;
        int tailBits = payloadBits - headBits - oldNameBits;
        Ue5BitWriter w = new(content.Length + 1024);
        for (int i = 0; i < payloadStart - sipLen; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        w.WriteSip((ulong)newPayloadBits);
        w.WriteBitWindow(content, payloadStart, headBits);
        w.WriteUInt32((uint)newLen);
        foreach (byte b in nameAscii) { w.WriteUInt8(b); }
        w.WriteUInt8(0);                       // the NUL terminator
        w.WriteBitWindow(content, fieldBit + oldNameBits, tailBits);
        for (int i = start + consumed; i < contentBits; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        patched = true;
        newContentBits = w.BitPosition;
        return w.ToArray();
    }

    /// <summary>
    /// The reader twin: parses a payload written by <see cref="Build"/> (the flag=0, all-
    /// ords-reachable subset of the receiver grammar — exactly what we emit). Returns the
    /// semantic model; throws FormatException on any structural surprise, so the round-
    /// trip tests and the future live parity gates fail loudly rather than half-parse.
    /// </summary>
    public static AppearanceCustomization Parse(byte[] data, int bits)
    {
        Ue5BitReader r = new(data, bits);
        AppearanceCustomization c = new();

        while (r.Position < bits)
        {
            if (r.ReadBit() != 0)
            {
                throw new FormatException($"flag=1 chain @{r.Position - 1}: the synthesizer never emits the +32 discard mode");
            }
            int firstOrd = ReadSip32(ref r);
            if (firstOrd == 0) continue;                    // the terminating empty chain
            int ord = firstOrd;
            while (ord != 0)
            {
                switch (ord)
                {
                    case 4:
                        // 2026-10-18c: the ord-4 record = the 64-bit guid ONLY (the live
                        // walker read the next ord at bit 73 = 9+64).
                        c.SharedAppearanceInfoGuid = r.ReadUInt64();
                        break;
                    case 7:
                        // 2026-10-19: the ord-7 record = the WHOLE CharacterCustomization
                        // struct as one 0x202 bulk value. Its interior grammar = the rung-3
                        // target; for now take the raw window (everything after this ord
                        // read except the trailing ord-0 chunk) — only valid when the ord-7
                        // record is the chain's last (which is the only form Build emits).
                        int ord7Len = bits - r.Position - 8;
                        if (ord7Len < 0) throw new FormatException($"ord-7 struct window negative @{r.Position}");
                        byte[] blob = new byte[(ord7Len + 7) / 8];
                        for (int i = 0; i < ord7Len; i++)
                        {
                            if ((int)r.ReadBits(1) != 0) blob[i >> 3] |= (byte)(1 << (i & 7));
                        }
                        c.GenuineStructBits = blob;
                        c.GenuineStructBitsLen = ord7Len;
                        break;
                    default:
                        // The retired per-member ord arms (6..43, one ord per struct member)
                        // were part of the REFUTED 43-slot model — the members live INSIDE
                        // the ord-7 struct value (the M1 law: WriteStructValue/ReadStructValue).
                        throw new FormatException($"unexpected ord {ord} @{r.Position} (the ords 1/2/3/5/8 are never emitted by Build)");
                }
                ord = ReadSip32(ref r);
            }
        }
        return c;
    }

    private static int ReadSip32(ref Ue5BitReader r)
    {
        ulong? v = r.ReadSip();
        if (v is null)
        {
            throw new FormatException($"SIP varint read failed @{r.Position}");
        }
        return checked((int)v.Value);
    }

    /// <summary>The reader twin of <see cref="WriteStructValue"/> (the M1 law): parses a
    /// struct window (the ord-7 value bits, e.g. the fixture's [81..26942)) into the
    /// semantic model. Throws FormatException on any structural surprise and on any
    /// under/over-consumption, so a law regression fails loudly. An element that rides
    /// pres 0 comes back as the all-zero record (the writer's element rule re-skips it),
    /// and a skipped scalar comes back null (= "client keeps the template default").</summary>
    public static AppearanceCustomization ReadStructValue(byte[] data, int bits)
    {
        Ue5BitReader r = new(data, bits);
        AppearanceCustomization c = new();

        c.PresetGuid = ReadPresU64(ref r);
        if (r.ReadBit() != 0) c.RandomSeed = unchecked((int)(uint)r.ReadBits(48));
        c.SkinColorHue = ReadPresF32(ref r);
        c.SkinColorPigmentation = ReadPresF32(ref r);
        c.NormalDetailStrength01 = ReadPresF32(ref r);
        c.NormalDetailStrength02 = ReadPresF32(ref r);
        c.SkinSet = ReadPresI32(ref r);
        c.EyeColor = ReadPresU64(ref r);
        c.EyeShape = ReadPresU64(ref r);
        c.ScleraShape = ReadPresU64(ref r);
        c.Eyebrows = ReadPresU64(ref r);
        c.HeadHair = ReadPresU64(ref r);
        c.HeadHairRootColor = ReadPresU64(ref r);
        c.HeadHairTipColor = ReadPresU64(ref r);
        c.HeadHairLength = ReadPresF32(ref r);
        c.HeadHairContrast = ReadPresF32(ref r);
        c.HeadHairGradient = ReadPresF32(ref r);
        c.FacialHairLip = ReadPresU64(ref r);
        c.FacialHairChin = ReadPresU64(ref r);
        c.FacialHairCheek = ReadPresU64(ref r);
        c.FacialHairLipLength = ReadPresF32(ref r);
        c.FacialHairChinLength = ReadPresF32(ref r);
        c.FacialHairCheekLength = ReadPresF32(ref r);
        c.EyelashLength = ReadPresF32(ref r);
        c.FacialHairRootColor = ReadPresU64(ref r);
        c.FacialHairTipColor = ReadPresU64(ref r);
        c.FacialHairContrast = ReadPresF32(ref r);
        c.FacialHairGradient = ReadPresF32(ref r);
        c.RacialHorns = ReadPresU64(ref r);
        c.RacialHornsLength = ReadPresF32(ref r);
        c.NailColor = ReadPresU64(ref r);
        c.NailOpacity = ReadPresF32(ref r);

        ReadDecalArray(ref r, c, bits);
        ReadBlendArray(ref r, c, bits);

        if (r.ReadBit() != 0) c.HelmetVisible = r.ReadBit() != 0;
        if (r.ReadBit() != 0) c.CapeVisible = r.ReadBit() != 0;

        // TMap sections: [pres][u32 count][count x 200b].
        if (r.ReadBit() != 0)
        {
            int count = ReadCheckedCount(ref r, bits, 200, "SectionsValues");
            for (int i = 0; i < count; i++)
            {
                int section = (int)r.ReadBits(8);
                c.SectionsValues.Add(new SectionValue(section,
                    BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64())),
                    BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64())),
                    BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64()))));
            }
        }

        // TMap<FName, float> FaceMorphWeightMaps: [pres][u32 count][count x ([1b leading]
        // [u32 len incl NUL][chars NUL][i32 number][f32 weight])]. Min per entry =
        // 1 + 32 + 8 + 32 + 32 = 105 bits.
        if (r.ReadBit() != 0)
        {
            int count = ReadCheckedCount(ref r, bits, 105, "FaceMorphWeightMaps");
            for (int i = 0; i < count; i++)
            {
                int leading = (int)r.ReadBit();
                if (leading != 0)
                {
                    throw new FormatException($"morph map entry {i} leading bit = 1 @{r.Position - 1} (unobserved; the 83 fixture entries are all 0)");
                }
                int len = checked((int)r.ReadBits(32));
                if (len < 1 || (bits - r.Position) / 8 < len)
                {
                    throw new FormatException($"morph map entry {i} string length {len} out of range @{r.Position}");
                }
                var name = new System.Text.StringBuilder();
                for (int k = 0; k < len; k++)
                {
                    byte ch = (byte)r.ReadBits(8);
                    if (ch != 0) name.Append((char)ch);
                    else if (k != len - 1) throw new FormatException($"embedded NUL in morph name pair {i}");
                }
                int number = unchecked((int)r.ReadBits(32));
                float weight = ReadF32(ref r);
                c.FaceMorphWeightMaps.Add(new FaceMorphWeight(name.ToString(), number, weight));
            }
        }

        if (r.Position != bits)
        {
            throw new FormatException($"struct window under-consumed: reader at {r.Position}, window is {bits} bits");
        }
        return c;
    }

    private static int ReadCheckedCount(ref Ue5BitReader r, int bits, int minEntryBits, string what)
    {
        long count = (long)r.ReadBits(32);
        long remaining = bits - r.Position;
        if (count < 0 || count * minEntryBits > remaining)
        {
            throw new FormatException($"{what} count {count} impossible with {remaining} bits left @{r.Position}");
        }
        return (int)count;
    }

    private static ulong? ReadPresU64(ref Ue5BitReader r) => r.ReadBit() != 0 ? r.ReadUInt64() : null;
    private static float? ReadPresF32(ref Ue5BitReader r) => r.ReadBit() != 0 ? ReadF32(ref r) : null;
    private static int? ReadPresI32(ref Ue5BitReader r) => r.ReadBit() != 0 ? unchecked((int)r.ReadBits(32)) : null;

    private static void ReadDecalArray(ref Ue5BitReader r, AppearanceCustomization c, int bits)
    {
        if (r.ReadBit() == 0) return;
        int count = ReadCheckedCount(ref r, bits, 425, "Decals");
        for (int i = 0; i < count; i++)
        {
            if (r.ReadBit() == 0)
            {
                c.Decals.Add(ZeroDecal);                  // skipped element = all-zero
                continue;
            }
            c.Decals.Add(new DecalData(
                r.ReadUInt64(), ReadF32(ref r), ReadF32(ref r), ReadF32(ref r), (byte)r.ReadBits(8),
                r.ReadUInt64(), ReadF32(ref r), ReadF32(ref r), ReadF32(ref r), r.ReadUInt64(), ReadF32(ref r)));
        }
    }

    private static void ReadBlendArray(ref Ue5BitReader r, AppearanceCustomization c, int bits)
    {
        if (r.ReadBit() == 0) return;
        int count = ReadCheckedCount(ref r, bits, 161, "DecalBlendGroups");
        for (int i = 0; i < count; i++)
        {
            if (r.ReadBit() == 0)
            {
                c.DecalBlendGroups.Add(ZeroBlend);
                continue;
            }
            c.DecalBlendGroups.Add(new DecalBlendGroup(r.ReadUInt64(), r.ReadUInt64(), ReadF32(ref r)));
        }
    }

    // unchecked: a negative float's raw bits (e.g. the fixture's -0.30656 gradient =
    // 0xBE9CEFBB) exceed int.MaxValue and would throw under `checked`.
    private static float ReadF32(ref Ue5BitReader r) =>
        BitConverter.Int32BitsToSingle(unchecked((int)r.ReadBits(32)));
}
