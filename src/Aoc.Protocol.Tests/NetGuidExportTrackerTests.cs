using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.Protocol.Tests;

/// <summary>
/// Tests for the Phase 2b NetGUID export tracker and the stateful ReadSubGuid rule it
/// enables in ContentBlockReader:
///   - small SIP value + tracker entry at that index  → exported GUID (resolved by index)
///   - SIP misread &gt; 65535                            → rewind, full 128-bit GUID, register
///   - otherwise                                       → flat small ObjectId (unchanged)
/// The bare &gt;65535 heuristic is preserved when no tracker is passed (legacy callers).
/// </summary>
public sealed class NetGuidExportTrackerTests
{
    private static ContentBlockReader.NetworkGuid Guid(ulong obj, uint serverId = 0, uint rnd = 0) =>
        new() { ObjectId = obj, ServerId = serverId, Randomizer = rnd };

    private static ContentBlockReader.ContentBlock? ReadFirstBlock(Ue5BitWriter w, NetGuidExportTracker? tracker, int channel)
    {
        var r = new Ue5BitReader(w.ToArray());
        return ContentBlockReader.ReadBlock(ref r, tracker: tracker, channel: channel);
    }

    // ─── tracker state machine ─────────────────────────────────

    [Fact]
    public void Register_IsIdempotent_AndChannelIsolated()
    {
        var t = new NetGuidExportTracker();
        var g1 = Guid(0x1111222233334444, serverId: 1, rnd: 2);

        Assert.Equal(0u, t.RegisterGuid(3, g1));
        Assert.Equal(0u, t.RegisterGuid(3, g1)); // idempotent re-export keeps index 0
        Assert.Equal(1, t.Count(3));

        Assert.True(t.TryGetByIndex(3, 0, out var got));
        Assert.Equal(g1.ObjectId, got.ObjectId);
        Assert.Equal(g1.ServerId, got.ServerId);
        Assert.Equal(g1.Randomizer, got.Randomizer);

        // Channel isolation: ch4 has its own index space.
        Assert.False(t.TryGetByIndex(4, 0, out _));
        Assert.False(t.IsKnown(4, g1.ObjectId));
        Assert.Equal(0, t.Count(4));
        Assert.Equal(0u, t.RegisterGuid(4, Guid(0xAAAA)));
        Assert.Equal(1, t.Count(3));
        Assert.Equal(1, t.Count(4));
        Assert.True(t.IsKnown(3, g1.ObjectId));
        Assert.True(t.TryGetByIndex(4, 0, out var other));
        Assert.Equal(0xAAAAUL, other.ObjectId);

        // Out-of-range and NULL-guard lookups.
        Assert.False(t.TryGetByIndex(3, 1, out _));
        Assert.False(t.IsKnown(3, 0xDEAD));
        Assert.Equal(0u, t.RegisterGuid(3, Guid(0))); // NULL never registered
        Assert.Equal(1, t.Count(3));
    }

    // ─── ReadSubGuid paths via ReadBlock ───────────────────────

    [Fact]
    public void SmallSipIndex_ResolvesToRegisteredExport()
    {
        var t = new NetGuidExportTracker();
        var known = Guid(0xCAFEBABE12345678, serverId: 99, rnd: 0xABCD);
        t.RegisterGuid(3, known);

        // [0][0] block whose sub-guid is SIP(0) — index 0 in ch3's export history.
        var w = new Ue5BitWriter(64);
        w.WriteBits(0b00, 2); // header
        w.WriteSip(0);        // export index 0
        w.WriteBit(0);        // stably=0
        w.WriteBit(0);        // bNew=0
        w.WriteBit(0);        // hasPayload=0

        var block = ReadFirstBlock(w, t, channel: 3);
        Assert.NotNull(block);
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, block.Value.Type);
        Assert.Equal(known.ObjectId, block.Value.SubGuid.ObjectId);
        Assert.Equal(known.ServerId, block.Value.SubGuid.ServerId);
        Assert.Equal(known.Randomizer, block.Value.SubGuid.Randomizer);
    }

    [Fact]
    public void FullGuid_MisreadAsSip_IsRewoundReadAndRegistered()
    {
        var t = new NetGuidExportTracker();

        // A full 128-bit GUID whose leading uint32 (0xFFFFFFFF) SIP-misreads far above
        // 65535 — exercises the >65535 rewind path. ObjectId = 0x12345678FFFFFFFF.
        var w = new Ue5BitWriter(128);
        w.WriteBits(0b00, 2); // header
        w.WriteUInt32(0xFFFFFFFF); // objLo — all ones, SIP decode >> 65535
        w.WriteUInt32(0x12345678); // objHi
        w.WriteUInt32(7);          // serverId
        w.WriteUInt32(8);          // randomizer
        w.WriteBit(0); w.WriteBit(0); w.WriteBit(0); // stably=0, bNew=0, hasPayload=0

        var block = ReadFirstBlock(w, t, channel: 3);
        Assert.NotNull(block);
        Assert.Equal(0x12345678FFFFFFFFUL, block.Value.SubGuid.ObjectId);
        Assert.Equal(7u, block.Value.SubGuid.ServerId);
        Assert.Equal(8u, block.Value.SubGuid.Randomizer);

        // The full GUID was registered as index 0 on ch3 — the client's export-history
        // behavior for a newly seen object.
        Assert.Equal(1, t.Count(3));
        Assert.True(t.TryGetByIndex(3, 0, out var registered));
        Assert.Equal(0x12345678FFFFFFFFUL, registered.ObjectId);
    }

    [Fact]
    public void SmallSipIndex_WithNoTrackerEntry_StaysFlatObjectId()
    {
        var t = new NetGuidExportTracker();
        t.RegisterGuid(3, Guid(0xCAFE)); // index 0 exists, index 5 does not

        var w = new Ue5BitWriter(64);
        w.WriteBits(0b00, 2);
        w.WriteSip(5); // index 5 — no export entry on ch3
        w.WriteBit(0); w.WriteBit(0); w.WriteBit(0);

        var block = ReadFirstBlock(w, t, channel: 3);
        Assert.NotNull(block);
        // Falls through to the flat small-ObjectId interpretation (legacy behavior).
        Assert.Equal(5UL, block.Value.SubGuid.ObjectId);
    }

    [Fact]
    public void FullGuid_WithoutTracker_KeepsLegacyBehavior()
    {
        // Same full-GUID block, but no tracker: the >65535 heuristic still rewinds and
        // reads the full GUID, exactly as Phase 1 did.
        var w = new Ue5BitWriter(128);
        w.WriteBits(0b00, 2);
        w.WriteUInt32(0xFFFFFFFF);
        w.WriteUInt32(0x12345678);
        w.WriteUInt32(7);
        w.WriteUInt32(8);
        w.WriteBit(0); w.WriteBit(0); w.WriteBit(0);

        var block = ReadFirstBlock(w, null, channel: 3);
        Assert.NotNull(block);
        Assert.Equal(0x12345678FFFFFFFFUL, block.Value.SubGuid.ObjectId);
        Assert.Equal(7u, block.Value.SubGuid.ServerId);
        Assert.Equal(8u, block.Value.SubGuid.Randomizer);
    }

    // ─── end-to-end over the 11-block fixture ──────────────────

    /// <summary>
    /// Walk the captured PC spawn fixture with a ch3 tracker. Result must be byte-identical
    /// to the no-tracker parse (11 blocks, end at 4372, block 9 full GUID intact) — the
    /// fixture's small SIP indices (0,0,0,63,1,0,0,0,33) precede any export registration,
    /// so they stay flat. The tracker must record exactly block 9's full GUID.
    /// </summary>
    [Fact]
    public void Fixture_WalkWithTracker_PreservesParseAndRegistersBlock9()
    {
        byte[] payload = File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));
        var r = new Ue5BitReader(payload, payload.Length * 8);
        var tracker = new NetGuidExportTracker();

        SkipToV3Start(ref r);
        Assert.Equal(4011, r.Position);
        r.SetBunchEnd(4372);

        int blockCount = 0;
        while (true)
        {
            var block = ContentBlockReader.ReadBlock(ref r, tracker: tracker, channel: 3);
            if (block is null) break;
            blockCount++;
        }

        Assert.False(r.Overflowed);
        Assert.Equal(11, blockCount);
        Assert.Equal(4372, r.Position);
        Assert.Equal(1, tracker.Count(3)); // only block 9's full GUID was registered
        Assert.True(tracker.TryGetByIndex(3, 0, out var registered));
        Assert.Equal(169435597217UL, registered.ObjectId);
        Assert.Equal(983040u, registered.ServerId);
        Assert.Equal(532217856u, registered.Randomizer);
    }

    // ─── helpers ───────────────────────────────────────────────

    private static void SkipToV3Start(ref Ue5BitReader r)
    {
        r.ReadBit(); // bHasRepLayoutExport
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++) SkipExport(ref r);
        ReadFullGuid(ref r); ReadFullGuid(ref r); ReadFullGuid(ref r); // SNA
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint bits = r.ReadSerializeInt(25);
            r.ReadBits((int)bits * 3);
        }
        r.ReadBit(); r.ReadBit(); r.ReadBit(); // flags
    }

    private static void SkipExport(ref Ue5BitReader r)
    {
        var g = ReadFullGuid(ref r);
        if (g.ObjectId == 0) return;
        int flags = r.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }
    }

    private static ContentBlockReader.NetworkGuid ReadFullGuid(ref Ue5BitReader r)
    {
        uint objLo = (uint)r.ReadBits(32);
        uint objHi = (uint)r.ReadBits(32);
        uint serverId = (uint)r.ReadBits(32);
        uint randomizer = (uint)r.ReadBits(32);
        return Guid(objLo | ((ulong)objHi << 32), serverId, randomizer);
    }
}
