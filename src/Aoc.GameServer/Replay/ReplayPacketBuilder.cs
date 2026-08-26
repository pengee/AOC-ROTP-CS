using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Builds a server→client game packet from a captured ReplayPacket, rewriting the
    /// outer headers (magic, session, client, seq/ack, custom field) for the current
    /// session while copying the captured bunch bits VERBATIM.
    ///
    /// Byte-for-byte port of C++ build_replay_packet (game_server.h:5986-6154):
    ///   - prefix: outer header(38) + FNetPacketNotify(32) + hist_count×32 all-ones
    ///     history words + custom field(48) if captured
    ///   - PacketInfo: has_pkt_info(1) [jitter(10) if set] has_srv_frame(1) ALWAYS
    ///     [frame_time(8) if set]  (hasServerFrameTime is INDEPENDENT of hasPktInfo)
    ///   - captured bunch bits copied verbatim from bunch_start_bit for bunch_bits
    ///   - termination via AddTermination() — NO AoC sentinel bit.  The captured
    ///     bunch data already ends at eff_bits; a sentinel would be read as
    ///     bControl=1 → phantom bunch header → BunchHeaderOverflow → FaultDisconnect.
    ///
    /// Unlike GamePacketBuilder.BuildGamePacket (synthetic spawn), this builder does
    /// NOT advance session.OutSeq — the ReplayLoop advances it only on successful
    /// build, mirroring the C++ replay loop's "advance only on success" rule.
    /// </summary>
    public sealed class ReplayPacketBuilder
    {
        // 38-bit outer header + 32-bit notify + max history (16×32) + custom field (48)
        // + PacketInfo worst case (1+10+1+8) — comfortably under 4096. Raw packets
        // max 65000B, so use a dynamic writer anyway (Ue5BitWriter grows).
        private const int InitialCapacityBytes = 65536 + 512;

        /// <summary>
        /// Build the full S→C game packet for a captured replay packet.
        /// </summary>
        /// <returns>The packet bytes, or null if the captured packet is a keepalive
        /// (bunch_bits == 0) — the caller sends its own keepalives instead.</returns>
        public byte[]? Build(ClientSession session, ReplayPacket rpkt)
        {
            if (rpkt.Raw.Length == 0 || rpkt.BunchBits == 0) { return null; }

            Ue5BitWriter w = new(InitialCapacityBytes);

            // ── Outer header (38 bits) ─────────────────────────────────────
            w.WriteBits(session.MagicHeader, 32);
            w.WriteBits(session.SessionId, 2);
            w.WriteBits(session.ClientId, 3);
            w.WriteBits(0, 1); // handshake=false (game data)

            // ── FNetPacketNotify packed header + history words ─────────────
            int histCount = rpkt.HistCount < 1 ? 1 : rpkt.HistCount;
            uint packed = ((uint)(session.OutSeq & GamePacketConstants.SeqMask) << 18)
                          | ((uint)(session.InAckSeq & GamePacketConstants.SeqMask) << 4)
                          | (uint)((histCount - 1) & 0x0F);
            w.WriteBits(packed, 32);
            for (int i = 0; i < histCount; i++) { w.WriteBits(0xFFFFFFFFu, 32); }

            // ── AoC custom field (48 bits / 6 bytes) if captured ───────────
            if (session is { CustomFieldCaptured: true, CustomField.Length: >= 6 })
            {
                for (int i = 0; i < 6; i++) { w.WriteBits(session.CustomField[i], 8); }
            }

            // ── PacketInfo from the CAPTURED packet's values ───────────────
            w.WriteBits(rpkt.HasPktInfo, 1);
            if (rpkt.HasPktInfo != 0) { w.WriteBits(rpkt.Jitter, 10); }
            w.WriteBits(rpkt.HasSrvFrame, 1); // always written, independent of hasPktInfo
            if (rpkt.HasSrvFrame != 0) { w.WriteBits(rpkt.FrameTime, 8); }

            // ── Bunch data — captured bits VERBATIM ────────────────────────
            CopyBits(w, rpkt.Raw, rpkt.BunchStartBit, rpkt.BunchBits);

            // ── Termination — NO AoC sentinel bit ──────────────────────────
            w.AddTermination();
            return w.ToArray();
        }

        /// <summary>Copy <paramref name="bitCount"/> bits from <paramref name="src"/>
        /// starting at bit offset <paramref name="srcBitOffset"/> into <paramref name="w"/>.</summary>
        private static void CopyBits(Ue5BitWriter w, ReadOnlySpan<byte> src, int srcBitOffset, int bitCount)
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
