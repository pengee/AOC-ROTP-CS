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
    // The ords of the scalar members in declaration order, with their wire kinds.
    private static readonly (int Ord, string Name, string Kind)[] Scalars =
    [
        (6,  nameof(AppearanceCustomization.PresetGuid), "i64"),
        (7,  nameof(AppearanceCustomization.RandomSeed), "i32"),
        (8,  nameof(AppearanceCustomization.SkinColorHue), "f"),
        (9,  nameof(AppearanceCustomization.SkinColorPigmentation), "f"),
        (10, nameof(AppearanceCustomization.NormalDetailStrength01), "f"),
        (11, nameof(AppearanceCustomization.NormalDetailStrength02), "f"),
        (12, nameof(AppearanceCustomization.SkinSet), "i32"),
        (13, nameof(AppearanceCustomization.EyeColor), "i64"),
        (14, nameof(AppearanceCustomization.EyeShape), "i64"),
        (15, nameof(AppearanceCustomization.ScleraShape), "i64"),
        (16, nameof(AppearanceCustomization.Eyebrows), "i64"),
        (17, nameof(AppearanceCustomization.HeadHair), "i64"),
        (18, nameof(AppearanceCustomization.HeadHairRootColor), "i64"),
        (19, nameof(AppearanceCustomization.HeadHairTipColor), "i64"),
        (20, nameof(AppearanceCustomization.HeadHairLength), "f"),
        (21, nameof(AppearanceCustomization.HeadHairContrast), "f"),
        (22, nameof(AppearanceCustomization.HeadHairGradient), "f"),
        (23, nameof(AppearanceCustomization.FacialHairLip), "i64"),
        (24, nameof(AppearanceCustomization.FacialHairChin), "i64"),
        (25, nameof(AppearanceCustomization.FacialHairCheek), "i64"),
        (26, nameof(AppearanceCustomization.FacialHairLipLength), "f"),
        (27, nameof(AppearanceCustomization.FacialHairChinLength), "f"),
        (28, nameof(AppearanceCustomization.FacialHairCheekLength), "f"),
        (29, nameof(AppearanceCustomization.EyelashLength), "f"),
        (30, nameof(AppearanceCustomization.FacialHairRootColor), "i64"),
        (31, nameof(AppearanceCustomization.FacialHairTipColor), "i64"),
        (32, nameof(AppearanceCustomization.FacialHairContrast), "f"),
        (33, nameof(AppearanceCustomization.FacialHairGradient), "f"),
        (34, nameof(AppearanceCustomization.NailColor), "i64"),
        (35, nameof(AppearanceCustomization.NailOpacity), "f"),
    ];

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
        if (c.GenuineStructBits is { } structBits)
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
        // consumes the whole payload); the tail writers (WriteDecals/WriteBlends/
        // WriteFaceMorphs/WriteSections) stay for the rung-3 struct synth.

        bits = w.BitPosition;
        return w.ToArray();
    }

    private static void WriteChainHead(Ue5BitWriter w, int firstOrd)
    {
        w.WriteBit(0);                 // the flag bit: no +32 discards after the ords
        w.WriteSip((ulong)firstOrd);
    }

    private static void WriteScalarValue(Ue5BitWriter w, string kind, object value)
    {
        switch (kind)
        {
            case "i64":
                // The nullable members box as ulong?/int?/float? — Convert handles any of them.
                w.WriteUInt64(Convert.ToUInt64(value, System.Globalization.CultureInfo.InvariantCulture));
                break;
            case "i32":
                w.WriteBits(unchecked((ulong)Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)), 32);
                break;
            // The chain-form float = 64 raw bits: the double reinterpreted (the vtable+200
            // 8-byte reader; fixture-confirmed by the sane scalar doubles).
            case "f":
                w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits((double)(float)value)));
                break;
            default:
                throw new NotSupportedException(kind);
        }
    }

    /// <summary>The ord-36 value: sub_16D55F0 = [raw u32 count] then per element the
    /// inner FStructProperty's vtable+176 native serializer — the 424-bit flat decal
    /// with 32-bit LE floats (E-B round 9, value-confirmed).</summary>
    private static void WriteDecals(Ue5BitWriter w, List<DecalData> decals)
    {
        w.WriteUInt32((uint)decals.Count);
        foreach (DecalData d in decals)
        {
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

    /// <summary>The ord-37 value: [u32 count][160-bit native blends].</summary>
    private static void WriteBlends(Ue5BitWriter w, List<DecalBlendGroup> blends)
    {
        w.WriteUInt32((uint)blends.Count);
        foreach (DecalBlendGroup b in blends)
        {
            w.WriteUInt64(b.DecalAppearanceGuid);
            w.WriteUInt64(b.ColorGuid);
            WriteF32(w, b.Intensity);
        }
    }

    private static void WriteF32(Ue5BitWriter w, float v) =>
        w.WriteBits(unchecked((ulong)BitConverter.SingleToInt32Bits(v)), 32);

    /// <summary>The ord-41 value: the fixture-extent-validated TMap<FName, float>
    /// form: [SIP count][per pair [i32 len incl. NUL][chars][NUL][i32 number][i32 weight][1 pad]].</summary>
    private static void WriteFaceMorphs(Ue5BitWriter w, List<FaceMorphWeight> morphs)
    {
        w.WriteSip((ulong)morphs.Count);
        foreach (FaceMorphWeight m in morphs)
        {
            byte[] chars = [.. System.Text.Encoding.ASCII.GetBytes(m.Name), 0];
            w.WriteBits((ulong)chars.Length, 32);
            foreach (byte ch in chars) w.WriteBits(ch, 8);
            w.WriteBits((ulong)(uint)m.Number, 32);
            WriteF32(w, m.Weight);
            w.WriteBit(0);
        }
    }

    /// <summary>The ord-42 value: [SIP count][per pair [5-bit section enum][three 64-bit
    /// doubles]] — the FVector = the three-double data-kind (sub_44E6B90 case 0xA..0x12).</summary>
    private static void WriteSections(Ue5BitWriter w, List<SectionValue> sections)
    {
        w.WriteSip((ulong)sections.Count);
        foreach (SectionValue s in sections)
        {
            w.WriteBits((ulong)s.Section, 5);
            w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(s.X)));
            w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(s.Y)));
            w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(s.Z)));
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
                    case 36: ReadDecals(ref r, c); break;
                    case 37: ReadBlends(ref r, c); break;
                    case 38: c.Gender = (int)r.ReadBits(1); break;
                    case 39: c.Race = (int)r.ReadBits(4); break;
                    case 40: c.Class = (int)r.ReadBits(5); break;
                    case 41: ReadFaceMorphs(ref r, c); break;
                    case 42: ReadSections(ref r, c); break;
                    case 43: c.ForceHideHeldItems = r.ReadBit() != 0; break;
                    case >= 6 and <= 35 and not 7: ReadScalar(ref r, c, ord); break;
                    default:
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

    private static void ReadScalar(ref Ue5BitReader r, AppearanceCustomization c, int ord)
    {
        var (_, Name, Kind) = Scalars[ord - 6];
        // The arms must be explicitly object: with bare nullable numeric arms C# infers
        // float? as the best common type (ulong→float and int→float are implicit numeric
        // conversions) and silently converts every value to a float.
        object v = Kind switch
        {
            "i64" => (object)r.ReadUInt64(),
            "i32" => (object)unchecked((int)r.ReadBits(32)),
            "f" => (object)(float)BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64())),
            _ => throw new NotSupportedException(Kind),
        };
        typeof(AppearanceCustomization).GetField(Name)!.SetValue(c, v);
    }

    private static void ReadDecals(ref Ue5BitReader r, AppearanceCustomization c)
    {
        int count = checked((int)r.ReadBits(32));
        for (int i = 0; i < count; i++)
        {
            c.Decals.Add(new DecalData(
                r.ReadUInt64(), ReadF32(ref r), ReadF32(ref r), ReadF32(ref r), (byte)r.ReadBits(8),
                r.ReadUInt64(), ReadF32(ref r), ReadF32(ref r), ReadF32(ref r), r.ReadUInt64(), ReadF32(ref r)));
        }
    }

    private static void ReadBlends(ref Ue5BitReader r, AppearanceCustomization c)
    {
        int count = checked((int)r.ReadBits(32));
        for (int i = 0; i < count; i++)
        {
            c.DecalBlendGroups.Add(new DecalBlendGroup(r.ReadUInt64(), r.ReadUInt64(), ReadF32(ref r)));
        }
    }

    private static float ReadF32(ref Ue5BitReader r) =>
        BitConverter.Int32BitsToSingle(checked((int)r.ReadBits(32)));

    private static void ReadFaceMorphs(ref Ue5BitReader r, AppearanceCustomization c)
    {
        int count = ReadSip32(ref r);
        for (int i = 0; i < count; i++)
        {
            int len = checked((int)r.ReadBits(32));
            var name = new System.Text.StringBuilder();
            for (int k = 0; k < len; k++)
            {
                byte ch = (byte)r.ReadBits(8);
                if (ch != 0) name.Append((char)ch);
                else if (k != len - 1) throw new FormatException($"embedded NUL in morph name pair {i}");
            }
            int number = checked((int)r.ReadBits(32));
            float weight = ReadF32(ref r);
            int pad = (int)r.ReadBit();
            if (pad != 0) throw new FormatException($"nonzero pad bit in morph pair {i}");
            c.FaceMorphWeightMaps.Add(new FaceMorphWeight(name.ToString(), number, weight));
        }
    }

    private static void ReadSections(ref Ue5BitReader r, AppearanceCustomization c)
    {
        int count = ReadSip32(ref r);
        for (int i = 0; i < count; i++)
        {
            int section = (int)r.ReadBits(5);
            c.SectionsValues.Add(new SectionValue(section,
                BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64())),
                BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64())),
                BitConverter.Int64BitsToDouble(unchecked((long)r.ReadUInt64()))));
        }
    }
}
