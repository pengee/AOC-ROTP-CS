namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Direction of a UE5 packet on the wire.
    /// </summary>
    public enum PacketDirection { ServerToClient, ClientToServer }

    /// <summary>
    /// Parses UE5 game packets from raw bytes. Extracts the outer header (sequence, history window),
    /// AoC 48-bit custom field, PacketInfo flags, and iterates through all FNetBunches.
    /// </summary>
    public static class PacketParser
    {
        // AoC outer packet header bits: Magic(32) + SessionID(2) + ClientID(3) + HandshakeBit(1) = 38.
        public const int OuterHdrBits = 38;
        // Custom field between ack-history and PacketInfo — 48 bits (6 bytes).
        public const int CustomFieldBits = 48;
        // BunchDataBits upper bound for the S->C bunch-header SerializeInt.
        // 2026-09-12 ground truth (x64dbg BDB-MAX BP, 446 hits): the client reads BDB via
        // FBitReader::SerializeInt with Max = [conn+0xC0]<<3 = 8224 (1028 bytes) — NOT a
        // power of two, so the read is VARIABLE-WIDTH: 13 bits for values >= 32,
        // 14 bits for values < 32. The old 8192 (fixed-13) desynced the cursor by 1 bit
        // after every sub-32 BDB bunch (GT parse loss + the 12 width-14 reads per
        // 2000-packet capture). Writers must use the same Max.
        public const uint MaxPktBits = 8224;

        // C->S BunchDataBits bound: fixed-13 SerializeInt(8192) — VERIFIED by the
        // C->S SULV decode (wire/CS_Gameplay_Wire_Format.md). The 8224 variable-width
        // bound is S->C ONLY (what the client reads; x64dbg ground truth 2026-09-12).
        public const uint MaxBunchDataBits_CS = 1024 * 8;
        // Maximum channel sequence value for reliable bunch check sequences.
        public const uint MaxChSeq = 1024;
        // Exclusive upper bound on a hardcoded EName index. Client semantics
        // (IDA sub_168B8D0, T2.5): `if (index >= 0x2BF) SetError()`.
        public const uint MaxNetworkedHardcodedName = 0x2BF;

        /// <summary>
        /// Parse a complete UE5 game packet from raw bytes. Strips the UE5 termination bit, reads
        /// the 38-bit outer header, ack/history window, AoC custom field, PacketInfo, and all FNetBunches.
        /// </summary>
        /// <param name="data">The raw packet bytes (including termination bit).</param>
        /// <param name="direction">The packet direction (ServerToClient or ClientToServer).</param>
        /// <param name="bunchStartBit">
        /// Replay-only override: the bit offset within <paramref name="data"/> where the bunch
        /// stream begins (from the YLPR fixture's per-packet <c>BunchStartBit</c>). When provided
        /// (with <paramref name="bunchBits"/>), the outer header is skipped and bunches are parsed
        /// directly within [bunchStartBit, bunchStartBit+bunchBits). This matches the client's own
        /// framing exactly — re-deriving the bunch start from the outer-header model can be offset
        /// by a few bits, which shifts every channel/seq read (the x64dbg oracle shows our walker
        /// reading channel 85 where the client reads channel 3 at pkt 14289).
        /// </param>
        /// <param name="bunchBits">Replay-only override: the bunch-stream bit length.</param>
        /// <returns>The parsed packet with its bunches, or null if the data is too short.</returns>
        public static ParsedPacket? ParsePacket(
            ReadOnlySpan<byte> data,
            PacketDirection direction,
            int bunchStartBit = -1,
            int bunchBits = -1,
            bool enforceChannelCap = true)
        {
            if (data.Length < 4)
            {
                return null;
            }

            int outerBits = Ue5Primitives.StripTermination(data);
            if (outerBits < OuterHdrBits + 64)
            {
                return null;
            }

            int bunchStreamStart;
            int bunchStreamEnd;
            ParsedPacket packet;

            if (bunchStartBit >= 0 && bunchBits >= 0)
            {
                // Replay path: parse the fixture's authoritative bunch window directly.
                bunchStreamStart = bunchStartBit;
                bunchStreamEnd = Math.Min(bunchStartBit + bunchBits, outerBits);
                packet = new ParsedPacket
                {
                    InnerStartBit = bunchStreamStart,
                    InnerEndBit = bunchStreamEnd,
                };
            }
            else
            {
                // Outer header via the shared extraction (Stage 0 ground-truth oracle
                // uses ParseOuterHeader directly); same reads, same order, same
                // bounds checks as the pre-extraction inline code.
                ParsedOuterHeader outer = ParseOuterHeader(data, direction);
                if (!outer.Ok) { return null; }

                packet = new ParsedPacket
                {
                    InnerStartBit = OuterHdrBits,
                    InnerEndBit = outerBits,
                    HistWordCount = outer.HistWordCount,
                    AckSeq = outer.AckSeq,
                    Sequence = outer.Sequence,
                    History = outer.History,
                    CustomField = outer.CustomField,
                    HasPacketInfo = outer.HasPacketInfo,
                    JitterMs = outer.JitterMs,
                    HasServerFrame = outer.HasServerFrame,
                    FrameTimeByte = outer.FrameTimeByte,
                };

                bunchStreamStart = outer.BunchStreamStartBit;
                bunchStreamEnd = outerBits;
            }

            // Client semantics (IDA sub_4230D50, T2.5): the FInBunch reader's NumBits is the
            // FULL payload bit count (bytes × 8), not the fixture's narrower bunch window.
            // Bounding the reader at outerBits keeps every bounds/overflow decision — BDB
            // fit, FString length check — identical to the client's reader.
            Ue5BitReader bReader = new Ue5BitReader(data, outerBits)
            {
                Position = bunchStreamStart
            };

            // Bunch parsing loop. Client semantics (IDA sub_4230D50, T2.5): the client
            // reads while pos < NumBits, where NumBits is the FULL byte-rounded payload
            // (outerBits), not the fixture's narrower bunch window. The fixture window
            // ends <=15 bits before total (byte padding), too few bits for a header, so
            // bounding at outerBits is both client-exact and output-identical.
            const int maxBunches = 64;
            while (bReader.Position < outerBits && packet.Bunches.Count < maxBunches)
            {
                uint bdbMax = direction == PacketDirection.ClientToServer ? MaxBunchDataBits_CS : MaxPktBits;
                ParsedBunch? bunch = ParseBunchHeader(ref bReader, outerBits, enforceChannelCap, bdbMax);
                if (bunch == null) { break; }

                int nextPos = bunch.DataStartBit + (int) bunch.BunchDataBits;
                // Client semantics (IDA sub_4230D50, T2.5): the client bounds the payload
                // against NumBits (the full byte-rounded payload), not against the fixture's
                // narrower bunch window. Using outerBits here keeps the walk identical.
                if (nextPos > outerBits) { break; }
                bReader.Position = nextPos;

                packet.Bunches.Add(bunch);
            }

            return packet;
        }

        /// <summary>
        /// The parsed AoC outer packet header: everything between the 38-bit fixed
        /// prefix (magic/session/client/handshake) and the bunch stream — the packed
        /// seq/ack word, the ack-history window, the 48-bit custom field, and
        /// PacketInfo — plus the derived bunch-stream start bit.
        /// </summary>
        public struct ParsedOuterHeader
        {
            public ParsedOuterHeader()
            {
                History = [];
            }

            // True when the outer header parsed within bounds (ParsePacket returns non-null).
            public bool Ok;
            // Total packet bit count after UE5 termination-bit strip.
            public int TotalBits;
            // Number of ack-history window words (packed-word low nibble + 1).
            public uint HistWordCount;
            // Last-seen receiver sequence number (packed word bits 4-17, 14 bits).
            public ushort AckSeq;
            // Sender sequence number (packed word bits 18-31, 14 bits).
            public ushort Sequence;
            // The ack-history window words.
            public uint[] History = [];
            // The AoC 48-bit custom field.
            public ulong CustomField;
            // True when a PacketInfo (jitter) field is present.
            public bool HasPacketInfo;
            // Jitter in milliseconds (present only when HasPacketInfo).
            public uint JitterMs;
            // True when a server-frame-time byte is present.
            public bool HasServerFrame;
            // The server frame time byte (present only when HasServerFrame and direction is S→C).
            public byte FrameTimeByte;
            // Bit offset where the bunch stream starts (reader position after the outer reads).
            public int BunchStreamStartBit;
            // Whether any out-of-range read occurred (informational; ParsePacket ignores it,
            // matching the client reader's overflow-returns-0 semantics).
            public bool Overflowed;
        }

        /// <summary>
        /// Parse the AoC outer header (packed seq/ack word, history window, custom field,
        /// PacketInfo) from raw packet bytes and return the derived bunch-stream start bit.
        /// This is a verbatim extraction of the reads <see cref="ParsePacket"/> performs on
        /// its non-replay path — same reader, same field order, same bounds checks, same
        /// overflow tolerance — so the model can be diffed field-by-field against the YLPR
        /// fixture's per-packet metadata (Stage 0 ground-truth oracle) without parsing
        /// bunches.
        /// </summary>
        /// <param name="data">The raw packet bytes (including termination bit).</param>
        /// <param name="direction">The packet direction (ServerToClient or ClientToServer).</param>
        /// <returns>The parsed outer header; <see cref="ParsedOuterHeader.Ok"/> is false when the data is too short.</returns>
        public static ParsedOuterHeader ParseOuterHeader(ReadOnlySpan<byte> data, PacketDirection direction)
        {
            ParsedOuterHeader h = new()
            {
                TotalBits = Ue5Primitives.StripTermination(data)
            };

            if (data.Length < 4)
            {
                return h;
            }
            if (h.TotalBits < OuterHdrBits + 64)
            {
                return h;
            }

            Ue5BitReader reader = new Ue5BitReader(data, h.TotalBits)
            {
                Position = OuterHdrBits
            };

            // Packed header (32 bits)
            if (reader.RemainingBits < 32) { return h; }

            uint packedHdr = reader.ReadUInt32();
            h.HistWordCount = ((packedHdr & 0xF) + 1);
            h.AckSeq = (ushort) ((packedHdr >> 4) & 0x3FFF);
            h.Sequence = (ushort) ((packedHdr >> 18) & 0x3FFF);

            // History words
            h.History = new uint[h.HistWordCount];
            for (uint i = 0; i < h.HistWordCount; i++)
            {
                if (reader.RemainingBits < 32) { return h; }
                h.History[i] = reader.ReadUInt32();
            }

            // AoC custom field (48 bits)
            if (reader.RemainingBits < CustomFieldBits) { return h; }
            h.CustomField = reader.ReadBits(CustomFieldBits);

            // PacketInfo. 2026-09-13 (P1.4q-3, bit-exact vs the client's own parse on
            // pkt22/23): the ServerFrame bit (+ frame byte) exists ONLY when PacketInfo
            // is present — the client's outer header ends ONE bit earlier on hpi=0
            // packets (client bunch stream verified at TotalBits−39−... = one bit less
            // than the old unconditional model). Reading hsf unconditionally shifted
            // every hpi=0 packet's bunch stream +1 (or +9 with a phantom frame byte),
            // which was THE GT parse-loss root cause (ch3 958-996 missing).
            if (reader.RemainingBits > 0)
            {
                h.HasPacketInfo = reader.ReadBit() != 0;
                if (h.HasPacketInfo)
                {
                    h.JitterMs = reader.ReadSerializeInt(1024);
                    h.HasServerFrame = reader.ReadBit() != 0;
                    if (h.HasServerFrame && direction == PacketDirection.ServerToClient)
                    {
                        h.FrameTimeByte = reader.ReadUInt8();
                    }
                }
            }

            h.BunchStreamStartBit = reader.Position;
            h.Overflowed = reader.Overflowed;
            h.Ok = true;
            return h;
        }

        /// <summary>
        /// Parse a single FNetBunch header from the bit reader. Reads control flags, channel info,
        /// partial-bunch state, channel name, and data bit count. Returns null if parsing fails.
        /// </summary>
        /// <param name="reader">The bit reader positioned at the bunch header start (passed by ref to preserve cursor advances).</param>
        /// <param name="contentEndBits">The total bit count of the packet payload (used for bounds validation).</param>
        /// <param name="enforceChannelCap">When true (default), reject ChIndex SIPs above 100000 as a
        /// defensive desync guard. The shipping client has no such bound — it reads ChIndex as an
        /// unconditional SIP and lets the channel-creation gate decide. Stage 1's ground-truth
        /// reader passes false to mirror client-faithful behavior; the shipped pipeline keeps
        /// the default for safety.</param>
        /// <returns>The parsed bunch, or null if the header is invalid.</returns>
        public static ParsedBunch? ParseBunchHeader(
            ref Ue5BitReader reader,
            int contentEndBits,
            bool enforceChannelCap = true,
            uint bdbMax = MaxPktBits)
        {
            Ue5BitReader.Snapshot start = reader.Save();

            ParsedBunch bunch = new ParsedBunch
            {
                DataStartBit = reader.Position,
                IsControl = reader.ReadBit() != 0
            };

            if (bunch.IsControl)
            {
                bunch.IsOpen = reader.ReadBit() != 0;
                bunch.IsClose = reader.ReadBit() != 0;
                if (bunch.IsClose)
                {
                    bunch.CloseReason = reader.ReadSerializeInt(15);
                }
            }

            bunch.IsPaused = reader.ReadBit() != 0;
            bunch.IsReliable = reader.ReadBit() != 0;

            // Defensive sanity bound (B3-i, Phase 3). The client reads ChIndex as an
            // UNCONDITIONAL SIP with no own upper bound; a value this large can only be a
            // desynced header. Empirical replay analysis shows no real channel exceeds ~4200,
            // so this bound rejects nothing in-range and is defensive only — it does NOT move
            // the channel count (the inflation is driven by open-detection, B3-ii).
            ulong? channel = reader.ReadSip();
            if (channel is null)
            {
                reader.Restore(start);
                return null;
            }
            if (enforceChannelCap && channel.Value > 100000)
            {
                reader.Restore(start);
                return null;
            }

            bunch.Channel = (uint) channel.Value;

            bunch.HasPackageMapExports = reader.ReadBit() != 0;
            bunch.HasMustMapGuids = reader.ReadBit() != 0;
            bunch.IsPartial = reader.ReadBit() != 0;

            if (bunch.IsReliable)
            {
                bunch.CheckSequence = reader.ReadSerializeInt(MaxChSeq);
            }

            if (bunch.IsPartial)
            {
                // Client semantics (IDA sub_4230D50, T2.5): the wire order is
                // Initial -> CustomExportsFinal -> Final, NOT Initial -> Final -> CEF.
                // The decompiled reads are, in order: bit5 (0x20, bPartialInitial),
                // v193 bit1 (bPartialCustomExportsFinal, gated on EngineNetVer >= 36),
                // then bit6 (0x40, bPartialFinal). Reading Final before CEF swaps the two:
                // since CEF is 0 on virtually every fragment, PartialFinal was read as 0 on
                // the terminating fragment and partial chains never closed.
                bunch.PartialInitial = reader.ReadBit() != 0;
                bunch.PartialHasCompExport = reader.ReadBit() != 0;
                bunch.PartialFinal = reader.ReadBit() != 0;
            }

            if (bunch.IsReliable || bunch.IsOpen)
            {
                string? name = ParseStaticName(ref reader);
                if (name == null)
                {
                    reader.Restore(start);
                    return null;
                }
                bunch.ChannelName = name;
            }

            bunch.BunchDataBits = reader.ReadSerializeInt(bdbMax);

            // Client semantics (IDA sub_4230D50, T2.5): the client validates the sub-bunch
            // payload by pulling exactly BDB bits from the parent reader; pos + BDB > NumBits
            // (RemainingBits here, since EffectiveBits == NumBits) -> SetError -> abort.
            // There is NO +16 slack, and an overrun during the SerializeInt read itself
            // (reader.Overflowed) is likewise a hard abort.
            if (reader.Overflowed || bunch.BunchDataBits > (uint) reader.RemainingBits)
            {
                reader.Restore(start);
                return null;
            }

            bunch.DataStartBit = reader.Position;
            bunch.HeaderBits = reader.Position - start.Pos;

            return bunch;
        }

        /// <summary>
        /// Parse a static FName from the wire: either a hardcoded EName index or a FString with optional numeric suffix.
        /// </summary>
        /// <param name="reader">The bit reader positioned at the name data (passed by ref to preserve cursor advances).</param>
        /// <returns>The parsed name string (e.g., "EName[42]" or "UWorld"), or null if parsing fails.</returns>
        public static string? ParseStaticName(ref Ue5BitReader reader)
        {
            if (reader.RemainingBits < 1) { return null; }
        
            int isHardcoded = reader.ReadBit();
        
            if (isHardcoded != 0)
            {
                // Client semantics (IDA sub_168B8D0 = UPackageMap::StaticSerializeName, T2.5):
                // for EngineNetVer >= 6 the hardcoded index is a SIP, then bounds-checked
                // `if (index >= 0x2BF) SetError()` — an out-of-range index aborts the read
                // rather than yielding a name. Index 0 is NAME_None.
                ulong? index = reader.ReadSip();
                if (index is null or >= MaxNetworkedHardcodedName) { return null; }
                return index.Value == 0 ? "None" : $"EName[{index.Value}]";
            }
        
            // Client semantics (IDA sub_1340770, T2.5): FString char count is compared
            // against NumBits — chars > NumBits -> SetError -> abort. EffectiveBits ==
            // NumBits here, so pass it as maxChars: an oversized/garbage length makes
            // ReadFString return null instead of the old no-arg overload, which swallowed
            // huge lengths and left the reader in a state where phantom BDB=0 bunches
            // were accepted.
            string? name = reader.ReadFString(reader.EffectiveBits);
            if (name == null) { return null; }
        
            if (reader.RemainingBits < 32) { return null; }
        
            uint num = reader.ReadUInt32();
            if (num != 0)
            {
                return name + "_" + num;
            }
        
            return name;
        }
    }
}
