using System.Text;
using Aoc.Protocol.Wire;
using Aoc.GameServer.Net;

namespace Aoc.GameServer.Wire;

/// <summary>
/// Result of scanning all bunches in a single game-data packet (Phase 6 — M5 ACK feasibility spike,
/// Active_Plans.md §2 Task 1). Extracts metadata without consuming the reader.
/// </summary>
public sealed class BunchScanResult
{
    public List<NmtOpcode> NmtOpcodes = new();
    public List<uint> ChIndexes = new();
    public List<bool> IsReliable = new();
    public List<int> BunchDataBitsList = new();
    public List<ulong> ServerMoveTimestamps = new();
    public List<(string PackageName, uint ChIndex)> SulvAcks = new();
}

/// <summary>
/// Multi-bunch scanner for a single game-data packet. Parses every FNetBunch header (via
/// <see cref="PacketParser"/>), identifies the NMT opcode from each bunch payload, and extracts
/// ServerMove / SULV signatures. Does not consume or mutate the input bytes. This is the foundation
/// the M5 ACK subsystem needs to observe the ServerMove / SULV bunches that the C# server currently
/// reads only the first of. (Active_Plans.md §2 Task 1.)
/// </summary>
public static class BunchScanner
{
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

            // NMT opcode = first payload byte of a control bunch (PLAN Task 1 pseudocode:
            // "if (header.Control && payloadBytes.Length > 0) { nmtOpcodes.Add((NmtOpcode)payloadBytes[0]); }").
            // Do NOT re-parse the header via NmtDispatcher here — bunch.DataStartBit is the
            // PAYLOAD start (after the header), so Identify would read payload bytes as a header.
            if (bunch.IsControl && payload.Length > 0)
            {
                result.NmtOpcodes.Add((NmtOpcode)payload[0]);
            }

            if (!bunch.IsReliable && !bunch.IsControl && (int)bunch.BunchDataBits == 230)
            {
                DetectServerMove(payload, result);
            }
            DetectSulv(payload, result, bunch.Channel);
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

    // ServerMove detection (Active_Plans.md §2 lines 4633-4651): an unreliable, non-control bunch of
    // exactly 230 data bits whose payload carries a 36-bit timestamp (ts_lo 32-bit from bytes 7-10,
    // ts_hi 4-bit from byte 11).
    private static void DetectServerMove(byte[] payload, BunchScanResult result)
    {
        if (payload.Length < 12) { return; }
        ulong tsLo = (ulong)payload[7] | ((ulong)payload[8] << 8) | ((ulong)payload[9] << 16) | ((ulong)payload[10] << 24);
        ulong tsHi = (ulong)(payload[11] & 0x0F);
        result.ServerMoveTimestamps.Add(tsLo | (tsHi << 32));
    }

    // SULV detection (Active_Plans.md §2 lines 4459-4469): payload >= 32 bytes containing the 12-byte
    // ASCII signature "_Generated_/". Extract the package name (read forward to a non-printable byte).
    private static void DetectSulv(byte[] payload, BunchScanResult result, uint channel)
    {
        if (payload.Length < 32) { return; }
        ReadOnlySpan<byte> sig = "_Generated_/"u8;
        int idx = payload.AsSpan().IndexOf(sig);
        if (idx < 0) { return; }

        int nameStart = idx + sig.Length;
        int nameEnd = nameStart;
        while (nameEnd < payload.Length && payload[nameEnd] >= 0x20 && payload[nameEnd] < 0x7F) { nameEnd++; }
        string name = Encoding.ASCII.GetString(payload, nameStart, Math.Max(0, nameEnd - nameStart));
        result.SulvAcks.Add((name, channel));
    }
}
