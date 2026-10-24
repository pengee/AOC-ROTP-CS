using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Synthetic AoCPlayerControllerBP_C actor-open emitter — PURE FIRST-PRINCIPLES.
    ///
    /// Wire shape (2026-08-24 genuine-capture recalibration, ChSeq=954 / pkt#22):
    ///   inline export section
    ///   → SerializeNewActor (3 GUIDs + MAIN location + rot/scale/vel has=0)  [ends @ SNA+468]
    ///   → PC-specific 40-zero-bit tail (<see cref="PostTransformTailBits"/>)  [blocks start @ SNA+508]
    ///   → component sub-object blocks ([0][0] DynamicSubObject, raw-128 instance+class GUIDs)
    ///   → EOF (no terminal marker — the client's block loop exits on reader exhaustion).
    ///
    /// KNOWN DIVERGENCE from the genuine (accepted for the P3 no-fail gate): the real PC open puts
    /// the channel-actor's own [1][1] root block FIRST (carrying a 519-bit RepLayout payload =
    /// the root's initial property state) followed by one archetype-typed dynamic sub-object;
    /// we emit our four SDK components instead and no root payload (client applies CDO defaults).
    /// Restructuring to the genuine root-first shape requires deriving that 519-bit RepLayout
    /// first-principles — a P4 follow-up, not needed for P3.
    ///
    /// [0][1] no-rep actor-root blocks (Phase 5 item 3, 2026-09-22): the genuine open carries
    /// [0][1] blocks whose payloads are consumed by the property loop (sub_3F2DC60) — the mode =
    /// the legacy flag (connection+240)&1, Mode B = the fh-verified handle-based form — and the
    /// command tree (sub_44E55B0) is the PreInit PRELUDE (a4=1/hasInit); the earlier "44-bit
    /// command-tree" label is a stale preliminary label from the retired force:true decode (the
    /// current-model boundary for the PC open's [0][1] block is 19 bits, 98 CC 05). Their wire
    /// shape is ambiguous (SIP+SIP+value under both readings; see
    /// Debugging/output/command_tree_sweep.txt + CommandTreeDecodeTests) and the per-class
    /// semantic content (the handle→prop map) is the runtime per-channel range table — not
    /// offline-derivable. They are omitted from emission for the same reason as the root payload:
    /// emitting synthesized/zeroed property values would apply wrong values; the per-class handle
    /// map is the M6 emitter phase.
    ///
    /// Every byte is GENERATED: GUIDs are minted (no captured values), and the component sub-objects
    /// are minted with their classes registered in the export section. No captured fixtures, no
    /// hardcoded fragments.
    ///
    /// Component sub-objects = the four ExportObject/InstancedReference members of AAoCPlayerController
    /// (Dumper-7 SDK GameSystemsPlugin_classes.hpp):
    ///   ActionResponseComponent, LevelingComponent, IntrepidSocialComponent, CombatProfileComponent.
    ///
    /// Encoding notes (IDA-confirmed — sub_141E960 / InternalLoadObject / ReadContentBlockHeader):
    /// every object reference (sub-object, class, archetype, level) is a RAW 128-bit
    /// FIntrepidNetworkGUID (IntrepidNetGuid.Write — 16 bytes, no sentinel, no packed-SIP), resolved
    /// by the client from its global NetGUID cache (sub_4288D60), populated by the NetGuidAssign
    /// bunches NativeConnectSequencer.AssignPlayerGuids issues for these exact minted GUIDs.
    /// Component payloads are emitted EMPTY — the client reads zero props and leaves the component
    /// at CDO defaults (P3 no-fail). Exact component RepLayout payloads are a follow-up once the
    /// live client confirms.
    /// </summary>
    public static class PcV3BlockGenerator
    {
        /// <summary>
        /// Width of the post-transform tail field on the PC (player-controller) actor-open, in bits.
        ///
        /// GENUINE-CAPTURE PROOF (2026-08-24, Debugging/output/genuine_posttransform_probe.txt):
        /// in the real server's ChSeq=954 PC open, the SNA transform ends at bit 468 (SNA-relative)
        /// and the first content-block header starts at bit 508 — the 40 bits between are ALL ZERO
        /// (ConstantSemanticsTests: a walk from 508 is exact (A1 519 + D), a walk from 468 lands on
        /// garbage). The live client consumes exactly these 40 bits between its post-velocity trap
        /// and the content-block loop (x64dbg session, docs/evidence/2026-08-23_postSNA_trace.md) —
        /// emitting our content blocks at 468 made it swallow the first component block's leading
        /// bits -> phantom [1][1] header -> PreInit cmdCount from stale memory ->
        /// ObjectReplicatorReceivedBunchFail.
        ///
        /// NOT a universal field: a full-replay sweep (genuine_tail_sweep.txt, ~150 opens) shows every
        /// other channel's open (pawn, PlayerState, NPC, world actors) has ZERO tail bits — content
        /// blocks start immediately at the transform end (Phase 5 item 6, 2026-09-22: re-verified with
        /// a valid PlayerState open — ch130, the real PS archetype — zero-run=0 and an exact 2-block
        /// walk; the sweep's ch125 3-bit and ch80 48-bit runs are misparse artifacts —
        /// ConstantSemanticsDiag). The tail is PC-channel-specific.
        ///
        /// READER UNATTRIBUTED (Phase 5 item 6, 2026-09-22): the long-standing prime suspect is
        /// OVERTURNED — the UActorChannel vtable slot +1000 (base 0xA60DE80; slot 112 = sub_3F30430,
        /// the bunch dispatcher) resolves to sub_3F1C7D0, a flag-setter that clears channel-flag
        /// bits 8-9 at +0x50, sets bit 3, and tail-calls slot 106 (a return-minus-one stub) — it
        /// reads ZERO bunch bits. All direct-window suspects are now ruled out: the SNA tail
        /// (sub_4285F10 reads nothing after the velocity), SetChannelActor (sub_3F3E000), the +1000
        /// call, and the actor-creation path (sub_41957A0's callees are all transform/actor
        /// machinery). The reader must be reached via a deeper path — named residual.
        /// Decomposition beyond "40 zero bits" is unconfirmed — emit zeros; revisit if a live
        /// capture ever shows non-zero values here. RETIREMENT IS NOT SAFE: the client consumes
        /// exactly those 40 bits (live-proven).
        /// </summary>
        public const int PostTransformTailBits = 40;

        /// <summary>
        /// The GATED-OFF baseline root (A1) payload: the empty changelist [magic=0][SIP(0)] = 9 bits
        /// (P2-A1, 2026-10-03, v28-trace-pinned — see WriteV3Blocks and ReplicationGrammar §3.2b).
        /// Used when AOC_SEND_PC_ROOT_STATE=false; superseded for the default path by the
        /// Phase A walk chain below.
        /// </summary>
        public const int PcA1PayloadBits = 9;

        // ── PHASE A (2026-10-12, r47): the ROOT WALK CHAIN — the genuine open's property path ──
        // IDA (sub_44E4A40 Mode B driver + sub_44E6570 walker + sub_44E6B90 serializer, all
        // decompiled 2026-10-12): the root payload = [1 flag bit][slot51 SIP: v47 = the
        // VISIT-COUNT of the first parent entry to process] then, per processed entry,
        // [the entry's FProperty::SerializeItem value bits][slot51 SIP: v47 = the visit-count
        // of the NEXT entry], until a status of 0 (the walker then runs off the table and the
        // driver succeeds iff the final v47 == 0). The object serializer reads a RAW 128-bit
        // FIntrepidNetworkGUID — no flag bit (proven by the guid anchor in the genuine blob).
        // The genuine 519-bit blob decodes as this SPARSE chain (TmpPcRootChainDecode, every
        // anchor bit-asserted, Debugging/output/p2_root_chain_decode.txt):
        //   [0][ord 1][54b visit-1 value][s19][PS guid 128b][s22][FVector 192b = 3 raw doubles:
        //   the exact spawn coords -777664.5/616578.6875/15952.05][s24][64b zero][s52][32b
        //   float][s0] — 519 bits EXACT.
        // Visit 19 = AController.PlayerState (the 128-bit guid = the session's own PS — the
        // value the genuine sets and we never sent; the r46 law: the [0][1] delta path is
        // RPC-only, so the ROOT is the only way to deliver it). Visit 22 = APlayerController
        // .SpawnLocation (its 192-bit value = 3 raw doubles = the pawn's spawn point — the
        // identity is confirmed by the decoded coordinates matching the fixture's transform).
        // The genuine's visits 24 (a default zero u64) and 52 (a session-specific float) are
        // SKIPPED — the client keeps equivalent defaults. Visit 1's 54-bit value is skipped
        // likewise: the chain may start at any ordinal, and the skipped AActor state is
        // default-able. OUR CHAIN = [0][Sip(19)][PS guid][Sip(22)][SpawnLocation][Sip(0)].
        public const uint PlayerStateVisitOrdinal = 19;
        public const uint SpawnLocationVisitOrdinal = 22;
        public const int PcRootStatePayloadBits = 345;   // 1 + 8 + 128 + 8 + 192 + 8

        // The PC component sub-objects are referenced in the V3 blocks by their full 128-bit
        // FIntrepidNetworkGUID (instance + class). Per IDA (sub_141E960) the client reads object
        // refs as raw 128-bit GUIDs and resolves them from its global NetGUID cache (sub_4288D60);
        // the matching component instance + class GUIDs are NetGuidAssign'd by NativeConnectSequencer
        // .AssignPlayerGuids from the same pcObjId (block.PlayerController), so they resolve.

        public static byte[] Build(ulong pcObjId, uint pcServerId, uint pcRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, bool includeGmCommands = false, Action<V3BlockDumpRecord>? blockDump = null, bool sendRootState = true)
        {
            FIntrepidNetworkGUID pcGuid = new()
            {
                ObjectId = pcObjId,
                ServerId = pcServerId,
                Randomizer = pcRandomizer,
            };

            // Mint component INSTANCE GUIDs (deterministic from pcObjId; no captured values). The
            // instance GUIDs are exported (hasPath=0) in BuildPcExportEntries AND referenced in the
            // V3 blocks by their full 128-bit FIntrepidNetworkGUID (IntrepidNetGuid.Write). Per IDA
            // (sub_141E960) the client reads object refs as raw 128-bit, so the inline reference must
            // be 128-bit — emitting a small SIP index there was the 2026-08-19 ContentBlockFail root
            // cause. The matching component CLASS exports (hasPath=1, with the /Script/... path) are
            // minted inside BuildPcExportEntries from the same PC ObjectId, so the 128-bit class
            // reference resolves to its path via the inline export section.
            // Pure first-principles: every GUID is minted, never captured.
            // Mint component INSTANCE GUIDs (deterministic from pcObjId; no captured values). Count
            // follows PcComponentScriptPaths (see SpawnEmitters — three chains fit the 8191-bit
            // BunchDataBits budget; the genuine open itself has one dynamic sub-object).
            FIntrepidNetworkGUID[] compInstance = new FIntrepidNetworkGUID[SpawnEmitters.PcComponentScriptPaths.Length];
            for (int i = 0; i < compInstance.Length; i++)
            {
                ulong instObj = SpawnEmitters.DeriveComponentObjId(pcObjId, (uint)(i + 1));
                compInstance[i] = new FIntrepidNetworkGUID { ObjectId = instObj, ServerId = pcServerId, Randomizer = pcRandomizer };
            }

            ActorRuntime runtime = new()
            {
                ActorNetGuid = pcObjId,
                ActorServerId = pcServerId,
                ActorRandomizer = pcRandomizer,
                ArchetypeNetGuid = SpawnEmitters.PcArchetypeObj,
                LevelNetGuid = SpawnEmitters.PcLevelObj,
                SerializeLocation = true,
                QuantizeLocation = true,
                LocationScaledX = (int)Math.Round(profile.SpawnX * 10),
                LocationScaledY = (int)Math.Round(profile.SpawnY * 10),
                LocationScaledZ = (int)Math.Round(profile.SpawnZ * 10),
                LocationMaxBits = profile.LocationMaxBits,
            };

            // Component sub-objects are referenced in the V3 blocks by their full 128-bit
            // FIntrepidNetworkGUID (IntrepidNetGuid.Write — raw 16 bytes, no sentinel, no SIP).
            // BuildPcExportEntries writes the component INSTANCE exports (hasPath=0, resolved via the
            // global NetGUID cache / inline export section) and the component CLASS exports
            // (hasPath=1, resolved via the /Script/... path) into the inline export section — so the
            // 128-bit inline reference and the export entry describe the same object and resolve.

            Ue5BitWriter payload = new(2048);
            // INIT-CHAIN FORM (includeGmCommands, 2026-10-12): match the GENUINE open exactly —
            // the export section carries ONLY the CDO chain + the level triple + the
            // GlobalGMCommands class chain (the ch3 decode: the genuine open registers no
            // component classes at all — the client constructs the PC's default-subobject
            // components itself at actor creation), and the content blocks = [1][1 root] +
            // [0][0 GMCommands] only. Our three SDK component chains (~1950 bits) + the
            // GMCommands chain overflow the 8191-bit BunchDataBits cap in the legacy form
            // (8500 measured), which is WHY the genuine keeps the open minimal. Chain-off =
            // the legacy live-proven form unchanged.
            List<ExportEntry> exports = includeGmCommands
                ? SpawnEmitters.BuildPcExportEntries(pcGuid, includeGmCommands: true)
                : SpawnEmitters.BuildPcExportEntries(pcGuid, compInstance, includeGmCommands: false);
            if (exports.Count > 0)
            {
                PackageMapExporter.WriteExportSection(payload, exports.ToArray());
            }

            ActorBuilder.WriteSerializeNewActor(payload, runtime);

            // PC-specific post-transform tail (see PostTransformTailBits): the genuine server emits
            // 40 zero bits here and the live client consumes exactly 40 bits between the transform
            // and its first content-block read. Omitting them desyncs every following block.
            for (int i = 0; i < PostTransformTailBits; i++)
            {
                payload.WriteBit(0);
            }

            WriteV3Blocks(payload, pcGuid, profile, compInstance, includeGmCommands, blockDump, block, sendRootState);

            // The genuine AOC PC actor-open carries NO POST-V3 actor-property substream: the real
            // server's PC bunch is exactly 949 B / 7592 bits and V3 consumes all of it (POST-V3 region
            // = empty). The client's ReceiveProperties terminates on payload EXHAUSTION, so emitting a
            // terminator here would make the client read those bytes as a real property handle, over-run,
            // and fail with "Invalid property terminator handle" -> ObjectReplicatorReceivedBunchFail
            // (AOC.log:1785/1790). The PC's root RepLayout defaults (incl. the PlayerState link needed
            // for P4) are applied by the client from CDO defaults for a P3 no-fail spawn. Pure
            // first-principles: this mirrors the genuine PC topology, no captured bytes, no terminator.
            payloadBits = payload.BitPosition;
            return payload.ToArray();
        }

        /// <summary>
        /// Build the DEDICATED exports-only ch3 bunch registering the BP_AOCHUD asset + class
        /// pair (the genuine chSeq-956 form; the 2026-10-12 ch3 decode). Header = the same
        /// live-proven shape as the PC open minus BOpen: reliable, non-partial, PME=1. The
        /// content is JUST the export section (the genuine also appends a 155-bit [0][1]
        /// command block we do not yet model; the class registrations are the load-bearing
        /// piece for the client's HUD init). The bunch must be EMITTED AFTER every lower
        /// ch3 sequence (the client drops out-of-order reliable bunches), so the sequencer
        /// routes it last with the next free ch3 sequence.
        /// </summary>
        public static byte[] BuildHudClassExportBunch(uint channel, ushort chSeq)
            => BuildExportsOnlyBunch(channel, chSeq, SpawnEmitters.BuildHudClassExportEntries().ToArray());

        /// <summary>
        /// r46 (2026-10-24d): a DEDICATED exports-only reliable non-partial bunch with the
        /// given entries (the genuine chSeq-956 form generalized from the HUD bunch). The
        /// PAWN-ARCHETYPE WARM-UP: the client EAGER-LOADS sid=0 static asset paths at export
        /// processing REGARDLESS of NoLoad (the r45 law), and a failed asset load there =
        /// the archive error = the corrupt verdict. On a PLAIN reliable bunch that verdict
        /// only drops the one packet - the reliable RETRANSMISSION then reprocesses the
        /// exports a few frames later, by which time the client's async package load (which
        /// the first failed attempt itself triggers) has completed (the r42 f841 recovery
        /// pattern). Sending this BEFORE the first ch4 bunch means the pawn open's own eager
        /// pair resolves from the already-bound cache instead of racing the residency.
        /// </summary>
        public static byte[] BuildExportsOnlyBunch(uint channel, ushort chSeq, ExportEntry[] entries)
        {
            Ue5BitWriter payload = new(256);
            PackageMapExporter.WriteExportSection(payload, entries);
            int payloadBits = payload.BitPosition;
            byte[] payloadBytes = payload.ToArray();

            EmitContext context = new()
            {
                Channel = channel,
                ChSequence = chSeq,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                ExplicitHasPme = true,
                HasPmeValue = true,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102, // Actor
            };
            Ue5BitWriter writer = new(payloadBytes.Length + 64);
            ActorBuilder.WriteBunchHeader(writer, context, (uint)payloadBits);
            for (int i = 0; i < payloadBits; i++)
            {
                writer.WriteBit((payloadBytes[i >> 3] >> (i & 7)) & 1);
            }
            return writer.ToArray();
        }

        public static byte[] BuildBunch(byte[] payload, int payloadBits, SpawnProfile profile)
        {
            // ROUND 38 (2026-10-13): the PC open MUST be a PARTIAL window — the genuine's
            // chSeq-954/955 form (bPartial:1, bPartialInitial:1, bPartialFinal:0 + a
            // partial-cont FINAL continuation). The live r25/v39 proof: our non-partial open
            // (the client logged "Bunch Create 3: ... bPartial: 0") NEVER triggers the
            // client's PostNetInit/BeginPlay path — the PC's BeginPlay has 0 hits across
            // every run (the v38 invoker chain) while the PARTIAL-open actors (the ch4 pawn,
            // ch14/ch114 NPCs) demonstrably run their gameplay code. The whole init chain
            // (BeginPlay → IntrepidInitialize → RequestInitializeCharacter) starves on this.
            int splitBits = OpenSplitBits(payload, payloadBits);

            EmitContext context = new()
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = true,
                PartialInitial = true,
                PartialFinal = false,
                IsControl = true,
                BOpen = true,
                ExplicitHasPme = true,
                HasPmeValue = true,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            // BunchDataBits is SerializeInt(8192) on the wire (13-bit field). A larger payload
            // SILENTLY WRAPS (8489 -> 297) and the client rejects the bunch as overflowing —
            // fail fast here instead of shipping corrupt wire bytes.
            if (payloadBits > 8191)
            {
                throw new InvalidOperationException(
                    $"PC actor-open payload is {payloadBits} bits; BunchDataBits caps at 8191. " +
                    "Shrink the export section or split the bunch.");
            }

            uint bunchDataBits = (uint)splitBits;
            Ue5BitWriter writer = new(2048);
            ActorBuilder.WriteBunchHeader(writer, context, bunchDataBits);
            for (int i = 0; i < bunchDataBits; i++)
            {
                int bit = (payload[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// The PC open's partial-cont FINAL bunch (the genuine chSeq-955 form): carries the
        /// remaining open-content bits (from the split point to the end) and closes the
        /// partial window — the client merges the pair and runs the actor's begin-play path.
        /// Sequenced at PcChSequence + 1, one chSeq after the partial-initial open.
        /// </summary>
        public static byte[] BuildOpenFinalBunch(byte[] payload, int payloadBits, SpawnProfile profile)
        {
            int splitBits = OpenSplitBits(payload, payloadBits);
            int finalBits = payloadBits - splitBits;

            EmitContext context = new()
            {
                Channel = profile.PcChannel,
                ChSequence = (ushort)((profile.PcChSequence + 1) & 0x3FF),
                IsReliable = true,
                IsPartial = true,
                PartialInitial = false,
                PartialFinal = true,
                IsControl = false,
                BOpen = false,
                ExplicitHasPme = true,
                HasPmeValue = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new(2048);
            ActorBuilder.WriteBunchHeader(writer, context, (uint)finalBits);
            for (int i = 0; i < finalBits; i++)
            {
                int bit = (payload[(splitBits + i) >> 3] >> ((splitBits + i) & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// The open-content split point between the partial-initial and partial-final bunches.
        /// ROUND 38 REGRESSION FIX (the r39 live lesson): the client reads the EXPORT SECTION
        /// PER BUNCH (ReceiveNetGUIDBunch at each bunch's content head) — a split landing
        /// MID-EXPORT (the old 73% rule did: the PC's exports are ~85% of the payload) truncates
        /// an entry, errors the bunch ("InternalLoadObject: Failed to load path name" ->
        /// "InBunch.IsError() after ReceiveNetGUIDBunch") and kills the whole channel. THE RULE:
        /// the split MUST land at-or-after the export section's end — computed with the canonical
        /// StripExportSection walk — with the genuine's ~1314-bit final-bunch tail as the floor
        /// (the 954/955 shape: exports + SNA + root in the initial, the content tail in the final).
        /// </summary>
        private static int OpenSplitBits(byte[] payload, int payloadBits)
        {
            int exportEnd = Replay.PartialReassembler.StripExportSection(payload, 0, payloadBits, null, 0);
            int split = Math.Max(exportEnd, payloadBits - 1314);
            if (split < 8) split = 8;
            if (split > payloadBits - 8) split = payloadBits - 8;   // both parts non-empty
            return split;
        }

        // PC SNA is emitted via the shared ActorBuilder.WriteSerializeNewActor (first-principles):
        // actor/archetype/level GUIDs + quantized MAIN location + rot/scale/vel has=0, followed by
        // the PC-specific 40-zero-bit tail (PostTransformTailBits). The earlier "no residual gap /
        // SpawnTailResidualBits = 0" model is SUPERSEDED (2026-08-24): the genuine ChSeq=954 capture
        // proves the real server emits a 40-bit all-zero field between the transform and the first
        // content block on the PC channel only — the live client consumes exactly those bits, so
        // skipping them desynced every following block into ContentBlockFail. (The separate phantom
        // "127-bit residual" from captured_pc_spawn_reassembled.bin remains retired — wrong width,
        // wrong corpus.)

        /// <summary>
        /// V3 content-block stream — P2-A1 recalibration (2026-10-03, v28-trace-pinned):
        ///
        /// ROOT BLOCK @SNA+508: [bHasRepLayout=1][bIsActor=1] SIP(numPayloadBits=9)
        ///   payload = [PreInit magic=0][SIP(0)] — the empty changelist (9 bits):
        ///   PreInit walks ZERO data nodes, succeeds, and the field loop exits clean at
        ///   Pos==End — no "Error reading RepIndex", no reader poisoning.
        ///   SUPERSEDED (2026-10-03): the "genuine 15-bit shape" model (payload bits set
        ///   at offsets 3 and 10) — a verbatim capture constant whose [0][SIP(2)] head
        ///   made the client's PreInit walk read two data nodes from the trailing bits,
        ///   setting the reader's error bit BEFORE the field loop (the run-13
        ///   "Error reading RepIndex" quota feeder; v28: FIELD1 logged errb bit1 already
        ///   set at Pos=10). Its provenance was the PHANTOM ch3 reassembly fixture
        ///   (ReplicationGrammar §3.1); the genuine PC A1 = the 519-bit payload with
        ///   prelude [0][SIP(1)].
        ///   The root's real values ride the CDO defaults + the possession/name paths.
        ///   Grammar: docs/wire/ReplicationGrammar.md §3.2b.
        /// → three sub-object blocks → EOF, no terminal marker.
        /// </summary>
        private static void WriteV3Blocks(Ue5BitWriter writer, FIntrepidNetworkGUID pcGuid, SpawnProfile profile, FIntrepidNetworkGUID[] compInstance, bool includeGmCommands, Action<V3BlockDumpRecord>? dump, PlayerNetGuidBlock block, bool sendRootState)
        {
            int blockIndex = 0;

            // ── ROOT BLOCK: the MINIMAL WELL-FORMED EMPTY CHANGE-LIST (P2-A1 fix,
            // 2026-10-03, v28-trace-pinned) — payload = [magic=0][SIP(0)] = 9 bits.
            // SUPERSEDED here: the "genuine 15-bit shape" (payload bits set at offsets
            // 3 and 10) — a verbatim capture constant (an Option-2 violation) whose
            // [0][SIP(2)] head made the client's PreInit walk read two data nodes from
            // the trailing bits, setting the reader's error bit before the field loop
            // (the "Error reading RepIndex" quota feeder; v28 logged errb bit1 already
            // set at FIELD1). Its provenance is also void: the 15-bit "raw-walk proof"
            // was taken on captured_pc_spawn_reassembled_ch3.bin, which
            // ReplicationGrammar §3.1 identifies as a PHANTOM hand-stitched reassembly
            // (the genuine PC A1 = the 519-bit payload, prelude [0][SIP(1)] = one data
            // node). SUPERSEDED (2026-10-12, Phase A): the root now carries the genuine
            // WALK CHAIN (see the constants block) — [ord 19 -> PlayerState guid][ord 22
            // -> SpawnLocation 3 doubles][terminator]. The empty changelist below
            // remains only as the AOC_SEND_PC_ROOT_STATE=false rollback form.
            // IDA: sub_44E4A40 / sub_44E6570 / sub_44E6B90 / sub_3F2DC60;
            // docs/wire/ReplicationGrammar.md §3.2b.
            int rootStart = writer.BitPosition;
            // bHasRepLayout = 1
            writer.WriteBit(1);
            // bIsActor = 1 (channel actor root)
            writer.WriteBit(1);

            int rootPayloadBits = sendRootState ? PcRootStatePayloadBits : PcA1PayloadBits;
            writer.WriteSip((ulong)rootPayloadBits);
            if (sendRootState)
            {
                // PHASE A (2026-10-12): the genuine walk chain, minimal faithful subset —
                // [flag 0][ord 19: PlayerState][128-bit PS guid][ord 22: SpawnLocation]
                // [3 raw doubles][terminator 0] = 345 bits (see the constants block for
                // the IDA grounding + the genuine 519-bit decode). The PS guid uses the
                // SAME construction as NativeConnectSequencer.AssignOne / the ch5 PS open
                // (ObjectId=block.PlayerState, ServerId=profile.ServerId,
                // RandomHash) so the client's FObjectProperty serializer resolves it to
                // our PlayerState actor — the delivery the genuine performs and the r46
                // law says can ONLY ride the root (the [0][1] delta path is RPC-only).
                writer.WriteBit(0);                                  // PreInit magic = 0 (no 0xABADF00D dword)
                writer.WriteSip(PlayerStateVisitOrdinal);            // -> visit 19 = AController.PlayerState
                IntrepidNetGuid.Write(writer, new FIntrepidNetworkGUID
                {
                    ObjectId = block.PlayerState,
                    ServerId = profile.ServerId,
                    Randomizer = SpawnEmitters.RandomHash(block.PlayerState),
                });
                writer.WriteSip(SpawnLocationVisitOrdinal);          // -> visit 22 = APlayerController.SpawnLocation
                writer.WriteUInt64(BitConverter.DoubleToUInt64Bits(profile.SpawnX));
                writer.WriteUInt64(BitConverter.DoubleToUInt64Bits(profile.SpawnY));
                writer.WriteUInt64(BitConverter.DoubleToUInt64Bits(profile.SpawnZ));
                writer.WriteSip(0);                                  // terminator: the walk ends, final v47 == 0
            }
            else
            {
                // The gated-off r40 baseline (AOC_SEND_PC_ROOT_STATE=false): the empty
                // changelist — PreInit walks zero data nodes, the field loop exits clean.
                writer.WriteBit(0);   // PreInit magic = 0 (no 0xABADF00D dword)
                writer.WriteSip(0);   // firstDataNodeIdx = 0: the empty changelist terminator
            }

            dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 1, rootStart, writer.BitPosition - rootStart, rootPayloadBits,
                "ActorRootRepLayout", V3BlockDump.HexBits(writer.RawBytes, rootStart, writer.BitPosition - rootStart)));

            // ── GLOBALGMCOMMANDS SUB-OBJECT (2026-10-12, the ch3 decode / round 31): the genuine
            // open's ONE dynamic sub-object, instantiated RIGHT AFTER the root block with an EMPTY
            // payload (the capture: sub 10341532/60/1860730596, class 485698175673737329/0/0,
            // payload 0 — its callout FastArray data follows in later bunches). Round 30 proved
            // the client NEVER runs the PC's BeginPlay/IntrepidInitialize dispatch in our
            // sessions while every client-side prerequisite exists — the leading mechanism = the
            // PC's sub-object ecosystem never arrives, so initial replication plausibly never
            // completes. The instance guid mints from the PC ObjectId (DeriveGmCommandsObjId);
            // the class guid is the registered identity constant (AssetIds.GmCommandLeaf), the
            // export chain for which BuildPcExportEntries just wrote.
            if (includeGmCommands)
            {
                int gmStart = writer.BitPosition;
                FIntrepidNetworkGUID gmInstance = new FIntrepidNetworkGUID
                {
                    ObjectId = SpawnEmitters.DeriveGmCommandsObjId(pcGuid.ObjectId),
                    ServerId = pcGuid.ServerId,
                    Randomizer = pcGuid.Randomizer,
                };
                FIntrepidNetworkGUID gmClass = new FIntrepidNetworkGUID
                {
                    ObjectId = Aoc.GameServer.Protocol.Schema.AssetStrings.AssetIds.GmCommandLeaf,
                    ServerId = 0,
                    Randomizer = 0,
                };
                WriteSubObjectDynamic(writer, gmInstance, gmClass);
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, gmStart, writer.BitPosition - gmStart, 0,
                    "GlobalGMCommands", V3BlockDump.HexBits(writer.RawBytes, gmStart, writer.BitPosition - gmStart)));
            }

            // The three component CLASS GUIDs (ObjectId = DeriveComponentClassObjId(pcObjId, i+1)),
            // minted from the SAME pcGuid the emitter and NativeConnectSequencer.AssignPlayerGuids
            // both use. AssignPlayerGuids NetGuidAssign's these exact GUIDs to the client's global
            // NetGUID cache, so the inline 128-bit ClassObj reference resolves. Pure first-principles.
            FIntrepidNetworkGUID[] compClass = new FIntrepidNetworkGUID[compInstance.Length];
            for (int i = 0; i < compInstance.Length; i++)
            {
                ulong classObj = SpawnEmitters.DeriveComponentClassObjId(pcGuid.ObjectId, (uint)(i + 1));
                compClass[i] = new FIntrepidNetworkGUID
                {
                    ObjectId = classObj,
                    ServerId = pcGuid.ServerId,
                    Randomizer = pcGuid.Randomizer,
                };
            }

            // Emit each PC component as a [0][0] DynamicSubObject — the LEGACY live-proven form
            // (chain-off only). The INIT-CHAIN form skips these: the genuine open's blocks are
            // [1][1 root] + the one [0][0] GlobalGMCommands block — the client constructs the
            // PC's default-subobject components itself at actor creation, so our synthetic
            // component blocks (and their ~1950-bit class chains) are a legacy addition that
            // the budget cap and the genuine topology both retire when the chain is on.
            if (!includeGmCommands)
            {
                for (int i = 0; i < compInstance.Length; i++)
                {
                    int start = writer.BitPosition;
                    WriteSubObjectDynamic(writer, compInstance[i], compClass[i]);
                    dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, writer.BitPosition - start, 0,
                        "ComponentSubObj_" + i, V3BlockDump.HexBits(writer.RawBytes, start, writer.BitPosition - start)));
                }
            }

            // NO terminal marker after the last block: the genuine stream simply ENDS (the client's
            // content-block loop exits on reader exhaustion — ProcessBunch while(1) + AtEnd check,
            // IDA sub_3F2A2A0). The previously emitted [bHasRepLayout=0][bIsActor=1]+SIP(0)
            // "actor-root terminator" is RETIRED (2026-08-24): the genuine never emits it.
        }

        // ── Sub-object writers matching the genuine AOC wire (IDA-confirmed) ──

        /// <summary>[0][0] dynamically-created native-component sub-object. Per IDA
        /// (sub_141E960 / InternalLoadObject / ReadContentBlockHeader), the client wire order is:
        ///   [bHasRepLayout=0][bIsActor=0]
        ///   SubObj   = 128-bit FIntrepidNetworkGUID (IntrepidNetGuid.Write — raw 16 bytes,
        ///              NO sentinel, NO packed-SIP) — the minted component INSTANCE GUID.
        ///   bStablyNamed = 0
        ///   bDeleted     = 0   (EngineNetVer>=30 gate; 0 = not deleted, so ClassObj follows)
        ///   ClassObj = 128-bit FIntrepidNetworkGUID (IntrepidNetGuid.Write) — the minted
        ///              component CLASS GUID.
        ///   bOuterIsActor = 1   (outer is the channel actor; no OuterGuid follows)
        ///   SIP(NumPayloadBits=0) — empty component payload; client applies CDO defaults.
        ///
        /// The client resolves both GUIDs from its global NetGUID cache (sub_4288D60), populated by
        /// the NetGuidAssign bunches NativeConnectSequencer.AssignPlayerGuids issues for these exact
        /// GUIDs (same pcObjId / ServerId / Randomizer). The old code wrote bIsDynamic=1 where the
        /// client reads bDeleted=1 -> CloseReason byte -> block short-circuit -> every later block
        /// desynced -> garbage 128-bit GUID -> SubObj:Null -> ContentBlockFail (the 2026-08-19 live
        /// failure). Pure first-principles: every GUID is minted, never captured.</summary>
        internal static void WriteSubObjectDynamic(Ue5BitWriter w, FIntrepidNetworkGUID instanceGuid, FIntrepidNetworkGUID classGuid)
        {
            // bHasRepLayout = 0
            w.WriteBit(0);
            // bIsActor = 0
            w.WriteBit(0);

            // Sub-object reference = raw 128-bit FIntrepidNetworkGUID (the minted instance GUID).
            // The client's SerializeObject (slot-0x340, via InternalLoadObject -> sub_141E960) reads
            // exactly 16 raw bytes and resolves via the global NetGUID cache.
            IntrepidNetGuid.Write(w, instanceGuid);

            // bStablyNamed = 0 (a dynamic component is not stably named)
            w.WriteBit(0);
            
            // bDeleted = 0 (NOT deleted -> client reads ClassObj next; this is the
            // bit the old code wrote as bIsDynamic=1, which the client reads as
            // bDeleted=1 -> CloseReason byte -> block short-circuit -> desync)
            w.WriteBit(0);
            
            // ClassObj = component class GUID
            IntrepidNetGuid.Write(w, classGuid);
            // bOuterIsActor = 1 (outer is the channel actor; no OuterGuid read)
            w.WriteBit(1);
            // empty component payload (SIP(0) -> 0 property bits, client applies CDO defaults)
            w.WriteSip(0);
        }
    }
}
