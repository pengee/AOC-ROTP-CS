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
    ///
    /// R98 (2026-11-16, P5): <see cref="BuildGenerative"/> emits the same window with ZERO
    /// captured bits — the export trio re-encoded through PackageMapExporter, the SNA from
    /// its three pinned triples, and a walk-chain ActorRootRepLayout block
    /// (GameStateRootBlockEmitter). The 18-bunch blob collapses to 2 bunches.
    /// R98's SPARSE block LOST the live A/B (world entered broken: no environment, no mesh,
    /// no UI — completion is not enough, the CONTENT drives activation). R99 adds the
    /// ENGINE-STATE HEAD to the chain (Role/RemoteRole/bReplicatedHasBegunPlay/GameMode ref/
    /// world clock/time scalars at wire ordinals 1..30 — v81b-anchored, round-trip proven).
    /// R99b (2026-11-17): the r99 live run PASSED (ch6 Completed at 774 bits, world alive -
    /// environment/mesh/UI intact), so AOC_GAMESTATE_GENERATIVE is FLIPPED DEFAULT ON; the
    /// captured replay remains the 0-rollback. The probe's 127,314b stay listed in the
    /// ConversionLedger until the field deletes at G5 (Ch3Config precedent).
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

        // ---- r98 P5 GENERATIVE window (zero captured bits) ----------------------------------

        /// <summary>The GameState actor's OWN NetGUID 4608|60|1860730596 — the window's single
        /// session-family guid, registered from its own export section against the real asset
        /// paths; our session keeps it verbatim (session guids are &gt;= 0x01000000, no collision).</summary>
        public static readonly FIntrepidNetworkGUID GameStateActorGuid =
            new() { ObjectId = 4608, ServerId = 60, Randomizer = 1_860_730_596 };

        /// <summary>SNA archetype = Default__AoCGameStateBP_C (0x72516BAC9471F0E3) — the
        /// static CDO the export trio registers. SpawnHeaderReader.KnownArchetypeObjectIds.</summary>
        public const ulong GameStateArchetypeObj = 0x72516BAC9471F0E3UL;

        /// <summary>SNA level = PersistentLevel (0xE42F6AFE6AC5E219) — SpawnHeaderReader.KnownLevelObjectIds.</summary>
        public const ulong GameStateLevelObj = 0xE42F6AFE6AC5E219UL;

        /// <summary>SNA bits: actor + archetype + level (3 x 128) + the transform tail. The
        /// GameState actor spawns at origin with no movement, so the tail is the four has-bits
        /// (loc/rot/scale/vel) all zero = 4 bits. 384 + 4 = 388 (the captured SNA size).</summary>
        public const int GameStateSnaBits = 3 * 128 + 4;   // 388

        /// <summary>Total generative merged window content: export trio (3,473) + SNA (388) +
        /// the engine-head root block (386, r99) = 4,247 bits (vs the captured 127,314 — the
        /// registry / war-rewards / quest-cache world state that the sparse policy omits).</summary>
        public const int GenerativeContentBits = 3_473 + GameStateSnaBits + GameStateRootBlockEmitter.BlockBits;   // 4,247

        /// <summary>
        /// Build the ch6 GameState join window GENERATIVELY (r98/r99, P5): zero captured bits.
        /// The export trio is re-encoded through PackageMapExporter, the SNA through the pinned
        /// actor/archetype/level triples + zero-transform tail, and the ActorRootRepLayout
        /// payload through GameStateRootBlockEmitter's ENGINE-HEAD walk chain (r99: roles,
        /// begun-play, GameMode ref, world clock, time scalars — the r98 live A/B proved the
        /// sparse cut left the client GameState inert). The head geometry (export boundary
        /// 3,473 / SNA 388) is asserted bit-identical to the capture by the swap test; the
        /// block region is deliberately SPARSE beyond the head (no world state). Same bunch
        /// framing as <see cref="Build"/> — the only difference is content (774 vs 123,841
        /// merged bits past the pInit export head, r99), so the window collapses from 18 bunches
        /// to the pInit-initial + one partial-final.
        /// </summary>
        public static List<byte[]> BuildGenerative(ushort baseSeq)
            => BuildGenerative(baseSeq, PcPostOpenPropertyEmitter.SessionUptimeSeconds);

        /// <summary>Overload with an explicit world clock (tests; production reads the session
        /// uptime clock shared with ClientSetTime).</summary>
        public static List<byte[]> BuildGenerative(ushort baseSeq, double worldTimeSeconds)
        {
            byte[] content = BuildGenerativeContent(out int totalBits, worldTimeSeconds);

            // 4) Fragment: the partial-initial = the export head only (the pme/guid bunch);
            //    the SNA + block ride the conts+final merge (here: one partial-final, 447 bits).
            int headBits = 3_473;
            int remaining = totalBits - headBits;
            int contCount = remaining / 7_616;
            int finalBits = remaining - contCount * 7_616;

            List<byte[]> bunches = [];
            bunches.Add(BuildFragment(baseSeq, content, 0, headBits,
                isControl: true, open: true, partial: true, pInit: true, pFinal: false, hasPme: true, capturedContent: false));
            for (int i = 0; i < contCount; i++)
            {
                int start = headBits + i * 7_616;
                bunches.Add(BuildFragment((ushort)((baseSeq + 1 + i) & 0x3FF), content, start, 7_616,
                    isControl: false, open: false, partial: true, pInit: false, pFinal: false, hasPme: false, capturedContent: false));
            }
            if (finalBits > 0)
            {
                bunches.Add(BuildFragment((ushort)((baseSeq + 1 + contCount) & 0x3FF), content, headBits + contCount * 7_616, finalBits,
                    isControl: false, open: false, partial: true, pInit: false, pFinal: true, hasPme: false, capturedContent: false));
            }
            return bunches;
        }

        /// <summary>The merged generative window bit-content (export head + SNA + engine-head block).
        /// Split out so the swap test can assert the head geometry bit-identical to the capture
        /// and decode the block region without re-deriving it from the bunch framing.</summary>
        public static byte[] BuildGenerativeContent(out int totalBits)
            => BuildGenerativeContent(out totalBits, PcPostOpenPropertyEmitter.SessionUptimeSeconds);

        public static byte[] BuildGenerativeContent(out int totalBits, double worldTimeSeconds)
        {
            Ue5BitWriter w = new(1024);

            // 1) The export trio, re-encoded through the proven PackageMapExporter grammar.
            WriteGameStateExportHead(w);
            int headBits = w.BitPosition;
            if (headBits != 3_473)
                throw new InvalidOperationException($"GameState export head is {headBits} bits; expected 3,473 (bit-identity with the capture is enforced by GameStateCh6GenerativeTests).");

            // 2) The SerializeNewActor prelude: actor + archetype + level + zero-transform tail.
            IntrepidNetGuid.Write(w, GameStateActorGuid);
            IntrepidNetGuid.Write(w, FIntrepidNetworkGUID.FromU64(GameStateArchetypeObj));
            IntrepidNetGuid.Write(w, FIntrepidNetworkGUID.FromU64(GameStateLevelObj));
            w.WriteBits(0, 1);   // location has = 0
            w.WriteBits(0, 1);   // rotation has = 0
            w.WriteBits(0, 1);   // scale has = 0
            w.WriteBits(0, 1);   // velocity has = 0

            // 3) The ActorRootRepLayout block (engine-state head, r99).
            GameStateRootBlockEmitter.WriteGameStateRootBlock(w, worldTimeSeconds);

            totalBits = w.BitPosition;
            if (totalBits != GenerativeContentBits)
                throw new InvalidOperationException($"GameState generative window is {totalBits} bits; expected {GenerativeContentBits}.");
            return w.ToArray();
        }

        /// <summary>The export trio, transcribed from the r98 decode of the capture's [0,3473)
        /// region (Debugging/output/p5_ch6_archive.bin). Three static assets — the GameState CDO
        /// (+ its /Game/GameBlueprints/AoCGameStateBP outer), the Verra_World_Master
        /// PersistentLevel chain, and the GameMode CDO (+ outer) — each with the capture's exact
        /// path/checksum/NoLoad flags. The swap test asserts bit-identity against the capture.</summary>
        public static void WriteGameStateExportHead(Ue5BitWriter w)
        {
            // export[0]: Default__AoCGameStateBP_C -> outer /Game/GameBlueprints/AoCGameStateBP -> NULL
            ExportEntry gameStateCdo = ExportEntry.Asset(0x72516BAC9471F0E3UL, "Default__AoCGameStateBP_C", 0x1442053);
            gameStateCdo.Outer = new ExportEntry
            {
                Guid = FIntrepidNetworkGUID.FromU64(0xC6546CC4140F45C3UL),
                HasPath = true,
                NoLoad = false,
                HasChecksum = true,   // capture sets the flag with a zero checksum
                Path = "/Game/GameBlueprints/AoCGameStateBP",
                Checksum = 0x0,
                Outer = null,
            };

            // export[1]: PersistentLevel -> Verra_World_Master -> /Game/Levels/... -> NULL (all NoLoad)
            ExportEntry persistentLevel = new()
            {
                Guid = FIntrepidNetworkGUID.FromU64(0xE42F6AFE6AC5E219UL),
                HasPath = true,
                NoLoad = true,
                HasChecksum = true,
                Path = "PersistentLevel",
                Checksum = 0x0,
                Outer = new ExportEntry
                {
                    Guid = FIntrepidNetworkGUID.FromU64(0xE66EEA9DCF2327D1UL),
                    HasPath = true,
                    NoLoad = true,
                    HasChecksum = true,
                    Path = "Verra_World_Master",
                    Checksum = 0x0,
                    Outer = new ExportEntry
                    {
                        Guid = FIntrepidNetworkGUID.FromU64(0xB359315214B240A7UL),
                        HasPath = true,
                        NoLoad = true,
                        HasChecksum = true,
                        Path = "/Game/Levels/Verra_World_Master/Verra_World_Master",
                        Checksum = 0x0,
                        Outer = null,
                    },
                },
            };

            // export[2]: AoCGameModeBaseBP_C -> outer /Game/GameBlueprints/AoCGameModeBaseBP -> NULL
            ExportEntry gameModeCdo = ExportEntry.Asset(0xF417B1429E1749E1UL, "AoCGameModeBaseBP_C", 0xAC6F1251);
            gameModeCdo.Outer = new ExportEntry
            {
                Guid = FIntrepidNetworkGUID.FromU64(0x75E922FE974AAC6DUL),
                HasPath = true,
                NoLoad = false,
                HasChecksum = true,
                Path = "/Game/GameBlueprints/AoCGameModeBaseBP",
                Checksum = 0x0,
                Outer = null,
            };

            PackageMapExporter.WriteExportSection(w, [gameStateCdo, persistentLevel, gameModeCdo]);
        }

        /// <summary>
        /// Wrap one window fragment in a bunch header mirroring the live-proven open form
        /// (the E-C AppendFragment shape: the open bunch = IsControl+BOpen; the conts =
        /// plain reliable partials; the pme bit declared in the header, the exports ride
        /// the payload).
        /// </summary>
        private static byte[] BuildFragment(ushort chSeq, byte[] content, int startBit, int bitCount,
            bool isControl, bool open, bool partial, bool pInit, bool pFinal, bool hasPme,
            bool capturedContent = true)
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

            // The provenance metric v2. (Region: the r23 begin-play fix; conversion = G4,
            // docs/plans/PLAN - Generative Emission Conversion.md.)
            //   captured path  : content = the captured window verbatim (CAPTURED), header = ours;
            //   generative path: the whole bunch is our writer-built grammar (all GENERATED).
            if (capturedContent)
            {
                EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch6GameState, bitCount);
                EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch6GameState, headerBits);
            }
            else
            {
                EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch6GameState, bitCount + headerBits);
            }
            return writer.ToArray();
        }
    }
}
