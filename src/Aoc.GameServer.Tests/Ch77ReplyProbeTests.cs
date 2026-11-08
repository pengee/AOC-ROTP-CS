using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r58b: the ability-reply v4 - the captured CONTENT bits (the headers stripped) wrapped
// in OUR headers with the session's ch77 seqs. The round-trip + the S->C parse-back.
public class Ch77ReplyProbeTests(ITestOutputHelper output)
{
    [Fact]
    public void The_Contents_Round_Trip_And_The_Emitted_Bunches_Parse_Back()
    {
        Assert.Equal(2793, Ch77ReplyProbe.Initial.Bits);
        Assert.Equal(6905, Ch77ReplyProbe.Final.Bits);
        Assert.Equal((2793 + 7) / 8, Ch77ReplyProbe.Initial.Bytes.Length);
        // r61: the initial's emitted size = 2793 + the class chain (1416b) = 4209
        Assert.Equal((6905 + 7) / 8, Ch77ReplyProbe.Final.Bytes.Length);

        List<byte[]> bunches = Ch77ReplyEmitter.BuildReplyBunches(400);
        Assert.Equal(2, bunches.Count);

        ClientSession session = new()
        {
            ClientKey = "reply-probe-test",
            RemoteEndpoint = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 1234),
            ReliableSeq = 0,
            OutSeq = 0,
            InAckSeq = 0,
            CustomFieldCaptured = true,
            CustomField = new byte[6],
        };
        (bool initial, bool final, ushort seq)[] expected = [(true, false, (ushort)400), (false, true, (ushort)401)];
        for (int i = 0; i < bunches.Count; i++)
        {
            byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunches[i]);
            ParsedPacket? parsed = PacketParser.ParsePacket(packet, PacketDirection.ServerToClient);
            Assert.NotNull(parsed);
            ParsedBunch? bunch = parsed!.Bunches.FirstOrDefault();
            Assert.NotNull(bunch);
            output.WriteLine($"bunch[{i}]: ch={bunch!.Channel} seq={bunch.CheckSequence} reliable={bunch.IsReliable} open={bunch.IsOpen} partial={bunch.IsPartial} init={bunch.PartialInitial} final={bunch.PartialFinal} pme={bunch.HasPackageMapExports} bdb={bunch.BunchDataBits}");
            Assert.Equal(77u, bunch.Channel);
            Assert.Equal(expected[i].seq, bunch.CheckSequence);
            Assert.True(bunch.IsReliable);
            Assert.True(bunch.IsPartial);
            Assert.Equal(expected[i].initial, bunch.PartialInitial);
            // r60: the OPEN bit must ride the initial (the IsControl gate) - the client's
            // "bOpen Bunch" line + the OpenPacketId depend on it.
            Assert.Equal(i == 0, bunch.IsOpen);
            Assert.Equal(expected[i].final, bunch.PartialFinal);
            // r62: the closer is truncated at the last block's type bits (4812) - the
            // map-carrying re-create block dropped (the fresh-destination map read = the
            // r61 "Array Property Improperly Terminated" fatal). The stat-effect records
            // (+1.0f/-1.0f @ bits 4128-4640) ride earlier blocks and still deliver.
            Assert.Equal((uint)(i == 0 ? 4209 : Ch77ReplyEmitter.LastBlockStartBit), bunch.BunchDataBits);
        }

        // r59: THE ARCHETYPE REMAP - the Final's SNA (bits 0..487 of its content) carries
        // the captured archetype 0x1CB486316E8BBB21 which our session never registers; the
        // emitter remaps it to the pawn CDO. Verify: bits 128..255 of the emitted closer's
        // DATA = SpawnEmitters.PawnArchetypeObj|0|0.
        {
            var r1 = new Ue5BitReader(bunches[1], bunches[1].Length * 8);
            ParsedBunch? pb = PacketParser.ParseBunchHeader(ref r1, bunches[1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(pb);
            int dataStart = r1.Position;
            r1.Position = dataStart + 128;
            ulong lo = r1.ReadBits(32), hi = r1.ReadBits(32);
            Assert.Equal(SpawnEmitters.PawnArchetypeObj, (hi << 32) | lo);
            Assert.Equal(0u, r1.ReadBits(32));
            Assert.Equal(0u, r1.ReadBits(32));
            output.WriteLine($"the closer's SNA archetype = 0x{hi:X8}{lo:X8} (the pawn CDO remap)");
        }

        // (the direct header re-parse omitted - the packet-level parse-back above = the client's path and verifies everything)
    }
}
