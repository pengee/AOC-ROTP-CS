using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// One channel's block-agreement summary from the dual-run diff.
    /// </summary>
    public readonly record struct ChannelAlignment(
        int ChIndex,
        int ShippedBlockCount,
        int GtBlockCount,
        int AgreedCount,
        int DisagreedCount,
        (ContentBlockReader.BlockType Ship, ContentBlockReader.BlockType Gt)? DominantDisagreement);

    /// <summary>
    /// Per-bunch dual-run alignment. One row per bunch the shipped reader walked.
    /// </summary>
    public readonly record struct BunchAlignment(
        int PktIdx,
        int BunchIdx,
        int Channel,
        int ContentShift,
        int ShippedBlockCount,
        int GtBlockCount,
        int Agreed,
        int Disagreed,
        int GtFailCount);

    /// <summary>
    /// Aggregate result of the dual-run diff.
    /// </summary>
    public sealed class GtDualRunResult
    {
        /// <summary>Histogram of the shipped reader's per-bunch ContentShift values: [-2, -1, 0, +1, +2].</summary>
        public int[] ShiftHistogram { get; } = new int[5]; // indexed by (s + 2)

        /// <summary>Of the non-zero-shift bunches, how many did the GT strict walk parse at shift 0?</summary>
        public int ShiftedBunchesStrictParsesAtZero { get; set; }

        /// <summary>Of the non-zero-shift bunches, how many did the GT strict walk fail on entirely (no blocks at shift 0)?</summary>
        public int ShiftedBunchesStrictFailsAtZero { get; set; }

        /// <summary>Per-block agreement count by BlockType (key: shared type, 0..3).</summary>
        public int[] AgreeByType { get; } = new int[4];

        /// <summary>Per-block disagreement count by shipped BlockType (key: shipped type, 0..3).</summary>
        public int[] DisagreeByType { get; } = new int[4];

        /// <summary>Disagreement pairs (shippedType, gtType) → count.</summary>
        public Dictionary<(ContentBlockReader.BlockType, ContentBlockReader.BlockType), int> DisagreementPairs { get; } = new();

        /// <summary>Channel set differences: only in the shipped reader, only in the GT path, in both.</summary>
        public (HashSet<int> OnlyShipped, HashSet<int> OnlyGt, HashSet<int> Both) ChannelSetDiff { get; set; }

        /// <summary>Per-channel alignment summary.</summary>
        public List<ChannelAlignment> ChannelAlignments { get; } = new();

        /// <summary>Per-bunch alignment (one row per shipped-walked bunch).</summary>
        public List<BunchAlignment> BunchAlignments { get; } = new();

        /// <summary>The bunches with GtFailCount >= 2 (Stage 2 residual).</summary>
        public List<BunchAlignment> MultiFailBunches { get; } = new();
    }

    /// <summary>
    /// Stage 3 (2026-09-03) — dual-run diff. Runs the shipped reader and the GT
    /// content path over the same fixture (with the Stage 2.5 cursor-snap in
    /// place), and produces a per-bunch, per-block, per-channel diff.
    ///
    /// The shipped reader's per-bunch block list is re-derived by walking the
    /// shipped framing walker (which applies the ±1/±2 ContentShift probe) and
    /// then reading blocks via the same ContentBlockReader the shipped reader
    /// uses. This avoids the need to expose the shipped reader's internal
    /// per-channel state and gives us a per-bunch (pktIdx, bunchIdx) → block
    /// list mapping that the diff can align against the GT path's.
    /// </summary>
    public sealed class GtDualRunDiff
    {
        public GtDualRunResult Run(ReplayData replay)
        {
            GtDualRunResult result = new();

            // ── Per-packet shipped framing walk + per-bunch shipped block walk ─
            // shipFraming[(pktIdx, bunchIdx)] = (channel, contentShift)
            // shipBlocks[(pktIdx, bunchIdx)] = list of ContentBlockRecord (re-walked
            // from the shipped framing's per-bunch content window).
            var shipFraming = new Dictionary<(int, int), (int Channel, int ContentShift)>();
            var shipBlocksByKey = new Dictionary<(int, int), List<ContentBlockRecord>>();
            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                List<BunchChunk> chunks = BunchFramingWalker.FramePacket(rp);
                ParsedOuterHeader outer = PacketParser.ParseOuterHeader(rp.Raw, PacketDirection.ServerToClient);
                if (!outer.Ok) continue;
                for (int k = 0; k < chunks.Count; k++)
                {
                    BunchChunk c = chunks[k];
                    int slot = c.ContentShift switch { -2 => 0, -1 => 1, 0 => 2, 1 => 3, 2 => 4, _ => 2 };
                    result.ShiftHistogram[slot]++;
                    shipFraming[(i, k)] = (c.Channel, c.ContentShift);

                    // Re-walk the bunch's content with the SAME ContentShift
                    // the shipped reader used. The ContentStartBit the shipped
                    // reader used is c.ContentStartBit; we apply c.ContentShift
                    // (which is already baked into the chunk), so the effective
                    // content start is c.ContentStartBit + c.ContentShift.
                    int effectiveStart = c.ContentStartBit + c.ContentShift;
                    int effectiveBits = c.ContentBitCount - c.ContentShift;
                    if (effectiveBits <= 0 || effectiveStart + effectiveBits > outer.TotalBits)
                    {
                        shipBlocksByKey[(i, k)] = new List<ContentBlockRecord>();
                        continue;
                    }
                    Ue5BitReader r = new Ue5BitReader(rp.Raw, outer.TotalBits) { Position = effectiveStart };
                    r.SetBunchEnd(effectiveStart + effectiveBits);
                    var blocks = new List<ContentBlockRecord>();
                    int blockIdx = 0;
                    while (true)
                    {
                        ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                            ref r, capturePayload: true, forceUnconditionalGuid: true);
                        if (bn is null) break;
                        ContentBlockReader.ContentBlock b = bn.Value;
                        if (b.HardOverflow)
                        {
                            // Mark as malformed and stop the bunch walk.
                            blocks.Add(new ContentBlockRecord(
                                blockIdx++,
                                b.Type.ToString() + ":MALFORMED",
                                $"ObjectId:{b.SubGuid.ObjectId}|ServerId:0|Randomizer:0",
                                b.PayloadBits,
                                Properties: null));
                            break;
                        }
                        string sub = b.Type is ContentBlockReader.BlockType.DynamicSubObject
                            or ContentBlockReader.BlockType.StablyNamedSubObject
                            ? $"ObjectId:{b.SubGuid.ObjectId}|ServerId:0|Randomizer:0"
                            : "";
                        blocks.Add(new ContentBlockRecord(
                            blockIdx++, b.Type.ToString(), sub, b.PayloadBits, Properties: null));
                    }
                    shipBlocksByKey[(i, k)] = blocks;
                }
            }

            // ── GT content path ────────────────────────────────────────────────
            GtContentPath.GtContentRunResult gt = new GtContentPath().Run(replay);
            var gtBlocksByKey = new Dictionary<(int, int), List<GtBlockRecord>>();
            var gtBunchesByKey = new Dictionary<(int, int), GtBunchRecord>();
            foreach (GtBunchRecord b in gt.Bunches) gtBunchesByKey[(b.PktIdx, b.BunchIdx)] = b;
            foreach (GtBlockRecord b in gt.Blocks)
            {
                if (!gtBlocksByKey.TryGetValue((b.PktIdx, b.BunchIdx), out var list))
                {
                    list = new List<GtBlockRecord>();
                    gtBlocksByKey[(b.PktIdx, b.BunchIdx)] = list;
                }
                list.Add(b);
            }

            // ── Per-bunch alignment ────────────────────────────────────────────
            // For each shipped-walked (pktIdx, bunchIdx):
            //   - look up the GT bunch + blocks
            //   - align k-th block pair; track per-type counts
            //   - track ContentShift distribution
            foreach (KeyValuePair<(int PktIdx, int BunchIdx), (int Channel, int ContentShift)> kv in shipFraming)
            {
                int pktIdx = kv.Key.PktIdx;
                int bunchIdx = kv.Key.BunchIdx;
                int ch = kv.Value.Channel;
                int shift = kv.Value.ContentShift;

                gtBunchesByKey.TryGetValue((pktIdx, bunchIdx), out GtBunchRecord gtB);
                gtBlocksByKey.TryGetValue((pktIdx, bunchIdx), out List<GtBlockRecord>? gtBlocks);
                gtBlocks ??= new List<GtBlockRecord>();
                shipBlocksByKey.TryGetValue((pktIdx, bunchIdx), out List<ContentBlockRecord>? shipBlocks);
                shipBlocks ??= new List<ContentBlockRecord>();

                // D1: of the shifted bunches, can the GT strict walk parse at shift 0?
                if (shift != 0)
                {
                    if (gtBlocks.Count > 0) result.ShiftedBunchesStrictParsesAtZero++;
                    else result.ShiftedBunchesStrictFailsAtZero++;
                }

                // D2: per-bunch block alignment.
                int agreed = 0, disagreed = 0;
                int n = Math.Min(shipBlocks.Count, gtBlocks.Count);
                for (int k = 0; k < n; k++)
                {
                    ContentBlockRecord sBlock = shipBlocks[k];
                    GtBlockRecord gBlock = gtBlocks[k];
                    ContentBlockReader.BlockType sType = ParseBlockType(sBlock.Type);
                    bool sHasSub = sType is ContentBlockReader.BlockType.DynamicSubObject
                        or ContentBlockReader.BlockType.StablyNamedSubObject;
                    bool sameType = sType == gBlock.Type;
                    bool sameSub = !sHasSub || sBlock.SubGuid == $"ObjectId:{gBlock.SubGuidObjectId}|ServerId:0|Randomizer:0";
                    if (sameType && sameSub)
                    {
                        agreed++;
                        if ((int)sType >= 0 && (int)sType < 4) result.AgreeByType[(int)sType]++;
                    }
                    else
                    {
                        disagreed++;
                        if ((int)sType >= 0 && (int)sType < 4) result.DisagreeByType[(int)sType]++;
                        var key = (sType, gBlock.Type);
                        result.DisagreementPairs.TryGetValue(key, out int dn);
                        result.DisagreementPairs[key] = dn + 1;
                    }
                }

                result.BunchAlignments.Add(new BunchAlignment(
                    PktIdx: pktIdx,
                    BunchIdx: bunchIdx,
                    Channel: ch,
                    ContentShift: shift,
                    ShippedBlockCount: shipBlocks.Count,
                    GtBlockCount: gtBlocks.Count,
                    Agreed: agreed,
                    Disagreed: disagreed,
                    GtFailCount: gtB.BlockCount > 0 || gtBlocks.Count > 0 ? gtB.FailCount : 0));

                if ((gtB.BlockCount > 0 || gtBlocks.Count > 0) && gtB.FailCount >= 2)
                {
                    result.MultiFailBunches.Add(result.BunchAlignments[^1]);
                }
            }

            // ── D3: channel-set diff ────────────────────────────────────────────
            HashSet<int> shipChannels = new();
            foreach (var kv in shipBlocksByKey.Values.SelectMany(b => b).Select(b => -1)) { }
            foreach (BunchAlignment ba in result.BunchAlignments) shipChannels.Add(ba.Channel);
            HashSet<int> gtChannels = new();
            foreach (GtBunchRecord b in gt.Bunches) gtChannels.Add(b.Channel);
            HashSet<int> onlyShipped = new(shipChannels); onlyShipped.ExceptWith(gtChannels);
            HashSet<int> onlyGt = new(gtChannels); onlyGt.ExceptWith(shipChannels);
            HashSet<int> both = new(shipChannels); both.IntersectWith(gtChannels);
            result.ChannelSetDiff = (onlyShipped, onlyGt, both);

            // ── Per-channel alignment (D2) ──────────────────────────────────────
            foreach (int ch in shipChannels.Union(gtChannels).OrderBy(k => k))
            {
                int shipBlockCount = result.BunchAlignments.Where(b => b.Channel == ch).Sum(b => b.ShippedBlockCount);
                int gtBlockCount = result.BunchAlignments.Where(b => b.Channel == ch).Sum(b => b.GtBlockCount);
                int ag = result.BunchAlignments.Where(b => b.Channel == ch).Sum(b => b.Agreed);
                int dis = result.BunchAlignments.Where(b => b.Channel == ch).Sum(b => b.Disagreed);
                (ContentBlockReader.BlockType, ContentBlockReader.BlockType)? dom = null;
                if (dis > 0 && result.DisagreementPairs.Count > 0)
                {
                    dom = result.DisagreementPairs.OrderByDescending(kv => kv.Value).First().Key;
                }
                result.ChannelAlignments.Add(new ChannelAlignment(
                    ch, shipBlockCount, gtBlockCount, ag, dis, dom));
            }

            return result;
        }

        private static ContentBlockReader.BlockType ParseBlockType(string s) => s switch
        {
            "DynamicSubObject" => ContentBlockReader.BlockType.DynamicSubObject,
            "StablyNamedSubObject" => ContentBlockReader.BlockType.StablyNamedSubObject,
            "ActorRootRepLayout" => ContentBlockReader.BlockType.ActorRootRepLayout,
            "ActorRootNoRepLayout" => ContentBlockReader.BlockType.ActorRootNoRepLayout,
            _ => ContentBlockReader.BlockType.ActorRootRepLayout,
        };
    }
}
