using System.Text;
using Aoc.Protocol.Wire;
using Aoc.GameServer.Net;
// ReSharper disable IdentifierTypo
// ReSharper disable InconsistentNaming

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Result of scanning all bunches in a single game-data packet (Phase 6 — M5 ACK feasibility spike,
    /// Active_Plans.md §2 Task 1). Extracts metadata without consuming the reader.
    /// </summary>
    public sealed class BunchScanResult
    {
        public List<NmtOpcode>                          NmtOpcodes           = [];
        public List<uint>                               ChIndexes            = [];
        public List<bool>                               IsReliable           = [];
        public List<int>                                BunchDataBitsList    = [];
        public List<ulong>                              ServerMoveTimestamps = [];
        public List<(string PackageName, uint ChIndex)> SULVAcks             = [];
    }

    /// <summary>
    /// Multi-bunch scanner for a single game-data packet. Parses every FNetBunch header (via
    /// <see cref="PacketParser"/>), identifies the NMT opcode from each bunch payload, and extracts
    /// ServerMove / ServerUpdateLevelVisibility signatures. Does not consume or mutate the input bytes.
    /// This is the foundation the M5 ACK subsystem needs to observe the ServerMove / ServerUpdateLevelVisibility
    /// bunches that the C# server currently reads only the first of. (Active_Plans.md §2 Task 1.)
    /// </summary>
    public static class BunchScanner
    {
        // The client's SULV request path = this constant 63-char prefix + the 25-char id
        // (capture-verified: docs/wire/CS_Gameplay_Wire_Format.md). The ACK's PackageName
        // must be the SAME FName the client keyed its visibility transaction with — the
        // FULL path. Run 17: the acks echoed the bare 25-char id (the scanner dropped the
        // prefix), so the client's transaction never matched and it re-requested 88 times.
        public const string SulvPathPrefix = "/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/";

        // The first N SULV request payloads are dumped (hex) so the cell's trailing-bit
        // layout (the Filename FName / VisibilityRequestId u32 positions, SDK
        // FUpdateLevelVisibilityLevelInfo) can be pinned from live bytes. Always-on: it
        // fires at most 4 times per server process and writes one file.
        private const int SulvDumpLimit = 4;
        private static int _sulvDumpCount;
        private static readonly string SulvDumpPath =
            Path.Combine(FindRepoRoot(), "Debugging", "output", "sulv_request_dump.txt");

        private static string FindRepoRoot()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")) &&
                   !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.slnx")))
            {
                dir = dir.Parent;
            }
            return dir?.FullName ?? AppContext.BaseDirectory;
        }

        public static BunchScanResult Scan(ReadOnlySpan<byte> packetData)
        {
            BunchScanResult result = new();
            ParsedPacket? packet = PacketParser.ParsePacket(packetData, PacketDirection.ClientToServer);
            if (packet == null) { return result; }

            foreach (ParsedBunch bunch in packet.Bunches)
            {
                result.ChIndexes.Add(bunch.Channel);
                result.IsReliable.Add(bunch.IsReliable);
                result.BunchDataBitsList.Add((int)bunch.BunchDataBits);

                byte[] payload = GetBunchPayload(packetData, bunch);

                // NMT opcode = first payload byte of a CONTROL-CHANNEL bunch (ch_idx == 0),
                // matching the C++ reference (AOC-ROTP game_server.h try_parse_bunch:
                // "First byte of bunch payload = NMT message type (for control channel)").
                // Do NOT gate on bunch.IsControl: the bControl flag is only set on the
                // opening bunch of a channel (the Hello). Real C→S Login/NetSpeed/Join
                // bunches have bControl=0 but ch=0, so gating on IsControl silently drops
                // every NMT opcode after Hello and the handshake stalls (M7 smoke, 2026-08-10
                // capture: login payload @bit216 = 0x05, header bdb=952 == client "Bits: 952").
                // Also do NOT re-parse the header via NmtDispatcher here — bunch.DataStartBit
                // is the PAYLOAD start (after the header), so Identify would read payload
                // bytes as a header.
                if (bunch.Channel == 0 && payload.Length > 0)
                {
                    result.NmtOpcodes.Add((NmtOpcode)payload[0]);
                }

                if (bunch is { IsReliable: false, IsControl: false })
                {
                    DetectServerMove(payload, (int)bunch.BunchDataBits, result);
                }

                DetectServerUpdateLevelVisibility(payload, result, bunch.Channel);
            }

            return result;
        }

        private static byte[] GetBunchPayload(ReadOnlySpan<byte> packetData, ParsedBunch bunch)
        {
            int bits = (int)bunch.BunchDataBits;
            if (bits <= 0) { return Array.Empty<byte>(); }
            Ue5BitReader reader = new Ue5BitReader(packetData);
            return reader.GetBytesAt(bunch.DataStartBit, bits);
        }

        // ServerMove detection - r122b: the VARIABLE-length ServerMovePacked GRAMMAR, not a
        // size pin. The old `BunchDataBits == 230` matched ONLY the standing-move minimum, so
        // a player who WALKS (r122 M4 run 2026-12-09: no [ACK] markers, gates provably ON) was
        // invisible to the ack path. Grammar (2026-09-24 ch19 capture, see ServerMovePayload):
        // payload = [bit0 mode=0][bit1 present=1][SIP(DataBits)][41-bit command-tree header]
        // [params], DataBits = BunchDataBits - 2 - 8*groups. The 36-bit move timestamp follows
        // the header at 2 + 8*groups + 41 (2 groups -> bits [59,95): IEEE f32 [59,91) + 4-bit
        // tail, the verified standing-form math). Accept on: mode/present bits + the
        // DataBits SELF-CONSISTENCY against the bunch length (~1/2^16 random-pass; the ack
        // emission stays behind AOC_SEND_ACK_GOODMOVE regardless, so the default path is
        // untouched). The legacy byte math (ts_lo = bytes 7-10, ts_hi = byte 11 & 0x0F, i.e.
        // bits [56,92)) was misaligned by the 3 frame bits it did not know about.
        private static void DetectServerMove(byte[] payload, int bunchDataBits, BunchScanResult result)
        {
            if (payload.Length < 12 || bunchDataBits < 96) { return; }
            if ((payload[0] & 1) != 0) { return; }        // bit0 mode must be 0
            if ((payload[0] & 2) == 0) { return; }        // bit1 present must be 1

            // Read the SIP(DataBits) at bit 2 (LSB-first 8-bit groups, continuation = LSB).
            ulong dataBits = 0;
            int bit = 2, groups = 0;
            while (true)
            {
                if (bit + 8 > bunchDataBits) { return; }
                int abs = bit;
                ulong grp = 0;
                for (int i = 0; i < 8; i++) { grp |= (ulong)((payload[(abs + i) >> 3] >> ((abs + i) & 7)) & 1) << i; }
                dataBits |= ((grp >> 1) & 0x7F) << (groups * 7);
                groups++;
                if ((grp & 1) == 0) { break; }
                bit += 8;
                if (groups > 4) { return; }
            }
            if (dataBits != (ulong)(bunchDataBits - 2 - groups * 8)) { return; }

            int tsStart = 2 + groups * 8 + 41;
            if (tsStart + 36 > bunchDataBits) { return; }
            ulong ts = 0;
            for (int i = 0; i < 36; i++)
            {
                int abs = tsStart + i;
                ts |= (ulong)((payload[abs >> 3] >> (abs & 7)) & 1) << i;
            }
            result.ServerMoveTimestamps.Add(ts);
        }

        // SULV detection (Active_Plans.md §2 lines 4459-4469): payload >= 32 bytes containing the 12-byte
        // ASCII signature "_Generated_/". Extract the package name (read forward to a non-printable byte).
        // The reported PackageName = the FULL 88-char path (the 63-char constant prefix + the id) —
        // the FName the client keyed its visibility transaction with; the ack must echo the same key.
        private static void DetectServerUpdateLevelVisibility(byte[] payload, BunchScanResult result, uint channel)
        {
            if (payload.Length < 32) { return; }
            ReadOnlySpan<byte> sig = "_Generated_/"u8;
            int idx = payload.AsSpan().IndexOf(sig);
            if (idx < 0)
            {
                // Live-run #7 fallback: real-world bunch payloads are extracted at arbitrary bit
                // offsets, so the signature is usually NOT byte-aligned (e.g. the 834-bit
                // ServerUpdateLevelVisibility cells arrived with the string shifted mid-byte).
                // Scan the payload's BITSTREAM for the signature and read names out bit-by-bit.
                DetectSulvBitShifted(payload, result, channel);
                return;
            }

            int nameStart = idx + sig.Length;
            int nameEnd = nameStart;
            while (nameEnd < payload.Length && payload[nameEnd] >= 0x20 && payload[nameEnd] < 0x7F) { nameEnd++; }
            string name = SulvPathPrefix + Encoding.ASCII.GetString(payload, nameStart, Math.Max(0, nameEnd - nameStart));
            result.SULVAcks.Add((name, channel));
            DumpSulvPayloadOnce(payload, name, channel, aligned: true);
        }

        /// <summary>Signature length in bytes.</summary>
        private const int SulvSigLen = 12;

        /// <summary>
        /// Bit-shift-tolerant SULV detection: scans every bit offset for the "_Generated_/"
        /// signature (chars assembled LSB-first), then reads the package name that follows,
        /// also bit-wise. Each distinct name becomes one SULV ack entry; the reported
        /// PackageName = the FULL 88-char path (the constant prefix + the scanned id).
        /// </summary>
        private static void DetectSulvBitShifted(byte[] payload, BunchScanResult result, uint channel)
        {
            int totalBits = payload.Length * 8;
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int start = 0; start + SulvSigLen * 8 <= totalBits; start++)
            {
                bool match = true;
                for (int i = 0; i < SulvSigLen * 8 && match; i++)
                {
                    int bit = (payload[(start + i) >> 3] >> ((start + i) & 7)) & 1;
                    byte expected = (byte)(("_Generated_/"[i >> 3] >> (i & 7)) & 1);
                    if (bit != expected) { match = false; }
                }
                if (!match) { continue; }

                int nameStart = start + SulvSigLen * 8;
                var nameChars = new List<byte>();
                for (int off = nameStart; off + 8 <= totalBits; off += 8)
                {
                    byte c = 0;
                    for (int b = 0; b < 8; b++)
                    {
                        if (((payload[(off + b) >> 3] >> ((off + b) & 7)) & 1) != 0)
                            c |= (byte)(1 << b);
                    }
                    if (c < 0x20 || c >= 0x7F) { break; }
                    nameChars.Add(c);
                }
                if (nameChars.Count == 0) { continue; }

                string name = SulvPathPrefix + Encoding.ASCII.GetString(nameChars.ToArray());
                if (seen.Add(name))
                {
                    result.SULVAcks.Add((name, channel));
                    DumpSulvPayloadOnce(payload, name, channel, aligned: false);
                }
            }
        }

        /// <summary>
        /// Dump the first few SULV request payloads (hex) so the cell's trailing-bit layout
        /// (the Filename FName / the VisibilityRequestId u32 — SDK FUpdateLevelVisibilityLevelInfo)
        /// can be pinned from live bytes. Fires at most <see cref="SulvDumpLimit"/> times per
        /// process; never throws (a dump failure must not break the scan).
        /// </summary>
        private static void DumpSulvPayloadOnce(byte[] payload, string name, uint channel, bool aligned)
        {
            if (_sulvDumpCount >= SulvDumpLimit) { return; }
            _sulvDumpCount++;
            try
            {
                string dir = Path.GetDirectoryName(SulvDumpPath)!;
                Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.AppendLine($"=== SULV request #{_sulvDumpCount} ch={channel} aligned={aligned} " +
                              $"payloadBytes={payload.Length} ({payload.Length * 8} bits) ===");
                sb.AppendLine($"name: {name}");
                for (int i = 0; i < payload.Length; i += 16)
                {
                    sb.Append($"{i / 2:X4}: ");
                    for (int j = i; j < Math.Min(i + 16, payload.Length); j++)
                    {
                        sb.Append(payload[j].ToString("x2")).Append(' ');
                    }
                    sb.AppendLine();
                }
                File.AppendAllText(SulvDumpPath, sb.ToString() + Environment.NewLine);
            }
            catch
            {
                // Diagnostics only — never break the scan path.
            }
        }
    }
}
