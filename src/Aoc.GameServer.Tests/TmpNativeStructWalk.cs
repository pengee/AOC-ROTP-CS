// Tmp diagnostic (round 26, rung-3): walk the GENUINE morph-struct bits (the ord-7
// 0x202 bulk value, ExtractGenuineStructBits) with the SDK's FCharacterCustomizationSaveData
// declaration order, to pin the FULL native grammar against the fixture before writing the
// rung-3 serializer: the 30 scalars, the decal TArray ([u32 count][424b native each]), the
// blend TArray ([u32 count][160b each]), the bit-packed zone (bIsHelmetVisible/bIsCapeVisible/
// Gender/Race/Class at the SDK's 0xE0-0xE2), the FaceMorphWeightMaps TMap, the SectionsValues
// TMap - and whether the walk consumes EXACTLY the genuine 26,861-bit slice.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpNativeStructWalk(ITestOutputHelper output)
    {
        [Fact]
        public void Walk_The_Genuine_Struct_Bits()
        {
            byte[] bits = MorphBlockSynthesizer.ExtractGenuineStructBits(out int len);
            output.WriteLine($"genuine struct slice: {len} bits ({bits.Length}B)");

            Ue5BitReader r = new(bits, len);
            r.SetBunchEnd(len);

            long preset = (long)r.ReadBits(64);
            int seed = (int)r.ReadBits(32);
            float hue = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float pig = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float nd1 = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float nd2 = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            int skinSet = (int)r.ReadBits(32);
            long eyeColor = (long)r.ReadBits(64);
            long eyeShape = (long)r.ReadBits(64);
            long sclera = (long)r.ReadBits(64);
            long brows = (long)r.ReadBits(64);
            long headHair = (long)r.ReadBits(64);
            long hairRoot = (long)r.ReadBits(64);
            long hairTip = (long)r.ReadBits(64);
            float hairLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float hairCon = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float hairGrad = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            output.WriteLine($"PresetGuid=0x{preset:X} RandomSeed={seed} Hue={hue:0.###} Pig={pig:0.###} ND={nd1:0.###},{nd2:0.###} SkinSet={skinSet} Eye=0x{eyeColor:X}/0x{eyeShape:X} Sclera=0x{sclera:X} Brows=0x{brows:X} Hair=0x{headHair:X} R/T=0x{hairRoot:X}/0x{hairTip:X} Len/Con/Grad={hairLen:0.###}/{hairCon:0.###}/{hairGrad:0.###} <<bit {r.Position}");
            long fhLip = (long)r.ReadBits(64);
            long fhChin = (long)r.ReadBits(64);
            long fhCheek = (long)r.ReadBits(64);
            float lipLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float chinLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float cheekLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float lash = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            long fhRoot = (long)r.ReadBits(64);
            long fhTip = (long)r.ReadBits(64);
            float fhCon = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            float fhGrad = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            long nail = (long)r.ReadBits(64);
            float nailOp = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            output.WriteLine($"FH=0x{fhLip:X}/0x{fhChin:X}/0x{fhCheek:X} lens={lipLen:0.###}/{chinLen:0.###}/{cheekLen:0.###} lash={lash:0.###} FHRT=0x{fhRoot:X}/0x{fhTip:X} con/grad={fhCon:0.###}/{fhGrad:0.###} Nail=0x{nail:X} op={nailOp:0.###} <<bit {r.Position}");

            uint decalCount = (uint)r.ReadBits(32);
            output.WriteLine($"DecalData count={decalCount} (at bit {r.Position})");
            for (int i = 0; i < decalCount && i < 64; i++)
            {
                // The 424-bit native decal (E-B round 9 form): 11 32-bit fields + 2 guids? The
                // WriteDecals form: guid 64b + 10 x f32/i32 - print the first 2 raw to sanity-check.
                long guid = (long)r.ReadBits(64);
                float strength = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                float su = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                float sv = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                int slot = (int)r.ReadBits(32);
                long merge = (long)r.ReadBits(64);
                float ou = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                float ov = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                float ang = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                long color = (long)r.ReadBits(64);
                float disc = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                if (i < 3)
                {
                    output.WriteLine($"  decal[{i}] guid=0x{guid:X} str={strength:0.###} scale=({su:0.###},{sv:0.###}) slot={slot} merge=0x{merge:X} off=({ou:0.###},{ov:0.###}) ang={ang:0.###} color=0x{color:X} disc={disc:0.###}");
                }
            }

            uint blendCount = (uint)r.ReadBits(32);
            output.WriteLine($"DecalBlendGroups count={blendCount} (at bit {r.Position})");
            for (int i = 0; i < blendCount && i < 64; i++)
            {
                long dg = (long)r.ReadBits(64);
                long cg = (long)r.ReadBits(64);
                float inten = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                if (i < 3) { output.WriteLine($"  blend[{i}] decal=0x{dg:X} color=0x{cg:X} intensity={inten:0.###}"); }
            }

            // The bit-packed zone (the SDK's 0xE0-0xE2 gap): print the next 32 raw bits,
            // then try the 12-bit read [helmet 1][cape 1][gender 1][race 4][class 5].
            int zoneAt = r.Position;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 32; i++) { sb.Append((int)r.ReadBit()); }
            output.WriteLine($"zone raw bits @{zoneAt}: {sb}");
            r.Position = zoneAt;
            int helmet = r.ReadBit();
            int cape = r.ReadBit();
            int gender = r.ReadBit();
            int race = (int)r.ReadBits(4);
            int cls = (int)r.ReadBits(5);
            output.WriteLine($"zone try: helmet={helmet} cape={cape} gender={gender} race={race} class={cls} (ends at bit {r.Position})");
            ulong? morphCount = r.ReadSip();
            output.WriteLine($"FaceMorphWeightMaps count (SIP right after the zone) = {morphCount} (at bit {r.Position})");
            if (morphCount is > 0 and <= 200)
            {
                int m0 = r.Position;
                int nameLen = (int)r.ReadBits(32);
                byte[] name = new byte[Math.Max(0, nameLen - 1)];
                for (int i = 0; i < name.Length * 8; i++) { if (r.ReadBit() != 0) { name[i >> 3] |= (byte)(1 << (i & 7)); } }
                int number = (int)r.ReadBits(32);
                float weight = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                int pad = r.ReadBit();
                output.WriteLine($"  morph[0]: len={nameLen} name='{System.Text.Encoding.ASCII.GetString(name)}' number={number} weight={weight:0.###} pad={pad} (pair form ends at {r.Position})");
                // Skip the rest, then the sections map.
                int pairBits = r.Position - m0;
                r.Position = m0 + (int)(morphCount ?? 0) * pairBits;
                ulong? sectionCount = r.ReadSip();
                output.WriteLine($"SectionsValues count (SIP at {r.Position - (sectionCount is null ? 0 : 0)}) = {sectionCount} (at bit {r.Position})");
                if (sectionCount is > 0 and <= 64)
                {
                    int sec = (int)r.ReadBits(5);
                    double x = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                    double y = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                    double z = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                    output.WriteLine($"  section[0]: idx={sec} v=({x:0.####},{y:0.####},{z:0.####}) (pair ends at {r.Position})");
                    int secPair = 5 + 192;
                    r.Position = r.Position - secPair + (int)(sectionCount ?? 0) * secPair;
                }
            }
            output.WriteLine($"walk consumed {r.Position} of {len} bits ({(r.Position == len ? "EXACT END" : "residual " + (len - r.Position) + "b")})");
        }
    }
}
