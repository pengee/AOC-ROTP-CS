using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Why a packet's GT header walk stopped before reaching the byte-rounded end
    /// of the payload. The shipping client aborts the remaining stream of one
    /// packet the moment a bunch header fails to parse (SetError) — so any non-NONE
    /// value here represents a packet the client would also have stopped on.
    /// </summary>
    public enum GtFailReason
    {
        /// <summary>Walk reached TotalBits or exited cleanly before any failure.</summary>
        None = 0,
        /// <summary>Outer header (ParseOuterHeader) returned !Ok (too short, under-bounds).</summary>
        OuterFail = 1,
        /// <summary>ChIndex SIP returned null (reader overflowed mid-SIP).</summary>
        ChannelSipOverflow = 2,
        /// <summary>ParseStaticName returned null (hardcoded out of range, FString garbage, or overflowed num read).</summary>
        NameFail = 3,
        /// <summary>BunchDataBits read overflowed the reader (SerializeInt bailed mid-read).</summary>
        BdbOverflow = 4,
        /// <summary>BunchDataBits > RemainingBits — the client would SetError and abort.</summary>
        BdbOverrun = 5,
        /// <summary>Safety cap (4096 bunches) tripped — would never happen on a valid packet.</summary>
        SafetyTripped = 6,
    }

    /// <summary>
    /// Per-packet output of the ground-truth (GT) header walk. Reuses the shipped
    /// <see cref="BunchRecord"/> and <see cref="OpenCloseRecord"/> shapes so the
    /// existing <see cref="ReplayJsonEmitter"/> can serialize GT channels without
    /// any new DTOs (Stage 1 L2 diff runs the shipped and GT emitters side by
    /// side and compares the resulting JSON).
    /// </summary>
    /// <param name="PktIdx">Index of the delivering packet within the replay fixture.</param>
    /// <param name="OriginalSeq">The delivering packet's original sequence.</param>
    /// <param name="OuterOk">Whether the outer header parsed within bounds.</param>
    /// <param name="BunchStreamStartBit">The derived bunch-stream start (Stage 0 ground truth).</param>
    /// <param name="TotalBits">The byte-rounded packet bit count used as the walk bound.</param>
    /// <param name="BunchBitsWindow">The fixture's narrower bunch window (BunchBits); tail is measured against this.</param>
    /// <param name="BunchCount">Number of bunch headers successfully walked.</param>
    /// <param name="FirstBunchChannel">The first walked bunch's channel (or -1 if no bunches).</param>
    /// <param name="FailReason">Why the walk stopped; <see cref="GtFailReason.None"/> if it ran to the end.</param>
    /// <param name="FailBit">Bit position at which the walk stopped (header end or fail).</param>
    /// <param name="LastBunchEndBit">End of the last successfully walked bunch (DataStartBit + BunchDataBits); equals BunchStreamStartBit if no bunches.</param>
    /// <param name="WindowTail">LastBunchEndBit − (BunchStreamStartBit + BunchBitsWindow). 0 = exhausted fixture window; positive = walk ended early; negative = walk went past (rare).</param>
    public readonly record struct GtPacketRecord(
        int PktIdx,
        ushort OriginalSeq,
        bool OuterOk,
        int BunchStreamStartBit,
        int TotalBits,
        int BunchBitsWindow,
        int BunchCount,
        int FirstBunchChannel,
        GtFailReason FailReason,
        int FailBit,
        int LastBunchEndBit,
        int WindowTail);

    /// <summary>
    /// Stage 1 (2026-09-02) ground-truth packet path. A standalone, client-faithful
    /// sequential walk through the outer header and every bunch header. The walk:
    /// <list type="bullet">
    ///   <item>reuses <see cref="PacketParser.ParseOuterHeader"/> verbatim (Stage 0 ground truth);</item>
    ///   <item>reuses <see cref="PacketParser.ParseBunchHeader"/> with <c>enforceChannelCap: false</c>
    ///         so the ChIndex SIP has no own bound (client reads unconditional SIP);</item>
    ///   <item>loops to <c>TotalBits</c> (the byte-rounded payload, the client's NumBits) with a
    ///         4096-bunch safety cap that is never expected to fire;</item>
    ///   <item>stops on the first null header (client: SetError aborts the remainder of the packet);</item>
    ///   <item>applies the same channel-creation gate as <see cref="FullReplayReader.Run"/> so the
    ///         dual-run diff isolates header/framing differences, not gating differences.</item>
    /// </list>
    /// Content blocks are intentionally NOT walked here — that's Stage 2. The GT path produces
    /// per-channel <see cref="BunchRecord"/> + <see cref="OpenCloseRecord"/> lists that the shipped
    /// emitter already knows how to serialize, so the L2 diff stays DTO-free.
    /// </summary>
    public sealed class GtPacketPath
    {
        /// <summary>4096-bunch safety cap per packet; the real client has no cap. Reported if tripped.</summary>
        public const int SafetyMaxBunches = 4096;
        /// <summary>Sanity bound for ChIndex in the per-channel re-walk. A bunch whose ChIndex SIP
        /// decodes above this is a misread into post-bunch garbage (the cap is OFF in the GT path
        /// to match client-faithful ChIndex reads). The shipped reader's 100k defensive cap is
        /// too loose to keep the channel dict clean here — use 100k anyway, but the channel dict
        /// uses <c>int</c> keys, so a uint that casts to a negative int is rejected by the re-walk.</summary>
        public const uint SaneChannelMax = 100_000;

        /// <summary>Walk one packet. The result is returned; the caller's collections are not mutated.</summary>
        public static GtPacketRecord WalkPacket(ReplayPacket pkt)
        {
            // 1) Outer header (Stage 0-verified verbatim)
            ParsedOuterHeader outer = PacketParser.ParseOuterHeader(pkt.Raw, PacketDirection.ServerToClient);
            int bunchBitsWindow = pkt.BunchBits;
            if (!outer.Ok)
            {
                return new GtPacketRecord(
                    PktIdx: 0,                  // caller sets
                    OriginalSeq: pkt.OriginalSeq,
                    OuterOk: false,
                    BunchStreamStartBit: outer.BunchStreamStartBit,
                    TotalBits: outer.TotalBits,
                    BunchBitsWindow: bunchBitsWindow,
                    BunchCount: 0,
                    FirstBunchChannel: -1,
                    FailReason: GtFailReason.OuterFail,
                    FailBit: outer.BunchStreamStartBit,
                    LastBunchEndBit: outer.BunchStreamStartBit,
                    WindowTail: outer.BunchStreamStartBit - (outer.BunchStreamStartBit + bunchBitsWindow));
            }

            // 2) Bunch walk. The walk bound is the fixture's narrower bunch window
            // (BunchBits) — the same reference the shipped BunchFramingWalker uses
            // (see BunchFramingWalker.cs:265: `dist = |lastEnd - (start + pkt.BunchBits)|`).
            // The window's end is also bounded by TotalBits so a header that would
            // read past the byte-rounded payload aborts cleanly. The 4096-bunch
            // safety cap is unreachable on a real AoC packet.
            int walkEnd = Math.Min(outer.BunchStreamStartBit + bunchBitsWindow, outer.TotalBits);
            Ue5BitReader reader = new Ue5BitReader(pkt.Raw, outer.TotalBits)
            {
                Position = outer.BunchStreamStartBit
            };

            int firstChannel = -1;
            int count = 0;
            int failBit = -1;
            int lastEnd = outer.BunchStreamStartBit;
            GtFailReason fail = GtFailReason.None;

            while (reader.Position < walkEnd && count < SafetyMaxBunches)
            {
                int before = reader.Position;
                ParsedBunch? bunch = PacketParser.ParseBunchHeader(
                    ref reader, walkEnd, enforceChannelCap: false);
                if (bunch is null)
                {
                    failBit = before;
                    fail = reader.Overflowed ? GtFailReason.BdbOverflow : GtFailReason.NameFail;
                    break;
                }

                if (count == 0)
                {
                    if (bunch.Channel > int.MaxValue) firstChannel = -1;
                    else firstChannel = (int)bunch.Channel;
                }
                count++;

                int nextPos = bunch.DataStartBit + (int)bunch.BunchDataBits;
                if (nextPos > walkEnd)
                {
                    // The client would SetError here (pos + BDB > NumBits).
                    failBit = nextPos;
                    fail = GtFailReason.BdbOverrun;
                    break;
                }
                lastEnd = nextPos;
                reader.Position = nextPos;
            }

            if (count >= SafetyMaxBunches && reader.Position < walkEnd)
            {
                fail = GtFailReason.SafetyTripped;
                failBit = reader.Position;
            }

            // Window tail: lastEnd − (bunchStreamStart + bunchBitsWindow). 0 = walk
            // exactly exhausted the fixture window; positive = walk ended early
            // (i.e. the walk stopped before the window's end without a fail reason
            // other than None — would be None here, so this case is impossible);
            // negative = walk ended past the window (the bunch's declared BDB
            // extends past the fixture window; documented as an exclusion).
            int windowTail = lastEnd - (outer.BunchStreamStartBit + bunchBitsWindow);

            return new GtPacketRecord(
                PktIdx: 0,                  // caller sets via the wrapper
                OriginalSeq: pkt.OriginalSeq,
                OuterOk: true,
                BunchStreamStartBit: outer.BunchStreamStartBit,
                TotalBits: outer.TotalBits,
                BunchBitsWindow: bunchBitsWindow,
                BunchCount: count,
                FirstBunchChannel: firstChannel,
                FailReason: fail,
                FailBit: failBit,
                LastBunchEndBit: lastEnd,
                WindowTail: windowTail);
        }

        // ── Full-replay walk + dual-run output ─────────────────────────────────

        /// <summary>One pass over the entire replay fixture: GT walk + per-channel records + a per-packet log.</summary>
        public GtRunResult Run(ReplayData replay)
        {
            var result = new GtRunResult();
            Dictionary<int, GtChannelState> channels = new();

            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                GtPacketRecord rec = WalkPacket(pkt) with { PktIdx = i };

                if (pkt.BunchBits == 0)
                {
                    // NMT / keepalive packets have no bunch stream; just record
                    // the outer result.
                    result.Packets.Add(rec);
                    continue;
                }

                // Re-walk to record per-channel records. Cheap: same parse,
                // same bounds as the WalkPacket call above. The re-walk stops
                // on the first bunch whose ChIndex decodes above SaneChannelMax
                // — that's a read past the real bunches into garbage. A uint
                // value that doesn't fit in int is also a misread (the dict
                // uses int keys).
                int walkEnd = Math.Min(rec.BunchStreamStartBit + rec.BunchBitsWindow, rec.TotalBits);
                Ue5BitReader reader = new Ue5BitReader(pkt.Raw, rec.TotalBits)
                {
                    Position = rec.BunchStreamStartBit
                };
                int bunchIdx = 0;
                while (reader.Position < walkEnd)
                {
                    int before = reader.Position;
                    ParsedBunch? bunch = PacketParser.ParseBunchHeader(
                        ref reader, walkEnd, enforceChannelCap: false);
                    if (bunch is null) break;
                    if (bunch.Channel > SaneChannelMax) break;

                    // Channel-creation gate (mirrors FullReplayReader.Run).
                    bool isOpen = bunch.IsOpen;
                    bool isClose = bunch.IsClose;
                    bool isReliable = bunch.IsReliable;
                    bool isPartial = bunch.IsPartial;
                    bool isFirstOnChannel = !channels.ContainsKey((int)bunch.Channel);
                    bool passesGate = isReliable || (isOpen && (isClose || isPartial));
                    bool ignored = isFirstOnChannel && !passesGate;

                    if (!ignored)
                    {
                        GtChannelState st = GetOrAdd(channels, (int)bunch.Channel);
                        st.Bunches.Add(new BunchRecord(
                            i, pkt.OriginalSeq, bunchIdx,
                            bunch.Kind.ToString(), (int)bunch.BunchDataBits, (int)bunch.CheckSequence));
                        if (bunch.Kind == BunchType.ActorOpen)
                        {
                            st.OpenClose.Add(new OpenCloseRecord(
                                "open_complete", (int)bunch.Channel, (int)bunch.CheckSequence, pkt.OriginalSeq));
                        }
                        else if (bunch.Kind == BunchType.ActorClose)
                        {
                            st.Destroyed = true;
                            st.OpenClose.Add(new OpenCloseRecord(
                                "close", (int)bunch.Channel, (int)bunch.CheckSequence, pkt.OriginalSeq));
                        }
                    }

                int nextPos = bunch.DataStartBit + (int)bunch.BunchDataBits;
                if (nextPos > walkEnd) break;
                reader.Position = nextPos;
                bunchIdx++;
            }

                result.Packets.Add(rec);
            }

            result.Channels = channels;
            return result;
        }

        private static GtChannelState GetOrAdd(Dictionary<int, GtChannelState> channels, int channel)
        {
            if (channels.TryGetValue(channel, out var st)) return st;
            st = new GtChannelState { ChIndex = channel, Type = ChannelType(channel) };
            channels[channel] = st;
            return st;
        }

        private static string ChannelType(int ch) => ch switch
        {
            0 => "Control",
            1 => "Voice",
            2 => "DataStream",
            _ => "Actor",
        };

        /// <summary>One GT channel's accumulated state (mirrors ChannelRecord's bunch/lifecycle fields).</summary>
        public sealed class GtChannelState
        {
            public int ChIndex;
            public string Type = "";
            public bool Destroyed;
            public List<OpenCloseRecord> OpenClose = new();
            public List<BunchRecord> Bunches = new();
        }

        /// <summary>Result of a full-replay GT walk.</summary>
        public sealed class GtRunResult
        {
            public List<GtPacketRecord> Packets { get; } = new();
            public Dictionary<int, GtChannelState> Channels { get; set; } = new();
        }
    }
}
