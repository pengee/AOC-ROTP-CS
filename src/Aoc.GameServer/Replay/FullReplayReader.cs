using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>One framed bunch as recorded against a channel (mirrors the schema's fixture_bunches).</summary>
    public readonly record struct BunchRecord(
        int FixturePktIdx,   // index of the delivering packet within the replay fixture
        ushort FixtureSeq,   // the delivering packet's original sequence
        int BunchIdx,        // bunch index within the delivering packet
        string Kind,         // BunchType name ("ActorOpen", "GUIDExport", ...)
        int Bits,            // BunchDataBits — content bits of this fragment
        int ChSeq);          // the bunch's channel sequence

    /// <summary>One open/close lifecycle event (mirrors the schema's open_close entries).</summary>
    public readonly record struct OpenCloseRecord(
        string EventType,    // "open_complete" | "close"
        int ChannelIndex,
        int ChSeq,
        ushort PacketSeq);   // the delivering packet's original sequence

    /// <summary>One property entry of an actor-root payload (ActorRootReader.ActorRootEntry).</summary>
    public readonly record struct PropertyRecord(
        uint CmdIndex,
        uint ElementCount,
        int ValueBits,
        int BitsConsumed,
        List<PropertyRecord>? Nested);

    /// <summary>One content block decoded from a channel's region (mirrors the schema's blocks).</summary>
    public readonly record struct ContentBlockRecord(
        int Index,
        string Type,                       // BlockType name
        string SubGuid,                    // "ObjectId:..|ServerId:..|Randomizer:.."; "" for actor-root blocks
        int PayloadBits,
        List<PropertyRecord>? Properties); // actor-root entries; null for sub-object stubs

    /// <summary>Per-channel accumulated record (mirrors the channel_open_schema.json shape).</summary>
    public readonly record struct ChannelRecord(
        int ChIndex,
        string Type,               // "Control", "Voice", "DataStream", "Actor"
        string? ActorClass,        // from the open bunch's ChName (best-effort; precise mapping is Phase 3)
        string? ActorPath,         // from NetGUID export FString paths (best-effort; requires export
        // path capture, deferred to Phase 3 — null for now)
        string? NetGuid,           // first registered export GUID: "ObjectId:..|ServerId:..|Randomizer:.."
        bool Destroyed,            // true once the channel saw an ActorClose bunch
        List<OpenCloseRecord> OpenClose,
        List<BunchRecord> Bunches,
        List<ContentBlockRecord> Blocks);

    /// <summary>
    /// Full replay pipeline (Phase 2c): frame → classify → reassemble → track exports →
    /// walk content blocks → decode actor-root payloads → hand per-channel records to a
    /// <see cref="ReplayJsonEmitter"/>.
    ///
    /// Loop over all 29,010 replay packets:
    ///   - every framed bunch is recorded against its channel (fixture_bunches) and its
    ///     NetGUID export section registered into a per-channel <see cref="NetGuidExportTracker"/>;
    ///   - completed content regions (reassembler runs with <see cref="PartialReassembler"/>
    ///     filterNonActorChannels: true — the client never walks ch0/1/2) are walked with
    ///     ContentBlockReader + tracker, and actor-root payloads decoded via
    ///     ActorRootReader.Decode;
    ///   - open/close bunches update the channel lifecycle state.
    /// ActorClass/ActorPath/NetGuid are best-effort annotations — the precise schema mapping
    /// (class by name table, export path capture) is Phase 3.
    /// </summary>
    public sealed class FullReplayReader
    {
        private readonly NetGuidExportTracker _tracker = new();

        /// <summary>Completed (walked) regions — moves toward the client's 15,247 baseline.</summary>
        public int RegionCount { get; private set; }

        /// <summary>Content blocks decoded across all regions.</summary>
        public int BlockCount { get; private set; }

        /// <summary>Actor-root property entries decoded (ActorRootReader).</summary>
        public int EntryCount { get; private set; }

        /// <summary>
        /// Content blocks flagged MALFORMED (payload SIP size exceeded the region's remaining
        /// bits — the trailing-SIP grammar divergence). The Phase 3 oracle's primary metric:
        /// target 0 after the export-strip / framing fixes land.
        /// </summary>
        public int MalformedCount { get; private set; }

        /// <summary>
        /// B3-ii (Phase 3) client-open model count: actor channels that received an
        /// <c>open_complete</c> bunch. The shipping client only instantiates a UChannel on an
        /// open, so this is the channel count the client actually tracked. Quantifies the
        /// open-detection gap vs the schema fixture's 359 actor channels.
        /// </summary>
        public int OpenedChannelCount { get; private set; }

        /// <summary>
        /// Bunches the client would have discarded because they arrived on a channel it had not
        /// created and did not qualify to create one (see the gate in <see cref="Run"/>).
        /// </summary>
        public int IgnoredBunchCount { get; private set; }

        /// <summary>Run the full replay loop and emit per-channel records.</summary>
        public void Run(ReplayData replay, ReplayJsonEmitter emitter)
        {
            Dictionary<int, ChannelState>? channels = new Dictionary<int, ChannelState>();

            PartialReassembler reassembler = new PartialReassembler(
                OnRegion,
                filterNonActorChannels: true,
                onExport: OnExport);

            int pktIdx = 0;
            foreach (ReplayPacket rpkt in replay.Packets)
            {
                if (rpkt.BunchBits == 0) { pktIdx++; continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    // Client channel-creation gate (IDA sub_4230D50, T2.5). With no UChannel
                    // for ChIndex the client tests
                    //     !bReliable && (!bOpen || (!bClose && !bPartial))
                    // and, when true, ignores the bunch outright — bSkipAck is set, no channel
                    // is created, and the payload never reaches a channel. Only the negation
                    //     bReliable || (bOpen && (bClose || bPartial))
                    // falls through to CreateChannelByName. Mirroring that stops a transient
                    // mis-framed header from minting a phantom channel: of the 294 channels we
                    // reported beyond the fixture-backed set, 186 carried exactly one bunch,
                    // against ~378 bunches/channel across the real ones.
                    if (!channels.ContainsKey(chunk.Channel)
                        && !(chunk.IsReliable || (chunk.IsOpen && (chunk.IsClose || chunk.IsPartial))))
                    {
                        IgnoredBunchCount++;
                        continue;
                    }

                    ChannelState st = GetOrAdd(channels, chunk.Channel);

                    st.Bunches.Add(new BunchRecord(
                        pktIdx, rpkt.OriginalSeq, chunk.Index,
                        chunk.Kind.ToString(), chunk.ContentBitCount, chunk.ChSeq));

                    if (chunk.Kind == BunchType.ActorOpen)
                    {
                        // The open bunch's ChName names the channel actor's class
                        // (best-effort — first open wins).
                        if (st.ActorClass is null && chunk.ChannelName is { Length: > 0 })
                            st.ActorClass = chunk.ChannelName;
                        st.OpenClose.Add(new OpenCloseRecord(
                            "open_complete", chunk.Channel, chunk.ChSeq, rpkt.OriginalSeq));
                    }
                    else if (chunk.Kind == BunchType.ActorClose)
                    {
                        st.Destroyed = true;
                        st.OpenClose.Add(new OpenCloseRecord(
                            "close", chunk.Channel, chunk.ChSeq, rpkt.OriginalSeq));
                    }

                    reassembler.Feed(chunk, rpkt.Raw);
                }
                pktIdx++;
            }
            reassembler.AbandonAll();

            // B3-ii (Phase 3): client-open model count. The shipping client only instantiates
            // a UChannel on an open bunch, so a channel that appears only in non-open bunches
            // (ActorUpdate etc.) but never opened is, from the client's view, not a real actor
            // channel. This count quantifies the open-detection gap vs the schema fixture's
            // 359 actor channels (all of which opened + carried a real class per AOC.log).
            int openedChannels = 0;
            OpenedChannelCount = 0;
            foreach ((int ch, ChannelState st) in channels.OrderBy(kv => kv.Key))
            {
                bool opened = st.OpenClose.Any(o => o.EventType == "open_complete");
                if (st.Type == "Actor" && opened) { openedChannels++; OpenedChannelCount = openedChannels; }
                emitter.EmitChannel(new ChannelRecord(
                    ch, st.Type, st.ActorClass, st.ActorPath, st.NetGuid, st.Destroyed,
                    st.OpenClose, st.Bunches, st.Blocks));
            }
            emitter.Metrics = new ReplayJsonEmitter.ReplayMetrics(
                channels.Count, RegionCount, BlockCount, EntryCount, MalformedCount, openedChannels);
            emitter.Finish();
            return;

            void OnExport(int channel, ContentBlockReader.NetworkGuid guid)
            {
                // First registered export GUID is the best-effort channel NetGuid.
                ChannelState st = GetOrAdd(channels, channel);
                st.NetGuid ??= $"ObjectId:{guid.ObjectId}|ServerId:{guid.ServerId}|Randomizer:{guid.Randomizer}";
                // B4 (Phase 3): capture the hasPath export entry's actor path. Applied
                // last-wins so a nested entry's own path wins over its outer container's path.
                if (guid.Path is not null)
                    st.ActorPath = guid.Path;
            }

            void OnRegion(CompletedRegion region)
            {
                RegionCount++;
                ChannelState st = GetOrAdd(channels, region.Channel);

                var r = new Ue5BitReader(region.Content, region.ContentBits);
                r.SetBunchEnd(region.ContentBits);

                int index = 0;
                while (true)
                {
                    int posBefore = r.Position;
                    ContentBlockReader.ContentBlock? block = ContentBlockReader.ReadBlock(
                        ref r, capturePayload: true, _tracker, region.Channel);
                    if (block is null) break;

                    // Guard 1 — a block must have made progress or the walk would spin on a
                    // garbage header; stop this region and keep what parsed (mirrors
                    // V3BlockDump.WalkContentBlocks, where the same guard was proven).
                    if (r.Position == posBefore) break;

                    var b = block.Value;
                    // Guard 2 — a declared payload the reader refused to capture (SIP size
                    // garbage > remaining bits) means the grammar diverged here: record it as
                    // malformed and stop the region so we don't churn the garbage tail.
                    bool malformed = b.PayloadBits > 0 && b.PayloadBytes is { Length: 0 };
                    BlockCount++;
                    ContentBlockRecord rec = ToBlockRecord(b, index++);
                    EntryCount += CountProperties(rec.Properties);
                    if (malformed)
                    {
                        rec = rec with { Type = rec.Type + ":MALFORMED" };
                        MalformedCount++;
                    }
                    st.Blocks.Add(rec);
                    if (malformed) break;
                }
            }
        }

        private static ContentBlockRecord ToBlockRecord(ContentBlockReader.ContentBlock b, int index)
        {
            List<PropertyRecord>? props = null;
            if (b.PayloadBits > 0 && b.PayloadBytes is { Length: > 0 }
                                  && b.Type is ContentBlockReader.BlockType.ActorRootNoRepLayout
                                      or ContentBlockReader.BlockType.ActorRootRepLayout)
            {
                // ReadBitsToBytes packed MSB-first (bit 0 → bit 0 of byte 0), so a reader
                // over PayloadBytes with PayloadBits reproduces the exact payload bit stream.
                var r2 = new Ue5BitReader(b.PayloadBytes, b.PayloadBits);
                var entries = ActorRootReader.Decode(ref r2);
                props = entries.Select(ToPropertyRecord).ToList();
            }

            string sub = b.Type is ContentBlockReader.BlockType.DynamicSubObject
                or ContentBlockReader.BlockType.StablyNamedSubObject
                ? $"ObjectId:{b.SubGuid.ObjectId}|ServerId:{b.SubGuid.ServerId}|Randomizer:{b.SubGuid.Randomizer}"
                : "";
            return new ContentBlockRecord(index, b.Type.ToString(), sub, b.PayloadBits, props);
        }

        private static PropertyRecord ToPropertyRecord(ActorRootReader.ActorRootEntry e) =>
            new(e.CmdIndex, e.ElementCount, e.ValueBits, e.BitsConsumed,
                e.NestedEntries is null ? null : e.NestedEntries.Select(ToPropertyRecord).ToList());

        /// <summary>Recursive count of actor-root property entries (incl. nested).</summary>
        private static int CountProperties(List<PropertyRecord>? props)
        {
            if (props is null) return 0;
            int n = 0;
            foreach (PropertyRecord p in props)
                n += 1 + CountProperties(p.Nested);
            return n;
        }

        private static string ChannelType(int ch) => ch switch
        {
            0 => "Control",
            1 => "Voice",
            2 => "DataStream",
            _ => "Actor",
        };

        private ChannelState GetOrAdd(Dictionary<int, ChannelState> channels, int channel)
        {
            if (channels.TryGetValue(channel, out var st)) return st;
            st = new ChannelState { ChIndex = channel, Type = ChannelType(channel) };
            channels[channel] = st;
            return st;
        }

        private sealed class ChannelState
        {
            public int ChIndex;
            public string Type = "";
            public string? ActorClass;
            /// <summary>null until Phase 3 export-path capture lands (best-effort annotation).</summary>
            public string? ActorPath { get; set; }
            public string? NetGuid;
            public bool Destroyed;
            public List<OpenCloseRecord> OpenClose = new();
            public List<BunchRecord> Bunches = new();
            public List<ContentBlockRecord> Blocks = new();
        }
    }
}
