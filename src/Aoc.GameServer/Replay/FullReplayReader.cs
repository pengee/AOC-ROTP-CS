using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;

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

    /// <summary>One property-change entry decoded from a single bunch (Layer 1 decoder output).
    /// Populated by <see cref="FullReplayReader"/>'s post-pass via <see cref="ActorPropertyReader"/>
    /// for every bunch on every schema-routed channel.</summary>
    public readonly record struct DecodedBunchProperty(
        int BunchIdx,
        ushort PktSeq,
        uint Handle,
        string Name,
        string TypeName,
        int PayloadBits,
        int ValueBitsConsumed,
        string Value);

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
        List<PropertyRecord>? Nested,
        // Schema-resolved fields (null for the schema-agnostic command-tree path):
        string? Name = null,        // resolved property name (e.g. "Pawn", "StateName")
        string? TypeName = null,    // resolved property wire type (e.g. "NetGUID", "Bool")
        string? Value = null);      // decoded, typed value (e.g. "Obj=... Srv=... Rnd=0x...")

    /// <summary>One content block decoded from a channel's region (mirrors the schema's blocks).</summary>
    public readonly record struct ContentBlockRecord(
        int Index,
        string Type,                       // BlockType name
        string SubGuid,                    // "ObjectId:..|ServerId:..|Randomizer:.."; "" for actor-root blocks
        int PayloadBits,
        List<PropertyRecord>? Properties, // actor-root entries; null for sub-object stubs
        // Stage 5 (2026-09-03) — per-bunch carve alignment. The block's bunch index within
        // the packet's stream; 0 for the first bunch on a channel. Used by the dual-run
        // diff to align per-bunch block lists between the shipped reader and the GT path.
        int BunchIdx = 0);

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
        List<ContentBlockRecord> Blocks,
        string? ActorClassPath = null,
        List<DecodedBunchProperty>? DecodedBunches = null);  // per-bunch property-change decode (Layer 1)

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

        /// <summary>Raw actor-root RepLayout payload bytes keyed by (channel, bunch index within packet,
        /// block index within bunch), captured during the per-bunch content walk so a post-pass
        /// can re-decode them once the channel's schema is known (the class path — and therefore
        /// the schema — is only resolved after all exports are seen).</summary>
        private readonly Dictionary<(int Channel, int Bunch, int Block), byte[]> _rawPayloads = new();

        /// <summary>Raw bunch content bytes keyed by (channel, bunch index), captured during the frame
        /// loop so the post-pass can decode every bunch as an actor property-change stream via
        /// <see cref="ActorPropertyReader"/>. Only populated for actor-channel bunches with non-zero
        /// content bits.</summary>
        // Key: (wire channel, cumulative per-channel bunch index == position in ChannelState.Bunches).
        // NOT the per-packet bunch index — the post-pass indexes ChannelState.Bunches with it directly.
        private readonly Dictionary<(int Channel, int Bunch), byte[]> _rawBunches = new();

        /// <summary>
        /// Per-channel property schema, populated lazily as each actor channel opens. The open
        /// bunch's SNA/export section carries the actor's class path (e.g. ".../Pawn_PC.Pawn_PC_C"),
        /// which we keyword-match to a per-class <see cref="ActorSchema"/>. (The open ChName is only
        /// the engine constant "Actor", so it cannot identify the class — the export path can.)
        /// Channel 3 is seeded with the PlayerController schema up front.
        /// </summary>
        private readonly Dictionary<int, ActorSchema> _schemas = new() { [3] = PcSchema.Build() };

        /// <summary>Keyword (case-insensitive substring) → schema factory, in priority order.</summary>
        private static readonly (string Keyword, Func<ActorSchema> Build)[] ClassSchemaFactories =
        {
            ("playercontroller", PcSchema.Build),
            ("playerstate", PcSchema.BuildPlayerState),
            ("playerpawn", PcSchema.BuildPlayerPawn),
            ("pawn_pc", PawnSchema.Build),
            ("/pawn/", PawnSchema.Build),
            ("npc", NpcSchema.Build),
            ("goblin", NpcSchema.Build),
            ("skeleton", NpcSchema.Build),
            ("monster", NpcSchema.Build),
            ("creature", NpcSchema.Build),
        };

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

            int pktIdx = 0;
            foreach (ReplayPacket rpkt in replay.Packets)
            {
                if (rpkt.BunchBits == 0) { pktIdx++; continue; }
                // Parse the outer header once per packet (Stage 0 ground truth).
                ParsedOuterHeader outer = PacketParser.ParseOuterHeader(rpkt.Raw, PacketDirection.ServerToClient);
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
                    // Cumulative per-channel bunch index (position in st.Bunches). Used as the
                    // _rawBunches key so the post-pass indexes the EXACT BunchRecord for this
                    // payload — chunk.Index is a per-packet index and is NOT a valid index into
                    // the cumulative per-channel list.
                    int stBunchIdx = st.Bunches.Count - 1;

                    // Layer 1 — capture raw bunch content bytes for the post-pass property decoder.
                    // Skip control/export bunches (no property stream), partial bunches (we'd need
                    // reassembly — done separately by PartialReassembler), and zero-content bunches.
                    if (chunk.ContentBitCount > 0
                        && chunk.Kind is BunchType.ActorUpdate or BunchType.ActorOpen
                        && !chunk.IsPartial)
                    {
                        // Stage 4 (2026-09-03) — under-declared BDB fallback. With the probe
                        // retired, the strict walk honors the declared BDB; when a bunch's
                        // declared end is more than UnderDeclaredBdbThreshold bits before the
                        // next bunch's content start, we derive the effective BDB from the
                        // next bunch's start (or walkEnd for the last bunch). This is the
                        // controlled fallback for the 22% of bunches that genuinely needed
                        // the probe (Stage 3 D1).
                        int nextBunchStart = BunchFramingWalker.DeriveNextBunchStart(rpkt, chunk.Index, chunk.ContentStartBit);
                        int declaredEnd = chunk.ContentStartBit + (int)chunk.ContentBitCount;
                        int effectiveBits;
                        int carveStart = chunk.ContentStartBit;
                        if (nextBunchStart != BunchFramingWalker.NoNextBunch
                            && nextBunchStart - declaredEnd > BunchFramingWalker.UnderDeclaredBdbThreshold)
                        {
                            // Under-declared: derive BDB from next bunch's start.
                            effectiveBits = nextBunchStart - carveStart;
                        }
                        else
                        {
                            // Well-formed: use declared BDB.
                            effectiveBits = (int)chunk.ContentBitCount;
                        }
                        if (effectiveBits > 0)
                        {
                            _rawBunches[(chunk.Channel, stBunchIdx)] = ExtractBits(
                                rpkt.Raw, carveStart, effectiveBits);
                        }
                    }

                    if (chunk.Kind == BunchType.ActorOpen)
                    {
                        // The open bunch's ChName names the channel actor's class
                        // (best-effort — first open wins).
                        if (st.ActorClass is null && chunk.ChannelName is { Length: > 0 })
                            st.ActorClass = FNameResolver.ResolveEName(chunk.ChannelName);

                        // Resolve the actor's real class from its SNA/export path (the ChName is
                        // only the engine constant "Actor"). The path lets us pick the per-class
                        // property schema so this channel's properties get real names/values.
                        if (st.ActorClassPath is null && chunk.ContentBitCount > 0)
                        {
                            try
                            {
                                // Stage 4 (2026-09-03) — same under-declared BDB fallback as above.
                                int nextBunchStart = BunchFramingWalker.DeriveNextBunchStart(rpkt, chunk.Index, chunk.ContentStartBit);
                                int declaredEnd = chunk.ContentStartBit + (int)chunk.ContentBitCount;
                                int carveStart = chunk.ContentStartBit;
                                int effectiveBits;
                                if (nextBunchStart != BunchFramingWalker.NoNextBunch
                                    && nextBunchStart - declaredEnd > BunchFramingWalker.UnderDeclaredBdbThreshold)
                                {
                                    effectiveBits = nextBunchStart - carveStart;
                                }
                                else
                                {
                                    effectiveBits = (int)chunk.ContentBitCount;
                                }
                                byte[] payload = ExtractBits(
                                    rpkt.Raw,
                                    carveStart,
                                    effectiveBits > 0 ? effectiveBits : 0);
                                string? openClassPath = DecodeActorClassPath(payload);
                                if (openClassPath != null)
                                {
                                    st.ActorClassPath = openClassPath;
                                    ActorSchema? schema = SchemaForClassPath(openClassPath);
                                    if (schema != null)
                                    {
                                        st.ActorClass = schema.ClassName;
                                        _schemas.TryAdd(chunk.Channel, schema);
                                    }
                                }
                            }
                            catch { /* diagnostics only */ }
                        }

                        st.OpenClose.Add(new OpenCloseRecord(
                            "open_complete", chunk.Channel, chunk.ChSeq, rpkt.OriginalSeq));
                    }
                    else if (chunk.Kind == BunchType.ActorClose)
                    {
                        st.Destroyed = true;
                        st.OpenClose.Add(new OpenCloseRecord(
                            "close", chunk.Channel, chunk.ChSeq, rpkt.OriginalSeq));
                    }

                    // Stage 5 (2026-09-03) — per-bunch content walk. The shipped reader
                    // previously delegated content walking to PartialReassembler.OnRegion,
                    // which concatenated all bunches' content for a single channel and walked
                    // the concatenated stream. That aggregation produced a different block
                    // sequence than the GT content path's per-bunch walk, driving the
                    // 87% disagreement on ActorRootNoRepLayout in Stage 3 D2. The new flow
                    // walks each bunch's content at its declared BDB (or the Stage 4
                    // under-declared BDB fallback) and records the blocks per-bunch.
                    if (chunk.ContentBitCount > 0
                        && chunk.Kind is BunchType.ActorUpdate or BunchType.ActorOpen
                        && !chunk.IsPartial
                        && outer.Ok)
                    {
                        ActorSchema? schema = _schemas.GetValueOrDefault(chunk.Channel);
                        var (bunchBlocks, rawPayloads) = WalkBunchContent(rpkt, chunk, outer, schema, _tracker);
                        // Capture raw payload bytes for the post-pass property decoder.
                        for (int bIdx = 0; bIdx < rawPayloads.Count; bIdx++)
                        {
                            byte[] payload = rawPayloads[bIdx];
                            if (payload.Length > 0)
                            {
                                _rawPayloads[(chunk.Channel, chunk.Index, bIdx)] = payload;
                            }
                        }
                        st.Blocks.AddRange(bunchBlocks);
                    }
                }
                pktIdx++;
            }

            // ── Task-2 routing + property re-decode (post-pass) ───────────────────────────────
            // Each actor channel's open bunch carries its class CDO path as the FIRST hasPath
            // export (verified across the capture: ch3→AoCPlayerControllerBP, ch7/10/13/14/23→
            // Goblin_*, ch24→Node_Villager_F, ch21→AnimatedArmor_Knight). The SNA archetype GUID's
            // ObjectId does NOT match that export's path key, so route by the channel's own export
            // paths, not the archetype GUID. Now that every export is seen, route each channel and
            // re-decode the actor-root RepLayout blocks whose schema was unknown during the walk.
            foreach ((int ch, ChannelState st) in channels)
            {
                if (st.ActorClassPath is null)
                {
                    (string ClassPath, ActorSchema Schema)? match = ClassPathFromExports(st.ExportPaths);
                    if (match is not null)
                    {
                        st.ActorClass = match.Value.Schema.ClassName;
                        st.ActorClassPath = match.Value.ClassPath;
                        _schemas.TryAdd(ch, match.Value.Schema);
                    }
                }

                if (!_schemas.TryGetValue(ch, out ActorSchema? schema2)) continue;
                // Stage 5 (2026-09-03) — derive the per-bunch block index by counting
                // how many blocks in the per-channel list have the same BunchIdx and
                // come before this one. The per-channel Index is no longer a stable
                // lookup key because blocks are now per-bunch.
                var perBunchCount = new Dictionary<int, int>();
                for (int i = 0; i < st.Blocks.Count; i++)
                {
                    ContentBlockRecord blk = st.Blocks[i];
                    int perBunchIdx = perBunchCount.GetValueOrDefault(blk.BunchIdx, 0);
                    perBunchCount[blk.BunchIdx] = perBunchIdx + 1;
                    // Only re-decode blocks that were left undecoded during the walk
                    // (Properties null) and still have a captured raw RepLayout payload.
                    if (blk.Properties is not null || !_rawPayloads.TryGetValue((ch, blk.BunchIdx, perBunchIdx), out var raw)) continue;
                    if (blk.Type is not (nameof(ContentBlockReader.BlockType.ActorRootRepLayout))
                        and not (nameof(ContentBlockReader.BlockType.ActorRootNoRepLayout))) continue;
                    var r2 = new Ue5BitReader(raw, blk.PayloadBits);
                    var decoded = PropertyValueDecoder.DecodeRepLayout(ref r2, schema2, blk.PayloadBits);
                    if (decoded != null)
                        st.Blocks[i] = blk with { Properties = decoded.Select(d => ToNamedProperty(d, blk.PayloadBits)).ToList() };
                    else
                    {
                        // Schema present but no named properties decoded → command-tree fallback.
                        var r3 = new Ue5BitReader(raw, blk.PayloadBits);
                        var entries = ActorRootReader.Decode(ref r3);
                        st.Blocks[i] = blk with { Properties = entries.Select(ToPropertyRecord).ToList() };
                    }
                }

                // Layer 1 — decode every captured bunch on this routed channel as an actor
                // property-change stream (the post-V3 wire form). Unrouted channels (no schema
                // match above) skip this entirely. Bunches without schema still walk the wire
                // but every handle maps to "?h{N}" with typeName="?".
                st.DecodedBunches = new List<DecodedBunchProperty>();
                foreach (KeyValuePair<(int Channel, int Bunch), byte[]> kv in _rawBunches)
                {
                    if (kv.Key.Channel != ch) continue;   // dict is keyed per-channel; skip other channels' bunches
                    int bIdx = kv.Key.Bunch;
                    byte[] payload = kv.Value;
                    if (bIdx < 0 || bIdx >= st.Bunches.Count) continue;
                    BunchRecord br = st.Bunches[bIdx];
                    if (br.Kind != nameof(BunchType.ActorUpdate) && br.Kind != nameof(BunchType.ActorOpen))
                        continue;
                    var props = ActorPropertyReader.Decode(ch, bIdx, br.FixtureSeq, payload, schema2);
                    foreach (var p in props)
                    {
                        st.DecodedBunches.Add(new DecodedBunchProperty(
                            p.BunchIdx, p.PktSeq, p.Handle, p.Name, p.TypeName,
                            p.PayloadBits, p.ValueBitsConsumed, p.Value));
                    }
                }
            }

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
                    st.OpenClose, st.Bunches, st.Blocks, st.ActorClassPath, st.DecodedBunches));
            }
            emitter.Metrics = new ReplayJsonEmitter.ReplayMetrics(
                channels.Count, RegionCount, BlockCount, EntryCount, MalformedCount, openedChannels);
            emitter.Finish();
            return;

            // Stage 5 (2026-09-03) — OnRegion removed. The shipped reader no longer
            // delegates content walking to PartialReassembler.OnRegion; the per-bunch
            // walker in the main loop is the single source of truth for content blocks.
            // OnExport is also removed in this stage; the per-bunch walker registers
            // sub-GUIDs directly into the NetGuidExportTracker. ExportPaths / ActorPath
            // population (which used hasPath FStrings) is preserved for any future stage
            // that re-implements export-section parsing in the per-bunch walker.
        }

        private static ContentBlockRecord ToBlockRecord(ContentBlockReader.ContentBlock b, int index, ActorSchema? schema = null)
        {
            List<PropertyRecord>? props = null;
            if (b.PayloadBits > 0 && b.PayloadBytes is { Length: > 0 }
                                  && b.Type is ContentBlockReader.BlockType.ActorRootNoRepLayout
                                      or ContentBlockReader.BlockType.ActorRootRepLayout)
            {
                // Schema-resolved path: when a per-class schema is available and this is a
                // RepLayout actor-root block, decode handle → name + typed value. When no schema
                // is known yet (routing happens in the post-pass), leave properties undecoded here;
                // the post-pass re-decodes routed channels and applies the command-tree fallback to
                // the rest.
                if (schema != null && b.Type == ContentBlockReader.BlockType.ActorRootRepLayout)
                {
                    var r2 = new Ue5BitReader(b.PayloadBytes, b.PayloadBits);
                    var decoded = PropertyValueDecoder.DecodeRepLayout(ref r2, schema, b.PayloadBits);
                    if (decoded != null)
                        props = decoded.Select(d => ToNamedProperty(d, b.PayloadBits)).ToList();
                }
            }

            string sub = b.Type is ContentBlockReader.BlockType.DynamicSubObject
                or ContentBlockReader.BlockType.StablyNamedSubObject
                ? $"ObjectId:{b.SubGuid.ObjectId}|ServerId:{b.SubGuid.ServerId}|Randomizer:{b.SubGuid.Randomizer}"
                : "";
            return new ContentBlockRecord(index, b.Type.ToString(), sub, b.PayloadBits, props, BunchIdx: 0);
        }

        /// <summary>
        /// Stage 5 (2026-09-03) — per-bunch content walker. Walks one bunch's content
        /// at its declared BDB (or the under-declared BDB fallback from Stage 4) and
        /// returns the per-block records with the bunch index tagged, plus a parallel
        /// list of raw payload bytes for the post-pass property decoder. Mirrors the
        /// GtContentPath.WalkPacket content loop, but adapted for the shipped reader's
        /// per-channel block accumulation.
        /// </summary>
        public static (List<ContentBlockRecord> Blocks, List<byte[]> RawPayloads) WalkBunchContent(
            ReplayPacket rp, BunchChunk chunk, ParsedOuterHeader outer, ActorSchema? schema = null,
            NetGuidExportTracker? tracker = null)
        {
            var blocks = new List<ContentBlockRecord>();
            var rawPayloads = new List<byte[]>();
            int nextBunchStart = BunchFramingWalker.DeriveNextBunchStart(rp, chunk.Index, chunk.ContentStartBit);
            int declaredEnd = chunk.ContentStartBit + chunk.ContentBitCount;
            int effectiveStart = chunk.ContentStartBit;
            int effectiveBits;
            if (nextBunchStart != BunchFramingWalker.NoNextBunch
                && nextBunchStart - declaredEnd > BunchFramingWalker.UnderDeclaredBdbThreshold)
            {
                effectiveBits = nextBunchStart - effectiveStart;
            }
            else
            {
                effectiveBits = chunk.ContentBitCount;
            }
            if (effectiveBits <= 0) return (blocks, rawPayloads);

            Ue5BitReader r = new Ue5BitReader(rp.Raw, outer.TotalBits) { Position = effectiveStart };
            r.SetBunchEnd(effectiveStart + effectiveBits);

            int blockIdx = 0;
            while (true)
            {
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: true, forceUnconditionalGuid: true);
                if (bn is null) break;
                ContentBlockReader.ContentBlock b = bn.Value;
                rawPayloads.Add(b.PayloadBytes ?? Array.Empty<byte>());
                // Register the sub-GUID into the export tracker so cross-bunch
                // references (e.g. ClassGuid on a DynamicSubObject) resolve.
                if (tracker != null && b.SubGuid.IsValid)
                {
                    tracker.RegisterGuid(chunk.Channel, b.SubGuid);
                }
                if (b.HardOverflow)
                {
                    // Mark as malformed; the per-channel state will record it.
                    blocks.Add(new ContentBlockRecord(
                        blockIdx++,
                        b.Type.ToString() + ":MALFORMED",
                        $"ObjectId:{b.SubGuid.ObjectId}|ServerId:0|Randomizer:0",
                        b.PayloadBits,
                        Properties: null,
                        BunchIdx: chunk.Index));
                    break;
                }
                blocks.Add(ToBlockRecord(b, blockIdx++, schema) with { BunchIdx = chunk.Index });
            }
            return (blocks, rawPayloads);
        }

        private static PropertyRecord ToPropertyRecord(ActorRootReader.ActorRootEntry e) =>
            new(e.CmdIndex, e.ElementCount, e.ValueBits, e.BitsConsumed,
                e.NestedEntries is null ? null : e.NestedEntries.Select(ToPropertyRecord).ToList());

        private static PropertyRecord ToNamedProperty(PropertyValueDecoder.DecodedProperty d, int payloadBits) =>
            new(d.Handle, 0, payloadBits, 0, null, d.Name, d.TypeName, d.Value);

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

        /// <summary>Extract <paramref name="bits"/> bits from <paramref name="data"/> starting at <paramref name="startBit"/> (LSB-first byte packing).</summary>
        private static byte[] ExtractBits(byte[] data, int startBit, int bits)
        {
            int bytes = (bits + 7) / 8;
            var result = new byte[bytes];
            for (int i = 0; i < bits; i++)
            {
                int srcByte = (startBit + i) >> 3;
                int srcBit = (startBit + i) & 7;
                if (srcByte < data.Length && ((data[srcByte] >> srcBit) & 1) != 0)
                    result[i >> 3] |= (byte)(1 << (i & 7));
            }
            return result;
        }

        /// <summary>
        /// Decode the actor's class path from an actor-open bunch payload's export section. Mirrors
        /// the SNA/export prefix of <c>PcSpawnDecoderTests.FullDecode</c>: reads NumGuids, then the
        /// export section (capturing each hasPath export's object-id → path). Returns the path of the
        /// actor GUID if present — almost always null here, because the open bunch's own export
        /// section only lists component GUIDs; the class CDO path is the channel's FIRST export,
        /// resolved in the post-pass via <see cref="ClassPathFromExports"/>.
        /// </summary>
        private static string? DecodeActorClassPath(byte[] data)
        {
            var r = new Ue5BitReader(data, data.Length * 8);
            uint numGuids = r.ReadUInt32();
            // A genuine actor-open's export count is small (< a few hundred). A garbage read (mis-
            // framed open bunch) yields a huge count; bound it so a bad frame can never spin forever.
            if (numGuids == 0 || numGuids > 4096) return null;
            var pathByObj = new Dictionary<ulong, string>();
            for (int i = 0; i < numGuids; i++)
            {
                FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
                if (g.ObjectId != 0)
                {
                    byte flags = r.ReadUInt8();
                    if ((flags & 1) != 0)
                    {
                        ReadOuterChain(ref r);
                        string path = r.ReadFString() ?? "";
                        if ((flags & 4) != 0) r.ReadUInt32();
                        pathByObj[g.ObjectId] = path;
                    }
                }
            }
            FIntrepidNetworkGUID actor = IntrepidNetGuid.Read(ref r);
            return pathByObj.GetValueOrDefault(actor.ObjectId);
        }

        /// <summary>Walk a UE export outer chain (nested GUIDs until ObjectId == 0).</summary>
        private static void ReadOuterChain(ref Ue5BitReader r)
        {
            while (true)
            {
                FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
                if (g.ObjectId == 0) break;
                int flags = r.ReadUInt8();
                if ((flags & 1) != 0) ReadOuterChain(ref r);
            }
        }

        /// <summary>Keyword-match a class path to its per-class schema (priority order). Delegates to
        /// <see cref="SchemaRegistry.GetByClassPath"/> so the keyword table lives in one place
        /// rather than being duplicated. The legacy <see cref="ClassSchemaFactories"/> table is
        /// retained as a fallback for paths the registry doesn't yet cover (e.g. some
        /// NPC subclasses registered after registry LoadAll).</summary>
        private static ActorSchema? SchemaForClassPath(string path)
        {
            ActorSchema? fromRegistry = SchemaRegistry.Instance.GetByClassPath(path);
            if (fromRegistry != null) return fromRegistry;
            // Fallback — keep the inline factory list for any path the registry can't route.
            string p = path.ToLowerInvariant();
            foreach (var (keyword, build) in ClassSchemaFactories)
                if (p.Contains(keyword)) return build();
            return null;
        }

        /// <summary>
        /// Pick the first export path on a channel that resolves to a per-class schema. The actor's
        /// class CDO path is the first hasPath export (see the Task-2 routing note above), and the
        /// component paths that follow (AbilityComponent, StatsComponent, …) are ignored because they
        /// never match a class keyword.
        /// </summary>
        private static (string ClassPath, ActorSchema Schema)? ClassPathFromExports(List<string> exportPaths)
        {
            foreach (string path in exportPaths)
            {
                ActorSchema? schema = SchemaForClassPath(path);
                if (schema != null) return (path, schema);
            }
            return null;
        }

        private sealed class ChannelState
        {
            public int ChIndex;
            public string Type = "";
            public string? ActorClass;
            /// <summary>Resolved real class path from the open bunch's SNA/export section (e.g. ".../Pawn_PC.Pawn_PC_C"). null if not yet decoded.</summary>
            public string? ActorClassPath;
            /// <summary>All hasPath export paths seen on this channel (component/class CDO paths). The
            /// first entry is the actor's class CDO path, used for schema selection in the post-pass.</summary>
            public List<string> ExportPaths = new();
            /// <summary>null until Phase 3 export-path capture lands (best-effort annotation).</summary>
            public string? ActorPath { get; set; }
            public string? NetGuid;
            public bool Destroyed;
            public List<OpenCloseRecord> OpenClose = new();
            public List<BunchRecord> Bunches = new();
            public List<ContentBlockRecord> Blocks = new();
            /// <summary>Layer 1 — per-bunch property-change decode output, populated by the
            /// post-pass via <see cref="ActorPropertyReader"/>. Null until the post-pass runs.</summary>
            public List<DecodedBunchProperty>? DecodedBunches;
        }
    }
}
