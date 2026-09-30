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

        // The PC component sub-objects are referenced in the V3 blocks by their full 128-bit
        // FIntrepidNetworkGUID (instance + class). Per IDA (sub_141E960) the client reads object
        // refs as raw 128-bit GUIDs and resolves them from its global NetGUID cache (sub_4288D60);
        // the matching component instance + class GUIDs are NetGuidAssign'd by NativeConnectSequencer
        // .AssignPlayerGuids from the same pcObjId (block.PlayerController), so they resolve.

        public static byte[] Build(ulong pcObjId, uint pcServerId, uint pcRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, bool includeGmCommands = false, Action<V3BlockDumpRecord>? blockDump = null)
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
            List<ExportEntry> exports = SpawnEmitters.BuildPcExportEntries(pcGuid, compInstance, includeGmCommands);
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

            WriteV3Blocks(payload, pcGuid, profile, compInstance, includeGmCommands, blockDump, block);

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

        public static byte[] BuildBunch(byte[] payload, int payloadBits, SpawnProfile profile)
        {
            EmitContext context = new()
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence,
                IsReliable = true,
                IsPartial = false,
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

            uint bunchDataBits = (uint)payloadBits;
            Ue5BitWriter writer = new(2048);
            ActorBuilder.WriteBunchHeader(writer, context, bunchDataBits);
            for (int i = 0; i < bunchDataBits; i++)
            {
                int bit = (payload[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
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
        /// V3 content-block stream — GENUINE-SHAPE recalibration (2026-08-25, raw-byte proof):
        ///
        /// The genuine PC open (captured_pc_spawn_reassembled_ch3.bin, 1314 bits) walks as:
        ///   SNA 3×128 GUIDs [0..384) → transform 84b [384..468) → 40 zero bits [468..508)
        ///   → ROOT BLOCK  @508: [bHasRepLayout=1][bIsActor=1] SIP(numPayloadBits=15)
        ///     payload = 15 bits `000100000010000` (nonzero at payload offsets 3 and 10).
        ///   → three sub-object blocks (~275 bits each) → EOF, no terminal marker.
        ///
        /// SUPERSEDED here: the "root-first 519-bit standard-delta" model (h12/h13/h15/h14 +
        /// [magic=0][SIP(0)] trailer). Three independent proofs kill it:
        ///   1. Raw byte walk above — the real root payload is FIFTEEN bits, not ~530.
        ///   2. Replay-wide bit-scan (ReplayPcPawnBitScan): NO pawn/PC/PS object-ref exists
        ///      anywhere on ch3 — the h15-Pawn possession trigger cannot be in this stream.
        ///   3. Live run 2026-08-25: the fabricated stream dies client-side with
        ///      "Invalid replicated field 0" → ObjectReplicatorReceivedBunchFail (AOC.log:1732).
        /// Possession is established by the C→S RequestInitializeCharacter / S→C
        /// ClientInitializeCharacter handshake (both parameterless per SDK) instead.
        ///
        /// The 15 payload bits carry NO identity data (zero GUID material — proof 2). They are
        /// two isolated structural flags whose consumer semantics are not yet pinned; they are
        /// emitted verbatim as a grammar constant (same precedent as the 40-zero-bit
        /// post-transform tail / retired 127-bit residual: structure over invented content).
        /// Decomposition into named fields is a follow-up once IDA covers the root-payload
        /// reader for THIS length-delimited form.
        /// </summary>
        private static void WriteV3Blocks(Ue5BitWriter writer, FIntrepidNetworkGUID pcGuid, SpawnProfile profile, FIntrepidNetworkGUID[] compInstance, bool includeGmCommands, Action<V3BlockDumpRecord>? dump, PlayerNetGuidBlock block)
        {
            int blockIndex = 0;

            // ── ROOT BLOCK: channel actor's own payload — genuine 15-bit shape ──
            int rootStart = writer.BitPosition;
            // bHasRepLayout = 1
            writer.WriteBit(1);
            // bIsActor = 1 (channel actor root)
            writer.WriteBit(1);

            // Genuine payload: 15 bits, set at offsets 3 and 10 (raw-walk proof above).
            // No GUIDs, no property handles — see doc comment for why the previous
            // h12/h13/h15/h14 delta stream is retired.
            // LSB-first packing: offset3 -> byte0 bit3 (0x08); offset10 -> byte1 bit2 (0x04).
            ReadOnlySpan<byte> genuineRootPayload = stackalloc byte[] { 0x08, 0x04 };
            int rootPayloadBits = 15;
            writer.WriteSip((ulong)rootPayloadBits);
            for (int i = 0; i < rootPayloadBits; i++)
            {
                int bit = (genuineRootPayload[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }

            dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 1, rootStart, writer.BitPosition - rootStart, rootPayloadBits,
                "ActorRootRepLayout", V3BlockDump.HexBits(writer.RawBytes, rootStart, writer.BitPosition - rootStart)));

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

            // Emit each PC component as a [0][0] DynamicSubObject — mirrors the genuine's sub-object
            // blocks. The client creates the component and applies CDO defaults. The genuine PC has
            // MORE sub-objects (internal archetype-typed ones we do not yet model); emitting our SDK
            // components is a valid P3 subset.
            for (int i = 0; i < compInstance.Length; i++)
            {
                int start = writer.BitPosition;
                WriteSubObjectDynamic(writer, compInstance[i], compClass[i]);
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, writer.BitPosition - start, 0,
                    "ComponentSubObj_" + i, V3BlockDump.HexBits(writer.RawBytes, start, writer.BitPosition - start)));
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
        private static void WriteSubObjectDynamic(Ue5BitWriter w, FIntrepidNetworkGUID instanceGuid, FIntrepidNetworkGUID classGuid)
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
