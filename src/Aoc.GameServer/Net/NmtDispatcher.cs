// Phase B — minimal NMT dispatcher. Port of the NMT opcode routing skeleton in
// src/net/game_server.h / src/net/opcode_dispatcher.cpp. Full actor replication is
// Phase D/E; for Phase B the dispatcher only needs to RECOGNIZE opcodes and expose
// a way to build the three server→client reply bunches (welcome/challenge/netguid_assign).

using System;
using Aoc.Protocol.Wire;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Net;

/// <summary>Decoded NMT bunch header (fields before the opcode byte).</summary>
public sealed class NmtBunchHeader
{
    public bool Control;
    public bool Open;
    public bool Close;
    public bool Reliable;
    public uint ChIndex;
    public int ChSequence;
    public int BunchDataBits;
    public byte Opcode;
    public NmtOpcode OpcodeEnum => (NmtOpcode)Opcode;
}

/// <summary>
/// Reads an NMT bunch header + opcode from bunch bits and routes to handlers.
/// Phase B recognizes all canonical NMT opcodes (enumerated) and can build the
/// three S→C reply bunches via the static <see cref="NmtBuilder"/> helpers.
/// </summary>
public sealed class NmtDispatcher
{
    /// <summary>
    /// Parse the NMT bunch header from <paramref name="bunchBits"/> and return the
    /// opcode, or null if the buffer is too short / malformed. The parser skips the
    /// full header layout written by <see cref="NmtBuilder.WriteNmtBunchHeader"/>.
    /// </summary>
    public NmtOpcode? Identify(ReadOnlySpan<byte> bunchBits)
    {
        var h = Parse(bunchBits);
        return h?.OpcodeEnum;
    }

    /// <summary>
    /// Parse the full NMT bunch header (including opcode) from <paramref name="bunchBits"/>.
    /// Returns null if the buffer is too short / malformed.
    /// </summary>
    public NmtBunchHeader? Parse(ReadOnlySpan<byte> bunchBits)
    {
        var r = new Ue5BitReader(bunchBits);
        return Parse(ref r);
    }

    /// <summary>
    /// Parse the full NMT bunch header (including opcode) from a bit-positioned
    /// reader (e.g. <see cref="GamePacketParser.CreateBunchReader"/>). The reader
    /// must already be positioned at the start of the bunch. Returns null if the
    /// buffer is too short / malformed.
    /// </summary>
    public NmtBunchHeader? Parse(ref Ue5BitReader r)
    {
        var h = SkipHeader(ref r);
        if (h == null) return null;
        h.Opcode = r.ReadUInt8();
        if (r.Overflowed) return null;
        return h;
    }

    /// <summary>
    /// Decode the NMT opcode from a bit-positioned reader already positioned at
    /// the start of a bunch. Returns null if the header/opcode can't be read.
    /// </summary>
    public NmtOpcode? Identify(ref Ue5BitReader r)
    {
        var h = SkipHeader(ref r);
        if (h == null) return null;
        byte op = r.ReadUInt8();
        if (r.Overflowed) return null;
        return (NmtOpcode)op;
    }

    /// <summary>
    /// Parse the NMT bunch header and return a reader positioned at the opcode byte
    /// (immediately after the BunchDataBits field), leaving <paramref name="hdr"/> filled
    /// with the decoded header fields (opcode left as 0). Throws on malformed input.
    /// </summary>
    public Ue5BitReader ParseToPayload(ReadOnlySpan<byte> bunchBits, out NmtBunchHeader hdr)
    {
        var r = new Ue5BitReader(bunchBits);
        var h = SkipHeader(ref r);
        if (h == null) throw new InvalidOperationException("Malformed NMT bunch header.");
        hdr = h;
        return r;
    }

    /// <summary>
    /// Read the NMT bunch header layout (control/open/close/paused/reliable/chIndex/
    /// pkgmap/mustbemapped/partial/chSeq/ChName/BDB) and leave <paramref name="r"/>
    /// positioned at the opcode byte. Returns null if the buffer is too short.
    /// </summary>
    private static NmtBunchHeader? SkipHeader(ref Ue5BitReader r)
    {
        var h = new NmtBunchHeader();

        h.Control = r.ReadBit() != 0;
        if (h.Control)
        {
            h.Open = r.ReadBit() != 0;
            h.Close = r.ReadBit() != 0;
        }
        r.ReadBit(); // bIsReplicationPaused (unused)
        h.Reliable = r.ReadBit() != 0;

        // ChIndex via SerializeIntPacked.
        ulong? chIdx = r.ReadSip();
        if (chIdx == null) return null;
        h.ChIndex = (uint)chIdx.Value;

        r.ReadBit(); // bHasPackageMapExports
        r.ReadBit(); // bHasMustBeMappedGUIDs
        r.ReadBit(); // bPartial

        h.ChSequence = (int)r.ReadBits(10);

        // ChName — bHardcoded=1 + 0xFF 0x02, or a full FString otherwise.
        bool hardcoded = r.ReadBit() != 0;
        if (hardcoded)
        {
            r.ReadUInt8(); // 0xFF
            r.ReadUInt8(); // 0x02
        }
        else
        {
            // TODO: a non-hardcoded ChName would be a full FString here; NMT never
            // uses it, so we only consume it defensively to keep the cursor aligned.
            if (r.ReadFString() == null && r.Overflowed) return null;
        }

        h.BunchDataBits = (int)r.ReadBits(13);
        if (r.Overflowed) return null;
        return h;
    }

    // ── Reply-bunch builders (S→C). Delegate to NmtBuilder. ──

    public Ue5BitWriter BuildWelcome(NmtBunchContext ctx, string level, string gameMode, string redirectUrl)
        => NmtBuilder.BuildWelcome(ctx, level, gameMode, redirectUrl);

    public Ue5BitWriter BuildChallenge(NmtBunchContext ctx, string challenge)
        => NmtBuilder.BuildChallenge(ctx, challenge);

    public Ue5BitWriter BuildNetGuidAssign(NmtBunchContext ctx, uint netGuid, string path)
        => NmtBuilder.BuildNetGuidAssign(ctx, netGuid, path);
}
