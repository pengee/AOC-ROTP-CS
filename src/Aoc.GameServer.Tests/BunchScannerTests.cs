using System.Net;
using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Verifies the Phase 6 M5 ACK feasibility spike (Active_Plans.md §2 Tasks 0-1): Ue5BitReader.GetBytesAt
/// is non-advancing, and BunchScanner parses every bunch in a packet, identifies NMT opcodes, and
/// extracts channel / reliability / payload metadata — the foundation the M5 ACK subsystem needs.
/// </summary>
public sealed class BunchScannerTests
{
    [Fact]
    public void GetBytesAt_ReadsBitsWithoutAdvancingPosition()
    {
        byte[] data = { 0b0001_0010, 0b0000_0011 }; // 0x12, 0x03
        Ue5BitReader r = new Ue5BitReader(data);

        byte[] at = r.GetBytesAt(0, 12);

        Assert.Equal(2, at.Length);
        Assert.Equal(0x12, at[0]);
        Assert.Equal(0x03, at[1]);
        Assert.Equal(0, r.Position); // unchanged
    }

    [Fact]
    public void Scan_IdentifiesChannelAndReliabilityForUe5Bunch()
    {
        // Build a standard UE5-format bunch (PacketParser-compatible header) and wrap it
        // in a game packet. NMT-format bunches use a different header layout
        // (10-bit ChSequence, raw hardcoded name) that PacketParser cannot parse.
        ClientSession session = new ClientSession
        {
            ClientKey = "c1",
            RemoteEndpoint = new IPEndPoint(IPAddress.Loopback, 1234),
            ReliableSeq = 0,
            OutSeq = 0,
            InAckSeq = 0,
            CustomFieldCaptured = true,
            CustomField = new byte[6], // 48-bit custom field (required for PacketParser alignment)
        };

        // Build an unreliable replication bunch on channel 7 using standard UE5 header grammar.
        // Unreliable → no ChSequence and no ChName, keeping the bunch small enough to fit
        // in a minimal packet alongside the server prefix + packet-info overhead.
        // Header: control=0, paused=0, reliable=0, chIndex(SIP)=7, pkgmap=0, mustmap=0,
        // partial=0, BDB=16, payload=2 bytes.
        Ue5BitWriter bunch = new Ue5BitWriter(64);
        bunch.WriteBit(0);                       // bControl = 0
        bunch.WriteBit(0);                       // bIsReplicationPaused = 0
        bunch.WriteBit(0);                       // bReliable = 0
        bunch.WriteSip(7);                       // ChIndex = 7
        bunch.WriteBit(0);                       // bHasPackageMapExports = 0
        bunch.WriteBit(0);                       // bHasMustBeMappedGUIDs = 0
        bunch.WriteBit(0);                       // bPartial = 0
        bunch.WriteSerializeInt(16, 1024 * 8);   // BunchDataBits = 16
        bunch.WriteUInt16(0xABCD);               // 16-bit payload

        byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunch.ToArray());

        BunchScanResult result = BunchScanner.Scan(packet);

        Assert.Single(result.ChIndexes);
        Assert.Equal(7u, result.ChIndexes[0]);
        Assert.False(result.IsReliable[0]);
        Assert.Equal(16, result.BunchDataBitsList[0]);
    }

    [Fact]
    public void Scan_ExtractsNmtOpcodeFromControlBunchPayload()
    {
        // NMT control bunch (Hello, ch=0, reliable, hardcoded 0xFF 0x02 ChName) — the
        // same shape the real client sends and GameServerHostTests drives end-to-end.
        // Regression: BunchScanner previously called NmtDispatcher.Identify at
        // bunch.DataStartBit (payload start), which re-read payload bytes as a header
        // and produced no opcodes — the server silently never answered Hello.
        ClientSession session = new ClientSession
        {
            ClientKey = "c1",
            RemoteEndpoint = new IPEndPoint(IPAddress.Loopback, 1234),
            ReliableSeq = 0,
            OutSeq = 0,
            InAckSeq = 0,
            CustomFieldCaptured = true,
            CustomField = new byte[6],
        };

        GamePacketBuilder builder = new GamePacketBuilder();
        builder.WriteServerPrefix(session, false, [0xFFFFFFFF], GamePacketConstants.CustomFieldBits);
        builder.WritePacketInfo(true, 1023, false);
        Ue5BitWriter w = builder.Writer;
        w.WriteBit(1);      // bControl = 1
        w.WriteBit(1);      // bOpen = 1
        w.WriteBit(0);      // bClose = 0
        w.WriteBit(0);      // bIsReplicationPaused = 0
        w.WriteBit(1);      // bReliable = 1
        w.WriteSip(0);      // ChIndex = 0 (NMT control channel)
        w.WriteBit(0);      // bHasPackageMapExports = 0
        w.WriteBit(0);      // bHasMustBeMappedGUIDs = 0
        w.WriteBit(0);      // bPartial = 0
        w.WriteBits(0u, 10); // ChSequence
        w.WriteBit(1);      // bHardcoded ChName
        w.WriteUInt8(0xFF);
        w.WriteUInt8(0x02);
        w.WriteBits(8u, 13); // BunchDataBits = 8 (opcode only)
        w.WriteUInt8((byte)NmtOpcode.Hello); // NMT opcode

        BunchScanResult result = BunchScanner.Scan(builder.Finish());

        Assert.Single(result.NmtOpcodes);
        Assert.Equal(NmtOpcode.Hello, result.NmtOpcodes[0]);
    }
}
