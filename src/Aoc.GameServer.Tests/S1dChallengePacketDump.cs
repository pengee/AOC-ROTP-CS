// S1-1d follow-up diagnostic (2026-10-03, run 15): the live client discarded the NMT
// Challenge packet ("Received packet with 0's in last byte of packet" -> whole-packet
// drop in UNetConnection::ReceivedPacket, IDA sub_42453D0) and overran the keep-alive
// ("Failed to read extra PacketHeader information" = FBitReader error bit, IDA
// sub_4244590). This diag builds both packets exactly as GameServer.SendChallenge /
// SendNmt / SendKeepAlive do and dumps byte counts, last bytes, and the bunch-header
// parse result so the client's "Received 37"/"Received 16" numbers can be reconciled
// against what we actually emit. Report -> Debugging/output/s1d_challenge_packet.txt.
// Never hard-fails.

using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class S1dChallengePacketDump(ITestOutputHelper output)
    {
        private static string Hex(byte[] data)
        {
            var sb = new System.Text.StringBuilder(data.Length * 3);
            foreach (byte b in data)
            {
                sb.Append(b.ToString("x2")).Append(' ');
            }
            return sb.ToString().TrimEnd();
        }

        // Mirror GameServer.SendChallenge + SendNmt byte-for-byte.
        private static (byte[] Packet, byte[] Bunch) BuildChallenge(ClientSession session)
        {
            NmtBunchContext context = new()
            {
                ChSequence = (ushort)(session.ReliableSeq & 0x3FF),
                OpensChannel = false,
            };
            string challenge = System.Security.Cryptography.RandomNumberGenerator
                .GetInt32(int.MinValue, int.MaxValue).ToString("X8");
            Ue5BitWriter bunch = NmtBuilder.BuildChallenge(context, challenge);
            session.ReliableSeq = (ushort)((session.ReliableSeq + 1) & 0xFFF);
            byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunch.ToArray());
            return (packet, bunch.ToArray());
        }

        private static byte[] BuildKeepAlive(ClientSession session)
        {
            return new GamePacketBuilder().BuildKeepAlive(session);
        }

        [Fact]
        public void Dump_Challenge_And_KeepAlive_Packets()
        {
            var lines = new List<string>();

            foreach (bool withCustomField in new[] { false, true })
            {
                ClientSession session = new()
                {
                    ClientKey = "diag",
                    ClientId = 5,
                    SessionId = 0,
                    MagicHeader = 0x500C7696,
                    CustomFieldCaptured = withCustomField,
                    OutSeq = 151,
                    InAckSeq = 150,
                    ReliableSeq = 150,
                };
                if (withCustomField)
                {
                    for (int i = 0; i < ClientSession.CustomFieldBytes; i++)
                    {
                        session.CustomField[i] = (byte)(0x10 + i);
                    }
                }

                (byte[] challengePacket, byte[] bunch) = BuildChallenge(session);
                byte[] keepAlive = BuildKeepAlive(session);

                Ue5BitReader r = new(bunch, bunch.Length * 8);
                ParsedBunch? b = PacketParser.ParseBunchHeader(
                    ref r, bunch.Length * 8, enforceChannelCap: false);

                lines.Add($"--- CustomFieldCaptured={withCustomField} ---");
                lines.Add($"bunch bits={bunch.Length * 8} bytes={bunch.Length} lastByte=0x{bunch[^1]:x2}");
                lines.Add($"bunch hex: {Hex(bunch)}");
                lines.Add($"ParseBunchHeader: parsed={b is not null} readerPos={(b is null ? -1 : r.Position)} " +
                          $"bdb={(b is null ? -1 : (int)b.BunchDataBits)} " +
                          $"bitExactLen={(b is null ? -1 : r.Position + (int)b.BunchDataBits)}");
                lines.Add($"challenge packet bytes={challengePacket.Length} bits={challengePacket.Length * 8} " +
                          $"lastByte=0x{challengePacket[^1]:x2}");
                lines.Add($"challenge hex: {Hex(challengePacket)}");
                lines.Add($"keepalive packet bytes={keepAlive.Length} bits={keepAlive.Length * 8} " +
                          $"lastByte=0x{keepAlive[^1]:x2}");
                lines.Add($"keepalive hex: {Hex(keepAlive)}");
                lines.Add(string.Empty);
            }

            string outPath = RepoOutputPath("s1d_challenge_packet.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines)
            {
                output.WriteLine(line);
            }
        }

        // Debugging/output sits next to the repo root (Debugging/output rule), not under bin/.
        private static string RepoOutputPath(string fileName)
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")) &&
                   !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.slnx")))
            {
                dir = dir.Parent;
            }
            string root = dir is null ? AppContext.BaseDirectory : dir.FullName;
            return Path.Combine(root, "Debugging", "output", fileName);
        }

        // The client's receive path (IDA AOCClient sub_42453D0 UNetConnection::ReceivedPacket +
        // sub_1D4C9D0 FPacketHandler::ProcessPacket): strip the 38-bit outer header and the
        // termination bit, byte-align (ceil), then DISCARD the whole packet when the last byte
        // is 0 ("Received packet with 0's in last byte of packet", failure 28). This mirrors
        // that check on our packets.
        private static int ClientPostStripLastByte(byte[] packet)
        {
            var bits = new List<int>();
            foreach (byte b in packet)
            {
                for (int i = 0; i < 8; i++)
                {
                    bits.Add((b >> i) & 1);
                }
            }
            int last = bits.Count - 1;
            while (last >= 0 && bits[last] == 0)
            {
                last--;
            }
            var inner = bits.GetRange(38, Math.Max(0, last - 38));
            int nbytes = (inner.Count + 7) / 8;
            var buf = new byte[Math.Max(nbytes, 1)];
            for (int i = 0; i < inner.Count; i++)
            {
                buf[i >> 3] |= (byte)(inner[i] << (i & 7));
            }
            return buf[nbytes - 1];
        }

        [Fact]
        public void NmtChallenge_PostStripLastByte_NonZero()
        {
            // Run-15 regression: the Challenge's FString NUL was the packet's last data byte;
            // with the sentinel removed the client's post-strip last byte was 0x00 -> the whole
            // packet discarded -> the client never sent Login -> the handshake deadlocked.
            foreach (bool withCustomField in new[] { false, true })
            {
                ClientSession session = new()
                {
                    ClientKey = "diag",
                    ClientId = 5,
                    SessionId = 0,
                    MagicHeader = 0x500C7696,
                    CustomFieldCaptured = withCustomField,
                    OutSeq = 151,
                    InAckSeq = 150,
                    ReliableSeq = 150,
                };
                (byte[] packet, _) = BuildChallenge(session);

                // The tail law (28,930 genuine packets): [bunch bits][sentinel '1'][termination '1'][pad]
                Assert.NotEqual(0, packet[^1]);            // the sentinel+termination land in the last byte
                Assert.NotEqual(0, ClientPostStripLastByte(packet));
            }
        }

        [Fact]
        public void KeepAlive_PostStripLastByte_NonZero()
        {
            foreach (bool withCustomField in new[] { false, true })
            {
                ClientSession session = new()
                {
                    ClientKey = "diag",
                    ClientId = 5,
                    SessionId = 0,
                    MagicHeader = 0x500C7696,
                    CustomFieldCaptured = withCustomField,
                    OutSeq = 152,
                    InAckSeq = 151,
                };
                byte[] packet = BuildKeepAlive(session);

                Assert.NotEqual(0, packet[^1]);
                Assert.NotEqual(0, ClientPostStripLastByte(packet));
            }
        }
    }
}
