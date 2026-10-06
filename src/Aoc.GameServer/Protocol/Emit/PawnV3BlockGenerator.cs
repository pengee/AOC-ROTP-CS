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
    /// Payload interiors (P2-A1, 2026-10-03): the A1 = the MINIMAL WELL-FORMED EMPTY
    /// CHANGE-LIST `[1][1] SIP(9) + [magic=0][SIP(0)]` (9 bits) — the IDA-pinned stock
    /// PreInit form with ZERO data nodes: the cmd-tree walk (sub_44E6570) reads nothing,
    /// succeeds with the final terminator == 0, and the field loop (sub_3F2DC60) exits
    /// clean at Pos==End. The earlier forms are SUPERSEDED with live evidence:
    /// SIP(0) = the V3 terminator (drops every later block); 672 zero-filled bits =
    /// the trailing zeros parse as field entries ("Invalid replicated field 0", run 4);
    /// SIP(14)+H4 bTearOff = its [0][SIP(1)] head makes the PreInit walk read a data
    /// node from the trailing bits, poisoning the reader before the field loop (the
    /// "Error reading RepIndex" feeder, runs 4-13; v28: errb bit1 already set at FIELD1).
    /// The component blocks stay SIP(0) empties (live-proven: the client instantiates
    /// every sub-object and reads no errors from them). Grammar:
    /// docs/wire/ReplicationGrammar.md §3.2b; IDA sub_44E4A40 / sub_44E6570 / sub_3F2DC60.
    /// </summary>
    public static class PawnV3BlockGenerator
    {
        // ── capture-pinned payload bit-lengths (DOCUMENTATION ONLY — superseded 2026-09-29,
        // run-4: zero-filled interiors at these lengths die client-side "Invalid replicated
        // field 0"; the shipped interiors are SIP(0) — the PC's live-proven shape) ──
        // (A1PayloadBits moved below — the shipped 9-bit empty-changelist form, 2026-10-03.)
        public const int AlignmentPayloadBits = 529;
        public const int InteractInfoPayloadBits = 153;
        public const int BaseCharacterInfoPayloadBits = 241;
        public const int CombatPayloadBits = 18;
        public const int AbilityPayloadBits = 202;
        public const int StatsPayloadBits = 1563;   // the capture's D block

        /// <summary>
        /// The A1 payload = the empty changelist: [magic=0][SIP(0)] = 9 bits (P2-A1, 2026-10-03).
        /// SUPERSEDED: the "SIP(14) + one H4 bTearOff entry" form - its [0][SIP(1)] head makes
        /// the client's PreInit walk read a data node from the trailing bits, setting the
        /// reader's error bit before the field loop (the run-4..13 "Error reading RepIndex"
        /// feeder). The 672-bit zero-filled interior (run 4's first failure) is likewise
        /// superseded: SIP(0) head + 663 trailing zero bits = parsed as field entries.
        /// </summary>
        public const int A1PayloadBits = 9;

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
            ulong pawnObjId, uint pawnServerId, uint pawnRandomizer, SpawnProfile profile, PlayerNetGuidBlock block,
            bool includeAppearance = false)
        {
            Ue5BitWriter exportsW = new(1024);
            FIntrepidNetworkGUID pawnGuid = new FIntrepidNetworkGUID
            {
                ObjectId = pawnObjId,
                ServerId = pawnServerId,
                Randomizer = pawnRandomizer,
            };
            List<ExportEntry> exports = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, pawnServerId, includeAppearance);
            if (exports.Count > 0)
            {
                PackageMapExporter.WriteExportSection(exportsW, exports.ToArray());
            }
            byte[] expBytes = exportsW.ToArray();
            int exportBits = exportsW.BitPosition;

            Ue5BitWriter content = new(1024);
            WriteSnaAndBlocks(content, pawnObjId, pawnServerId, pawnRandomizer, profile, block, includeAppearance);
            byte[] contentBytes = content.ToArray();
            int cBits = content.BitPosition;

            return (expBytes, exportBits, contentBytes, cBits);
        }

        public static byte[] Build(ulong pawnObjId, uint pawnServerId, uint pawnRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, bool includeExports = true, bool includeAppearance = false)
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

                List<ExportEntry> exports = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, pawnServerId, includeAppearance);
                if (exports.Count > 0)
                {
                    PackageMapExporter.WriteExportSection(payload, exports.ToArray());
                }
            }

            // ── SNA with the FULL 296-bit transform (real SpawnProfile values) ──
            WriteSnaAndBlocks(payload, pawnObjId, pawnServerId, pawnRandomizer, profile, block, includeAppearance);

            payloadBits = payload.BitPosition;
            return payload.ToArray();
        }

        /// <summary>SNA + the 7-block stream (fragment B's payload).</summary>
        private static void WriteSnaAndBlocks(Ue5BitWriter payload, ulong pawnObjId, uint pawnServerId, uint pawnRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, bool includeAppearance = false)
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

            WriteBlocks(payload, profile, block, includeAppearance);
        }

        /// <summary>
        /// The TRUE 7-block stream from the transform end (680): A1 + 5 stably-named component
        /// blocks + the dynamic block, in the capture's order, with the capture's payload
        /// bit-lengths and zero-filled interiors (see the class doc for why zeros, not invented
        /// property content). Sub-object GUIDs = the SAME minted GUIDs the export section binds.
        /// </summary>
        private static void WriteBlocks(Ue5BitWriter w, SpawnProfile profile, PlayerNetGuidBlock block, bool includeAppearance = false)
        {
            FIntrepidNetworkGUID Slot(ulong objectId) => new()
            {
                ObjectId = objectId,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(objectId),
            };

            // The A1 = the MINIMAL WELL-FORMED EMPTY CHANGE-LIST (P2-A1 fix, 2026-10-03,
            // v28-trace-pinned). The A1 payload = the stock PreInit form `[1 magic bit]
            // [slot-51 firstDataNodeIdx][0xABADF00D dword if magic]` + the cmd-tree walk:
            // magic=0 (no dword), firstDataNodeIdx=0 (ZERO data nodes -> the walk's skip
            // path reads NOTHING and succeeds with the final terminator == 0) = 9 bits.
            // v28 proof: with the old [0][SIP(1)] head the walk's data-node read overran
            // the carved payload and set the reader's error bit BEFORE the field loop
            // (FIELD1 logged errb bit1 already set at Pos=10/12) — the field loop then
            // reported the inherited error as "ReadFieldHeaderAndPayload: Error reading
            // RepIndex" once per open (the run-13 quota feeder). With [0][SIP(0)] the
            // field loop starts at Pos==End(9) and exits clean. The A1 also CANNOT be
            // SIP(0) (an actor-root NumPayloadBits==0 = the client's V3 TERMINATOR, which
            // drops every later block) and CANNOT be zero-filled (run 4: the 663 trailing
            // zero bits parse as field entries -> "Invalid replicated field 0").
            // IDA: sub_44E4A40 (PreInit) / sub_44E6570 (walk) / sub_3F2DC60 (field loop);
            // docs/wire/ReplicationGrammar.md §3.2b.
            w.WriteBit(1);
            w.WriteBit(1);
            w.WriteSip(A1PayloadBits);
            w.WriteBit(0);   // PreInit magic = 0 (no 0xABADF00D dword)
            w.WriteSip(0);   // firstDataNodeIdx = 0: the empty changelist terminator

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

            if (includeAppearance)
            {
                WriteAppearanceBlock(w, profile, block);
            }
        }

        /// <summary>
        /// The 8th/FINAL content block (P2, 2026-10-05): the stably-named "Character Appearance"
        /// sub-object. Wire form (IDA-confirmed: sub_3F2C340 stably path returns right after the
        /// stably bit; sub_3F2DA40 = the slot-51 SIP payload length; sub_14F5CB0 copies the payload
        /// bits bit-wise):
        /// [bHasRepLayout=1][bIsActor=0][full128 SubGUID][bStablyNamed=1][SIP(payloadBits)]
        /// [payload].
        ///
        /// v2 payload (2026-10-06, the terminator-envelope pin): the client's ReceiveProperties
        /// (sub_44E4A40 Mode-B path + sub_44E6570 walk) reads [1 bit v30][SIP handle0]
        /// [4 bytes if v30] then per property [u16 payloadBits][value][SIP next][4 bytes if v30]
        /// until a 0 handle; success requires the final handle == 0. The live Handle=20 failure
        /// (runs 22/23) was the v1 raw morph array's byte0 0x52: its bit0 fed the v30 read and
        /// the first SIP then returned 20. v2 mirrors the GENUINE capture's property section
        /// shape exactly except the two 4-byte words, which the decompile proves are read and
        /// discarded (dead store), so they are emitted as zeros (Option-2: no captured bytes):
        /// [1][SIP 65][u32 0][u16 32][u32 0][SIP 0][u32 0] = 129 bits.
        /// The genuine 7313-bit tail after the terminator is the post-ReceiveProperties RPC
        /// section (the morph table's ride) - deferred to v3; our payload ends at the
        /// terminator so the client sees Ar.AtEnd() and skips ReceivedRPC.
        /// </summary>
        private static void WriteAppearanceBlock(Ue5BitWriter w, SpawnProfile profile, PlayerNetGuidBlock block)
        {
            FIntrepidNetworkGUID appearanceGuid = new()
            {
                ObjectId = block.Appearance,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.Appearance),
            };
            w.WriteBit(1);   // bHasRepLayout
            w.WriteBit(0);   // bIsActor = 0 (sub-object block)
            IntrepidNetGuid.Write(w, appearanceGuid);
            w.WriteBit(1);   // bStablyNamed = 1 -> the client's early-return header path
            w.WriteSip((ulong)AppearancePayloadBits);
            w.WriteBit(1);               // v30: the 4-byte words accompany each SIP handle
            w.WriteSip(65);              // handle0: parent command 64 carries one 32-bit zero value
            w.WriteUInt32(0);            // the discarded 4-byte word
            w.WriteUInt16(32);           // the property's payload bit count
            w.WriteUInt32(0);            // the property's value: 32 zero bits
            w.WriteSip(0);               // terminator: no more properties
            w.WriteUInt32(0);            // the discarded post-terminator 4-byte word
        }

        /// <summary>Bit length of the v2 appearance property section (see WriteAppearanceBlock).</summary>
        public static int AppearancePayloadBits => 1 + 8 + 32 + 16 + 32 + 8 + 32;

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
