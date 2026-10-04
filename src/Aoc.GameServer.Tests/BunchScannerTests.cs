using System.Net;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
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
            bunch.WriteSerializeInt(16, 1024 * 8); // BunchDataBits = 16 (C->S fixed-13)
            // (Max=8224 variable-width: values < 32 encode as 14 bits — matches the client,
            //  ground truth 2026-09-12; a 8192-encode desyncs the Max=8224 reader by 1 bit)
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

        /// <summary>
        /// Regression (M7 smoke, 2026-08-10): the REAL client's Login packet captured on the wire
        /// (Debugging/output/cs_capture_20260810-170825.log, pkt #1). The header parses byte-exact
        /// (ch=0 reliable=1 bdb=952 == client log "Bits: 952"), the payload's first byte is 0x05
        /// (NMT Login), but BunchScanner did NOT emit the opcode: it gated on bunch.IsControl,
        /// and the login bunch has bControl=0 (only the opening Hello has bControl=1). The C++
        /// reference (AOC-ROTP game_server.h try_parse_bunch) identifies NMT by ch_idx == 0 —
        /// "First byte of bunch payload = NMT message type (for control channel)".
        /// Without this opcode, ProcessNmt never ran and the server never sent Welcome.
        /// </summary>
        [Fact]
        public void Scan_CapturedRealLoginPacket_YieldsNmtLoginOpcode()
        {
            // Real C→S Login packet, 147 bytes, captured 2026-08-10 17:08 (AOC_DUMP_CS=1).
            // packet: seq=1012 ack=8115 hist=1 pktinfo=1 jitter=372 srvframe=0 bunchStartBit=162.
            // bunch: bControl=0 open=0 close=0 paused=0 reliable=1 ch=0 exports=0 guids=0
            //        partial=0 chSeq=1013 ChName=EName[255] BDB=952; payload @bit216 = 0x05.
            byte[] login = Convert.FromHexString(
                "96760C5000CC7EF403000000C0B8EE7DF9735BBA1000F5FF17C01D05020000003000320000003F4E61" +
                "6D653D42656E4465736B746F702D3235393343373139344336384345443537443037434542413835" +
                "32393333443400082C00000042656E4465736B746F702D3235393343373139344336384345443537" +
                "44303743454241383532393333443400050000004E554C4C0003");

            ParsedPacket? packet = PacketParser.ParsePacket(login, PacketDirection.ClientToServer);
            Assert.NotNull(packet);
            Assert.NotEmpty(packet.Bunches);

            ParsedBunch bunch = packet.Bunches[0];
            // Header parse must be byte-exact against the client log ("Bits: 952").
            Assert.Equal(0u, bunch.Channel);
            Assert.True(bunch.IsReliable);
            Assert.Equal(952u, bunch.BunchDataBits);
            // The payload's first byte IS the Login opcode — the whole point of the regression.
            Ue5BitReader reader = new Ue5BitReader(login);
            byte[] payload = reader.GetBytesAt(bunch.DataStartBit, (int)bunch.BunchDataBits);
            Assert.Equal((byte)NmtOpcode.Login, payload[0]);

            BunchScanResult result = BunchScanner.Scan(login);
            Assert.Contains(NmtOpcode.Login, result.NmtOpcodes);
        }
    }
}

public static class BunchScannerLiveSulv
{
    // Exact 834-bit bunch payload captured live (2026-08-25 run #7, ch=3 seq=209):
    // a ServerUpdateLevelVisibility cell whose "_Generated_/" signature sits at bit 489 —
    // NOT byte-aligned, which is why the original byte-scan detector missed it.
    public const string LiveSulvCellHex =
        "863170D1C270B20000005E8EC2DACA5E98CAECCAD8E65EACCAE4E4C2BEAEDEE4D8C8BE" +
        "9AC2E6E8CAE45EACCAE4E4C2BEAEDEE4D8C8BE9AC2E6E8CAE45EBE8ECADCCAE4C2E8CA" +
        "C8BE5E84AAA484866A829CA49896929070A8A28CB4A6A490629C867000000000000000";
}

public sealed class BunchScannerLiveSulvTests
{
    [Fact]
    public void Scan_BitShiftedSulvCell_ExtractsPackageName()
    {
        byte[] payload = Convert.FromHexString(BunchScannerLiveSulv.LiveSulvCellHex);

        ClientSession session = new()
        {
            ClientKey = "sulv",
            RemoteEndpoint = new IPEndPoint(IPAddress.Loopback, 1234),
            ReliableSeq = 0,
            OutSeq = 0,
            InAckSeq = 0,
            CustomFieldCaptured = true,
            CustomField = new byte[6],
        };

        // Reliable ch3 delta bunch (the shape the client's world-load SULVs arrive in).
        Ue5BitWriter w = new(256);
        var ctx = new EmitContext
        {
            Channel = 3,
            ChSequence = 209,
            IsReliable = true,
            IsPartial = false,
            IsControl = false,
            BOpen = false,
        };
        ActorBuilder.WriteBunchHeader(w, ctx, (uint)(payload.Length * 8));
        for (int i = 0; i < payload.Length * 8; i++)
            w.WriteBit((payload[i >> 3] >> (i & 7)) & 1);

        byte[] packet = new GamePacketBuilder().BuildGamePacket(session, w.ToArray());
        BunchScanResult result = BunchScanner.Scan(packet);

        Assert.NotEmpty(result.SULVAcks);
        // The reported PackageName = the FULL 88-char path (the 63-char constant prefix +
        // the scanned id) - the FName the client keyed its visibility transaction with.
        // Run 17: the acks echoed the bare id, the transaction never matched, and the
        // client re-requested 88 times with zero _Generated_ level loads.
        Assert.Contains(result.SULVAcks, a => a.PackageName ==
            "/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/BURBC5ANRLKIH8TQFZSRH1NC8"
            && a.ChIndex == 3u);
    }
}
