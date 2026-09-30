using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Pawn ActorOpen bunch generator — the TRUE 7-block topology (P6.2 rewrite, 2026-09-29).
    ///
    /// Structure (client-trace-proven: the 2026-09-29 v4 capture's ch78 spawn window logs the
    /// client's own reader positions, and they match the merged walk bit-for-bit):
    /// <list type="bullet">
    /// <item>[exports] 6 component GUID→path entries (<see cref="SpawnEmitters.BuildPawnExportEntries"/>,
    ///       unchanged — the same 6 GUIDs the blocks below reference, pawn+&#123;6,8,10,12,14,16&#125;).</item>
    /// <item>[SNA] actor/archetype/level GUIDs + the FULL 296-bit transform (loc MAIN 24-bit
    ///       scaled from SpawnProfile, rot quantized with the profile yaw, scale full-precision
    ///       1.0, vel absent) → ends at bit 680 (the client's SNA-ret Pos).</item>
    /// <item>[A1] [bHasRepLayout=1][bIsActor=1] SIP(672) + 672-bit payload → 1370.</item>
    /// <item>[5×S] stably-named component blocks [1][0] + GUID + [bStablyNamed=1] + SIP(len) +
    ///       payload, capture order: Alignment(529)→2046, InteractInfo(153)→2346,
    ///       BaseCharacterInfo(241)→2734, Combat(18)→2891, Ability(202)→3240.</item>
    /// <item>[D] [0][0] + GUID + [bStablyNamed=1] + SIP(1563) + payload → 4950 EXACT
    ///       (the content stream is bit-length-identical to the capture).</item>
    /// </list>
    ///
    /// Every position above is the client's own (PB preBlock / Block payload trace positions
    /// 698/1370/1517/2046/2193/2346/2493/2734/2873/2891/3038/3240/3387) and matches the
    /// capture's sub-GUID anchors pawn+&#123;6,8,10,12,14,16&#125; at 1372/2048/2348/2736/2893/3242
    /// (<c>PawnSpawnTopologyTests</c>' B4..B9 anchors; the old B1..B3 anchors sit INSIDE the A1
    /// payload — the object-ref data of the root property stream).
    ///
    /// SUPERSEDED by this rewrite: the "127-bit residual → S0 → B1..B9" emission — the old
    /// residual+S0 bytes are the A1 block's header + payload prefix, and the old B1..B3
    /// "blocks" are GUID-shaped data inside the A1 payload (Phase 5 item 6 named the artifact;
    /// the client trace closed it: the property loop consumed the A1's 672 bits to exhaustion
    /// with NO Mode-B FH events — the A1 interior is the per-class command-table stream, not
    /// the fh property loop).
    ///
    /// Payload interiors: the A1's and the components' interiors are the client's per-class
    /// RepLayout command-table data (Mode-A/no-FH per the trace; neither the fh grammar nor a
    /// fixed-width Mode-A sweep parses them — PawnBlockTrailingDiag / PawnModeADecodeDiag).
    /// They are emitted as ZEROS of the exact capture bit-lengths: exhaustion-clean under
    /// every candidate reader (the command walker's cmd=0 clean-END; the property loop's
    /// H0/npb=0 entries), zero captured bytes, and bit-length parity with the capture so every
    /// downstream offset stays capture-exact. The render-critical values ride the SNA transform
    /// (real SpawnProfile values), the export GUID→path bindings, and the live-proven
    /// possession path. Emitted content (never captured): all GUIDs are minted from the
    /// NetGUID block; the transform values come from SpawnProfile.
    /// </summary>
    public static class PawnV3BlockGenerator
    {
        // ── capture-pinned payload bit-lengths (DOCUMENTATION ONLY — superseded 2026-09-29,
        // run-4: zero-filled interiors at these lengths die client-side "Invalid replicated
        // field 0"; the shipped interiors are SIP(0) — the PC's live-proven shape) ──
        public const int A1PayloadBits = 672;
        public const int AlignmentPayloadBits = 529;
        public const int InteractInfoPayloadBits = 153;
        public const int BaseCharacterInfoPayloadBits = 241;
        public const int CombatPayloadBits = 18;
        public const int AbilityPayloadBits = 202;
        public const int StatsPayloadBits = 1563;   // the capture's D block

        /// <summary>The A1 entry: handle(~5b, Max 31) + SIP(1) + 1 bit = 14 bits.</summary>
        public const int A1EntryBits = 14;

        /// <summary>The full transform: loc 81 + rot 20 (yaw present) + scale 194 + vel 1.</summary>
        public const int TransformBits = 296;
        /// <summary>3×128 GUIDs + the transform = the client's SNA-ret Pos (680).</summary>
        public const int SnaBits = 384 + TransformBits;

        /// <summary>
        /// The SPLIT build (P6.4 session-1 run-2 fix): fragment A = the export section ONLY
        /// (the capture's "It only contained NetGUIDs" partial-initial shape), fragment B =
        /// SNA + the 7 blocks (partial-final). The archetype export pair pushes the combined
        /// payload past the 8191-bit BunchDataBits cap, and the real server's own pawn open is
        /// multi-packet in exactly this shape. The client reassembles (the merged-walk-proven
        /// model: accumulated content = Σ(BDB − exportBits), so the merged content = fragment
        /// B's bytes only, with fragment A's GUID paths registered first).
        /// </summary>
        public static (byte[] Exports, int ExportBits, byte[] Content, int ContentBits) BuildSplit(
            ulong pawnObjId, uint pawnServerId, uint pawnRandomizer, SpawnProfile profile, PlayerNetGuidBlock block)
        {
            Ue5BitWriter exportsW = new(1024);
            FIntrepidNetworkGUID pawnGuid = new FIntrepidNetworkGUID
            {
                ObjectId = pawnObjId,
                ServerId = pawnServerId,
                Randomizer = pawnRandomizer,
            };
            List<ExportEntry> exports = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, pawnServerId);
            if (exports.Count > 0)
            {
                PackageMapExporter.WriteExportSection(exportsW, exports.ToArray());
            }
            byte[] expBytes = exportsW.ToArray();
            int exportBits = exportsW.BitPosition;

            Ue5BitWriter content = new(1024);
            WriteSnaAndBlocks(content, pawnObjId, pawnServerId, pawnRandomizer, profile, block);
            byte[] contentBytes = content.ToArray();
            int cBits = content.BitPosition;

            return (expBytes, exportBits, contentBytes, cBits);
        }

        public static byte[] Build(ulong pawnObjId, uint pawnServerId, uint pawnRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, bool includeExports = true)
        {
            Ue5BitWriter payload = new(1024);

            if (includeExports)
            {
                FIntrepidNetworkGUID pawnGuid = new FIntrepidNetworkGUID
                {
                    ObjectId = pawnObjId,
                    ServerId = pawnServerId,
                    Randomizer = pawnRandomizer,
                };

                List<ExportEntry> exports = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, pawnServerId);
                if (exports.Count > 0)
                {
                    PackageMapExporter.WriteExportSection(payload, exports.ToArray());
                }
            }

            // ── SNA with the FULL 296-bit transform (real SpawnProfile values) ──
            WriteSnaAndBlocks(payload, pawnObjId, pawnServerId, pawnRandomizer, profile, block);

            payloadBits = payload.BitPosition;
            return payload.ToArray();
        }

        /// <summary>SNA + the 7-block stream (fragment B's payload).</summary>
        private static void WriteSnaAndBlocks(Ue5BitWriter payload, ulong pawnObjId, uint pawnServerId, uint pawnRandomizer, SpawnProfile profile, PlayerNetGuidBlock block)
        {
            ActorRuntime runtime = new()
            {
                ActorNetGuid = pawnObjId,
                ActorServerId = pawnServerId,
                ActorRandomizer = pawnRandomizer,
                // The archetype = the MINTED PlayerPawn_C CDO GUID in the STATIC form (ServerId=0,
                // Randomizer=0) — run-3 fix: the export pair registers exactly those 128 bits
                // (RegisterNetGUIDFromPath_Client printed ServerId: 0 | Randomizer: 0) and the
                // client's cache keys on the full 128-bit value; the earlier AssignOne-matching
                // stamping (srv=60/rnd=hash) mismatched the registration and the lookup missed.
                ArchetypeNetGuid = SpawnEmitters.PawnClassCdoGuid,
                ArchetypeServerId = 0,
                ArchetypeRandomizer = 0,
                LevelNetGuid = SpawnEmitters.PcLevelObj,
                Transform = new SpawnHeaderTransform(
                    new OptionalVector3(true, profile.SpawnX, profile.SpawnY, profile.SpawnZ),
                    new OptionalVector3(true, 0, profile.SpawnYawDegrees, 0),
                    new OptionalVector3(true, 1.0, 1.0, 1.0),
                    new OptionalVector3(false, 0, 0, 0)),
            };
            ActorBuilder.WriteSerializeNewActor(payload, runtime);

            WriteBlocks(payload, profile, block);
        }

        /// <summary>
        /// The TRUE 7-block stream from the transform end (680): A1 + 5 stably-named component
        /// blocks + the dynamic block, in the capture's order, with the capture's payload
        /// bit-lengths and zero-filled interiors (see the class doc for why zeros, not invented
        /// property content). Sub-object GUIDs = the SAME minted GUIDs the export section binds.
        /// </summary>
        private static void WriteBlocks(Ue5BitWriter w, SpawnProfile profile, PlayerNetGuidBlock block)
        {
            FIntrepidNetworkGUID Slot(ulong objectId) => new()
            {
                ObjectId = objectId,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(objectId),
            };

            // P6.4 run-4/5 fixes: the A1 CANNOT be SIP(0) — an actor-root block with
            // NumPayloadBits==0 is the client's V3 TERMINATOR (the block stream ENDS there
            // and every component block is dropped) — and it CANNOT be zero-filled (run 4:
            // the zeros decode as handle-0 entries and the client errors "Invalid replicated
            // field 0 in PlayerPawn_C" -> Closing connection). The capture's A1 first field
            // is H4 bTearOff (a replicated bitfield = 1 bit client-side): emit ONE real
            // bTearOff=false entry (PostV3PropertyStream's fh-verified form), so the loop
            // consumes it and exits at exhaustion with no handle-0 reads.
            w.WriteBit(1);
            w.WriteBit(1);
            w.WriteSip(A1EntryBits);
            w.WriteSerializeInt(4, 31);   // H4 bTearOff
            w.WriteSip(1);                // 1-bit payload (replicated bitfield)
            w.WriteBit(0);                // bTearOff = false

            WriteStablyBlock(w, Slot(block.AlignmentComponent), 0);
            WriteStablyBlock(w, Slot(block.InteractInfo), 0);
            WriteStablyBlock(w, Slot(block.BaseCharacterInfo), 0);
            WriteStablyBlock(w, Slot(block.CombatComponent), 0);
            WriteStablyBlock(w, Slot(block.AbilityComponent), 0);

            // D — the dynamic block: [hasRep=0][isActor=0] + GUID + bStablyNamed=1 + SIP(0).
            w.WriteBit(0);
            w.WriteBit(0);
            IntrepidNetGuid.Write(w, Slot(block.StatsComponent));
            w.WriteBit(1);
            w.WriteSip(0);
        }

        /// <summary>[bHasRepLayout=1][bIsActor=0] + GUID + [bStablyNamed=1] + SIP(len) + zeros.</summary>
        private static void WriteStablyBlock(Ue5BitWriter w, FIntrepidNetworkGUID guid, int payloadBits)
        {
            w.WriteBit(1);
            w.WriteBit(0);
            IntrepidNetGuid.Write(w, guid);
            w.WriteBit(1);
            w.WriteSip((ulong)payloadBits);
            WriteZeros(w, payloadBits);
        }

        private static void WriteZeros(Ue5BitWriter w, int bitCount)
        {
            for (int i = 0; i < bitCount; i++)
            {
                w.WriteBit(0);
            }
        }
    }
}
