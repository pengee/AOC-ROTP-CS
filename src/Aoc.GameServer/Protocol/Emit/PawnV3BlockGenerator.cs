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
            /// every sub-object and reads no errors from them) — r107p EXCEPTION: the
            /// BaseCharacterInfo block carries the CharacterName walk chain (visit 8,
            /// <see cref="WriteBciNameBlock"/>; the stale-paint fix, AOC_BCI_NAME kill-switch). Grammar:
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
        // The capture's BCI interior length. Shipped interior since r107p = the name walk chain
        // (49 + 8*(len+1) bits, profile-dependent — WriteBciNameBlock), not this capture number.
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
            if (profile.BciNameOnRoute)
            {
                // r107p: the name rides HERE (visit-8 chain) - the stale-paint fix, see
                // WriteBciNameBlock. AOC_BCI_NAME=0 takes the old SIP(0) empty below.
                // r122h: the chain EXTENDS with Race (SIP 9, 4b) + Gender (SIP 10, 2b) when
                // profile.BciIdentityOnRoute carries resolved values - the BCI IDENTITY LAW.
                WriteBciNameBlock(w, Slot(block.BaseCharacterInfo), profile.CharacterName,
                    profile.BciIdentityOnRoute ? profile.BciRace : null,
                    profile.BciIdentityOnRoute ? profile.BciGender : null,
                    profile.BciRaceOrdinal, profile.BciGenderOrdinal);
            }
            else
            {
                WriteStablyBlock(w, Slot(block.BaseCharacterInfo), 0);
            }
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
        /// v2c payload (2026-10-06e, x64dbg v30 trace round): the A1 form - [v30=0][SIP 0],
        /// 9 bits, the exact empty initial section the pawn/PC actor-root blocks ship (the
        /// "9-bit empty changelist"). v2b's 0-bit payload was safe but let the dispatcher's
        /// if (subReader.TotalBits != 0) gate SKIP the whole apply path (sub_3F2F820 ->
        /// sub_3F2DC60 never ran for the appearance object - the v30 trace shows FH hits only
        /// for the A1-carrying pawn/PC blocks). The 9-bit A1 form crosses that gate, so the
        /// change loop runs (and immediately ends on the exhausted reader), sub_3F2DC60 fires,
        /// and the x64dbg FH BP dumps the appearance class's RepLayout + Mode + range list -
        /// the inputs v3 needs to decode the genuine morph change stream. The section itself
        /// is the proven-safe empty form: v30=0 -> no 4-byte word, SIP 0 -> empty walk ->
        /// terminator check passes.
        /// </summary>
        private static void WriteAppearanceBlock(Ue5BitWriter w, SpawnProfile profile, PlayerNetGuidBlock block)
        {
            FIntrepidNetworkGUID appearanceGuid = new()
            {
                ObjectId = block.Appearance,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.Appearance),
            };
            
            // r63 G1a: the AOC_SEND_APPEARANCE_GENUINE v31/v32 trace-probe branch is
            // DELETED with AppearanceGenuinePayloadProbe - the grammar it probed landed
            // (the appearance chain rides the ch19 route; the morph block is G3).
            w.WriteBit(1);   // bHasRepLayout
            w.WriteBit(0);   // bIsActor = 0 (sub-object block)
            IntrepidNetGuid.Write(w, appearanceGuid);
            w.WriteBit(1);   // bStablyNamed = 1
            w.WriteSip((ulong)AppearancePayloadBits);   // 9
            w.WriteBit(0);   // v30 = 0: no per-handle 4-byte words, empty property walk
            w.WriteSip(0);   // handle0 = 0: terminator of the empty initial section
        }

        /// <summary>Bit length of the v2c appearance payload: the A1 form [v30=0][SIP 0]
        /// (see WriteAppearanceBlock).</summary>
        public static int AppearancePayloadBits => 9;

        /// <summary>
        /// r107p (2026-11-27): THE SELF-NAMETAG FIX. The BaseCharacterInfo block with the
        /// CharacterName walk chain inside — [1][0][BCI GUID][stably=1][SIP][chain] where the
        /// chain = the SPARSE visit-8-only form of the r105b live-proven Ch19WrapperEmitter
        /// block 1: [chain=0][SIP 8 = CharacterName][FString: i32(len+1)][ascii][NUL][SIP 0].
        ///
        /// WHY (the r107o x64dbg trace, docs/RUNBOOK-trace-r107n-nameplate.md): the 3D tag is a
        /// STALE PAINT. The nameplate comp binds from the replicated BaseCharacterInfo record
        /// (pawn+0x7C8 → display FString +0x130) at actor-creation moments — both observed binds
        /// fire INSIDE ch3 bunch consumption (19:54:29.742 + 33.965), while the ch19 wrapper's
        /// name write lands at 34.351 and never re-triggers a push (WPUSH stays 2 all session;
        /// the replication-core in-place FString write bypasses the revision-bumping setter).
        /// Riding the name in the ch3 block puts it in the record BEFORE the bind paints; the
        /// chain is consumed by the client's own SetPropertyCmd walk during block processing.
        /// The same class + same block type + same reader on ch19 make this form live-proven;
        /// here it rides 4.2 s earlier. AOC_BCI_NAME=0 (SpawnProfile.BciNameOnRoute=false)
        /// restores the byte-identical old SIP(0) empty-interior block.
        ///
        /// r122h THE BCI IDENTITY LAW: the chain EXTENDS (ascending, sparse) with
        /// [SIP 9][race 4b] + [SIP 10][gender 2b] when the caller passes resolved values -
        /// UCharacterInfo.Race/Gender are Net+RepNotify (BaseCharacterInfo = a UPlayerInfo), the
        /// only replicated race/gender site on the player wire. Ordinals: the v81b leaf table
        /// (Guid x4 = 3..6, Name = 8) over the SDK declaration order (Name, Race, Gender) => 9/10.
        /// Widths: IntrepidNet enum packing ceil(log2(MAX+1)) (ERole = 3b, G3c bit-exact tiling
        /// anchor): ECharacterRace MAX 10 => 4b, ECharacterGender MAX 3 => 2b. Writing them inside
        /// this ch3 block = the record holds race/gender BEFORE any appearance/mesh-set consumer
        /// runs (same pre-bind placement that made the r107p name fix work). Nulls = sparse skip,
        /// byte-identical to the r107p name-only chain.
        /// </summary>
        /// <param name="raceOrdinal">THE WIRE HANDLE for Race in the LIVE client schema. THE
        /// DERIVED TRUTH (r122j) = 10: v81b anchors CharacterName=8, the B8 client death named
        /// handle 9 = CreatureOwnerName (live insertion absent from the stale SDK - the r104
        /// RacialHorns trap), and the live ObjectDump shows Name 0x130 -> CreatureOwnerName 0x140
        /// -> Race 0x150 with ZERO GAP (consecutive scalar visits). AOC_BCI_RACE_ORD = the
        /// zero-rebuild A/B (the r107 PS-name pattern).</param>
        /// <param name="genderOrdinal">Gender's live handle = 11 (Race's immediate successor at
        /// 0x151); AOC_BCI_GENDER_ORD overrides.</param>
        private static void WriteBciNameBlock(Ue5BitWriter w, FIntrepidNetworkGUID guid, string characterName,
            int? race = null, int? gender = null, int raceOrdinal = 10, int genderOrdinal = 11)
        {
            Ue5BitWriter p = new(256);
            p.WriteBit(0);                                   // walk-chain flag (wrapper block-1 form)
            p.WriteSip(8);                                   // BaseCharacterInfo visit ordinal = CharacterName
            byte[] nameAscii = System.Text.Encoding.ASCII.GetBytes(characterName);
            p.WriteUInt32((uint)(nameAscii.Length + 1));     // FString incl NUL
            foreach (byte b in nameAscii) p.WriteBits(b, 8);
            p.WriteBits(0, 8);
            if (race is { } rv)                              // r122h: Race, 4b packed enum (width from the
            {                                                // ERole-3b G3c anchor; ordinal = the LIVE handle)
                p.WriteSip((ulong)raceOrdinal);
                p.WriteBits((ulong)rv, 4);
            }
            if (gender is { } gv)                            // r122h: Gender, 2b packed enum
            {
                p.WriteSip((ulong)genderOrdinal);
                p.WriteBits((ulong)gv, 2);
            }
            p.WriteSip(0);                                   // chain terminator
            w.WriteBit(1);
            w.WriteBit(0);
            IntrepidNetGuid.Write(w, guid);
            w.WriteBit(1);
            w.WriteSip((ulong)p.BitPosition);
            w.WriteBitWindow(p.ToArray(), 0, (int)p.BitPosition);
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
