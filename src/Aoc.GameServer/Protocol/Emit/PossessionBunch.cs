using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Possession bunch emitter — byte-faithful port of C++ pc_emitter.cpp
/// <c>emit_pawn_link</c> (PM97 "POSSESSION PROVEN").
///
/// AOC ignores the property-only <c>PC.Pawn</c> path; it requires an explicit
/// <c>ClientRestart</c> RPC (function handle 45) carrying the full 128-bit minted
/// Pawn GUID on the PlayerController channel to actually possess the pawn — which
/// is what raises the in-game HUD and makes the pawn's actor-open location the
/// spawn point. The proven config bundles three fields into one AOC-intrepid V3
/// content block:
///   - ClientRestart RPC (handle 45)  → full 128-bit Pawn GUID
///   - ClientInitializeCharacter RPC (handle 173) → no params
///   - PC.PlayerState link (property handle 13) → full 128-bit PlayerState GUID
///
/// Wire format (proven): bare_mode=3 (serialize-int handle + SIP payload size +
/// per-prop bit + raw GUID), value_num_bits=128, perprop=1, MAX=1024, no end marker.
/// </summary>
public static class PossessionBunch
{
    private const uint ClientRestartHandle = 45;
    private const uint ClientInitializeCharacterHandle = 173;
    private const uint PlayerStateLinkHandle = 13;

    // MAX for the RPC/property handle SerializeInt — PM97 proven (= APlayerController NetFields count).
    private const uint HandleMax = 1024;

    /// <summary>
    /// Build the possession bunch (bunch header + V3 content block + the three
    /// possession fields) on the PlayerController channel. Sent after the
    /// Name-update bunch, so it uses the next reliable sequence on that channel.
    /// </summary>
    /// <param name="profile">The per-player spawn profile (channel + sequence base).</param>
    /// <param name="block">The minted per-player NetGUID block (Pawn + PlayerState).</param>
    /// <returns>The complete possession bunch bytes.</returns>
    public static byte[] Build(SpawnProfile profile, PlayerNetGuidBlock block)
    {
        ulong pawnObj = block.Pawn;
        uint pawnRnd = SpawnEmitters.RndFor(pawnObj);
        ulong psObj = block.PlayerState;
        uint psRnd = SpawnEmitters.RndFor(psObj);

        // Inner payload = the three fields inside the V3 content block.
        Ue5BitWriter inner = new Ue5BitWriter(256);

        // ClientRestart(APawn* NewPawn): SerializeInt(45, MAX) + SIP(129)
        //   + per-prop "present" bit + 128-bit FIntrepidNetworkGUID.
        inner.WriteSerializeInt(ClientRestartHandle, HandleMax);
        uint clientRestartPayloadBits = 1u /*per-prop*/ + 0u /*leading zeros*/ + 128u /*guid*/;
        inner.WriteSip(clientRestartPayloadBits);
        inner.WriteBit(1);
        IntrepidNetGuid.Write(inner, new FIntrepidNetworkGUID
        {
            ObjectId = pawnObj,
            ServerId = profile.ServerId,
            Randomizer = pawnRnd,
        });

        // ClientInitializeCharacter(): SerializeInt(173, MAX) + SIP(0) (no params).
        inner.WriteSerializeInt(ClientInitializeCharacterHandle, HandleMax);
        inner.WriteSip(0);

        // PC.PlayerState link (property): SerializeInt(13, MAX) + SIP(128)
        //   + 128-bit FIntrepidNetworkGUID.
        inner.WriteSerializeInt(PlayerStateLinkHandle, HandleMax);
        inner.WriteSip(128);
        IntrepidNetGuid.Write(inner, new FIntrepidNetworkGUID
        {
            ObjectId = psObj,
            ServerId = profile.ServerId,
            Randomizer = psRnd,
        });

        uint innerBits = (uint)inner.BitPosition;

        // V3 content block: bOutermostEnd=0, bIsChannelActor=1, SIP(innerBits), inner bits.
        Ue5BitWriter payload = new Ue5BitWriter(256);
        payload.WriteBit(0); // bOutermostEnd
        payload.WriteBit(1); // bIsChannelActor
        payload.WriteSip(innerBits);
        for (int i = 0; i < innerBits; i++)
        {
            int bit = (inner.RawBytes[i >> 3] >> (i & 7)) & 1;
            payload.WriteBit(bit);
        }

        uint payloadBits = (uint)payload.BitPosition;

        EmitContext context = new EmitContext
        {
            Channel = profile.PcChannel,
            ChSequence = profile.PcChSequence + 1,
            IsReliable = true,
            IsPartial = false,
            IsControl = false,
            BOpen = false,
            BClose = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102,
        };

        Ue5BitWriter writer = new Ue5BitWriter(256);
        int padBuf = ActorBuilder.ComputeByteAlignmentPad(context, payloadBits);
        uint paddedPayload = payloadBits + (uint)padBuf;
        ActorBuilder.WriteBunchHeader(writer, context, paddedPayload);
        for (int i = 0; i < payloadBits; i++)
        {
            int bit = (payload.RawBytes[i >> 3] >> (i & 7)) & 1;
            writer.WriteBit(bit);
        }
        if (padBuf > 0) writer.WriteBits(0, padBuf);

        return writer.ToArray();
    }

    /// <summary>
    /// Verbatim possession/ClientRestart bunch: V3-wrap the captured inner (which is
    /// the ClientRestart subobject block stream: OOB + an <c>FF C9</c> subobject +
    /// handles 45 / 173 / 13 tails) and emit it as a non-open reliable bunch on the PC
    /// channel. Used by <c>PlayerPawnSplicer.AssembleVerbatim</c> so the genuine
    /// server's possession bunch is replayed byte-for-byte (the schema-driven
    /// <c>Build</c> above is preserved for the eventual generated path).
    /// </summary>
    public static byte[] BuildVerbatim(SpawnProfile profile, byte[] capturedInner)
    {
        // The captured inner is ALREADY a complete V3 content-block stream
        // (OOB + subobject GUID + ClientRestart/ClientInit/PlayerState-link tails) —
        // i.e. the exact bunch payload the real server sent. It must be replayed
        // VERBATIM as the bunch payload. Adding a second outer content-block wrapper
        // (bOutermostEnd + bIsChannelActor + SIP) double-wraps it: the client reads
        // our outer bIsActor=1 block and then mis-parses the real content-block bytes
        // as the PC's own RepLayout/RPC field blocks, tearing the channel down so the
        // Possession bunch (seq 5495) is never acked. This mirrors WriteActorOpen,
        // which sends the captured PC/Pawn payloads raw with no extra wrapper.
        uint payloadBits = (uint)(capturedInner.Length * 8);

        EmitContext context = new EmitContext
        {
            Channel = profile.PcChannel,
            ChSequence = profile.PcChSequence + 1,
            IsReliable = true,
            IsPartial = false,
            IsControl = false,
            BOpen = false,
            BClose = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102,
        };

        Ue5BitWriter writer = new Ue5BitWriter(capturedInner.Length + 32);
        int padVbt = ActorBuilder.ComputeByteAlignmentPad(context, payloadBits);
        uint paddedVbt = payloadBits + (uint)padVbt;
        ActorBuilder.WriteBunchHeader(writer, context, paddedVbt);
        for (int i = 0; i < payloadBits; i++)
        {
            int bit = (capturedInner[i >> 3] >> (i & 7)) & 1;
            writer.WriteBit(bit);
        }
        if (padVbt > 0) writer.WriteBits(0, padVbt);
        return writer.ToArray();
    }
}
