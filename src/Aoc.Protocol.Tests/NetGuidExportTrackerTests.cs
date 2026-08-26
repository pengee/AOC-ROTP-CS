using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.Protocol.Tests
{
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

        /// <summary>
        /// Append the client-grammar tail of a live (non-deleted, non-stably-named) sub-object
        /// block: bStablyNamed=0, bDeleted=0, ClassNetGUID, bOuterIsActor=1, SIP(0) payload.
        /// See ContentBlockReader's class remarks for the IDA-confirmed field order.
        /// </summary>
        private static void WriteLiveSubObjectTail(Ue5BitWriter w, uint classIndex)
        {
            w.WriteBit(0);          // bStablyNamed = 0
            w.WriteBit(0);          // bDeleted = 0
            w.WriteSip(classIndex); // ClassNetGUID
            w.WriteBit(1);          // bOuterIsActor = 1 -> no outer GUID follows
            w.WriteSip(0);          // NumPayloadBits = 0
        }

        [Fact]
        public void SmallSipIndex_ResolvesToRegisteredExport()
        {
            var t = new NetGuidExportTracker();
            var known = Guid(0xCAFEBABE12345678, serverId: 99, rnd: 0xABCD);
            t.RegisterGuid(3, known);

            // [0][0] block whose sub-guid is SIP(0) — index 0 in ch3's export history.
            var w = new Ue5BitWriter(64);
            w.WriteBits(0b00, 2); // bHasRepLayout=0, bIsActor=0
            w.WriteSip(0);        // export index 0
            WriteLiveSubObjectTail(w, classIndex: 5);

            var block = ReadFirstBlock(w, t, channel: 3);
            Assert.NotNull(block);
            Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, block.Value.Type);
            Assert.Equal(known.ObjectId, block.Value.SubGuid.ObjectId);
            Assert.Equal(known.ServerId, block.Value.SubGuid.ServerId);
            Assert.Equal(known.Randomizer, block.Value.SubGuid.Randomizer);

            // Tail fields parsed too: class index 5 has no export entry, so it stays flat.
            Assert.False(block.Value.ObjectDeleted);
            Assert.Equal(5UL, block.Value.ClassGuid.ObjectId);
            Assert.Equal(0UL, block.Value.OuterGuid.ObjectId);
            Assert.Equal(0, block.Value.PayloadBits);
        }

        [Fact]
        public void FullGuid_MisreadAsSip_IsRewoundReadAndRegistered()
        {
            var t = new NetGuidExportTracker();

            // A full 128-bit GUID whose leading uint32 (0xFFFFFFFF) SIP-misreads far above
            // 65535 — exercises the >65535 rewind path. ObjectId = 0x12345678FFFFFFFF.
            // The block then takes the bDeleted path (bit + CloseReason byte, no payload SIP),
            // which is the shortest legal tail under the client grammar.
            var w = new Ue5BitWriter(128);
            w.WriteBits(0b00, 2);      // bHasRepLayout=0, bIsActor=0
            w.WriteUInt32(0xFFFFFFFF); // objLo — all ones, SIP decode >> 65535
            w.WriteUInt32(0x12345678); // objHi
            w.WriteUInt32(7);          // serverId
            w.WriteUInt32(8);          // randomizer
            w.WriteBit(0);             // bStablyNamed = 0
            w.WriteBit(1);             // bDeleted = 1
            w.WriteUInt8(0x02);        // CloseReason

            var block = ReadFirstBlock(w, t, channel: 3);
            Assert.NotNull(block);
            Assert.Equal(0x12345678FFFFFFFFUL, block.Value.SubGuid.ObjectId);
            Assert.Equal(7u, block.Value.SubGuid.ServerId);
            Assert.Equal(8u, block.Value.SubGuid.Randomizer);

            // Deleted blocks stop at the close reason: no class/outer GUID, no payload SIP.
            Assert.True(block.Value.ObjectDeleted);
            Assert.Equal(0x02, block.Value.CloseReason);
            Assert.Equal(0, block.Value.PayloadBits);
            Assert.Equal(2 + 128 + 1 + 1 + 8, block.Value.ConsumedBits);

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
            WriteLiveSubObjectTail(w, classIndex: 6);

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
            w.WriteBit(0);      // bStablyNamed = 0
            w.WriteBit(1);      // bDeleted = 1
            w.WriteUInt8(0x02); // CloseReason

            var block = ReadFirstBlock(w, null, channel: 3);
            Assert.NotNull(block);
            Assert.Equal(0x12345678FFFFFFFFUL, block.Value.SubGuid.ObjectId);
            Assert.Equal(7u, block.Value.SubGuid.ServerId);
            Assert.Equal(8u, block.Value.SubGuid.Randomizer);
        }

        // ─── end-to-end over the spawn fixture ─────────────────────

        /// <summary>
        /// Walk the captured PC spawn fixture's V3 content-block region (bits 4126..4372) with
        /// a ch3 tracker. The result must be identical to the no-tracker parse — two blocks
        /// closing on 4372 — because the only sub-object reference in the region is block 0's
        /// full 128-bit GUID, which precedes any export registration. The tracker must record
        /// exactly that GUID.
        ///
        /// See <see cref="ContentBlockReaderTests"/> and
        /// Debugging/output/T2.5_content_block_region.md for why the region starts at 4126.
        /// </summary>
        [Fact]
        public void Fixture_WalkWithTracker_PreservesParseAndRegistersDestroyedSubObject()
        {
            byte[] payload = File.ReadAllBytes(
                Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));
            var r = new Ue5BitReader(payload, payload.Length * 8) { Position = 4126 };
            var tracker = new NetGuidExportTracker();
            r.SetBunchEnd(4372);

            int blockCount = 0;
            while (ContentBlockReader.ReadBlock(ref r, tracker: tracker, channel: 3) is not null)
            {
                blockCount++;
            }

            Assert.False(r.Overflowed);
            Assert.Equal(2, blockCount);
            Assert.Equal(4372, r.Position);
            Assert.Equal(1, tracker.Count(3)); // only block 0's full GUID was registered
            Assert.True(tracker.TryGetByIndex(3, 0, out var registered));
            Assert.Equal(169435597217UL, registered.ObjectId);
            Assert.Equal(983040u, registered.ServerId);
            Assert.Equal(532217856u, registered.Randomizer);
        }
    }
}
