using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// ROUND 23 (2026-10-20f) — THE ROOT-CAUSE FIX of the E-C arc: the ch6 GameState channel.
    ///
    /// The v53/v54 fixture-replay runs proved the client's world completion runs ONLY when
    /// the genuine's ch6 actor (AoCGameStateBP_C, NetGUID 4608|60|1860730596) receives its
    /// join window: the 3473-bit exports-only partial-initial (the export trio:
    /// Default__AoCGameStateBP_C + the Verra_World_Master level chain + AoCGameModeBaseBP_C)
    /// + 16 x 7616-bit partial-conts + the 1985-bit partial-final — merged by the client
    /// into the GameState's open payload. The window's FastArray maps
    /// (int64FGuidMapElement, int64FClientNodeDataMapElement, uint8uint8/32MapElements,
    /// GlobalNarrativeInstance) drive the catch-up driver (sub_47BB130): it walks the
    /// world's channel actors, dispatches BeginPlay on each (the PC first — the v53 replay
    /// trace: CATCHUP-1 fires BEFORE the PC's BeginPlay line), then calls
    /// SetActorsInitialized(world, true). Everything downstream — the LSA's
    /// IntrepidInitialize chain, RequestInitializeCharacter, the component setup, the
    /// appearance queue drain, the pawn's mesh — unblocks with it.
    ///
    /// Our live sessions never spawned this actor: the FastArray set our client ever
    /// processed is DISJOINT from the genuine's (STATUS 2026-10-20e) — THE root cause of
    /// the universal BeginPlay 0-hit law.
    ///
    /// Emission model: the E-C splice precedent (AppearanceChainEmitter) — the captured
    /// window bytes verbatim (GameStateChainRegionProbe.Content), re-split at the genuine
    /// boundaries, each fragment wrapped in our own bunch header on ch6. NO GUID REMAPS:
    /// the window contains exactly one session-family guid — the GameState's own — which
    /// our session keeps verbatim (the client registers it from the window's own export
    /// section against the real asset paths; our session's guids are >= 0x01000000, no
    /// collision). The window references world-actor guids our session never exports;
    /// those resolve to NULL on the client — the tolerated miss ("failed and we should
    /// ignore (2)", seen in every live log).
    /// </summary>
    public static class GameStateChainEmitter
    {
        public const uint GameStateChannel = 6;

        /// <summary>
        /// Build the ch6 GameState join window: 18 bunches (the partial-initial + 16
        /// partial-conts + the partial-final), sequenced from <paramref name="baseSeq"/>,
        /// one chSeq per bunch. The content is the captured window re-split at the
        /// genuine boundaries — byte-faithful.
        /// </summary>
        public static List<byte[]> Build(ushort baseSeq)
        {
            byte[] content = GameStateChainRegionProbe.Content;
            int totalBits = GameStateChainRegionProbe.ContentBits;
            int contEnd = GameStateChainRegionProbe.InitialBits + GameStateChainRegionProbe.ContCount * GameStateChainRegionProbe.ContBits;
            if (content.Length * 8 < totalBits)
                throw new InvalidOperationException($"GameState window content is {content.Length * 8} bits; expected {totalBits}");

            List<byte[]> bunches = [];

            // The partial-initial: the exports-only bunch. Mirrors the live-proven open form
            // (AppearanceChainEmitter.AppendFragment / WorldStreamingEmitter.BuildCh14OpenBunch):
            // the open bunch carries IsControl=true, and the pme bit is declared in the header
            // while the exports ride the payload verbatim.
            bunches.Add(BuildFragment(baseSeq, content, 0, GameStateChainRegionProbe.InitialBits,
                isControl: true, open: true, partial: true, pInit: true, pFinal: false, hasPme: true));

            // The 16 partial-conts.
            for (int i = 0; i < GameStateChainRegionProbe.ContCount; i++)
            {
                int start = GameStateChainRegionProbe.InitialBits + i * GameStateChainRegionProbe.ContBits;
                bunches.Add(BuildFragment((ushort)((baseSeq + 1 + i) & 0x3FF), content, start,
                    GameStateChainRegionProbe.ContBits, isControl: false, open: false, partial: true, pInit: false, pFinal: false, hasPme: false));
            }

            // The partial-final.
            bunches.Add(BuildFragment((ushort)((baseSeq + 1 + GameStateChainRegionProbe.ContCount) & 0x3FF),
                content, contEnd, GameStateChainRegionProbe.FinalBits,
                isControl: false, open: false, partial: true, pInit: false, pFinal: true, hasPme: false));

            return bunches;
        }

        /// <summary>
        /// Wrap one window fragment in a bunch header mirroring the live-proven open form
        /// (the E-C AppendFragment shape: the open bunch = IsControl+BOpen; the conts =
        /// plain reliable partials; the pme bit declared in the header, the exports ride
        /// the payload).
        /// </summary>
        private static byte[] BuildFragment(ushort chSeq, byte[] content, int startBit, int bitCount,
            bool isControl, bool open, bool partial, bool pInit, bool pFinal, bool hasPme)
        {
            EmitContext context = new()
            {
                Channel = GameStateChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsControl = isControl,
                BOpen = open,
                BClose = false,
                IsPartial = partial,
                PartialInitial = pInit,
                PartialCustomExportsFinal = false,
                PartialFinal = pFinal,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102, // Actor
                ExplicitHasPme = true,
                HasPmeValue = hasPme,
                PackageMapExports = [],
            };

            Ue5BitWriter writer = new((bitCount + 7) / 8 + 64);
            ActorBuilder.WriteBunchHeader(writer, context, (uint)bitCount);
            int headerBits = writer.BitPosition;
            for (int i = 0; i < bitCount; i++)
            {
                writer.WriteBit((content[(startBit + i) >> 3] >> ((startBit + i) & 7)) & 1);
            }

            // The provenance metric v2: the content = the captured window verbatim;
            // the header = our writer-built grammar. (Region: the r23 begin-play fix;
            // conversion = G4, docs/plans/PLAN - Generative Emission Conversion.md.)
            EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch6GameState, bitCount);
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch6GameState, headerBits);
            return writer.ToArray();
        }
    }
}
