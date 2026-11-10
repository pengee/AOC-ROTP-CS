using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// G4 r71: the QuestConsumerComponent sparse (fresh-character, zero-write) block and the FTUE
/// Component block header must parse back through the production <see cref="ContentBlockReader"/>
/// with exact consumption - the reader-side oracle. The captured QC block carried payload 11,925
/// (wB, [h3:11905]) / 24,361 (wA, [h2][h3][h4]) of the captured character's quest state; the
/// fresh-character emission keeps the registration header (the client instantiates + replicates
/// the component, CreateReplicator path) and writes nothing: CDO-empty state, the honest truth.
/// </summary>
public class QuestComponentEmitterTests
{
    private const ulong QcObj = 0x1234_5678_9ABC_0001UL, FtueObj = 0x1234_5678_9ABC_0002UL;
    private const uint Srv = 60, Rnd = 0xAABBCCDD;

    [Fact]
    public void QuestConsumerSparseBlock_ParsesBack_ExactConsumption()
    {
        var w = new Ue5BitWriter(256);
        QuestComponentEmitter.WriteQuestConsumerBlock(w, QcObj, Srv, Rnd);
        int total = w.BitPosition;
        byte[] buf = w.RawBytes.ToArray();

        var r = new Ue5BitReader(buf, total);
        r.SetBunchEnd(total);
        ContentBlockReader.ContentBlock? blk =
            ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);

        Assert.NotNull(blk);
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, blk.Value.Type);
        Assert.Equal(QcObj, blk.Value.SubGuid.ObjectId);
        Assert.Equal(Srv, blk.Value.SubGuid.ServerId);
        Assert.Equal(Rnd, blk.Value.SubGuid.Randomizer);
        Assert.True(blk.Value.StablyNamed);
        Assert.Equal(0, blk.Value.PayloadBits);
        Assert.Equal(139, total);            // 2 + 128 + 1 + SIP(0)=8
        Assert.Equal(total, r.Position);     // flush
    }

    [Fact]
    public void FtueComponentHeader_ParsesBack_StablyNamedWithPayloadBits()
    {
        // header + a stand-in payload (production appends the kept captured 329b region).
        var w = new Ue5BitWriter(512);
        QuestComponentEmitter.WriteFtueComponentHeader(w, FtueObj, Srv, Rnd, 329);
        for (int i = 0; i < 329; i++) { w.WriteBit((i * 7 + 3) & 1); }
        int total = w.BitPosition;
        byte[] buf = w.RawBytes.ToArray();

        var r = new Ue5BitReader(buf, total);
        r.SetBunchEnd(total);
        ContentBlockReader.ContentBlock? blk =
            ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);

        Assert.NotNull(blk);
        Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, blk.Value.Type);
        Assert.Equal(FtueObj, blk.Value.SubGuid.ObjectId);
        Assert.True(blk.Value.StablyNamed);
        Assert.Equal(329, blk.Value.PayloadBits);
        Assert.Equal(147, total - blk.Value.PayloadBits);   // captured header size: 2 + 128 + 1 + SIP(329)=16
        Assert.Equal(total, blk.Value.ConsumedBits);        // whole block, exact consumption
        Assert.Equal(total, r.Position);
    }
}
