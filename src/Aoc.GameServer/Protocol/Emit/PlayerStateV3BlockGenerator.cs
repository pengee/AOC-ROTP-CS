using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Synthetic AoCPlayerStateBP_C actor-open emitter — PURE FIRST-PRINCIPLES.
    ///
    /// Topology derived from the GENUINE capture decode (replay_data.bin, channels carrying the
    /// PlayerState archetype CDO GUID 0xC3E8EE6168429C0D; see PlayerStateGenuineStructureTests /
    /// Debugging/output/genuine_ps_ground_truth.txt). Every byte is GENERATED: GUIDs are minted
    /// (no captured values), and the component sub-objects are minted with their classes registered
    /// in the export section. No captured fixtures, no hardcoded fragments.
    ///
    /// Genuine block-type sequence (preserved, minus the two command-tree blocks):
    ///   Blk0 [00] stably-named sub-obj (DefaultSceneRoot, USceneComponent)   Blk1 [01] actor block, no rep layout  (OMITTED — grammar unknown; see below)
    ///   Blk2 [00] dynamic sub-obj (class export)                            Blk3 [11] root props — EMPTY (0 payload)
    ///   Blk4 [10] dynamic sub-obj WITH rep layout (class export)            Blk5 [01] actor block, no rep layout  (OMITTED — grammar unknown)
    ///   Blk6 [00] dynamic sub-obj (class export)                            Blk7 [00] tail-desync artifact (NOT emitted)
    ///   terminator [01] 0 payload
    ///
    /// Blk7 in the genuine decode is a 35-bit tail fragment (a real [00] sub-object needs ≥261 bits),
    /// i.e. a walk tail-desync, so it is intentionally NOT emitted. The two [01] actor blocks
    /// (Blk1 127b, Blk5 82b) are OMITTED (Phase 5 item 3, 2026-09-22): IDA (sub_3F2F820, session
    /// 78482e2a) shows the client consumes actor-root payloads via the property loop (sub_3F2DC60,
    /// run UNCONDITIONALLY after both a4 paths converge; the mode = the legacy flag
    /// (connection+240)&1 — Mode B = the fh-verified handle-based form), and the command tree
    /// (sub_44E55B0 = ReceiveProperties_r) is the PreInit PRELUDE (a4=1/hasInit), not the [01]
    /// payload form — the earlier "command-tree block" label is a stale preliminary label. The wire
    /// shape is ambiguous (SIP+SIP+value under both readings; the sweep's 282 exact-consumption
    /// candidates, Debugging/output/command_tree_sweep.txt + CommandTreeDecodeTests) and the
    /// per-class semantic content (the handle→prop map) is the runtime per-channel range table —
    /// not offline-derivable. Omitting whole blocks does NOT misalign later blocks (each block is
    /// self-framing via SIP); emitting synthesized/zeroed property values would apply wrong values,
    /// so the emission stays omitted until the per-class handle map is derived (M6).
    ///
        /// Encoding notes (IDA-confirmed client truth, sub_141E960: object refs are raw 128-bit
        /// FIntrepidNetworkGUID — IntrepidNetGuid.Write, no SIP/sentinel):
        ///  - Sub-object references are full 128-bit FIntrepidNetworkGUID (IntrepidNetGuid.Write),
        ///    matching the proven pawn/PC emitters. Emitting a small SIP index there desynced the
        ///    client's 128-bit read and caused ContentBlockFail.
        ///  - The referenced instances (DefaultSceneRoot + 3 component classes) are exported in the inline
        ///    export section with the PS as their outer (FirstPsComponentExportIndex = 2), so the inline
        ///    128-bit GUID binds to its path.
        ///  - [11] actor-root block: bHasRepLayout + bIsActor + SIP(payloadBits) + payload.
        ///  - [00] dynamic sub-obj: 128-bit instance GUID + bStablyNamed=0 + bIsDynamic=0 + bHasPayload=0
        ///        (no class GUID inline; the instance's class is resolved from the export).
        ///  - [00] stably sub-obj: 128-bit instance GUID + bStablyNamed=1 (no payload field follows).
    ///  Component payloads are emitted EMPTY — the client reads zero props and leaves the sub-object at
    ///  CDO defaults, which is valid for a spawn (P3 no-fail). Exact RepLayout payloads are a follow-up
    ///  once the live client confirms.
    ///
    /// UNVERIFIED ASSUMPTIONS (live P3/P4 oracle will confirm or refute):
    ///  - The 3 dynamic sub-object CLASS identities are not in the SDK (AAoCPlayerState has zero
    ///    component members; only DefaultSceneRoot is a named component on the BP_C). They are
    ///    hypothesized to be the same GameSystemsPlugin component classes as the PC's components; the
    ///    real names must come from IDA (PlayerState::ReplicateSubobjects) or the live client.
    ///  - The [01] actor blocks: grammar IDA-DERIVED (Phase 5 item 3, 2026-09-22 — the property
    ///    loop's grammar / the PreInit prelude; see the Blk1/Blk5 note above). Whether their
    ///    content is required for the live no-fail gate is the M6/P4 oracle.
    /// </summary>
    public static class PlayerStateV3BlockGenerator
    {
        public static byte[] Build(ulong psObjId, uint psServerId, uint psRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, Action<V3BlockDumpRecord>? blockDump = null)
        {
            FIntrepidNetworkGUID psGuid = new()
            {
                ObjectId = psObjId,
                ServerId = psServerId,
                Randomizer = psRandomizer,
            };

            // SUB-OBJECT CHAINS AND BLOCKS ARE DISABLED (2026-08-24 live run #4): the stub's
            // hypothesized stably-named block ("DefaultSceneRoot" etc.) made the real client fail
            // "Stably named sub-object not found" -> ProcessBunch failure -> engine RequestExit
            // (hard crash) immediately after the otherwise-SUCCESSFUL PS open (SetChannelActor +
            // replicator created). The PS class has ZERO known component members and its genuine
            // topology is still unverified, so the P3-minimal emit is exports(arch+level)+SNA —
            // mirroring the shape proven on the PC channel. Empty subInstance => the export
            // builder's length-guarded loop emits no sub chains.
            var subInstance = Array.Empty<FIntrepidNetworkGUID>();

            ActorRuntime runtime = new()
            {
                ActorNetGuid = psObjId,
                ActorServerId = psServerId,
                ActorRandomizer = psRandomizer,
                ArchetypeNetGuid = SpawnEmitters.PsArchetypeObj,
                LevelNetGuid = SpawnEmitters.PcLevelObj,
                SerializeLocation = false,   // PS SNA carries NO location (388-bit SNA = 3 GUIDs + 4 has-bits)
                SerializeRotation = false,
                SerializeScale = false,
                SerializeVelocity = false,
            };

            Ue5BitWriter payload = new(2048);
            List<ExportEntry> exports = SpawnEmitters.BuildPlayerStateExportEntries(psGuid, subInstance);
            if (exports.Count > 0)
                PackageMapExporter.WriteExportSection(payload, exports.ToArray());

            // PS SNA: 3 GUIDs + 4 has-bits (loc/rot/scale/vel all 0), NO location, NO residual.
            // The shared ActorBuilder.WriteSerializeNewActor appends no SNA-caller residual
            // (SpawnTailResidualBits = 0 — the phantom 127-bit value is not emitted) for any path;
            // PlayerState's genuine SNA is exactly 388 bits (3×128 + 4 has-bits) and carries none,
            // so we serialize it directly via WritePsSerializeNewActor.
            WritePsSerializeNewActor(payload, runtime);

            // No V3 content blocks (see subInstance note above): the bunch ends after the SNA and
            // the client's block loop exits on reader exhaustion — the configuration proven on PC.
            // r107 EXCEPTION (AOC_PS_NAME): a single [1][1] actor-root block rides the open, its
            // wB-form walk chain writing PlayerNamePrivate = the character name (the 3D nametag).
            // The r107 fixture-replay trace proved the genuine PS open reads ZERO content blocks
            // (the byte-identical ch193 bunch fired no ReadContentBlockHeader/PAY and no property
            // narration) — so this block is an INTRODUCED write, gated until the visit-ordinal
            // A/B passes live. The genuine's unread trailing bits after its SNA are NOT copied;
            // our block is the only content the client's loop finds.
            if (profile.PsNameWrite && !string.IsNullOrEmpty(profile.CharacterName))
            {
                Ue5BitWriter rootInner = new(256);
                PcRootChainEmitter.WritePsNameChain(rootInner, profile.PsNameVisitOrdinal,
                    profile.CharacterName, profile.PsNameVisitOrdinal2);
                ActorBuilder.WriteV3ChannelActorBlock(payload, rootInner);
            }

            payloadBits = payload.BitPosition;
            return payload.ToArray();
        }

        public static byte[] BuildBunch(byte[] payload, int payloadBits, SpawnProfile profile)
        {
            EmitContext context = new()
            {
                Channel = profile.PcChannel + 2,
                ChSequence = profile.PcChSequence + 2,
                IsReliable = true,
                IsPartial = false,
                IsControl = true,
                BOpen = true,
                ExplicitHasPme = true,
                HasPmeValue = true,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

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

        /// <summary>V3 content-block stream — the genuine PS topology (minus the 2 [01] command
        /// blocks + the Blk7 tail artifact), generated.</summary>
        private const uint FirstPsComponentExportIndex = 2; // archetype=0, level=1, instances 2..5

        /// <summary>Mint the 4 PlayerState sub-object INSTANCE GUIDs (deterministic from psObjId;
        /// never captured). Index 0 = DefaultSceneRoot; 1..3 = the hypothesized GameSystemsPlugin
        /// component classes. These are exported (with paths + PS as outer) so the V3 blocks can
        /// reference each by its small SIP export index.</summary>
        public static FIntrepidNetworkGUID[] MintSubInstances(ulong psObjId, uint serverId, uint randomizer)
        {
            var subInstance = new FIntrepidNetworkGUID[4];
            for (int i = 0; i < 4; i++)
            {
                ulong instObj = SpawnEmitters.DeriveComponentObjId(psObjId, (uint)(i + 1));
                subInstance[i] = new FIntrepidNetworkGUID { ObjectId = instObj, ServerId = serverId, Randomizer = randomizer };
            }
            return subInstance;
        }

        private static void WriteV3Blocks(Ue5BitWriter w, FIntrepidNetworkGUID[] subInstance, Action<V3BlockDumpRecord>? dump)
        {
            int blockIndex = 0;

            // ── Blk0 [0][0] stably-named sub-obj (DefaultSceneRoot, USceneComponent) ──
            // Referenced by its full 128-bit instance GUID (subInstance[0]).
            {
                int start = w.BitPosition;
                WriteSubObjectStably(w, subInstance[0]);
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, w.BitPosition - start, 0,
                    "PlayerStateStablyRoot", V3BlockDump.HexBits(w.RawBytes, start, w.BitPosition - start)));
            }

            // ── Blk1 [0][1] (genuine: 127b actor block without rep layout) ── OMITTED.
            // ── Blk5 [0][1] (genuine:  82b actor block without rep layout) ── OMITTED.
            // Phase 5 item 3 (2026-09-22): the payload grammar is IDA-derived (the property loop's
            // fh-verified form / the PreInit prelude — see the class doc above); emission stays
            // omitted (per-class handle map not derivable offline; see the doc for the full reason).

            // ── Blk2 [0][0] ── dynamic sub-obj (component instance #0, subInstance[1]).
            {
                int start = w.BitPosition;
                WriteSubObjectDynamic(w, subInstance[1], hasRepLayout: false);
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, w.BitPosition - start, 0,
                    "PsDynamic_0", V3BlockDump.HexBits(w.RawBytes, start, w.BitPosition - start)));
            }

            // ── Blk3 [1][1] ── root props, EMPTY (genuine Blk3 is 0-payload). No handle stream.
            {
                int start = w.BitPosition;
                Ue5BitWriter inner = new(16);
                ActorBuilder.WriteV3ChannelActorBlock(w, inner);
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, w.BitPosition - start, 0,
                    "PsRootEmpty", V3BlockDump.HexBits(w.RawBytes, start, w.BitPosition - start)));
            }

            // ── Blk4 [0][0] ── dynamic sub-obj WITH rep layout (component instance #1, subInstance[2]).
            {
                int start = w.BitPosition;
                WriteSubObjectDynamic(w, subInstance[2], hasRepLayout: true);
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, w.BitPosition - start, 0,
                    "PsDynamicRepLayout_1", V3BlockDump.HexBits(w.RawBytes, start, w.BitPosition - start)));
            }

            // ── Blk6 [0][0] ── dynamic sub-obj (component instance #2, subInstance[3]).
            {
                int start = w.BitPosition;
                WriteSubObjectDynamic(w, subInstance[3], hasRepLayout: false);
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, w.BitPosition - start, 0,
                    "PsDynamic_2", V3BlockDump.HexBits(w.RawBytes, start, w.BitPosition - start)));
            }

            // ── Blk7 [0][0] ── genuine 35-bit tail-desync artifact; intentionally NOT emitted. ──

            // ── terminator [0][1] 0-payload actor block ──
            {
                int start = w.BitPosition;
                w.WriteBit(0); // bHasRepLayout = 0
                w.WriteBit(1); // bIsActor = 1
                w.WriteSip(0); // 0 payload bits -> walk terminates
                dump?.Invoke(new V3BlockDumpRecord(blockIndex++, 0, start, w.BitPosition - start, 0,
                    "Terminator", V3BlockDump.HexBits(w.RawBytes, start, w.BitPosition - start)));
            }
        }

        // ── Sub-object writers: RAW 128-bit FIntrepidNetworkGUID (IDA-confirmed, sub_141E960) ──

        /// <summary>Serialize a new actor for PlayerState: actor + archetype + level GUIDs (128-bit)
        /// then loc/rot/scale/vel has-bits = 0. No MAIN location codec and NO captured SNA residual
        /// (the shared ActorBuilder path appends 127 fixture bits that are PC-specific). This matches
        /// the genuine PS SNA exactly (388 bits = 3×128 GUIDs + 4 has-bits).</summary>
        private static void WritePsSerializeNewActor(Ue5BitWriter writer, ActorRuntime runtime)
        {
            FIntrepidNetworkGUID actor = new()
            {
                ObjectId = runtime.ActorNetGuid,
                ServerId = runtime.ActorServerId,
                Randomizer = runtime.ActorRandomizer,
            };
            IntrepidNetGuid.Write(writer, actor);

            FIntrepidNetworkGUID archetype = new()
            {
                ObjectId = runtime.ArchetypeNetGuid != 0 ? runtime.ArchetypeNetGuid : 0,
                ServerId = runtime.ArchetypeServerId,
                Randomizer = runtime.ArchetypeRandomizer,
            };
            IntrepidNetGuid.Write(writer, archetype);

            FIntrepidNetworkGUID level = new()
            {
                ObjectId = runtime.LevelNetGuid != 0 ? runtime.LevelNetGuid : 0,
                ServerId = runtime.LevelServerId,
                Randomizer = runtime.LevelRandomizer,
            };
            IntrepidNetGuid.Write(writer, level);

            writer.WriteBit(0); // hasLoc
            writer.WriteBit(0); // hasRot
            writer.WriteBit(0); // hasScale
            writer.WriteBit(0); // hasVel
        }

        /// <summary>[0][0] dynamic sub-object creation: 128-bit FIntrepidNetworkGUID (subInstance)
        /// + bStablyNamed=0 + bIsDynamic=0 + bHasPayload=0 (no class GUID inline; the instance's class
        /// is resolved from the inline export section). Pass hasRepLayout=true to emit the [1][0]
        /// bHasRepLayout bit (genuine Blk4 carries a RepLayout), though no payload follows regardless.
        /// Per IDA (sub_141E960) object refs are raw 128-bit GUIDs — a packed-SIP export index here
        /// desynced the client's 128-bit read and caused ContentBlockFail.</summary>
        private static void WriteSubObjectDynamic(Ue5BitWriter w, FIntrepidNetworkGUID instanceGuid, bool hasRepLayout)
        {
            w.WriteBit(hasRepLayout ? 1 : 0); // bHasRepLayout
            w.WriteBit(0); // bIsActor = 0
            IntrepidNetGuid.Write(w, instanceGuid); // sub-object reference = raw 128-bit GUID
            w.WriteBit(0); // bStablyNamed = 0
            w.WriteBit(0); // bIsDynamic = 0
            w.WriteBit(0); // bHasPayload = 0 (no payload)
        }

        /// <summary>[0][0] stably-named sub-object: 128-bit FIntrepidNetworkGUID (subInstance)
        /// + bStablyNamed=1. No payload field follows (the genuine PS root carries no sub-object payload).</summary>
        private static void WriteSubObjectStably(Ue5BitWriter w, FIntrepidNetworkGUID instanceGuid)
        {
            w.WriteBit(0); // bHasRepLayout = 0
            w.WriteBit(0); // bIsActor = 0
            IntrepidNetGuid.Write(w, instanceGuid); // sub-object reference = raw 128-bit GUID
            w.WriteBit(1); // bStablyNamed = 1
        }
    }
}
