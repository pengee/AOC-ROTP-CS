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
        // Maximum packet bit count: 1024 * 8.
        public const uint MaxPktBits = 1024 * 8;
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
            int bunchBits = -1)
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
                Ue5BitReader reader = new Ue5BitReader(data, outerBits)
                {
                    Position = OuterHdrBits
                };

                packet = new ParsedPacket
                {
                    InnerStartBit = OuterHdrBits,
                    InnerEndBit = outerBits,
                };

                // Packed header (32 bits)
                if (reader.RemainingBits < 32) { return null; }

                uint packedHdr = reader.ReadUInt32();
                packet.HistWordCount = ((packedHdr & 0xF) + 1);
                packet.AckSeq = (ushort) ((packedHdr >> 4) & 0x3FFF);
                packet.Sequence = (ushort) ((packedHdr >> 18) & 0x3FFF);

                // History words
                packet.History = new uint[packet.HistWordCount];
                for (uint i = 0; i < packet.HistWordCount; i++)
                {
                    if (reader.RemainingBits < 32) { return null; }
                    packet.History[i] = reader.ReadUInt32();
                }

                // AoC custom field (48 bits)
                if (reader.RemainingBits < CustomFieldBits) { return null; }
                packet.CustomField = reader.ReadBits(CustomFieldBits);

                // PacketInfo
                if (reader.RemainingBits == 0) { return packet; }

                packet.HasPacketInfo = reader.ReadBit() != 0;
                if (packet.HasPacketInfo)
                {
                    packet.JitterMs = reader.ReadSerializeInt(1024);
                }

                packet.HasServerFrame = reader.ReadBit() != 0;
                if (packet.HasServerFrame && direction == PacketDirection.ServerToClient)
                {
                    packet.FrameTimeByte = reader.ReadUInt8();
                }

                bunchStreamStart = reader.Position;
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
                ParsedBunch? bunch = ParseBunchHeader(ref bReader, outerBits);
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
        /// Parse a single FNetBunch header from the bit reader. Reads control flags, channel info,
        /// partial-bunch state, channel name, and data bit count. Returns null if parsing fails.
        /// </summary>
        /// <param name="reader">The bit reader positioned at the bunch header start (passed by ref to preserve cursor advances).</param>
        /// <param name="contentEndBits">The total bit count of the packet payload (used for bounds validation).</param>
        /// <returns>The parsed bunch, or null if the header is invalid.</returns>
        public static ParsedBunch? ParseBunchHeader(ref Ue5BitReader reader, int contentEndBits)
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
            if (channel is null or > 100000)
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

            bunch.BunchDataBits = reader.ReadSerializeInt(MaxPktBits);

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
