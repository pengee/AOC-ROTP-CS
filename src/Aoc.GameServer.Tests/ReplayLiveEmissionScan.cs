// Phase 1 diagnostic (Grammar Completion plan) — runs the REAL host in SPAWN_REPLAY
// mode with a fake UDP client and captures every S→C datagram the host emits during
// the replay, to identify the live-emitter source of the interleaved non-replay ch3
// bunches (the 1965-bit question from the 2026-09-07 capture analysis).
//
// Mirrors the real 2026-09-07 run: env gates SPAWN_REPLAY=1 + AOC_SEND_SULV_ACK=1 +
// AOC_SEND_ACK_GOODMOVE=1, NMT handshake with BOTH Join(9) and WorldReady(18) (the
// real client sends both — each fires NmtComplete), a captured C→S SULV datagram to
// trigger the ACK path, then a timed drain of everything the host sends.
//
// Report → Debugging/output/replay_live_emission_scan.txt. Diagnostic never hard-fails.

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Handshake;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class ReplayLiveEmissionScan(ITestOutputHelper output)
    {
        [Fact]
        public void Scan_CaptureEverythingHostSendsDuringReplay()
        {
            // ── Env gates (mirrors the 2026-09-07 capture run) ──
            Environment.SetEnvironmentVariable("SPAWN_REPLAY", "1");
            Environment.SetEnvironmentVariable("AOC_SPAWN_REPLAY_MAX_PACKETS", "120");
            Environment.SetEnvironmentVariable("AOC_SEND_SULV_ACK", "1");
            Environment.SetEnvironmentVariable("AOC_SEND_ACK_GOODMOVE", "1");
            try
            {
                RunScan();
            }
            finally
            {
                Environment.SetEnvironmentVariable("SPAWN_REPLAY", null);
                Environment.SetEnvironmentVariable("AOC_SPAWN_REPLAY_MAX_PACKETS", null);
                Environment.SetEnvironmentVariable("AOC_SEND_SULV_ACK", null);
                Environment.SetEnvironmentVariable("AOC_SEND_ACK_GOODMOVE", null);
            }
            Assert.True(true);
        }

        private void RunScan()
        {
            using GameServerHost host = new GameServerHost(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
            host.Start();
            int port = host.Port;
            output.WriteLine($"[scan] host on :{port}, replay armed = {host.Port > 0}");

            using Socket client = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            client.Connect(IPAddress.Loopback, port);
            client.ReceiveTimeout = 2000;

            // ── Handshake (mirrors GameServerHostTests harness) ──
            HandshakePacket initialPacket = new HandshakePacket
            {
                MagicHeader = GamePacketConstants.MagicHeader,
                SessionId = 1, ClientId = 2, MinVersion = 3, CurVersion = 4,
                NetworkVersion = GamePacketConstants.NetworkVersion,
                NetworkFeatures = 0,
                HasCustomExt = true,
            };
            for (int i = 0; i < 16; i++)
            {
                initialPacket.CharIdRaw[i] = (byte)(i + 1);
                initialPacket.TokenRaw[i] = (byte)(0x10 + i);
            }
            byte[] cookie = new byte[20];
            RandomNumberGenerator.Fill(cookie);
            IntrepidHandshakeData data = new IntrepidHandshakeData();
            data.Generate(initialPacket.CharIdRaw, initialPacket.TokenRaw, new System.Numerics.Vector3(1, 2, 3));
            byte[] marker = [0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f];
            for (int i = 0; i < 6; i++) { data.Data[i] = marker[i]; }
            client.Send(HandshakeBuilder.Build(initialPacket, HandshakePacketType.Initial, 1, 1, 1234.5, cookie, data, 28));

            // Receive the Challenge and echo ITS cookie (not ours).
            byte[] buffer = new byte[65536];
            int nCh = client.Receive(buffer);
            Assert.True(HandshakePacket.TryParse(buffer[..nCh], out var challenge), "expected a parseable Challenge");
            Assert.True((byte)HandshakePacketType.Challenge == challenge.PacketType, "expected Challenge packet type");
            byte[] respCookie = new byte[20];
            Array.Copy(challenge.Cookie, respCookie, 20);

            HandshakePacket responsePacket = new HandshakePacket
            {
                MagicHeader = GamePacketConstants.MagicHeader,
                SessionId = 1, ClientId = 2, MinVersion = 3, CurVersion = 4,
                NetworkVersion = GamePacketConstants.NetworkVersion,
                NetworkFeatures = 0,
                HasCustomExt = true,
            };
            Array.Copy(initialPacket.CharIdRaw, responsePacket.CharIdRaw, 16);
            Array.Copy(initialPacket.TokenRaw, responsePacket.TokenRaw, 16);
            client.Send(HandshakeBuilder.Build(responsePacket, HandshakePacketType.Response, 2, 1, challenge.Timestamp, respCookie, null, 28));

            ClientSession cs = new ClientSession
            {
                MagicHeader = GamePacketConstants.MagicHeader,
                SessionId = 1, ClientId = 2,
                CustomFieldCaptured = true,
                CustomField = [0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f],
                OutSeq = 2, InAckSeq = 0,
            };
            client.Send(BuildClientNmt(cs, (byte)NmtOpcode.Hello, true));   // → Challenge
            client.Send(BuildClientNmt(cs, (byte)NmtOpcode.Login, false));  // → Welcome
            client.Send(BuildClientNmt(cs, (byte)NmtOpcode.Netspeed, false));
            client.Send(BuildClientNmt(cs, (byte)NmtOpcode.Join, false));   // NmtComplete #1 → ReplayLoop?
            client.Send(BuildClientNmt(cs, 18, false));                     // NmtComplete #2 (WorldReady) → ReplayLoop AGAIN?

            // LoadMap signal (non-control bunch).
            GamePacketBuilder pb = new GamePacketBuilder();
            pb.WriteServerPrefix(cs, false, [0xFFFFFFFF], GamePacketConstants.CustomFieldBits);
            pb.WritePacketInfo(true, 1023, false);
            pb.Writer.WriteBits(0u, 1);
            client.Send(pb.Finish());

            // ── Trigger the SULV ACK path with a captured C→S datagram ──
            string sulvPath = Path.Combine(AppContext.BaseDirectory, "Resources", "cs_sulv_pkt19_964.bin");
            if (File.Exists(sulvPath))
            {
                byte[] sulv = File.ReadAllBytes(sulvPath);
                for (int i = 0; i < 3; i++)
                {
                    client.Send(sulv);
                    Thread.Sleep(150);
                }
            }

            // ── Capture everything for 12 s ──
            var datagrams = new List<byte[]>();
            var deadline = Stopwatch.GetTimestamp() + (long)(12.0 * Stopwatch.Frequency);
            while (Stopwatch.GetTimestamp() < deadline)
            {
                try
                {
                    int n = client.Receive(buffer);
                    datagrams.Add(buffer[..n].ToArray());
                }
                catch (SocketException) { /* timeout — keep waiting until deadline */ }
            }

            // ── Parse all captured datagrams' bunch headers ──
            var bunches = new List<string>();
            var seqCounts = new Dictionary<uint, int>();
            int parseFail = 0;
            int bdb1965 = 0;
            foreach (byte[] dg in datagrams)
            {
                if (!GamePacketParser.TryParse(dg, out var pkt, GamePacketConstants.ScCustomFieldBits) || pkt.IsHandshake) { parseFail++; continue; }
                seqCounts[pkt.Seq] = seqCounts.GetValueOrDefault(pkt.Seq) + 1;
                Ue5BitReader r = pkt.CreateBunchReader();
                while (r.RemainingBits > 0)
                {
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, r.EffectiveBits, enforceChannelCap: false);
                    if (b is null) break;
                    bunches.Add($"ch={b.Channel} rel={b.IsReliable} seq={b.CheckSequence} bdb={b.BunchDataBits} part(i={b.PartialInitial},f={b.PartialFinal}) ctrl={b.IsControl} open={b.IsOpen}");
                    if (b.BunchDataBits == 1965) bdb1965++;
                    int next = b.DataStartBit + (int)b.BunchDataBits;
                    if (next > r.EffectiveBits) break;
                    r.Position = next;
                }
            }

            int dupSeqs = seqCounts.Count(kv => kv.Value > 1);
            var ch3 = bunches.Where(b => b.StartsWith("ch=3 ")).ToList();
            int ch19Count = bunches.Count(b => b.StartsWith("ch=19 "));
            int controlCount = bunches.Count(b => b.Contains("ctrl=True"));
            var nonCh3 = bunches.Where(b => !b.StartsWith("ch=3 ") && !b.Contains("ctrl=True")).ToList();
            var lines = new List<string>
            {
                $"datagrams captured: {datagrams.Count} (parse-fail: {parseFail})",
                $"distinct outer seqs: {seqCounts.Count}, seqs sent >1x: {dupSeqs}",
                $"total bunches parsed: {bunches.Count}",
                $"bunches with BDB==1965: {bdb1965}",
                $"ch3 bunches: {ch3.Count}",
                $"ch19 bunches: {ch19Count}",
                $"ch0/control bunches: {controlCount}",
                "",
                "── ch3 bunches (first 80) ──",
            };
            lines.AddRange(ch3.Take(80));
            lines.Add("");
            lines.Add("── all non-ch3 non-ch0 bunch kinds histogram ──");
            foreach (var g in nonCh3.Select(b => b.Split(' ')[0]).GroupBy(c => c).OrderByDescending(g => g.Count()))
                lines.Add($"  {g.Key}: {g.Count()}");

            string outPath = ResolveRepoOutput("replay_live_emission_scan.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(50)) output.WriteLine(l);
        }

        private static byte[] BuildClientNmt(ClientSession cs, byte opcode, bool open)
        {
            GamePacketBuilder pb = new GamePacketBuilder();
            pb.WriteServerPrefix(cs, false, [0xFFFFFFFF], GamePacketConstants.CustomFieldBits);
            pb.WritePacketInfo(true, 1023, false);
            Ue5BitWriter w = pb.Writer;
            w.WriteBits(1u, 1);          // bControl
            w.WriteBits(open ? 1u : 0u, 1); // bOpen
            w.WriteBits(0u, 1);          // bClose
            w.WriteBits(0u, 1);          // bIsReplicationPaused
            w.WriteBits(1u, 1);          // bReliable
            w.WriteSip(0);               // ChIndex = 0
            w.WriteBits(0u, 1);          // bHasPackageMapExports
            w.WriteBits(0u, 1);          // bHasMustBeMappedGUIDs
            w.WriteBits(0u, 1);          // bPartial
            w.WriteBits(0u, 10);         // ChSequence
            w.WriteBits(1u, 1);          // bHardcoded ChName
            w.WriteUInt8(0xFF);
            w.WriteUInt8(0x02);
            w.WriteBits(8u, 13);         // BunchDataBits = 8
            w.WriteUInt8(opcode);
            return pb.Finish();
        }

        private static string ResolveRepoOutput(string fileName)
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        string outDir = Path.Combine(d.FullName, "Debugging", "output");
                        Directory.CreateDirectory(outDir);
                        return Path.Combine(outDir, fileName);
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }
    }
}
