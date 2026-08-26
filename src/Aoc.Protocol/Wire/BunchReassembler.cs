namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Reassembles partial bunch chains from parsed packets.
    ///
    /// UE5 splits large bunches across multiple packets when they exceed MTU.
    /// Each fragment has <c>partial_initial</c> / <c>partial_final</c> flags.
    /// A complete chain is:
    ///
    ///   partial_initial=1, partial_final=0  (first fragment)
    ///   partial_initial=0, partial_final=0  (zero or more middle fragments)
    ///   partial_initial=0, partial_final=1  (last fragment)
    ///
    /// Port of <c>bunch_reassembler.cpp</c> (128 lines, two-pass algorithm).
    /// Ground truth: C++ reference in <c>AOC-ROTP/src/protocol/wire/bunch_reassembler.cpp</c>.
    ///
    /// Single-fragment bunches (<c>partial=0</c>, OR <c>partial_initial=1</c> AND
    /// <c>partial_final=1</c>) are NOT considered fragments and are NOT added
    /// to the skip set.
    /// </summary>
    public static class BunchReassembler
    {
        /// <summary>
        /// A fully reassembled logical bunch, produced by walking partial chains.
        /// </summary>
        /// <param name="Header">Copy of first fragment's header with <c>BunchDataBits</c> set to total.</param>
        /// <param name="Data">Packed payload bytes (LSB-first per byte).</param>
        /// <param name="TotalBits">Sum of all fragment <c>BunchDataBits</c>.</param>
        /// <param name="Direction">Packet direction (from source packets).</param>
        /// <param name="SourcePktFirst">Index of first fragment's source packet.</param>
        /// <param name="SourcePktLast">Index of last fragment's source packet.</param>
        public readonly record struct ReassembledBunch(
            ParsedBunch Header,
            byte[] Data,
            int TotalBits,
            PacketDirection Direction,
            int SourcePktFirst,
            int SourcePktLast);

        /// <summary>
        /// Fragment key = (packet_index, bunch_index_within_packet). Identifies
        /// a specific parsed bunch that should be suppressed from normal handling
        /// because it is part of a reassembled chain.
        /// </summary>
        /// <param name="PktIndex">The index of the packet containing this fragment.</param>
        /// <param name="BunchIndex">The index of the bunch within that packet.</param>
        public readonly record struct FragmentKey(int PktIndex, int BunchIndex);

        /// <summary>
        /// Result of the reassembly pass: reassembled bunches and the set of
        /// fragment keys that should be skipped during downstream processing.
        /// </summary>
        /// <param name="Bunches">Fully reassembled logical bunches.</param>
        /// <param name="SkipSet">Fragment keys to suppress.</param>
        public readonly record struct ReassemblyResult(
            List<ReassembledBunch> Bunches,
            HashSet<FragmentKey> SkipSet);

        /// <summary>
        /// Internal fragment record for tracking partial bunches during reassembly.
        /// Matches C++ <c>Fragment</c> struct (bunch_reassembler.cpp lines 15-22).
        /// </summary>
        private struct Fragment
        {
            public int PktIndex;
            public int BunchIndex;
            public ParsedBunch Bunch;
            public ReadOnlyMemory<byte> RawBuffer;
        }

        /// <summary>
        /// Reassemble partial bunch chains from a sequence of parsed packets.
        ///
        /// Two-pass algorithm (C++ bunch_reassembler.cpp lines 68-126):
        ///
        /// Pass 1 (lines 71-86): Collect partial bunches per channel, in packet order.
        /// Pass 2 (lines 88-123): Find complete chains per channel, reassemble.
        ///
        /// </summary>
        /// <param name="packets">
        /// Sequence of parsed packets (must be in packet order).
        /// </param>
        /// <param name="rawBuffers">
        /// Raw packet buffers corresponding to each parsed packet.
        /// Must be the same length as <paramref name="packets"/>.
        /// </param>
        /// <param name="direction">
        /// Packet direction. All packets in a reassembly batch share the same direction.
        /// </param>
        /// <returns>
        /// Reassembled bunches and the set of fragment keys to skip.
        /// </returns>
        public static ReassemblyResult Reassemble(
            IEnumerable<ParsedPacket> packets,
            IEnumerable<ReadOnlyMemory<byte>> rawBuffers,
            PacketDirection direction = PacketDirection.ServerToClient)
        {
            var bunches = new List<ReassembledBunch>();
            var skipSet = new HashSet<FragmentKey>();

            // Convert to arrays for indexed access
            var packetArray = packets as ParsedPacket[] ?? packets.ToArray();
            var bufferArray = rawBuffers as ReadOnlyMemory<byte>[] ?? rawBuffers.ToArray();

            // ── Pass 1: collect partial bunches per channel, in packet order ──
            // C++ lines 71-86: std::unordered_map<uint32_t, std::vector<Fragment>>
            var partialByChannel = new Dictionary<uint, List<Fragment>>();

            for (int pktIdx = 0; pktIdx < packetArray.Length; pktIdx++)
            {
                var packet = packetArray[pktIdx];
                if (packet == null) continue;

                ReadOnlyMemory<byte> rawBuf = pktIdx < bufferArray.Length ? bufferArray[pktIdx] : default;

                for (int bIdx = 0; bIdx < packet.Bunches.Count; bIdx++)
                {
                    var b = packet.Bunches[bIdx];
                    if (b == null || !b.IsPartial) continue;

                    if (!partialByChannel.TryGetValue(b.Channel, out var channelFragments))
                    {
                        channelFragments = new List<Fragment>();
                        partialByChannel[b.Channel] = channelFragments;
                    }

                    channelFragments.Add(new Fragment
                    {
                        PktIndex = pktIdx,
                        BunchIndex = bIdx,
                        Bunch = b,
                        RawBuffer = rawBuf,
                    });
                }
            }

            // ── Pass 2: find complete chains per channel, reassemble ──
            // C++ lines 88-123: walk fragments; start chain at partial_initial;
            // extend with middle fragments; complete at partial_final.
            foreach (var (_, fragments) in partialByChannel)
            {
                var currentChain = new List<Fragment>();

                foreach (var frag in fragments)
                {
                    var b = frag.Bunch;

                    if (b.PartialInitial)
                    {
                        // C++ line 97-108: new chain starts here
                        // Drop any previous incomplete chain (don't add to skip_set)
                        currentChain.Clear();

                        if (b.PartialFinal)
                        {
                            // C++ lines 102-106: self-contained single-fragment bunch
                            // NOT a chain to reassemble; skip_set should NOT contain it
                            currentChain.Clear();
                            continue;
                        }

                        currentChain.Add(frag);
                    }
                    else if (currentChain.Count > 0)
                    {
                        // C++ lines 109-118: middle fragment with open chain
                        currentChain.Add(frag);

                        if (b.PartialFinal)
                        {
                            // Complete chain! Reassemble + mark fragments for skip.
                            foreach (var f in currentChain)
                                skipSet.Add(new FragmentKey(f.PktIndex, f.BunchIndex));

                            bunches.Add(FinalizeChain(currentChain, direction));
                            currentChain.Clear();
                        }
                    }
                    // else: middle fragment with no initial → dangling, ignore (C++ line 120)
                }
                // Any leftover currentChain is an incomplete chain — discard (C++ line 122)
            }

            return new ReassemblyResult(bunches, skipSet);
        }

        /// <summary>
        /// Concatenate the payload bits of a chain of fragments into a single
        /// reassembled buffer.
        ///
        /// Port of <c>finalize_chain()</c> (bunch_reassembler.cpp lines 26-64).
        /// Matches Python reassembly loop 1000-1015.
        /// </summary>
        private static ReassembledBunch FinalizeChain(List<Fragment> chain, PacketDirection direction)
        {
            var first = chain[0];
            var last = chain[^1];

            // C++ lines 34-36: copy header from first fragment, override partial flags
            var header = new ParsedBunch
            {
                IsControl = first.Bunch.IsControl,
                IsOpen = first.Bunch.IsOpen,
                IsClose = first.Bunch.IsClose,
                CloseReason = first.Bunch.CloseReason,
                IsPaused = first.Bunch.IsPaused,
                IsReliable = first.Bunch.IsReliable,
                Channel = first.Bunch.Channel,
                ChannelName = first.Bunch.ChannelName,
                HasPackageMapExports = first.Bunch.HasPackageMapExports,
                HasMustMapGuids = first.Bunch.HasMustMapGuids,
                IsPartial = first.Bunch.IsPartial,
                PartialInitial = true,
                PartialHasCompExport = first.Bunch.PartialHasCompExport,
                PartialFinal = true,  // synthetic: treat as single complete bunch
                BunchDataBits = 0,  // computed below
                DataStartBit = first.Bunch.DataStartBit,
                HeaderBits = first.Bunch.HeaderBits,
                CheckSequence = first.Bunch.CheckSequence,
            };

            // C++ line 38-41: sum bunch_data_bits across all fragments
            int totalBits = 0;
            foreach (var f in chain)
                totalBits += (int)f.Bunch.BunchDataBits;

            header.BunchDataBits = (uint)totalBits;

            // C++ line 44: allocate output buffer
            var data = new byte[(totalBits + 7) / 8];

            // C++ lines 46-60: copy payload bits from each fragment in order
            int writePos = 0;
            foreach (var f in chain)
            {
                var rawBuffer = f.RawBuffer;
                int srcStart = f.Bunch.DataStartBit;
                int numBits = (int)f.Bunch.BunchDataBits;

                for (int i = 0; i < numBits; i++)
                {
                    int srcBit = srcStart + i;
                    int srcByte = srcBit >> 3;

                    if (srcByte < rawBuffer.Length)
                    {
                        byte bit = (byte)((rawBuffer.Span[srcByte] >> (srcBit & 7)) & 1);
                        if (bit != 0)
                            data[writePos >> 3] |= (byte)(1 << (writePos & 7));
                    }

                    writePos++;
                }
            }

            return new ReassembledBunch(
                header,
                data,
                totalBits,
                direction,
                first.PktIndex,
                last.PktIndex);
        }
    }
}
