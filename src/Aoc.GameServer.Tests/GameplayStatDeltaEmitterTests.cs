// r111f G2-3 TESTS: the GENERATIVE per-cast stat-effect pulse (GameplayStatDeltaEmitter).
// The r70 arbitration pattern: walk the emitted bunch EXACTLY with the production client-side
// readers (PacketParser header + ContentBlockReader with the real raw-128 SerializeObject model)
// and re-parse the payload with the pinned G2-3 window grammar (Ch77GameplayReplyLawTests.
// Payload_of_the_602_block_is_the_r90_property_stream_to_the_block_end). Also pins that the
// pulse targets THE SAME StatsComponent mint the r111 closer created (one guid = one client
// object) and holds the 7616-bit fragment cap.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Net;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class GameplayStatDeltaEmitterTests
{
    private const uint Srv = 42;          // arbitrary session server id (proves nothing is baked)
    private const ushort PulseSeq = 77;

    private static (byte[] Bunch, FIntrepidNetworkGUID Stats) BuildPulse()
    {
        var alloc = new NetGuidAllocator();
        PlayerNetGuidBlock block = alloc.AllocatePlayerBlock("p1");
        FIntrepidNetworkGUID stats = GameplayActorRegistry.StatsComponentGuid(block, Srv);
        byte[] bunch = GameplayStatDeltaEmitter.BuildCastPulseBunch(
            stats.ObjectId, stats.ServerId, stats.Randomizer, PulseSeq);
        return (bunch, stats);
    }

    [Fact]
    public void Pulse_Is_A_Plain_Reliable_Ch77_Bunch_With_Header_And_Content_Only()
    {
        (byte[] bunch, _) = BuildPulse();
        Ue5BitReader r = new(bunch, bunch.Length * 8);
        ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(b);
        Assert.Equal(77u, b!.Channel);
        Assert.True(b.IsReliable);
        Assert.False(b.IsControl);
        Assert.False(b.IsOpen);          // the window is ALREADY open (identity half G2-2)
        Assert.False(b.IsPartial);       // a plain content-block stream (r50 bunch-content law)
        Assert.False(b.HasPackageMapExports);
        Assert.Equal((uint)PulseSeq, b.CheckSequence);
        Assert.Equal(r.Position, b.DataStartBit);
        // THE 7616-BIT FRAGMENT CAP: one pulse is ~450 content bits - trivially inside.
        Assert.True(b.BunchDataBits <= 7616, $"pulse content {b.BunchDataBits} b");
        Assert.True(b.BunchDataBits > 0);
    }

    [Fact]
    public void Pulse_Content_Is_One_StatsComponent_Block_Whose_Stream_Walks_Exact_To_The_End()
    {
        (byte[] bunch, FIntrepidNetworkGUID stats) = BuildPulse();
        Ue5BitReader hr = new(bunch, bunch.Length * 8);
        ParsedBunch b = PacketParser.ParseBunchHeader(ref hr, bunch.Length * 8, enforceChannelCap: false)!;
        int contentEnd = b.DataStartBit + (int)b.BunchDataBits;

        Ue5BitReader r = new(bunch, bunch.Length * 8);
        r.SetBunchEnd(contentEnd);
        r.Position = b.DataStartBit;

        // the ONE block: our StatsComponent mint (the closer's object - same triple), dynamic
        // stably form, SIP'd property-stream payload (the fixture 602 block grammar).
        ContentBlockReader.ContentBlock? blk = ContentBlockReader.ReadBlock(ref r, capturePayload: true,
            forceUnconditionalGuid: true);
        Assert.True(blk.HasValue);
        Assert.False(blk!.Value.HardOverflow);
        Assert.Equal(stats.ObjectId, blk.Value.SubGuid.ObjectId);
        Assert.Equal(stats.ServerId, blk.Value.SubGuid.ServerId);
        Assert.Equal(stats.Randomizer, blk.Value.SubGuid.Randomizer);
        Assert.Equal(contentEnd, r.Position);              // the block = the WHOLE bunch content
        Assert.True(blk.Value.PayloadBits > 0);
        Assert.NotNull(blk.Value.PayloadBytes);

        // the payload: [SI(6, 24)][SIP][window] walking the pinned G2-3 window law.
        Ue5BitReader p = new(blk.Value.PayloadBytes!, blk.Value.PayloadBits);
        p.SetBunchEnd(blk.Value.PayloadBits);
        Assert.Equal(6u, p.ReadSerializeInt(GameplayStatDeltaEmitter.OrdinalBound));
        ulong windowBits = p.ReadSip()!.Value;
        Assert.Equal((ulong)(blk.Value.PayloadBits - p.Position), windowBits);   // entry = payload

        Assert.Equal(1, p.ReadBit());                      // THE LEADING WINDOW BIT
        Assert.Equal(GameplayStatDeltaEmitter.WindowAllocCount, p.ReadUInt32());
        Assert.Equal(0UL, p.ReadUInt64());                 // B + C
        Assert.Equal((uint)GameplayStatDeltaEmitter.CastPulseOps.Length, p.ReadUInt32());
        foreach ((uint key, ulong record, uint valueBits) in GameplayStatDeltaEmitter.CastPulseOps)
        {
            Assert.Equal(key, p.ReadUInt32());
            Assert.Equal(record, p.ReadUInt64());
            Assert.Equal(valueBits, p.ReadUInt32());
        }
        Assert.Equal(blk.Value.PayloadBits, p.Position);   // NO slack: stream ends flush
    }

    [Fact]
    public void Pulse_Pair_Is_Apply_Then_Remove_Net_Zero_At_The_Genuine_Keys()
    {
        // The transient-pulse semantics (PLAN G2-3 first cut): the genuine closer's own pair in
        // the genuine order - +1.0f at the APPLY record then -1.0f at the REMOVE record.
        (uint k0, ulong rec0, uint v0) = GameplayStatDeltaEmitter.CastPulseOps[0];
        (uint k1, ulong rec1, uint v1) = GameplayStatDeltaEmitter.CastPulseOps[1];
        Assert.Equal(24u, k0);
        Assert.Equal(0x5429E7C0562F018EUL, rec0);
        Assert.Equal(0x3F800000u, v0);                     // +1.0f
        Assert.Equal(25u, k1);
        Assert.Equal(0x5429E594439B0079UL, rec1);
        Assert.Equal(0xBF800000u, v1);                     // -1.0f
        Assert.Equal(v0 ^ 0x80000000u, v1);                // exact sign flip = net zero
    }
}
