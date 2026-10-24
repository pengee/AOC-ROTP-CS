// Round 24 (2026-10-20): the BaseCharacterInfo name patch. The region-955 content rides
// verbatim from the capture, so the captured player's name ("RandomChar") reached the
// live client and the nameplate displayed it (the 2026-10-20 in-world run) even though
// the PC's Name property delta carried the configured name. MorphBlockSynthesizer.
// ReplaceCharacterName rewrites the block's FIRST payload field - the raw-archive
// FString [i32 len incl NUL][len bytes] (the r17 anchor: the len at region bit 1153) -
// and re-encodes the block's NumPayloadBits SIP. Tests: the exact patch (the anchor
// decodes as pinned, the name lands, the tail shifts by the width delta, the downstream
// block walk stays aligned to the new region end), the patch-after-morph-splice order
// (the exact BuildChain sequencing with AOC_SYNTH_MORPH on), and the fail-safe skip (a
// corrupted anchor returns the content untouched).
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class CharacterNamePatchTests
    {
        private sealed record FoundBlock(int Start, ContentBlockReader.ContentBlock Block)
        {
            public int PayloadStart => Start + Block.ConsumedBits - Block.PayloadBits;
        }

        /// <summary>Walk the region's block stream (from the 487-bit SNA) and collect the
        /// blocks with their start positions; stops at the stream end or a bad read.</summary>
        private static List<FoundBlock> WalkBlocks(byte[] content, int contentBits, out int endPos)
        {
            List<FoundBlock> blocks = new();
            Ue5BitReader reader = new(content, contentBits);
            reader.SetBunchEnd(contentBits);
            // The region-955 SNA = 487 bits (the live-proven morph-splice anchor) - NOT
            // PawnV3BlockGenerator.SnaBits (680), which is the PAWN-channel SNA form.
            reader.Position = 487;
            while (reader.RemainingBunchBits > 1 && blocks.Count < 32)
            {
                int start = reader.Position;
                ContentBlockReader.ContentBlock? blk;
                try { blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, forceUnconditionalGuid: true); }
                catch { break; }
                if (blk is null) { break; }
                blocks.Add(new FoundBlock(start, blk.Value));
                if (blk.Value.HardOverflow) { break; }
            }
            endPos = reader.Position;
            return blocks;
        }

        /// <summary>Read the name FString field [i32 len incl NUL][len bytes] at the
        /// given bit position as (len, the chars without the NUL).</summary>
        private static (int Len, string Text) ReadNameField(byte[] content, int at, int contentBits)
        {
            Ue5BitReader r = new(content, contentBits);
            r.SetBunchEnd(contentBits);
            r.Position = at;
            int len = (int)r.ReadBits(32);
            byte[] bytes = new byte[Math.Clamp(len - 1, 0, 64)];
            for (int i = 0; i < bytes.Length * 8; i++)
            {
                if (r.ReadBit() != 0) { bytes[i >> 3] |= (byte)(1 << (i & 7)); }
            }
            return (len, System.Text.Encoding.ASCII.GetString(bytes));
        }

        // The measured field position: the r17 pin, confirmed by the round-24 dump - the
        // name FString sits at the BaseCharacterInfo block's payload offset +169 (region
        // bit 1153), preceded by 169 bits of other fields.
        private const int NameFieldPayloadOffset = 169;

        private static FoundBlock FindBaseCharacterInfo(List<FoundBlock> blocks)
            => blocks.First(b => b.Block.SubGuid.ObjectId == MorphBlockSynthesizer.BaseCharacterInfoSubObj);

        [Fact]
        public void Patch_Replaces_The_Captured_Name_And_Keeps_The_Block_Walk_Aligned()
        {
            byte[] original = AppearanceChainRegionProbe.Content;
            int originalBits = AppearanceChainRegionProbe.ContentBits;

            // The anchor is exactly the r17 pin: [i32 11]["RandomChar\0] at the
            // BaseCharacterInfo block's payload offset +169 (region bit 1153).
            List<FoundBlock> before = WalkBlocks(original, originalBits, out _);
            FoundBlock bci = FindBaseCharacterInfo(before);
            (int oldLen, string oldName) = ReadNameField(original, bci.PayloadStart + NameFieldPayloadOffset, originalBits);
            Assert.Equal(11, oldLen);
            Assert.Equal("RandomChar", oldName);

            byte[] patched = MorphBlockSynthesizer.ReplaceCharacterName(original, originalBits, "MyHero", out int newBits, out bool ok);
            Assert.True(ok);
            // "MyHero"+NUL (7 bytes) vs "RandomChar"+NUL (11 bytes): the region shrinks by 32 bits.
            Assert.Equal(originalBits - 32, newBits);

            // The new field decodes as the configured name, at the same head offset
            // (the 169 bits before the field do not move).
            List<FoundBlock> after = WalkBlocks(patched, newBits, out int walkEnd);
            FoundBlock patchedBci = FindBaseCharacterInfo(after);
            (int newLen, string newName) = ReadNameField(patched, patchedBci.PayloadStart + NameFieldPayloadOffset, newBits);
            Assert.Equal(7, newLen);
            Assert.Equal("MyHero", newName);

            // The block's SIP re-encoded to the shrunken payload, and the payload TAIL
            // (the fields after the name) shifted left by exactly 32 bits: the patched
            // stream's tail equals the original's, from field-end to payload-end.
            Assert.Equal(bci.Block.PayloadBits - 32, patchedBci.Block.PayloadBits);
            int patchedTailStart = patchedBci.PayloadStart + NameFieldPayloadOffset + 32 + 7 * 8;
            int originalTailStart = bci.PayloadStart + NameFieldPayloadOffset + 32 + 11 * 8;
            int tailCount = bci.Block.PayloadBits - NameFieldPayloadOffset - 32 - 11 * 8;
            for (int i = 0; i < tailCount; i++)
            {
                int expected = (original[(originalTailStart + i) >> 3] >> ((originalTailStart + i) & 7)) & 1;
                int actual = (patched[(patchedTailStart + i) >> 3] >> ((patchedTailStart + i) & 7)) & 1;
                Assert.True(expected == actual, $"payload tail mismatch at +{i} (bit {patchedTailStart + i})");
            }

            // The downstream walk stays aligned: the morph block (after the name block)
            // still parses with an unchanged payload, and the walk consumed exactly the
            // new region end.
            FoundBlock morph = after.First(b => b.Block.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj);
            Assert.Equal(before.First(b => b.Block.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj).Block.PayloadBits,
                morph.Block.PayloadBits);
            Assert.Equal(newBits, walkEnd);
        }

        [Fact]
        public void Patch_Runs_After_The_Morph_Splice_The_BuildChain_Order()
        {
            byte[] content = (byte[])AppearanceChainRegionProbe.Content.Clone();
            int bits = AppearanceChainRegionProbe.ContentBits;

            // The exact BuildChain sequencing with AOC_SYNTH_MORPH on: splice first, then
            // the name patch on the spliced stream.
            byte[] synthPayload = MorphBlockSynthesizer.Build(
                new AppearanceCustomization { SharedAppearanceInfoGuid = 0x5429E4D51CE60000 },
                out int synthBits);
            content = MorphBlockSynthesizer.ReplaceMorphBlockPayload(content, bits, synthPayload, synthBits, out bits);

            byte[] patched = MorphBlockSynthesizer.ReplaceCharacterName(content, bits, "MyHero", out int newBits, out bool ok);
            Assert.True(ok);
            Assert.Equal(bits - 32, newBits);

            // Both blocks survive in the final stream and the walk lands exactly on the end.
            List<FoundBlock> blocks = WalkBlocks(patched, newBits, out int walkEnd);
            FoundBlock bci = FindBaseCharacterInfo(blocks);
            (_, string name) = ReadNameField(patched, bci.PayloadStart + NameFieldPayloadOffset, newBits);
            Assert.Equal("MyHero", name);
            Assert.Contains(blocks, b => b.Block.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj);
            Assert.Equal(newBits, walkEnd);
        }

        [Fact]
        public void Patch_Skips_On_Any_Anchor_Mismatch()
        {
            byte[] corrupted = (byte[])AppearanceChainRegionProbe.Content.Clone();
            int bits = AppearanceChainRegionProbe.ContentBits;

            // Flip one bit inside the captured name's first char (inside the pattern, at
            // the measured field offset +169 + the 32-bit len).
            List<FoundBlock> before = WalkBlocks(corrupted, bits, out _);
            FoundBlock bci = FindBaseCharacterInfo(before);
            int nameBit = bci.PayloadStart + NameFieldPayloadOffset + 32;
            corrupted[nameBit >> 3] ^= (byte)(1 << (nameBit & 7));

            byte[] result = MorphBlockSynthesizer.ReplaceCharacterName(corrupted, bits, "MyHero", out int newBits, out bool ok);
            Assert.False(ok);
            Assert.Equal(bits, newBits);
            Assert.Same(corrupted, result);
        }
    }
}
