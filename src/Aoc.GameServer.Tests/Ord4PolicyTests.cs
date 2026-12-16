// r122g (2026-12-10): the ORD-4 POLICY tests - the base-body selector (morph block ord-4
// SharedAppearanceInfoId) now resolves OVERRIDE (AOC_ORD4_OVERRIDE) > RaceGenderOrd4[(race,gender)]
// > the captured constant. THE LAW UNDER TEST: unset + empty table = byte-identical r122f (the
// constant rides every model); the store model of a REAL row (the FemalVekMage CustomizationJson
// shape) is a MUTATION TARGET - the policy must rewrite it and only it. r124 W8b ADDS the PRESET
// POLICY (AOC_PRESET_OVERRIDE -> the struct's first presence slot, the W7g RGA-ref body lever):
// unset + json '0' = null = pres bit 0 (baseline); override wins over a nonzero json preset;
// the set value = the map-slot u64 RAW (no shift) and rides [1][64b] at the struct START -
// the header grows 1b -> 65b (net +64) with the remainder bit-identical, round-tripping
// through ReadStructValue. r126 W10 REPLACES the three r125 "ord-6 RGA lever" tests with two
// FORBIDDEN-SLOT pins: the envelope never writes anything between ord 4 and ord 7, and our walker
// rejects a [SIP 6] record outright (handle 6 = SharedAppearanceInfoId's FName member - the r125
// live law). Statics are restored in Dispose (serialized suite - xunit.runner.json).
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class Ord4PolicyTests : IDisposable
{
    private const ulong Captured = AppearanceStoreMapper.CapturedSharedAppearanceInfoGuid;   // 0x5429E4D51CE60000
    private const ulong FixtureChainA = 0x5429E4D3D50D0000;    // the capture's only Chain-A morph guid (r122g bit-level dig)
    private const ulong VekF = 0xDEADBEEF00000001;             // table probe value (real value pending the x64dbg readout)
    // r124: the GENUINE body ids - dbc fixture map 0x61AF485F567A slot 11 (VekF) / slot 10 (VekM),
    // stored u64s read RAW (byte-level dbc read 2026-12-12; the 0x62 family rides its low 16 bits,
    // like the wire-proven EyeColor 0x627151A35678 - the r122g "<<16" reading applied only to the
    // 5429-family ids whose stored low bits are 0).
    private const ulong VekFRgaRaw = 0x0000_62B1A4BF_56A8UL;
    private const ulong VekMRgaRaw = 0x0000_62BB12A2_56C1UL;

    public void Dispose()
    {
        AppearanceChainEmitter.Ord4Override = null;
        AppearanceChainEmitter.PresetOverride = null;
        AppearanceStoreMapper.RaceGenderOrd4.Clear();
    }

    private static AppearanceCustomization VekFemaleModel() =>
        AppearanceStoreMapper.FromJson("""
        { "presetGuid": "0", "randomSeed": 7, "gender": "Female", "race": "Vek", "class": "Mage",
          "skinColorHue": 0.5, "faceMorphWeightMaps": { "racial_1": 0.7 } }
        """);

    [Fact]
    public void Default_Policy_Keeps_The_Captured_Constant()
    {
        AppearanceCustomization c = VekFemaleModel();
        Assert.Equal(Captured, c.SharedAppearanceInfoGuid);       // the mapper seeds the constant
        AppearanceChainEmitter.ApplyOrd4Policy(c, "test");
        Assert.Equal(Captured, c.SharedAppearanceInfoGuid);       // empty table + no override = untouched (r122f identical)
    }

    [Fact]
    public void Table_Hit_Replaces_The_Constant_By_Race_And_Gender()
    {
        AppearanceStoreMapper.RaceGenderOrd4[(2, 1)] = VekF;      // Vek=2, Female=1
        AppearanceCustomization c = VekFemaleModel();
        AppearanceChainEmitter.ApplyOrd4Policy(c, "test");
        Assert.Equal(VekF, c.SharedAppearanceInfoGuid);
    }

    [Fact]
    public void Table_Miss_On_Other_Race_Keeps_Constant()
    {
        AppearanceStoreMapper.RaceGenderOrd4[(0, 0)] = FixtureChainA;   // Kaelar/Male only
        AppearanceCustomization c = VekFemaleModel();
        AppearanceChainEmitter.ApplyOrd4Policy(c, "test");
        Assert.Equal(Captured, c.SharedAppearanceInfoGuid);
    }

    [Fact]
    public void Override_Beats_The_Table()
    {
        AppearanceStoreMapper.RaceGenderOrd4[(2, 1)] = VekF;
        AppearanceChainEmitter.Ord4Override = FixtureChainA;
        AppearanceCustomization c = VekFemaleModel();
        AppearanceChainEmitter.ApplyOrd4Policy(c, "test");
        Assert.Equal(FixtureChainA, c.SharedAppearanceInfoGuid);
    }

    [Fact]
    public void JsonLess_Model_Has_Null_Race_Table_Miss_And_Keeps_Constant()
    {
        // The store-less default shape (race/gender null): the table cannot fire; the
        // constant stands. (The OVERRIDE path for this shape is covered by the precedence
        // test above - the policy keys the table on null-safe ints.)
        AppearanceStoreMapper.RaceGenderOrd4[(2, 1)] = VekF;
        AppearanceCustomization sparse = new()
        {
            SharedAppearanceInfoGuid = Captured,
            GenerativeStruct = true,
        };
        AppearanceChainEmitter.ApplyOrd4Policy(sparse, "test");
        Assert.Equal(Captured, sparse.SharedAppearanceInfoGuid);
    }

    [Fact]
    public void Policy_Mutates_Per_Model_Not_Any_Shared_Instance()
    {
        // The r122g fresh-instance law: two models from the same json are distinct objects -
        // rewriting one must leave a later one at the constant (the pre-r122g shared
        // DefaultAppearanceModel singleton would have leaked the first rewrite process-wide).
        AppearanceChainEmitter.Ord4Override = FixtureChainA;
        AppearanceCustomization a = VekFemaleModel();
        AppearanceChainEmitter.ApplyOrd4Policy(a, "a");
        AppearanceChainEmitter.Ord4Override = null;               // per the host's reset-on-build rule
        AppearanceCustomization b = VekFemaleModel();
        AppearanceChainEmitter.ApplyOrd4Policy(b, "b");
        Assert.Equal(FixtureChainA, a.SharedAppearanceInfoGuid);
        Assert.Equal(Captured, b.SharedAppearanceInfoGuid);
    }

    // ---- r124 W8b: the PRESET policy + the first-pres-slot wire shape (the W7g body lever) ----

    [Fact]
    public void Preset_Unset_Zero_Json_Keeps_Pres_Bit_Zero_Baseline()
    {
        AppearanceCustomization c = VekFemaleModel();      // json presetGuid "0" -> mapper 0-skip
        Assert.Null(c.PresetGuid);
        AppearanceChainEmitter.ApplyOrd4Policy(c, "test");
        Assert.Null(c.PresetGuid);                          // unset = untouched (byte-identical baseline)
        Ue5BitWriter w = new(4096);
        MorphBlockSynthesizer.WriteStructValue(w, c);
        Assert.Equal(0, w.ToArray()[0] & 1);                // struct bit 0 = the PresetGuid presence bit
    }

    [Fact]
    public void Preset_Override_Beats_Store_Json()
    {
        AppearanceCustomization c = AppearanceStoreMapper.FromJson("""
        { "presetGuid": "12345", "randomSeed": 7, "gender": "Female", "race": "Vek", "class": "Mage" }
        """);
        Assert.Equal(12345UL, c.PresetGuid);                // nonzero json flows through the mapper
        AppearanceChainEmitter.PresetOverride = VekFRgaRaw;
        AppearanceChainEmitter.ApplyOrd4Policy(c, "test");
        Assert.Equal(VekFRgaRaw, c.PresetGuid);             // OVERRIDE > STORE-JSON
    }

    [Fact]
    public void Preset_Override_Applies_To_JsonLess_Default_Model()
    {
        AppearanceCustomization sparse = new()
        {
            SharedAppearanceInfoGuid = Captured,
            GenerativeStruct = true,
        };
        Assert.Null(sparse.PresetGuid);
        AppearanceChainEmitter.PresetOverride = VekMRgaRaw;
        AppearanceChainEmitter.ApplyOrd4Policy(sparse, "test");
        Assert.Equal(VekMRgaRaw, sparse.PresetGuid);        // the default (json-less) path is covered too
    }

    [Fact]
    public void Preset_Set_Writes_65_Bits_At_Struct_Start_Rest_Bit_Identical()
    {
        Ue5BitWriter baseW = new(8192);
        MorphBlockSynthesizer.WriteStructValue(baseW, VekFemaleModel());    // pres 0 (baseline)

        AppearanceCustomization with = VekFemaleModel();
        with.PresetGuid = VekFRgaRaw;
        Ue5BitWriter setW = new(8192);
        MorphBlockSynthesizer.WriteStructValue(setW, with);                 // [1][u64][rest]

        // baseline header = [pres 0] (1 bit); set header = [pres 1][u64] (65 bits) -> net +64
        Assert.Equal(baseW.BitPosition + 64, setW.BitPosition);
        Ue5BitReader r = new(setW.ToArray(), setW.BitPosition);
        Assert.Equal(1, r.ReadBit());
        Assert.Equal(VekFRgaRaw, r.ReadUInt64());                           // RAW stored id, no shift
        byte[] baseBits = baseW.ToArray();
        byte[] setBits = setW.ToArray();
        for (int i = 1; i < baseW.BitPosition; i++)                         // skip base's 1-bit pres header
        {
            int a = (baseBits[i / 8] >> (i % 8)) & 1;
            int j = i + 64;                                                 // set header = 65 bits vs base 1
            int b = (setBits[j / 8] >> (j % 8)) & 1;
            Assert.Equal(a, b);                                             // remainder = baseline bits
        }

        AppearanceCustomization back = MorphBlockSynthesizer.ReadStructValue(setBits, setW.BitPosition);
        Assert.Equal(VekFRgaRaw, back.PresetGuid);                          // round-trips through the reader
        Assert.Equal(with.RandomSeed, back.RandomSeed);
        // (SharedAppearanceInfoGuid is NOT in the struct body - the [ord4][guid] envelope rides
        // outside ReadStructValue's window; its live-constant path is pinned by the wrapper tests.)
    }

    // ---- r126 W10: ord-6 is a FORBIDDEN slot (the r125/W6e LIVE post-mortem pins) ----

    [Fact]
    public void Envelope_Never_Emits_Ord6_Baseline_Shape_RoundTrips()
    {
        AppearanceCustomization c = VekFemaleModel();
        AppearanceChainEmitter.ApplyOrd4Policy(c, "test");              // no overrides
        byte[] payload = MorphBlockSynthesizer.Build(c, out int bits);
        // The r123 baseline envelope, restored by the r126 rollback: [flag 0][SIP 4][u64]
        // [SIP 7][struct][SIP 0] - NOTHING between ord 4 and ord 7. Wire handle 6 =
        // SharedAppearanceInfoId's third member (FName-typed, variable-width); RaceGenderAppearanceId
        // has NO cmd in the live table at all (the r125 ConnectionLost law).
        Ue5BitReader r = new(payload, bits);
        Assert.Equal(0, r.ReadBit());
        Assert.Equal(4u, r.ReadSip()!.Value);
        Assert.Equal(Captured, r.ReadUInt64());
        Assert.Equal(7u, r.ReadSip()!.Value);
        AppearanceCustomization back = MorphBlockSynthesizer.Parse(payload, bits);   // exact consumption
        Assert.Equal(Captured, back.SharedAppearanceInfoGuid);
    }

    [Fact]
    public void Parse_Rejects_Ord6_The_Fatal_SAII_Name_Slot()
    {
        // r125 LIVE LAW: [SIP 6][u64] aimed raw bits at SAII's FName leaf - the client's walk
        // errored the bunch ("BunchIsError - Property=SharedAppearanceInfoId, ... ReadHandle=6")
        // and closed the connection. Our walker must REFUSE such a chain, never misread it.
        Ue5BitWriter w = new(64);
        w.WriteBit(0);
        w.WriteSip(4);
        w.WriteUInt64(Captured);
        w.WriteSip(6);              // the fatal slot - must throw, not consume
        w.WriteUInt64(VekFRgaRaw);
        w.WriteSip(0);
        Assert.Throws<FormatException>(() => MorphBlockSynthesizer.Parse(w.ToArray(), w.BitPosition));
    }
}
