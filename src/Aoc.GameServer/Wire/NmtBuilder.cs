// Phase B — NMT bunch-bit builders. Port of src/protocol/emit/nmt_builder.{h,cpp}.
// Produces the BUNCH portion of a packet (bunch header + NMT opcode byte + payload);
// the outer game-packet framing is handled elsewhere (GamePacketBuilder).

using Aoc.Protocol.Wire;
using Aoc.GameServer.Net;

namespace Aoc.GameServer.Wire;

/// <summary>
/// Per-bunch context for building NMT messages. Mirrors the C++ NmtBunchContext.
/// </summary>
public struct NmtBunchContext
{
    /// <summary>Channel sequence number (10-bit for NMT-format bunches).
    /// Per-control-channel reliable-bunch counter. Typical first value after
    /// the channel opens: 955.</summary>
    public ushort ChSequence;

    /// <summary>When true this is the FIRST bunch on the control channel and
    /// carries bControl=1 + bOpen=1. NMT_Challenge is the typical case; later
    /// NMTs (Welcome, NetGUIDAssign) pass false.</summary>
    public bool OpensChannel;
}

/// <summary>
/// Pure bunch-bit builders for UE5 NMT control-channel messages. Each builder
/// returns a <see cref="Ue5BitWriter"/> positioned at the end of the bunch bits
/// (no termination bit). Call <c>.ToArray()</c> to get the bytes.
/// </summary>
public static class NmtBuilder
{
    // C++ write_nmt_bunch_header reserves 13 bits for BunchDataBits.
    private const int BdbBits = 13;
    private const int ChSeqBits = 10;

    /// <summary>
    /// Write an NMT-format bunch header. Mirrors C++ write_nmt_bunch_header:
    /// ctrl/open/close + bIsReplicationPaused + reliable + chIndex (SIP) +
    /// bHasPackageMapExports + bHasMustBeMappedGUIDs + bPartial + chSeq(10) +
    /// ChName=EName[255] (bHardcoded=1, packed 0xFF 0x02) + 13-bit BDB (zero,
    /// caller patches after computing payload size). Returns the bit position
    /// where the 13-bit BunchDataBits field begins.
    /// </summary>
    /// <param name="control">bControl. When true, open/close bits are emitted.</param>
    /// <param name="open">bOpen (only meaningful when control is true).</param>
    /// <param name="close">bClose (only meaningful when control is true).</param>
    /// <param name="reliable">bReliable.</param>
    /// <param name="chSequence">10-bit control-channel sequence number.</param>
    /// <param name="chIndex">Channel index (NMT always 0, SerializeIntPacked).</param>
    /// <param name="hasSip">Reserved — channel index is always SIP-encoded.</param>
    /// <param name="chName">Reserved — NMT always uses the hardcoded EName[255] name.</param>
    public static int WriteNmtBunchHeader(
        Ue5BitWriter w,
        bool control,
        bool open,
        bool close,
        bool reliable,
        int chSequence,
        int chIndex = 0,
        bool hasSip = true,
        string? chName = null)
    {
        // TODO: hasSip / chName are accepted for API parity with the requested
        // signature but NMT always encodes chIndex via SerializeIntPacked and
        // ChName as the hardcoded EName[255] (0xFF 0x02); the C++ does not vary these.
        if (control)
        {
            w.WriteBit(1);              // bControl = 1
            w.WriteBit(open ? 1 : 0);   // bOpen
            w.WriteBit(close ? 1 : 0);  // bClose
        }
        else
        {
            w.WriteBit(0);              // bControl = 0 (open/close not re-emitted)
        }

        w.WriteBit(0);                  // bIsReplicationPaused
        w.WriteBit(reliable ? 1 : 0);   // bReliable

        // ChIndex = 0 via SerializeIntPacked — a single byte 0x00 (more-follows
        // bit unset). WriteSip(0) produces exactly those 8 zero bits.
        w.WriteSip((ulong)chIndex);

        w.WriteBit(0);                  // bHasPackageMapExports
        w.WriteBit(0);                  // bHasMustBeMappedGUIDs
        w.WriteBit(0);                  // bPartial

        // ChSequence (10-bit for NMT C>S-format reliable bunches).
        w.WriteBits((uint)(chSequence & 0x3FF), ChSeqBits);

        // ChName — bHardcoded=1 + packed 0xFF 0x02 → hardcoded index 255.
        w.WriteBit(1);
        w.WriteUInt8(0xFF);
        w.WriteUInt8(0x02);

        // Reserve 13 bits for BunchDataBits; caller patches after payload.
        int bdbBitPos = w.BitPosition;
        w.WriteBits(0, BdbBits);
        return bdbBitPos;
    }

    /// <summary>
    /// Write a 13-bit BunchDataBits field at <paramref name="bitPos"/> without
    /// advancing the writer's position. Used to back-fill BDB after computing
    /// the payload size. Mirrors C++ patch_bunch_data_bits.
    /// </summary>
    public static void PatchBunchDataBits(Ue5BitWriter w, int bitPos, int bdb)
    {
        w.WriteBitsAt(bitPos, (uint)(bdb & 0x1FFF), BdbBits);
    }

    /// <summary>
    /// Write a UE5 ANSI FString: int32 save_num (incl. NUL) + ASCII bytes + NUL.
    /// Empty string → int32(0), no bytes. Mirrors C++ write_fstring_ansi.
    /// </summary>
    public static void WriteFStringAnsi(Ue5BitWriter w, string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            w.WriteUInt32(0);
            return;
        }
        int saveNum = s.Length + 1; // +1 for NUL
        w.WriteUInt32((uint)saveNum);
        foreach (char c in s)
            w.WriteUInt8((byte)c);
        w.WriteUInt8(0);            // NUL terminator
    }

    /// <summary>Build an NMT_Welcome bunch. FString level + gameMode + redirectUrl.</summary>
    public static Ue5BitWriter BuildWelcome(string level, string gameMode, string redirectUrl)
        => BuildWelcome(default, level, gameMode, redirectUrl);

    /// <inheritdoc cref="BuildWelcome(string,string,string)"/>
    public static Ue5BitWriter BuildWelcome(NmtBunchContext ctx, string level, string gameMode, string redirectUrl)
    {
        var w = new Ue5BitWriter();
        int bdbBitPos = WriteNmtBunchHeader(w, true, ctx.OpensChannel, false, true, ctx.ChSequence);
        int payloadStart = w.BitPosition;

        w.WriteUInt8((byte)NmtOpcode.Welcome); // NMT_Welcome = 1
        WriteFStringAnsi(w, level);
        WriteFStringAnsi(w, gameMode);
        WriteFStringAnsi(w, redirectUrl);

        int payloadBits = w.BitPosition - payloadStart;
        if (payloadBits > 0x1FFF) return new Ue5BitWriter(); // overflow 13-bit BDB
        PatchBunchDataBits(w, bdbBitPos, payloadBits);
        return w;
    }

    /// <summary>Build an NMT_Challenge bunch. Single FString challenge.</summary>
    public static Ue5BitWriter BuildChallenge(string challenge)
        => BuildChallenge(default, challenge);

    /// <inheritdoc cref="BuildChallenge(string)"/>
    public static Ue5BitWriter BuildChallenge(NmtBunchContext ctx, string challenge)
    {
        var w = new Ue5BitWriter();
        int bdbBitPos = WriteNmtBunchHeader(w, true, ctx.OpensChannel, false, true, ctx.ChSequence);
        int payloadStart = w.BitPosition;

        w.WriteUInt8((byte)NmtOpcode.Challenge); // NMT_Challenge = 3
        WriteFStringAnsi(w, challenge);

        int payloadBits = w.BitPosition - payloadStart;
        if (payloadBits > 0x1FFF) return new Ue5BitWriter();
        PatchBunchDataBits(w, bdbBitPos, payloadBits);
        return w;
    }

    /// <summary>Build an NMT_NetGUIDAssign bunch. FNetworkGUID (SIP) + FString path.</summary>
    public static Ue5BitWriter BuildNetGuidAssign(uint netGuid, string path)
        => BuildNetGuidAssign(default, netGuid, path);

    /// <inheritdoc cref="BuildNetGuidAssign(uint,string)"/>
    public static Ue5BitWriter BuildNetGuidAssign(NmtBunchContext ctx, uint netGuid, string path)
    {
        var w = new Ue5BitWriter();
        int bdbBitPos = WriteNmtBunchHeader(w, true, ctx.OpensChannel, false, true, ctx.ChSequence);
        int payloadStart = w.BitPosition;

        w.WriteUInt8((byte)NmtOpcode.NetGUIDAssign); // NMT_NetGUIDAssign = 18
        w.WriteSip(netGuid);                          // FNetworkGUID via SerializeIntPacked
        WriteFStringAnsi(w, path);

        int payloadBits = w.BitPosition - payloadStart;
        if (payloadBits > 0x1FFF) return new Ue5BitWriter();
        PatchBunchDataBits(w, bdbBitPos, payloadBits);
        return w;
    }
}
