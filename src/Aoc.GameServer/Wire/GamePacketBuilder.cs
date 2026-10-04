using Aoc.Protocol.Wire;
using Aoc.GameServer.Net;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Builds S>C UE5 game packets: outer header, FNetPacketNotify, AoC custom field,
    /// PacketInfo, and bunch payloads. Used by BroadcastManager to deliver spawn/delta/destroy/movement.
    /// </summary>
    public sealed class GamePacketBuilder
    {
        // The underlying bit writer with 8192-byte initial capacity.
        // The raw bit writer for direct access when appending bunch payloads.
        public Ue5BitWriter Writer { get; } = new(8192);

        /// <summary>
        /// Write the 38-bit outer header: magic(32) + session(2) + client(3) + handshake(1).
        /// </summary>
        /// <param name="magic">The AoC magic header (0x500c7696).</param>
        /// <param name="session">The session ID (2 bits).</param>
        /// <param name="client">The client ID (3 bits).</param>
        /// <param name="handshake">True if this is a handshake packet, false for game data.</param>
        public void WriteOuterHeader(uint magic, byte session, byte client, bool handshake)
        {
            Writer.WriteBits(magic, 32);
            Writer.WriteBits(session, 2);
            Writer.WriteBits(client, 3);
            Writer.WriteBits(handshake ? 1u : 0u, 1);
        }

        /// <summary>
        /// Write the 32-bit FNetPacketNotify packed header 
        /// </summary>
        /// <param name="sequence">The outgoing sequence number (masked to 14 bits).</param>
        /// <param name="ackedSeq">The acknowledged incoming sequence number (masked to 14 bits).</param>
        /// <param name="historyWords">Optional history window words; defaults to a single all-ones word.</param>
        public void WritePacketNotify(ushort sequence, ushort ackedSeq, uint[]? historyWords = null)
        {
            // (seq << 18 | acked<<4 | histCount-1)
            // followed by history words (or a default all-ones word if none provided).
            int histCount = historyWords?.Length ?? 1;
        
            uint packed = ((uint)(sequence & GamePacketConstants.SeqMask) << 18)
                          | ((uint)(ackedSeq & GamePacketConstants.SeqMask) << 4)
                          | ((uint)((histCount - 1) & 0x0F));
        
            Writer.WriteBits(packed, 32);
        
            if (historyWords != null)
            {
                foreach (uint history in historyWords)
                {
                    Writer.WriteBits(history, 32);
                }
            }
            else
            {
                Writer.WriteBits(0xFFFFFFFFu, 32);
            }
        }

        /// <summary>
        /// Write the AoC custom field as 48 bits (6 bytes) LSB-first.
        /// </summary>
        /// <param name="bytes">The 6-byte custom field value.</param>
        public void WriteCustomField(ReadOnlySpan<byte> bytes)
        {
            foreach (byte field in bytes)
            {
                Writer.WriteBits(field, 8);
            }
        }

        /// <summary>
        /// Write the PacketInfo field: hasPktInfo(1) + jitter(10) + hasFrameTime(1).
        /// Jitter is always 1023 (max) on synthesized S>C packets to match the real client's expectation.
        /// </summary>
        /// <param name="hasPktInfo">True to include the PacketInfo field.</param>
        /// <param name="jitter">Jitter in milliseconds (10 bits, default 1023).</param>
        /// <param name="hasFrameTime">True to include a server frame time byte after jitter.</param>
        public void WritePacketInfo(bool hasPktInfo, uint jitter, bool hasFrameTime)
        {
            Writer.WriteBits(hasPktInfo ? 1u : 0u, 1);
            Writer.WriteBits(jitter, 10);
            Writer.WriteBits(hasFrameTime ? 1u : 0u, 1);
        }
    
        /// <summary>
        /// Append the server-side prefix for a connected client.
        /// client parses a 48-bit (6-byte) S→C field — same width as C→S
        ///  A 7-byte field misaligned every S→C bunch by 8 bits and breaks NMT.
        /// Defaults to S→C.
        /// </summary>
        /// <param name="session"></param>
        /// <param name="handshake"></param>
        /// <param name="historyWords"></param>
        /// <param name="customFieldBits">Custom-field width on this direction. </param>
        public void WriteServerPrefix(ClientSession session, bool handshake, uint[]? historyWords = null, int customFieldBits = GamePacketConstants.ScCustomFieldBits)
        {
            WriteOuterHeader(session.MagicHeader, session.SessionId, session.ClientId, handshake);
            // Honest notify history (capture_ack_scan): genuine server emits real per-packet
            // ack history. BUT emitting tracked history during the NMT handshake regressed the
            // handshake live (client rejected Challenge, Hello/Login loop) — the genuine
            // capture's 0x0-start came from a mid-session recording, not fresh handshake.
            // So: all-ones until world bootstrap completes, honest word afterwards.
            uint[]? words;
            if (historyWords != null)
                words = historyWords;
            else if (session.WorldBootstrapComplete)
                words = new[] { session.OutNotifyHistory };
            else
                words = null; // → single all-ones word (proven handshake behavior)
            WritePacketNotify(session.OutSeq, session.InAckSeq, words);
        
            // only when captured (the C++ omits it entirely otherwise)
            // we skip it to stay byte-exact
            // Bounds write to customFieldBits to honor the caller.
            if (session is not { CustomFieldCaptured: true, CustomField.Length: > 0 }) { return; }
        
            int byteCount = Math.Min(customFieldBits / 8, session.CustomField.Length);
            WriteCustomField(session.CustomField.AsSpan(0, byteCount));
        }

        /// <summary>
        /// Finish the packet: append the AoC sentinel '1' bit, then the UE5 termination '1'
        /// bit, then pad with zeros to the next byte boundary.
        ///
        /// S1-1d CORRECTED (2026-10-03, run 15): the sentinel is REQUIRED in the genuine S>C.
        /// Proof: all 28,930 genuine capture packets with bunches have the gap between the last
        /// bunch's data end and the termination = exactly 2 bits, [sentinel '1'][termination '1']
        /// (Debugging/output/s1d_genuine_challenge_parse.txt). The client's receive path
        /// (IDA AOCClient sub_42453D0 = UNetConnection::ReceivedPacket + sub_1D4C9D0 =
        /// FPacketHandler::ProcessPacket) strips the 38-bit outer header and the termination,
        /// then discards the WHOLE packet when the remainder's last byte is 0 ("Received packet
        /// with 0's in last byte of packet", failure 28). The sentinel guarantees that byte is
        /// non-zero when the bunch data ends with zero bytes (e.g. an FString NUL - run 15: the
        /// NMT Challenge's NUL was the last byte before the termination, the post-strip last
        /// byte = 0x00, the challenge discarded, the client never sent Login). The sentinel sits
        /// OUTSIDE the client's bunch window ([BunchStreamStartBit, TotalBits-1) ends exactly at
        /// the bunch data end), so it does NOT cause phantom-bunch parse attempts - those came
        /// from the byte-rounded wholesale bunch copy (fixed separately by BunchBitLength).
        /// The earlier "111/224 packets lack the sentinel" reading is superseded (wrong bit
        /// position measured). The C>S direction keeps its capture-faithful trailing
        /// (ClientSulvEmitter); the S>C genuine form = [bunches][sentinel '1'][termination '1'][zero pad].
        /// </summary>
        /// <returns>The complete game packet bytes.</returns>
        public byte[] Finish()
        {
            Writer.WriteBit(1);   // AoC sentinel: keeps the post-strip last byte non-zero
            Writer.AddTermination();
            return Writer.ToArray();
        }

        /// <summary>
        /// Wrap a pre-built bunch payload into a complete S>C game packet:
        /// server prefix (outer + PacketNotify + custom field) + PacketInfo + bunch
        /// bits + UE5 termination. Used by Phase F to deliver spawn/delta bunches.
        ///
        /// S1-1d fix (2026-10-03): the bunch is delivered BIT-EXACT — only its true bit
        /// length (header + BunchDataBits, self-describing via the bunch's own BDB field)
        /// is copied into the packet, NOT the whole byte array. The bunch arrays are
        /// byte-rounded, so copying them wholesale put the array's trailing pad bits
        /// INSIDE the client's bunch window after the declared BunchDataBits — the
        /// client's packet loop attempted a phantom bunch header on them once per packet
        /// ("Bunch header overflowed" -> the NetFaultState quota). With the bit-exact
        /// write the client's window = [bunch header][BunchDataBits] exactly and the
        /// termination bit follows immediately (the genuine 29k-packet shape).
        /// </summary>
        public byte[] BuildGamePacket(ClientSession session, ReadOnlySpan<byte> bunch, uint[]? historyWords = null)
        {
            WriteServerPrefix(session, false, historyWords);

            // Advance our outgoing sequence number, matching C++ wrap_and_send_with_state
            // (the S>C seq is bumped as each packet is emitted, not by the caller).
            session.OutSeq = (ushort)((session.OutSeq + 1) & GamePacketConstants.SeqMask);
            WritePacketInfo(true, 1023, false);
            WriteBitRange(Writer, bunch, 0, BunchBitLength(bunch));
            return Finish();
        }

        /// <summary>
        /// The bunch's true bit length: its own header bits + the declared BunchDataBits
        /// (the bunch is self-describing: [header incl. BDB][content bits][byte pad]).
        /// Falls back to the whole array when the header does not parse (a non-standard
        /// bunch kind) — the pre-fix behaviour.
        /// </summary>
        private static int BunchBitLength(ReadOnlySpan<byte> bunch)
        {
            Ue5BitReader r = new(bunch.ToArray(), bunch.Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
            if (b is null)
            {
                return bunch.Length * 8;
            }
            int bits = r.Position + (int)b.BunchDataBits;
            return Math.Min(bits, bunch.Length * 8);
        }

        /// <summary>
        /// Build a keep-alive (heartbeat)
        /// Advances the outgoing sequence number so the client's NetConnection
        /// doesn't time out while we wait for LoadMap to finish.
        /// </summary>
        public byte[] BuildKeepAlive(ClientSession cs, uint[]? historyWords = null)
        {
            WriteServerPrefix(cs, false, historyWords);
            cs.OutSeq = (ushort)((cs.OutSeq + 1) & GamePacketConstants.SeqMask);
            WritePacketInfo(true, 1023, false);
            return Finish();
        }

        /// <summary>Copy <paramref name="bitCount"/> bits from <paramref name="src"/> into <paramref name="w"/>.</summary>
        private static void WriteBitRange(Ue5BitWriter w, ReadOnlySpan<byte> src, int srcBitOffset, int bitCount)
        {
            for (int i = 0; i < bitCount; i++)
            {
                int byteIdx = (srcBitOffset + i) >> 3;
                int bitIdx = (srcBitOffset + i) & 7;
                int bit = (src[byteIdx] >> bitIdx) & 1;
                w.WriteBits((ulong)bit, 1);
            }
        }
    }
}
