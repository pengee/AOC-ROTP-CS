// G3c WRAPPER TESTS (r105, 2026-11-20) - the generative ch19 region-955 wrapper.
//  W1: the capture-form swap - Build(ForCaptureForm(), "RandomChar", the rung-2 payload)
//      must be BIT-IDENTICAL to AppearanceChainRegionProbe.Content (the gate-OFF baseline,
//      ELEVEN-SWAP style; the writer spec is only allowed to ship on this evidence).
//  W2: the session-form walk - with minted block ids, the output must walk clean through
//      ContentBlockReader in the exact 10-block order with the RIGHT triples (incl the bind
//      block), and the SNA must read as our pawn + the static archetype/level + the transform.
//  W3: name-length variation (short/long) - the SIPs recompute, the walk stays exact and
//      the BaseCharacterInfo FString carries the profile name (replaces the r24 name patch).
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class Ch19WrapperEmitterTests
{
    private static byte[] Rung2MorphPayload(out int bits)
    {
        // G5 (r106): the genuine payload = the M1 law pipeline over the oracle window (the
        // raw-passthrough rung-2 model retired; law reader+writer bit-exactness is the crux
        // MorphStructLawTests pins).
        byte[] window = OracleMorph.ExtractGenuineStructBits(out int structLen);
        AppearanceCustomization rung2 = MorphBlockSynthesizer.ReadStructValue(window, structLen);
        rung2.SharedAppearanceInfoGuid = 0x5429E4D51CE60000;
        rung2.GenerativeStruct = true;
        return MorphBlockSynthesizer.Build(rung2, out bits);
    }

    [Fact]
    public void W1_Capture_Form_Swap_Is_Bit_Identical_To_The_Probe()
    {
        byte[] morph = Rung2MorphPayload(out int morphBits);
        byte[] built = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForCaptureForm(), "RandomChar",
            morph, morphBits, includeBind: false, out int bits);
        Assert.Equal(AppearanceChainRegionProbe.ContentBits, bits);
        int mismatch = -1;
        for (int i = 0; i < bits; i++)
        {
            int a = (built[i >> 3] >> (i & 7)) & 1;
            int b = (AppearanceChainRegionProbe.Content[i >> 3] >> (i & 7)) & 1;
            if (a != b) { mismatch = i; break; }
        }
        Assert.True(mismatch < 0, $"bit mismatch at {mismatch} (block boundary near " +
            $"{(mismatch < 505 ? "SNA/root" : mismatch < 837 ? "root" : mismatch < 1321 ? "BCI" : "later")})");
    }

    private static PlayerNetGuidBlock SessionBlock() => new()
    {
        PlayerController = 20000001, PlayerState = 20000002, Pawn = 20000003,
        BaseCharacterInfo = 20000004, CombatComponent = 20000005, Appearance = 20000006,
        AlignmentComponent = 20000007, AbilityComponent = 20000008, StatsComponent = 20000009,
        BackpackComponent = 20000010, EquipmentComponent = 20000011, QuestStorageComponent = 20000012,
    };

    [Fact]
    public void W2_Session_Form_Walks_Exact_With_Minted_Triples()
    {
        PlayerNetGuidBlock block = SessionBlock();
        byte[] morph = Rung2MorphPayload(out int morphBits);
        byte[] c = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            "boonthug", morph, morphBits, includeBind: true, out int bits);

        Ue5BitReader r = new(c, bits);
        r.SetBunchEnd(bits);
        var sna = Aoc.GameServer.Replay.SpawnHeaderReader.ReadSerializeNewActor(ref r);
        Assert.Equal(487, r.Position);
        Assert.Equal(block.Pawn, sna.Actor.ObjectId);
        Assert.Equal(SpawnEmitters.RandomHash(block.Pawn), sna.Actor.Randomizer);
        Assert.Equal(Ch19WrapperEmitter.PawnArchetypeObj, sna.Archetype.ObjectId);
        Assert.Equal(Ch19WrapperEmitter.PersistentLevelObj, sna.Level.ObjectId);
        Assert.True(Aoc.GameServer.Replay.SpawnHeaderReader.IsValidSpawnHeader(sna));

        List<ContentBlockReader.ContentBlock> blocks = new();
        while (r.Position < bits)
        {
            var b = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);
            Assert.NotNull(b);
            Assert.False(b!.Value.HardOverflow);
            blocks.Add(b.Value);
        }
        Assert.Equal(bits, r.Position);
        Assert.Equal(10, blocks.Count);   // root, BCI, Combat, 5 markers, bind, morph

        Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocks[0].Type);
        Assert.Equal(block.BaseCharacterInfo, blocks[1].SubGuid.ObjectId);
        Assert.Equal(SpawnEmitters.RandomHash(block.BaseCharacterInfo), blocks[1].SubGuid.Randomizer);
        Assert.Equal(block.CombatComponent, blocks[2].SubGuid.ObjectId);
        Assert.Equal(block.BackpackComponent, blocks[4].SubGuid.ObjectId);
        Assert.Equal(block.EquipmentComponent, blocks[5].SubGuid.ObjectId);
        Assert.Equal(block.QuestStorageComponent, blocks[6].SubGuid.ObjectId);
        Assert.Equal(10341544UL, blocks[3].SubGuid.ObjectId);          // OwnerInfo: identity form
        Assert.Equal(10341552UL, blocks[7].SubGuid.ObjectId);          // Reward: identity form
        Assert.Equal(10341556UL, blocks[8].SubGuid.ObjectId);          // the bind (never remapped)
        Assert.Equal(ResourceStorageBind.ClientClassObjId, blocks[8].ClassGuid.ObjectId);
        Assert.Equal(block.Appearance, blocks[9].SubGuid.ObjectId);
        Assert.Equal(morphBits, blocks[9].PayloadBits);
    }

    [Theory]
    [InlineData("Z")]
    [InlineData("Boonthegreat")]
    [InlineData("a_very_long_character_name_12345")]
    public void W3_Name_Variation_Walks_And_Carries_The_Name(string name)
    {
        PlayerNetGuidBlock block = SessionBlock();
        byte[] morph = Rung2MorphPayload(out int morphBits);
        byte[] c = Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForSession(block, genStorage: true),
            name, morph, morphBits, includeBind: true, out int bits);

        Ue5BitReader r = new(c, bits);
        r.SetBunchEnd(bits);
        r.Position = 487;
        ContentBlockReader.ContentBlock? b;
        do { b = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
        while (b is not null && b.Value.SubGuid.ObjectId != block.BaseCharacterInfo);
        Assert.NotNull(b);
        // chain 1 + 4x40 guid + 8 + [32 len + 8*(len+1)] name + 8 + 32 + 8 = 249 + 8*(len+1)
        Assert.Equal(249 + 8 * (name.Length + 1), b!.Value.PayloadBits);

        // the FString anchor: [i32 len = name+1][ascii+NUL] must appear inside the payload window
        byte[] pattern = new byte[4 + name.Length + 1];
        pattern[0] = (byte)(name.Length + 1);
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(pattern, 4);
        int pStart = b.Value.StartBit + b.Value.ConsumedBits - b.Value.PayloadBits;
        bool found = false;
        for (int s = pStart; s + pattern.Length * 8 <= pStart + b.Value.PayloadBits && !found; s++)
        {
            found = true;
            for (int i = 0; i < pattern.Length * 8; i++)
            {
                int bit = (pattern[i >> 3] >> (i & 7)) & 1;
                int got = (c[(s + i) >> 3] >> ((s + i) & 7)) & 1;
                if (bit != got) { found = false; break; }
            }
        }
        Assert.True(found, $"name FString '{name}' not found in the BCI payload");
        Assert.Equal(bits, r.RemainingBunchBits + r.Position);
    }
}
