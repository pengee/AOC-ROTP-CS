using System.Net;
using System.Net.Sockets;
using Aoc.GameServer.Net;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Behavioral tests for the replay send loop: out_seq advance rules, keepalive
    /// skipping, the hard window block, and the map-load wait. Runs the loop against
    /// a real UDP loopback receiver (the transport's Send works without Start()).
    /// </summary>
    public sealed class ReplayLoopTests
    {
        private static string FixturePath => Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        /// <summary>Build a minimal in-memory replay file from real captured packets.
        /// The loader requires ≥3 packets.</summary>
        private static ReplayData MakeTinyReplay(params ReplayPacket[] packets)
        {
            byte[] header =
            [
                0x59, 0x4C, 0x50, 0x52,             // magic 'RPLY'
                0x01, 0x00, 0x00, 0x00,             // version 1
                (byte)packets.Length, 0x00, 0x00, 0x00,
                0x94, 0xBD, 0x26, 0x4C, 0xB1, 0x47, // server custom field
                0x94, 0xBD, 0x26, 0x4C, 0xB1, 0x47, // client custom field
                0x00,                               // session_id
                0x03,                               // client_id
                0xB9, 0x37,                         // initial_seq 14265 (0x37B9 LE)
                0x93, 0x04,                         // initial_ack 1171 (0x0493 LE)
                0x00, 0x00, 0x00, 0x00,             // reserved
            ];
            using MemoryStream ms = new();
            ms.Write(header);
            foreach (ReplayPacket p in packets)
            {
                WriteU32(ms, p.TimestampMs);
                WriteU16(ms, (ushort)p.Raw.Length);
                WriteU16(ms, p.OriginalSeq);
                WriteU16(ms, p.OriginalAck);
                WriteU16(ms, p.BunchStartBit);
                WriteU16(ms, p.BunchBits);
                ms.WriteByte(p.HasPktInfo);
                ms.WriteByte(p.HasSrvFrame);
                ms.WriteByte(p.FrameTime);
                WriteU16(ms, p.Jitter);
                ms.WriteByte(p.HistCount);
                ms.Write(p.Raw);
            }
            ReplayData replay = new();
            Assert.True(replay.Parse(ms.ToArray()), "tiny replay must parse");
            return replay;
        }

        private static void WriteU16(Stream s, ushort v) { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); }
        private static void WriteU32(Stream s, uint v) { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 24)); }

        /// <summary>Real fixture packets: #0 (data, 42B, seq 14265), #1 (keepalive, bb=0),
        /// #2 (data, 151B). The loop advances out_seq only for data packets, so #2 is
        /// emitted at InitialSeq+1, not at its original seq.</summary>
        private static ReplayPacket[] SamplePackets()
        {
            ReplayData replay = ReplayData.TryLoad(FixturePath)!;
            return [replay.Packets[0], replay.Packets[1], replay.Packets[2]];
        }

        private static ClientSession MakeSession(ReplayData replay, IPEndPoint remote, ushort outSeq,
            ushort clientAck = 0, bool mapLoaded = true)
        {
            return new ClientSession
            {
                MagicHeader = GamePacketConstants.MagicHeader,
                SessionId = replay.SessionId,
                ClientId = replay.ClientId,
                OutSeq = outSeq,
                InAckSeq = replay.InitialAck,
                ClientAckOfServerSeq = clientAck,
                MapLoaded = mapLoaded,
                RemoteEndpoint = remote,
                CustomFieldCaptured = true,
                CustomField = (byte[])replay.ServerCustomField.Clone(),
            };
        }

        /// <summary>Receive datagrams for <paramref name="duration"/>, returning them.</summary>
        private static List<byte[]> Drain(Socket receiver, TimeSpan duration)
        {
            List<byte[]> received = [];
            DateTime deadline = DateTime.UtcNow + duration;
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    byte[] buf = new byte[65536];
                    int n = receiver.Receive(buf);
                    if (n > 0) { received.Add(buf[..n]); }
                }
                catch (SocketException) { } // receive timeout — keep draining
            }
            return received;
        }

        [Fact]
        public void OutSeqAdvancesOnlyForDataPackets()
        {
            ReplayData replay = MakeTinyReplay(SamplePackets()); // pkt0 data, pkt1 keepalive, pkt2 data
            using Socket receiver = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            receiver.ReceiveTimeout = 100;

            using UdpGameTransport transport = new(new Aoc.GameServer.Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 }));
            ClientSession session = MakeSession(replay, (IPEndPoint)receiver.LocalEndPoint!, replay.InitialSeq);
            CancellationTokenSource cts = new();
            ReplayLoop.Start(session, replay, transport, cts.Token);

            // Wait until both data packets have been sent (out_seq = InitialSeq + 2).
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (session.OutSeq != replay.InitialSeq + 2 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(20);
            }
            cts.Cancel();
            List<byte[]> received = Drain(receiver, TimeSpan.FromMilliseconds(300)); // collect any post-replay keepalives

            // The keepalive (bb=0) is skipped: only the two data packets advanced out_seq.
            Assert.Equal((ushort)(replay.InitialSeq + 2), session.OutSeq);
            // At least the two data packets arrived (a post-replay keepalive may follow).
            Assert.True(received.Count >= 2, $"expected ≥2 datagrams, got {received.Count}");
        }

        [Fact]
        public void DataPacketsAreReceivedWithLoopSequencedBytes()
        {
            ReplayData replay = MakeTinyReplay(SamplePackets());
            using Socket receiver = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            receiver.ReceiveTimeout = 100;

            using UdpGameTransport transport = new(new Aoc.GameServer.Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 }));
            ClientSession session = MakeSession(replay, (IPEndPoint)receiver.LocalEndPoint!, replay.InitialSeq);
            CancellationTokenSource cts = new();
            ReplayLoop.Start(session, replay, transport, cts.Token);

            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (session.OutSeq != replay.InitialSeq + 2 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(20);
            }
            cts.Cancel();
            List<byte[]> received = Drain(receiver, TimeSpan.FromMilliseconds(300));

            // Expected bytes use the LOOP's sequence numbers: pkt0 at InitialSeq (14265),
            // pkt2 at InitialSeq+1 (14266) because the intervening keepalive is skipped.
            ReplayPacketBuilder builder = new();
            ClientSession seqSession = MakeSession(replay, (IPEndPoint)receiver.LocalEndPoint!, replay.InitialSeq);
            byte[] expected0 = builder.Build(seqSession, replay.Packets[0])!;
            seqSession.OutSeq = (ushort)(replay.InitialSeq + 1);
            byte[] expected2 = builder.Build(seqSession, replay.Packets[2])!;

            Assert.True(received.Count >= 2, $"expected ≥2 datagrams, got {received.Count}");
            Assert.True(received[0].SequenceEqual(expected0), "packet #0 bytes differ");
            // The second data packet may be at index 1 (if no keepalive raced ahead) or 2.
            byte[]? second = received.FirstOrDefault(b => b.Length == expected2.Length && b.SequenceEqual(expected2));
            Assert.NotNull(second);
        }

        [Fact]
        public void WindowBlockHaltsSendingWithoutAcks()
        {
            // One data packet, but start ahead above MAX_WINDOW (200): OutSeq=1500 vs
            // ClientAckOfServerSeq=0 → signed ahead = 1500 (<8192, stays 1500) → blocks.
            ReplayData replay = MakeTinyReplay(SamplePackets());

            using Socket receiver = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            receiver.ReceiveTimeout = 200;

            using UdpGameTransport transport = new(new Aoc.GameServer.Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 }));
            ClientSession session = MakeSession(replay, (IPEndPoint)receiver.LocalEndPoint!, outSeq: 1500, clientAck: 0);
            CancellationTokenSource cts = new();
            ReplayLoop.Start(session, replay, transport, cts.Token);

            // Drain for 2s — keepalives at most every 2s, so expect ~0 datagrams, and
            // NEVER the data packets while ahead >= MAX_WINDOW.
            List<byte[]> received = Drain(receiver, TimeSpan.FromSeconds(2));
            cts.Cancel();

            // At most one keepalive ping (the 2s cadence fires near the deadline), and
            // keepalives DO advance out_seq (matching C++ send_keepalive). The real
            // assertion: no DATA packet got through — that would advance OutSeq by 1
            // per data packet (2 in this replay) on top of any keepalive.
            Assert.True(received.Count <= 2, $"expected window block (no sends), got {received.Count}");
            Assert.True(session.OutSeq <= 1501,
                $"data packet slipped through during window block (OutSeq={session.OutSeq})");
        }

        [Fact]
        public void MapLoadWaitSendsKeepalivesThenReplays()
        {
            ReplayData replay = MakeTinyReplay(SamplePackets());

            using Socket receiver = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            receiver.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            receiver.ReceiveTimeout = 100;

            using UdpGameTransport transport = new(new Aoc.GameServer.Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 }));
            ClientSession session = MakeSession(replay, (IPEndPoint)receiver.LocalEndPoint!, replay.InitialSeq, mapLoaded: false);
            CancellationTokenSource cts = new();
            ReplayLoop.Start(session, replay, transport, cts.Token);

            // While not map-loaded the loop sends keepalives every 500ms, never the data
            // packet. Keepalives DO advance out_seq (matching C++ send_keepalive), so
            // OutSeq grows by ~1 per 500ms — but the 42-byte data packet must NOT arrive.
            List<byte[]> pre = Drain(receiver, TimeSpan.FromMilliseconds(1300));
            Assert.True(pre.Count >= 1, "expected keepalives during map-load wait");
            Assert.True(session.OutSeq >= replay.InitialSeq + 1,
                "expected out_seq to advance via keepalives during wait");
            Assert.True(session.OutSeq <= replay.InitialSeq + 4,
                $"too many advances during wait (OutSeq={session.OutSeq})");
            Assert.DoesNotContain(pre, d => d.Length == 42); // data packet #0 must not arrive yet

            // Now the client finishes loading: the loop proceeds and sends the data packets.
            ushort before = session.OutSeq;
            session.MapLoaded = true;
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (session.OutSeq != before + 2 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(20);
            }
            cts.Cancel();
            Assert.Equal((ushort)(before + 2), session.OutSeq);
        }
    }
}
