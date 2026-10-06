using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// The CharacterAppearanceComponent morph-weight payload (P2, 2026-10-05).
    ///
    /// Option-2 synthetic table: the VALUES decoded from the genuine capture's appearance
    /// open (region#49, ch19 chSeq 955-958, 29350 bits; Debugging/output/p2_appearance_morphs.txt)
    /// - zero captured bytes. The capture character's face weights, emitted for every spawned
    /// pawn until the per-character RawProfileBytes mapping (M4) lands.
    ///
    /// Entry wire grammar (decode-pinned, validated across 80+ consecutive entries):
    ///   [u32 len][name bytes + NUL][u32 0][f32 weight][1 bit 0]
    ///   = 32 + 8*len + 65 bits per entry (exactly 249 bits for an 18-char name,
    ///   confirming the 2026-08-10 model). Array = [u32 count][entries].
    /// </summary>
    public static class AppearanceMorphTable
    {
        /// <summary>One decoded morph weight (name, weight). w1 = 0.0 and the trailing bit = 0
        /// for every entry in the capture, so they are emitted as constants.</summary>
        public readonly record struct MorphEntry(string Name, float Weight);

        /// <summary>The capture character's face morph weights (83 entries; the capture's
        /// "RandomChar" head entry wraps a numeric zone that is not part of the simple entry
        /// grammar and is omitted from v1).</summary>
        public static readonly MorphEntry[] Entries =
        [
            new("Nose_Bridge_Hooked", 0f),
            new("Temples_Sharp", 1f),
            new("Temples_Width", -0.7f),
            new("Cheekbone_UpDown", 0.74f),
            new("Cheekbone_Protrusion", 1f),
            new("Cheeks_Fat", 0.052f),
            new("Dimple_Right", 0f),
            new("Jaw_Corners_UpDown", 0.442f),
            new("Jaw_Corners_InOut", 0.572f),
            new("Jaw_Sharpness", 0.071f),
            new("Chin_UpDown", 0.279f),
            new("Chin_Wide", 0.16f),
            new("Chin_Pointy", 0.59f),
            new("Chin_Jutt", 0.455f),
            new("Chin_Cleft", 1f),
            new("Jowls", 0f),
            new("Snear_Right", 0.71f),
            new("Snear_Left", 0.13f),
            new("Lips_Corners_Pinch", 0.472f),
            new("Lips_Top_Thickness", 0.845f),
            new("Lips_Bottom_Thickness", 1f),
            new("Lips_Top_Outer", 0.383f),
            new("Lips_Bottom_Outer", 0.344f),
            new("Lips_Top_Middle", 0f),
            new("Lips_Bottom_Middle", 0.225f),
            new("Lips_Top_Shape", 0.563f),
            new("Lips_Bottom_Shape", 0.907f),
            new("Lips_Top_Puff", 0f),
            new("Lips_Bottom_Puff", 0f),
            new("Eyebrows_Pinch", 1f),
            new("Eyebrows_Forward", 0.396f),
            new("Eyebrows_Inside_UpDown", -1f),
            new("Eyebrows_Middle_UpDown", 0.588f),
            new("Eyebrows_Outside_UpDown", -1f),
            new("Eyebrows_Cocked_Right", 0.39f),
            new("Eyebrows_Cocked_Left", 0.997f),
            new("Eyes_UpDown_OuterCorners", 0.477f),
            new("Eyes_UpDown_InnerCorners", 0.702f),
            new("Eyes_EyelidThickness", -1f),
            new("Eyes_Sag", 1f),
            new("Nose_Scale", 0.182f),
            new("Nose_Forward", 0.65f),
            new("Nose_BridgeWidth", -0.111f),
            new("Nose_Bridge_Sharp", 1f),
            new("Nose_Bridge_Hump", 0.485f),
            new("Nose_Tip_Wide", 0.51f),
            new("Nose_Tip_Narrow", 0.753f),
            new("Nose_Tip_Sharp", 0.31f),
            new("Nose_Tip_UpDown", 0.166f),
            new("Nose_Tip_Bulge", 0f),
            new("Nose_Tip_Snarl", 0.279f),
            new("Nose_NaselFold", 0f),
            new("Ears_Scale", 0.51f),
            new("Ears_Out", 0.36f),
            new("Ears_Rotate", 0.51f),
            new("Ears_Round", 0.29f),
            new("Ears_Tips_Out", 0.43f),
            new("Ears_Tip_Pointy", 0.53f),
            new("Ears_Tips_UpDown", 0.74f),
            new("Ears_Middle_Pointy", 0.39f),
            new("Ears_Lobe", 0.58f),
            new("Dimple_Left", 0f),
            new("Nose_Tip_Height", 0.48f),
            new("Eyes_TopLid_InsideCorner", 0.681f),
            new("Eyes_TopLid_Middle", 0.6f),
            new("Eyes_TopLid_OutsideCorner", 0.48f),
            new("Eyes_BottomLid_OutsideCorner", 0.071f),
            new("Eyes_BottomLid_Middle", 0.344f),
            new("Eyes_BottomLid_InsideCorner", 0.822f),
            new("Lips_TopEdgeOut", 0f),
            new("Lips_BottomEdgeOut", 0f),
            new("Nose_UpDown", 0.36f),
            new("Jaw_Corners_ForwardBack", 0.69f),
            new("Philtrum", 0.445f),
            new("FaceWidth", 0.64f),
            new("Racial", 0.77f),
            new("Racial", 0.63f),
            new("Racial", 0.31f),
            new("Eyebrows_Thickness", 1f),
            new("Eyebrows_Shape1", 0f),
            new("Nose_Broken_Left", 0.469f),
            new("Nose_Broken_Right", 0f),
        ];

        /// <summary>Bit length of one entry: [u32 len][name+NUL][u32 0][f32 weight][1 bit].</summary>
        public static int EntryBits(string name) => 32 + 8 * (name.Length + 1) + 32 + 32 + 1;

        /// <summary>Total bit length of the morph payload: [u32 count] + the entries.</summary>
        public static int PayloadBits
        {
            get
            {
                int bits = 32;
                foreach (MorphEntry e in Entries)
                {
                    bits += EntryBits(e.Name);
                }
                return bits;
            }
        }

        /// <summary>
        /// Write the morph payload: [u32 count][entries: [u32 len][name+NUL][u32 0]
        /// [f32 weight][1 bit 0]]. LSB-first bit order throughout (Ue5BitWriter).
        /// </summary>
        public static void Write(Ue5BitWriter w)
        {
            w.WriteUInt32((uint)Entries.Length);
            foreach (MorphEntry e in Entries)
            {
                byte[] nameBytes = System.Text.Encoding.ASCII.GetBytes(e.Name + "\0");
                w.WriteUInt32((uint)nameBytes.Length);
                foreach (byte b in nameBytes)
                {
                    w.WriteUInt8(b);
                }
                w.WriteUInt32(0);          // the FName instance number (0 for every entry)
                w.WriteUInt32(BitConverter.SingleToUInt32Bits(e.Weight));
                w.WriteBit(0);             // the entry's trailing bit (0 for every entry)
            }
        }
    }
}
