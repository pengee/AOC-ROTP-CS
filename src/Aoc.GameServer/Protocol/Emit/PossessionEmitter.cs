using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Emits the PC-possession property-change bunch for the generative server.
    ///
    /// Per the 2026-08-28 live run + capture re-scan (<c>Debugging/output/pc_pawn_handle_confirm.txt</c>,
    /// <see cref="docs/STATUS.md"/>), the client possesses the local pawn when the server replicates
    /// <c>PC.Pawn</c> (wire handle <b>90</b>) with the pawn's <c>FIntrepidNetworkGUID</c> on the
    /// PlayerController channel (ch3). The old <c>ClientRestart</c>/<c>ClientInitializeCharacter</c> RPC
    /// model (<see cref="PossessionBunch"/>) is RETIRED.
    ///
    /// Wire shape of the genuine possession bunch (replay seq=992, 2026-08-28; verified by
    /// <c>PcPossessionRawDecode</c>):
    ///   [17-bit V3 property-block header]      — structural envelope; identical for every player
    ///                                            (verified constant across the capture; carries no
    ///                                            player data). Mirrors the other hardcoded structural
    ///                                            constants in this emitter family (the 40-bit PC
    ///                                            post-transform tail, the 15-bit PC root payload).
    ///   [handle 90 : SerializeIntFull(2048)]   — 11-bit field; 2048 is the PC FRepLayout bound
    ///   [SIP(129)]                             — property value length (1 export bit + 128-bit GUID)
    ///   [export bit = 1]                       — reference carries an export flag
    ///   [128-bit FIntrepidNetworkGUID]         — the pawn's NetGUID (emulator-minted, see below)
    ///
    /// The pawn GUID is the SAME GUID the pawn actor-open / NetGuidAssign used
    /// (<c>ObjectId = block.Pawn, ServerId = profile.ServerId, Randomizer = SpawnEmitters.RndFor(block.Pawn)</c>),
    /// so the client resolves it from its global NetGUID cache and fires OnNewPawn.
    ///
    /// No captured player data is embedded: only the 17-bit structural envelope is a constant; the
    /// 128-bit GUID is minted per session.
    /// </summary>
    public static class PossessionEmitter
    {
        // Wire handle of PC.Pawn in the AAoCPlayerController FRepLayout (capture-verified, 2026-08-28).
        private const uint PawnHandle = 90;

        // FRepLayout property-count bound for the PC. The genuine server encodes the handle with
        // SerializeIntFull(handle, 2048) -> 11-bit field; 2048 is the verified bound (ceil(log2)=11).
        private const uint PcMaxHandle = 2048;

        // 17-bit V3 property-block header, transmission order (verified against replay seq=992).
        // Structural envelope only — identical for all players, no player data.
        // Internal (2026-10-12): shared with PcPostOpenPropertyEmitter — the follow-up
        // property bunches clone this exact live-proven block shape.
        internal const string V3PropertyHeaderBits = "01111011000100000";

        /// <summary>Build the bare possession bunch content (no bunch header).</summary>
        /// <returns>The content bytes (padded to a byte boundary) and the exact content bit count.</returns>
        public static (byte[] Content, int BitCount) BuildContent(PlayerNetGuidBlock block, SpawnProfile profile)
        {
            FIntrepidNetworkGUID pawnGuid = new()
            {
                ObjectId = block.Pawn,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.Pawn),
            };

            Ue5BitWriter w = new(64);

            // 17-bit V3 property-block header (structural constant).
            foreach (char c in V3PropertyHeaderBits)
            {
                w.WriteBit(c == '1' ? 1 : 0);
            }

            // Post-V3 property change: handle 90 = PC.Pawn.
            w.WriteSerializeIntFull(PawnHandle, PcMaxHandle);
            w.WriteSip(129);            // 1 export bit + 128-bit GUID
            w.WriteBit(1);              // export flag (verified: genuine capture had export=1)
            IntrepidNetGuid.Write(w, pawnGuid);

            return (w.ToArray(), w.BitPosition);
        }

        /// <summary>
        /// Build the full ch3 possession bunch: delta (non-open, reliable) header wrapping the
        /// property-change content, sequenced immediately after the PC actor-open (PcChSequence + 1).
        /// <summary>
        /// Build the full ch3 possession bunch: delta (non-open, reliable) header wrapping the
        /// property-change content. <paramref name="chSeq"/> = the channel sequence baked into
        /// the bunch header — the r47 law: the CLIENT reads the header's seq, not the route's,
        /// so the caller must pass the slot the bunch actually occupies (pc+3 when the r46
        /// archetype warm-up rides at pc+2, else pc+2; a stale seq = the client drops the
        /// bunch as "outdated" and the reliable stream gaps forever).
        /// </summary>
        public static byte[] Build(PlayerNetGuidBlock block, SpawnProfile profile, ushort chSeq)
        {
            (byte[] content, int bitCount) = BuildContent(block, profile);
            uint contentBits = (uint)bitCount;

            EmitContext context = new()
            {
                Channel = profile.PcChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ExplicitHasPme = false,   // pawn GUID already assigned via the pawn NetGuidAssign
                HasPmeValue = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,     // Actor
            };

            Ue5BitWriter writer = new(content.Length + 32);
            ActorBuilder.WriteBunchHeader(writer, context, contentBits);
            for (int i = 0; i < contentBits; i++)
            {
                int bit = (content[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }
    }
}
