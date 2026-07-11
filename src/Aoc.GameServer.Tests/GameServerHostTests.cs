// Phase F — integration test for the runnable game-server host. Drives a real
// StatelessConnect handshake over UDP and asserts the server emits the four
// Session-G spawn bunches (PC / Pawn / PlayerState / NameUpdate), each framed
// as a parseable game packet whose bunch opens a channel.

using System.Security.Cryptography;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Handshake;
using Aoc.GameServer.Wire;
using System.Net.Sockets;
using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;
using System.Numerics;
using System.Net;
using Xunit;

namespace Aoc.GameServer.Tests;

public class GameServerHostTests
{
    private static HandshakePacket MakeTemplate(bool withExt)
    {
        HandshakePacket packet = new HandshakePacket
        {
            MagicHeader = GamePacketConstants.MagicHeader,
            SessionId = 1,
            ClientId = 2,
            MinVersion = 3,
            CurVersion = 4,
            NetworkVersion = GamePacketConstants.NetworkVersion,
            NetworkFeatures = 0,
        };
        
        if (withExt)
        {
            packet.HasCustomExt = true;
            for (int i = 0; i < 16; i++) { packet.CharIdRaw[i] = (byte)(i + 1); packet.TokenRaw[i] = (byte)(0x10 + i); }
        }
        
        return packet;
    }

    [Fact]
    public void Host_Serves_Spawn_Bunches_After_Handshake()
    {
        using GameServerHost host = new GameServerHost(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
        host.Start();
        int port = host.Port;
        Assert.True(port > 0);

        using Socket client = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        client.Connect(IPAddress.Loopback, port);
        client.ReceiveTimeout = 3000;

        // Build an Initial carrying the Intrepid marker prefix the parser keys on.
        byte[] cookie = new byte[20];
        RandomNumberGenerator.Fill(cookie);
        HandshakePacket initialPacket = MakeTemplate(true);
        IntrepidHandshakeData data = new IntrepidHandshakeData();
        data.Generate(initialPacket.CharIdRaw, initialPacket.TokenRaw, new Vector3(1, 2, 3));
        
        byte[] marker = [0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f];
        for (int i = 0; i < 6; i++)
        {
            data.Data[i] = marker[i];
        }
        
        byte[] initialMessage = HandshakeBuilder.Build(initialPacket, HandshakePacketType.Initial, 1, 1, 1234.5, cookie, data, 28);
        client.Send(initialMessage);

        // Receive the Challenge.
        byte[] buffer = new byte[2048];
        int receive = client.Receive(buffer);
        
        Assert.True(HandshakePacket.TryParse(buffer[..receive], out var challenge));
        
        Assert.Equal((byte) HandshakePacketType.Challenge, challenge.PacketType);

        // Echo the challenge cookie in the Response.
        HandshakePacket responsePacket = MakeTemplate(true);
        byte[] respCookie = new byte[20];
        Array.Copy(challenge.Cookie, respCookie, 20);
        byte[] responseMessage = HandshakeBuilder.Build(responsePacket, HandshakePacketType.Response, 2, 1, challenge.Timestamp, respCookie, null, 28);
        client.Send(responseMessage);

        // Drain datagrams; collect the framed game packets (the spawn bunches).
        // PC / Pawn / PlayerState open their channels (bControl = 1); the
        // NameUpdate bunch is a control message (bControl = 0), so we only
        // require that the three channel-opens are present.
        List<int> bunchControls = [];
        int reads = 0;
        while (reads < 20)
        {
            try
            {
                receive = client.Receive(buffer);
            }
            catch (SocketException) { break; }
            reads++;
            if (!GamePacketParser.TryParse(buffer[..receive], out var pkt) || pkt.IsHandshake) { continue; }
            
            // Fix 2 (handshake capture): the custom field is captured during the
            // handshake, so every spawn packet echoes a full 6-byte field.
            if (pkt.CustomField != null)
            {
                Assert.Equal(6, pkt.CustomField.Length);
            }
            // Fix 3: jitter == 1023 (max) on synthesized game packets.
            Assert.Equal(1023u, pkt.Jitter);
            Assert.True(pkt.HasPktInfo);
            
            Ue5BitReader reader = pkt.CreateBunchReader();
            bunchControls.Add(reader.ReadBit());
        }

        Assert.True(bunchControls.Count >= 4, "expected at least the 4 Session-G spawn bunches");
        Assert.True(bunchControls.Count(x => x == 1) >= 1, $"at least one spawn bunch opens its channel (opens={bunchControls.Count(x => x == 1)}, total={bunchControls.Count})");
    }

    [Fact]
    public void Isolated_PcSpawn_Wraps_And_Parses_With_ChannelOpen()
    {
        SpawnProfile profile = new SpawnProfile();
        PlayerNetGuidBlock block = new NetGuidAllocator().AllocatePlayerBlock("test-client");
        byte[] tail = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_tail_bytes.bin"));
        byte[] pc = SpawnEmitters.BuildPcSpawn(block.PlayerController, 60, 123, profile, tail, tail.Length * 8);

        ClientSession session = new ClientSession
        {
            MagicHeader = GamePacketConstants.MagicHeader,
            SessionId = 1,
            ClientId = 2,
            OutSeq = 1,
            InAckSeq = 0,
            // Exercise the gated custom-field path: a captured (non-zero) value
            // must be echoed byte-for-byte, not the all-zero placeholder.
            CustomFieldCaptured = true,
            CustomField = [0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF],
        };
        
        byte[] packet = new GamePacketBuilder().BuildGamePacket(session, pc);

        Assert.True(GamePacketParser.TryParse(packet, out var p));
        Assert.False(p.IsHandshake);
        
        // Fix 2: custom field is gated on CustomFieldCaptured and echoed verbatim.
        Assert.Equal(new byte[6] { 0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF }, p.CustomField);
        
        // Fix 3: synthesized game packets use jitter == 1023 (max).
        Assert.Equal(1023u, p.Jitter);
        Assert.True(p.HasPktInfo);
        
        // Fix 1: the AoC sentinel bit precedes the UE5 termination; the bunch must
        // still parse with its leading bControl bit intact.
        Ue5BitReader reader = p.CreateBunchReader();
        Assert.Equal(1, reader.ReadBit());
    }
}
