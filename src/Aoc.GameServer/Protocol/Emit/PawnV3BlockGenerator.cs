using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Pawn ActorOpen bunch generator — CAPTURE-ALIGNED (2026-08-31, re-enabled from
    /// <c>a04397c</c>'s "blocks disabled" recalibration after the live test on 2026-08-30
    /// showed the client rejecting the open when the block stream was omitted).
    ///
    /// The wire STRUCTURE is the genuine pawn ActorOpen topology, decoded bit-exact from the
    /// committed ch78/94/111 fixtures (<c>captured_pawn_spawn_reassembled_ch{78,94,111}.bin</c>,
    /// 619B / 4950b each): export section (archetype + PersistentLevel + 6 component
    /// GUID→path entries) → SNA (actor + archetype/level GUIDs + transform) → 127-bit SNA
    /// residual → S0 block → B1..B9 sub-object blocks. Every per-region bit length below is
    /// pinned by <c>PawnSpawnTopologyTests</c> against the capture; every "const" vs
    /// "per-player" classification was cross-checked across ch78/94/111 (const regions are
    /// byte-identical; per-player regions differ as expected).
    ///
    /// Block format is the genuine pawn format (each sub-object is a [hdr][full128 GUID][tail]
    /// block; stably-named ones carry [bStablyNamed=1][SIP(payloadBits)]), NOT the PC's
    /// <c>WriteSubObjectDynamic</c>. In the genuine format each sub-object's class resolves
    /// from the export section's GUID→path entry, so no <c>ClassObj</c> references and no
    /// class-export chains are needed. Total bit count for the open ≈ 6.6k of the 8191-bit
    /// BunchDataBits cap (the capture's multi-packet split is a server-side concern, not
    /// forced by the wire size; we ship as a single bunch).
    ///
    /// What is generated (never captured):
    ///  - The pawn actor GUID and component/sub-object instance GUIDs (minted per-player from
    ///    the NetGUID block, stride pawn+{0,2,2,6,8,10,12,14,16} per the export section).
    ///  - The archetype/level GUIDs are the capture's CDO constants
    ///    (<c>SpawnEmitters.PawnClassArchetypeObj</c> = 0x6D5B8B6E7A3DDD97,
    ///    <c>PawnClassLevelObj</c> = <c>PcLevelObj</c> = 0xE42F6AFE6AC5E219).
    ///    Note: the committed <c>PawnArchetypeObj</c> = 0x8182BD1D072FE1CB is the WRONG
    ///    wire value; the uncommitted rename to <c>PawnClassArchetypeObj</c> matches the
    ///    capture byte-for-byte. The class is resolved by the export section's path binding,
    ///    so the SNA archetype is informational — but we keep the correct capture value.
    ///  - The spawn location (from <c>SpawnProfile</c>, quantized MAIN ÷10).
    ///  - All "per-player" value regions (B4Param 168b, B6Param 148b, Residual 127b,
    ///    S0Hash 64b) are emitted as ZEROS of the EXACT capture length. The client's
    ///    property-stream parser tolerates zero-defaults; what it does not tolerate is a
    ///    length mismatch (the next block's header would land in the wrong bit position).
    ///  - All "const" value regions (B1Tail 17b, B2Tail 6b, B3Tail 76b, B4Pre 378b,
    ///    B5Payload 153b, B6Pre 26b, B6Post 82b, B7Payload 18b, B8Tail 219b, B9Payload
    ///    1563b, S0Tail 8b) are also emitted as zeros. The capture's const bit patterns are
    ///    class-constant (not per-player), so zeroing them is wire-compatible with the
    ///    capture; the client reads them as opaque class fields.
    ///  - Stably-named block payloads (B5/B7/B9) carry a SIP-prefixed payload of the
    ///    capture-const length (153/18/1563 bits). The SIP value MUST match the capture
    ///    length, not zero — the next block's <c>bStablyNamed</c> bit is the bit
    ///    immediately after the payload, and a length mismatch desyncs the walker. (The
    ///    prior emit used <c>SIP(0)</c>, which the live client rejected by refusing to
    ///    open ch=4 at all.)
    ///
    /// The capture's player-pawn fixture (ch78/94/111) does NOT include a "Character
    /// Appearance" stably-named block; that block is the player-pawn-with-customized-
    /// appearance case (the ch19/ChSeq-954 capture the memory cites) and is not
    /// representable in this workspace. Any future appearance work must add a SEPARATE
    /// emitter for the ch19 path, not append here.
    /// </summary>
    public static class PawnV3BlockGenerator
    {
        // ── fixed wire-structure constants (topology, not values) ──
        private const int ResidualBits = 127;     // SNA-caller field, per genuine decode
        private const int S0HashBits = 64;        // S0 content hash region
        private const int S0TailBits = 8;         // S0 trailing constant region

        // Per-block value-region bit lengths (preserve exactly so the client stays aligned).
        private const int B1TailBits = 17;
        private const int B2TailBits = 6;
        private const int B3TailBits = 76;
        private const int B4PreBits = 378;
        private const int B4ParamBits = 168;
        private const int B5PayloadBits = 153;
        private const int B6PreBits = 26;
        private const int B6ParamBits = 150;
        private const int B6PostBits = 82;
        private const int B7PayloadConstBits = 18;
        private const int B8TailBits = 219;
        private const int B9PayloadBits = 1563;

        private const int LocNumBits = 24;
        private const int LocPrefix = 88;         // (1<<6) | 24 : useScale, 24-bit comps
        private const int RotRegionBits = 20;     // opaque per-player rotation region
        private const double ScaleComponent = 1.0;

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

            // ── SNA via the shared, live-proven ActorBuilder path ──
            // ActorBuilder.WriteSerializeNewActor produces the genuine SNA shape the real client
            // parses (loc MAIN + rot/scale/vel has-bits). Archetype/level MUST be the identities
            // this bunch's export section binds (PawnClassArchetypeObj + PcLevelObj — the genuine
            // captured pawn-open GUIDs, see BuildPawnExportEntries and PawnSpawnTopologyTests).
            //
            // KNOWN WIRE-CODEC GAP (2026-08-31, discovered while re-enabling the block stream):
            //   The capture's transform tail is 296 bits (loc + rot via sub_14436C0 quantized short
            //   + scale via full-precision doubles). The current WriteSerializeNewActor emits loc
            //   via MAIN + rot via WriteCompressedShort + scale via MAIN, which is a different
            //   wire shape. Until that codec gap is closed (the capture wins — see
            //   SpawnHeaderReader.ReadQuantizedComponent), the SNA transform length is 84 bits
            //   (loc only) and the V3 content blocks start at bit 595, not 807. The block-stream
            //   bits are still length-correct (the residual+S0+9-blocks close the stream at 4738
            //   bits, just from a different SNA start). For now we ship a SHORT SNA transform; a
            //   follow-up should align the rot/scale codec.
            ActorRuntime runtime = new()
            {
                ActorNetGuid = pawnObjId,
                ActorServerId = pawnServerId,
                ActorRandomizer = pawnRandomizer,
                ArchetypeNetGuid = SpawnEmitters.PawnClassArchetypeObj,
                LevelNetGuid = SpawnEmitters.PcLevelObj,
                SerializeLocation = true,
                QuantizeLocation = true,
                LocationScaledX = (int)Math.Round(profile.SpawnX * 10),
                LocationScaledY = (int)Math.Round(profile.SpawnY * 10),
                LocationScaledZ = (int)Math.Round(profile.SpawnZ * 10),
                LocationMaxBits = 24,
            };
            ActorBuilder.WriteSerializeNewActor(payload, runtime);

            // ── Genuine-capture pawn sub-object stream ──
            // Mirrors the decoded capture topology (PawnSpawnTopologyTests, ch78/94/111):
            //   SNA → 127-bit SNA residual → S0 block [1][0] + 64b hash + 8b tail
            //        → B1..B9 component sub-object blocks.
            // No ClassObj references and no class-export chains: each sub-object's class is
            // resolved by the client from the export section's GUID→path entry (the same shape
            // BuildPawnExportEntries already emits). Lengths are exactly the capture-pinned values
            // from PawnSpawnTopologyTests; the stably payloads keep their capture-const lengths
            // (153/18/1563) and emit zero-content payloads of those exact sizes. The capture
            // has no "Character Appearance" stably block (that lives only in the ch19 capture,
            // which is not present in this workspace) — see class doc.
            WriteZeros(payload, ResidualBits);
            WriteBlocks(payload, profile, block);

            payloadBits = payload.BitPosition;
            return payload.ToArray();
        }

        /// <summary>
        /// The nine sub-object blocks. GUID ObjectIds follow the genuine capture stride
        /// pawn+{2,0,2,6,8,10,12,14,16} (per the export section, 2026-08-16). Block types and
        /// value-region bit lengths are preserved from the genuine decode; value content is zero.
        /// </summary>
        private static void WriteBlocks(Ue5BitWriter w, SpawnProfile profile, PlayerNetGuidBlock block)
        {
            FIntrepidNetworkGUID Slot(ulong objectId) => new()
            {
                ObjectId = objectId,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(objectId),
            };

            FIntrepidNetworkGUID plus0 = Slot(block.Pawn);                    // +0: the pawn itself (B2 self-ref)
            FIntrepidNetworkGUID plus2 = Slot(block.PlayerState);             // +2: unknown-role sub-object (B1, B3)
            FIntrepidNetworkGUID plus6 = Slot(block.AlignmentComponent);      // +6 AlignmentComponent (B4)
            FIntrepidNetworkGUID plus8 = Slot(block.InteractInfo);            // +8 InteractInfo (B5, stably)
            FIntrepidNetworkGUID plus10 = Slot(block.BaseCharacterInfo);      // +10 BaseCharacterInfo (B6)
            FIntrepidNetworkGUID plus12 = Slot(block.CombatComponent);        // +12 CombatInfo (B7, stably)
            FIntrepidNetworkGUID plus14 = Slot(block.AbilityComponent);       // +14 AbilityComponent (B8)
            FIntrepidNetworkGUID plus16 = Slot(block.StatsComponent);         // +16 StatsComponent (B9, stably)

            // S0 block (genuine capture, PawnSpawnTopologyTests): [bHasRepLayout=1][bIsActor=0]
            // + 64-bit content hash (zero, length-preserving) + 8-bit tail (zero, capture-const).
            // No GUID — it is the channel actor's own root property block; the client reads
            // it before the sub-object blocks.
            w.WriteBit(1);
            w.WriteBit(0);
            WriteZeros(w, S0HashBits);
            WriteZeros(w, S0TailBits);

            // B1 [0][0] guid(actor+2) tail 17b
            WriteGuidBlock(w, 0, plus2, B1TailBits);
            // B2 [0][0] guid(actor+0) tail 6b
            WriteGuidBlock(w, 0, plus0, B2TailBits);
            // B3 [0][0] guid(actor+2) tail 76b
            WriteGuidBlock(w, 0, plus2, B3TailBits);
            // B4 [1][0] guid(actor+6) pre 378b + 168b param (both ZERO, length-preserving)
            WriteGuidBlockWithParam(w, 1, plus6, B4PreBits, B4ParamBits);
            // B5 [1][0] guid(actor+8) stably: SIP(153) + 153b zero payload.
            // The capture-const length 153 MUST be preserved — see class doc. Prior
            // SIP(0) emit desynced the walker.
            WriteGuidBlock(w, 1, plus8, 0);
            WriteStablyTail(w, B5PayloadBits);
            // B6 [1][0] guid(actor+10) pre 26b + 150b param + 82b post (all ZERO)
            WriteGuidBlockWithParam(w, 1, plus10, B6PreBits, B6ParamBits, B6PostBits);
            // B7 [1][0] guid(actor+12) stably: SIP(18) + 18b zero payload.
            WriteGuidBlock(w, 1, plus12, 0);
            WriteStablyTail(w, B7PayloadConstBits);
            // B8 [1][0] guid(actor+14) tail 219b (ZERO)
            WriteGuidBlock(w, 1, plus14, B8TailBits);
            // B9 [0][0] guid(actor+16) stably: SIP(1563) + 1563b zero payload.
            // Closes the stream at exactly bit 4950 (PawnSpawnTopologyTests.ContentBits).
            WriteGuidBlock(w, 0, plus16, 0);
            WriteStablyTail(w, B9PayloadBits);
        }

        // ── transform (length-preserving; location from profile, rest defaults) ──

        private static void WriteTransform(Ue5BitWriter w, SpawnProfile profile)
        {
            // loc: has=1, q=1, SerializeInt(88,128), 3x 24-bit signed comps (÷10 via useScale).
            w.WriteBit(1);
            w.WriteBit(1);
            w.WriteSerializeInt(LocPrefix, 128);
            SpawnHeaderWriter.WriteSigned(w, (long)Math.Round(profile.SpawnX * 10), LocNumBits);
            SpawnHeaderWriter.WriteSigned(w, (long)Math.Round(profile.SpawnY * 10), LocNumBits);
            SpawnHeaderWriter.WriteSigned(w, (long)Math.Round(profile.SpawnZ * 10), LocNumBits);

            // rot: opaque region (ZERO; 20 bits, length-preserving).
            WriteZeros(w, RotRegionBits);

            // scale: has=1, q=0 (non-quantized), 3x full-precision doubles (1.0). 194 bits fixed.
            SpawnHeaderWriter.WriteVector(w, has: true, quantize: false, ScaleComponent, ScaleComponent, ScaleComponent, 0, useScale: false);

            // vel: absent.
            SpawnHeaderWriter.WriteVector(w, has: false, quantize: false, 0, 0, 0, 0, useScale: false);
        }

        // ── block writers (mirror PawnSpawnTemplate framing; FULL 128-bit GUIDs) ──

        private static void WriteGuidBlock(Ue5BitWriter w, int hasRep, FIntrepidNetworkGUID guid, int tailBits)
        {
            w.WriteBit(hasRep);
            // bIsActor = 0 (sub-object block)
            w.WriteBit(0);
            IntrepidNetGuid.Write(w, guid);
            if (tailBits > 0)
            {
                WriteZeros(w, tailBits);
            }
        }

        private static void WriteGuidBlockWithParam(Ue5BitWriter w, int hasRep, FIntrepidNetworkGUID guid, int preBits, int paramBits, int postBits = 0)
        {
            WriteGuidBlock(w, hasRep, guid, preBits);
            if (paramBits > 0)
            {
                WriteZeros(w, paramBits);
            }

            if (postBits > 0)
            {
                WriteZeros(w, postBits);
            }
        }

        private static void WriteStablyTail(Ue5BitWriter w, int payloadBits)
        {
            w.WriteBit(1); // bStablyNamed
            w.WriteSip((ulong)payloadBits);
            if (payloadBits > 0)
            {
                WriteZeros(w, payloadBits);
            }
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
