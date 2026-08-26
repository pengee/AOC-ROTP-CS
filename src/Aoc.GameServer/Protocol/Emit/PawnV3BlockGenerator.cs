using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Pawn ActorOpen bunch generator — PURE FIRST-PRINCIPLES (P2 rework, 2026-08-18).
    ///
    /// The wire STRUCTURE below is the genuine pawn ActorOpen topology, decoded bit-exact from
    /// the capture in <c>PawnSpawnTopologyTests</c> (9 V3 blocks, fixed per-block bit lengths,
    /// GUID stride pawn+{2,0,2,6,8,10,12,14,16}). That structure is part of the UE5/AoC wire
    /// grammar, NOT captured player data, so it is preserved verbatim.
    ///
    /// What is generated (never captured):
    ///  - The pawn actor GUID (minted per-player from the NetGUID block).
    ///  - The archetype/level GUIDs are WELL-KNOWN CLASS constants
    ///    (<c>SpawnEmitters.PawnClassArchetypeObj</c> / <c>PawnClassLevelObj</c>), resolved by
    ///    the client from its own package map — identical in kind to <c>PcArchetypeObj</c>/
    ///    <c>PcLevelObj</c>, not per-player fixtures.
    ///  - The spawn location (from <c>SpawnProfile</c>, quantized MAIN ÷10).
    ///  - Every value region the capture had populated (127-bit SNA residual, 64-bit S0 content
    ///    hash, per-player component param tails/payloads) is emitted as ZEROS of the SAME bit
    ///    length. Zero-length-preserving keeps the client's block walk aligned (the client reads
    ///    a default-valued / empty property stream for each sub-object, exactly as the PC emitter
    ///    does for its component sub-objects). Any non-default field the live client requires is a
    ///    P2.3b tuning step using SYNTHESIZED values, never captured bytes.
    ///
    /// This replaces the old <c>PawnSpawnTemplate</c> captured-constant blobs, satisfying the
    /// standing Option-2 no-captured-bytes rule for the live (synthetic) spawn path.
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

            // ── SNA via the shared, live-proven ActorBuilder path (2026-08-24) ──
            // The previous hand-rolled transform wrote a 296-bit region that does NOT match the
            // client grammar (sub_42618D0 / SpawnHeaderReader: loc MAIN + rot/scale/vel has-bits
            // = 84 bits total). ActorBuilder.WriteSerializeNewActor produces exactly that shape —
            // it is what the PC and PlayerState opens use, both of which the real client parsed.
            // Archetype/level MUST be the identities this bunch's export section binds
            // (PawnArchetypeObj + PcLevelObj — see BuildPawnExportEntries).
            ActorRuntime runtime = new()
            {
                ActorNetGuid = pawnObjId,
                ActorServerId = pawnServerId,
                ActorRandomizer = pawnRandomizer,
                ArchetypeNetGuid = SpawnEmitters.PawnArchetypeObj,
                LevelNetGuid = SpawnEmitters.PcLevelObj,
                SerializeLocation = true,
                QuantizeLocation = true,
                LocationScaledX = (int)Math.Round(profile.SpawnX * 10),
                LocationScaledY = (int)Math.Round(profile.SpawnY * 10),
                LocationScaledZ = (int)Math.Round(profile.SpawnZ * 10),
                LocationMaxBits = 24,
            };
            ActorBuilder.WriteSerializeNewActor(payload, runtime);

            // LEGACY BLOCK STREAM DISABLED (2026-08-24 live recalibration): the residual(127)+
            // S0-stable-first+9-block topology predates the genuine-capture corrections
            // (root-first opens, no SNA residual, tail=0 on non-PC channels) and was never
            // client-validated. P3-minimal emit = exports+SNA, exactly the shape proven on the
            // PC and PlayerState channels. The six component chains in the export section already
            // bind the sub-object identities for the P4 root-first RepLayout restructure.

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
                Randomizer = SpawnEmitters.RndFor(objectId),
            };

            FIntrepidNetworkGUID plus0 = Slot(block.Pawn);                    // +0: the pawn itself (B2 self-ref)
            FIntrepidNetworkGUID plus2 = Slot(block.PlayerState);             // +2: unknown-role sub-object (B1, B3)
            FIntrepidNetworkGUID plus6 = Slot(block.AlignmentComponent);      // +6 AlignmentComponent (B4)
            FIntrepidNetworkGUID plus8 = Slot(block.InteractInfo);            // +8 InteractInfo (B5, stably)
            FIntrepidNetworkGUID plus10 = Slot(block.BaseCharacterInfo);      // +10 BaseCharacterInfo (B6)
            FIntrepidNetworkGUID plus12 = Slot(block.CombatComponent);        // +12 CombatInfo (B7, stably)
            FIntrepidNetworkGUID plus14 = Slot(block.AbilityComponent);       // +14 AbilityComponent (B8)
            FIntrepidNetworkGUID plus16 = Slot(block.StatsComponent);         // +16 StatsComponent (B9, stably)

            // B1 [0][0] guid(actor+2) tail 17b
            WriteGuidBlock(w, 0, plus2, B1TailBits);
            // B2 [0][0] guid(actor+0) tail 6b
            WriteGuidBlock(w, 0, plus0, B2TailBits);
            // B3 [0][0] guid(actor+2) tail 76b
            WriteGuidBlock(w, 0, plus2, B3TailBits);
            // B4 [1][0] guid(actor+6) pre 378b + 168b param (ZERO)
            WriteGuidBlockWithParam(w, 1, plus6, B4PreBits, B4ParamBits);
            // B5 [1][0] guid(actor+8) stably: SIP(153) + 153b (ZERO)
            WriteGuidBlock(w, 1, plus8, 0);
            WriteStablyTail(w, B5PayloadBits);
            // B6 [1][0] guid(actor+10) pre 26b + 150b param + 82b post (ZERO)
            WriteGuidBlockWithParam(w, 1, plus10, B6PreBits, B6ParamBits, B6PostBits);
            // B7 [1][0] guid(actor+12) stably: SIP(18) + 18b (ZERO)
            WriteGuidBlock(w, 1, plus12, 0);
            WriteStablyTail(w, B7PayloadConstBits);
            // B8 [1][0] guid(actor+14) tail 219b (ZERO)
            WriteGuidBlock(w, 1, plus14, B8TailBits);
            // B9 [0][0] guid(actor+16) stably: SIP(1563) + 1563b (ZERO, closes stream)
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
            w.WriteBit(0); // bIsActor = 0 (sub-object block)
            IntrepidNetGuid.Write(w, guid);
            if (tailBits > 0) WriteZeros(w, tailBits);
        }

        private static void WriteGuidBlockWithParam(Ue5BitWriter w, int hasRep, FIntrepidNetworkGUID guid, int preBits, int paramBits, int postBits = 0)
        {
            WriteGuidBlock(w, hasRep, guid, preBits);
            if (paramBits > 0) WriteZeros(w, paramBits);
            if (postBits > 0) WriteZeros(w, postBits);
        }

        private static void WriteStablyTail(Ue5BitWriter w, int payloadBits)
        {
            w.WriteBit(1); // bStablyNamed
            w.WriteSip((ulong)payloadBits);
            if (payloadBits > 0) WriteZeros(w, payloadBits);
        }

        private static void WriteZeros(Ue5BitWriter w, int bitCount)
        {
            for (int i = 0; i < bitCount; i++) w.WriteBit(0);
        }
    }
}
