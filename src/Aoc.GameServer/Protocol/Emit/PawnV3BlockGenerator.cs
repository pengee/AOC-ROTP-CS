using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Pawn ActorOpen bunch generator, rebuilt (2026-08-15) on the capture-derived true
/// structure (<see cref="PawnSpawnTemplate"/>). The old synthetic block sequence
/// (deleted-0xEE block, +10..+15 components, placeholder class GUIDs, 88-zero-bit
/// actor-root, phantom post-V3 4x object-ref stream) is retired — none of it exists in
/// the real capture; the "post-V3 root property stream" reading of this fixture was a
/// misparse (see PawnSpawnTopologyTests).
///
/// Export-stripped frame: with <paramref name="includeExports"/> = false the payload
/// starts at the SNA actor GUID (bit 0), exactly matching the reassembled capture
/// fixtures (captured_pawn_spawn_reassembled_chNN.bin) for BitDiff comparison. The
/// production path keeps its export section.
/// </summary>
public static class PawnV3BlockGenerator
{
    public static byte[] Build(ulong pawnObjId, uint pawnServerId, uint pawnRandomizer, SpawnProfile profile, PlayerNetGuidBlock block, out int payloadBits, bool includeExports = true, PawnSpawnTemplate.Profile? captureProfile = null, PawnSpawnTemplate.Family? family = null)
    {
        PawnSpawnTemplate.Family fam = family ?? PawnSpawnTemplate.Family.Standard619;
        PawnSpawnTemplate.Profile cp = captureProfile ?? new PawnSpawnTemplate.Profile(
            (long)Math.Round(profile.SpawnX * 10),
            (long)Math.Round(profile.SpawnY * 10),
            (long)Math.Round(profile.SpawnZ * 10),
            0,
            PawnSpawnTemplate.FromHex("055807"),
            PawnSpawnTemplate.Profile.Ch78.Residual,
            PawnSpawnTemplate.Profile.Ch78.B4Param,
            PawnSpawnTemplate.Profile.Ch78.B6Param);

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

        // ── SNA: actor GUID (per-player) + archetype/level GUIDs (class constants) ──
        IntrepidNetGuid.Write(payload, new FIntrepidNetworkGUID
        {
            ObjectId = pawnObjId,
            ServerId = pawnServerId,
            Randomizer = pawnRandomizer,
        });
        IntrepidNetGuid.Write(payload, new FIntrepidNetworkGUID { ObjectId = PawnSpawnTemplate.ArchetypeObj });
        IntrepidNetGuid.Write(payload, new FIntrepidNetworkGUID { ObjectId = PawnSpawnTemplate.LevelObj });

        // ── transform + 127-bit SNA-caller residual ──
        PawnSpawnTemplate.WriteTransform(payload, cp);
        PawnSpawnTemplate.WriteBlob(payload, cp.Residual, fam.ResidualBits);

        // ── S0: [1][0] + per-player 64-bit content hash + const tail ──
        payload.WriteBit(1);   // bHasRepLayout
        payload.WriteBit(0);   // bIsActor = 0
        payload.WriteBits(cp.Hash64, 64);
        PawnSpawnTemplate.WriteBlob(payload, PawnSpawnTemplate.S0Tail, 8);

        // ── nine GUID-bearing blocks (capture deltas -> emulator block slots) ──
        WriteBlocks(payload, profile, block, cp, fam);

        payloadBits = payload.BitPosition;
        return payload.ToArray();
    }

    /// <summary>
    /// The nine sub-object blocks. Real capture GUID offsets from the pawn ObjectId map
    /// to emulator PlayerNetGuidBlock slots by offset role: +0 = pawn itself (self
    /// reference), +2 = unknown-role sub-object (appears twice — mapped to PlayerState),
    /// +6..+16 = the six components in stride order.
    /// </summary>
    private static void WriteBlocks(Ue5BitWriter w, SpawnProfile profile, PlayerNetGuidBlock block, PawnSpawnTemplate.Profile cp, PawnSpawnTemplate.Family fam)
    {
        FIntrepidNetworkGUID Slot(ulong objectId) => new()
        {
            ObjectId = objectId,
            ServerId = profile.ServerId,
            Randomizer = SpawnEmitters.RndFor(objectId),
        };

        // Slot mapping is NAME-aligned with the real capture offsets (per the export
        // table, 2026-08-16): pawn+6=Alignment, +8=InteractInfo, +10=BaseCharacterInfo,
        // +12=CombatInfo, +14=AbilityComponent, +16=StatsComponent. The emulator block's
        // slot VALUES are its own; the remap/gate keep both sides consistent by value.
        FIntrepidNetworkGUID plus0 = Slot(block.Pawn);                    // +0: the pawn itself (SNA + B2 self-ref)
        FIntrepidNetworkGUID plus2 = Slot(block.PlayerState);             // +2: unknown role (B1, B3; not exported)
        FIntrepidNetworkGUID plus6 = Slot(block.AlignmentComponent);      // +6 AlignmentComponent (B4)
        FIntrepidNetworkGUID plus8 = Slot(block.InteractInfo);            // +8 InteractInfo (B5, stably 153b)
        FIntrepidNetworkGUID plus10 = Slot(block.BaseCharacterInfo);      // +10 BaseCharacterInfo (B6)
        FIntrepidNetworkGUID plus12 = Slot(block.CombatComponent);        // +12 CombatInfo (B7, stably 18b)
        FIntrepidNetworkGUID plus14 = Slot(block.AbilityComponent);       // +14 AbilityComponent (B8)
        FIntrepidNetworkGUID plus16 = Slot(block.StatsComponent);         // +16 StatsComponent (B9, stably 1563b — closes stream)

        // B1 [0][0] guid(actor+2) tail 17b
        PawnSpawnTemplate.WriteGuidBlock(w, 0, plus2, PawnSpawnTemplate.B1Tail, 17);
        // B2 [0][0] guid(actor+0) tail 6b
        PawnSpawnTemplate.WriteGuidBlock(w, 0, plus0, PawnSpawnTemplate.B2Tail, 6);
        // B3 [0][0] guid(actor+2) tail: pre-const + (variant-only) 18b per-player + post-const
        PawnSpawnTemplate.WriteGuidBlock(w, 0, plus2, fam.B3Pre, fam.B3PreBits);
        if (fam.B3ParamBits > 0 && cp.B3Param is not null)
            PawnSpawnTemplate.WriteBlob(w, cp.B3Param, fam.B3ParamBits);
        if (fam.B3PostBits > 0)
            PawnSpawnTemplate.WriteBlob(w, fam.B3Post, fam.B3PostBits);
        // B4 [1][0] guid(actor+6) pre 378b + per-player 168b
        WriteGuidBlockWithParam(w, 1, plus6, PawnSpawnTemplate.B4Pre, 378, cp.B4Param, 168, null, 0);
        // B5 [1][0] guid(actor+8) stably: SIP(153) + 153b const payload
        PawnSpawnTemplate.WriteGuidBlock(w, 1, plus8, null, 0);
        PawnSpawnTemplate.WriteStablyTail(w, PawnSpawnTemplate.B5PayloadBits, fam.B5Payload);
        // B6 [1][0] guid(actor+10) pre 26b + per-player 150b + post 82b
        WriteGuidBlockWithParam(w, 1, plus10, fam.B6Pre, fam.B6PreBits, cp.B6Param, fam.B6ParamBits, fam.B6Post, fam.B6PostBits);
        // B7 [1][0] guid(actor+12) stably: SIP(18) + 18b const payload
        PawnSpawnTemplate.WriteGuidBlock(w, 1, plus12, null, 0);
        PawnSpawnTemplate.WriteStablyTail(w, PawnSpawnTemplate.B7PayloadBits, PawnSpawnTemplate.B7Payload);
        // B8 [1][0] guid(actor+14) tail 219b
        PawnSpawnTemplate.WriteGuidBlock(w, 1, plus14, PawnSpawnTemplate.B8Tail, 219);
        // B9 [0][0] guid(actor+16) stably: SIP(1563) + 1563b const payload (stream end)
        PawnSpawnTemplate.WriteGuidBlock(w, 0, plus16, null, 0);
        PawnSpawnTemplate.WriteStablyTail(w, PawnSpawnTemplate.B9PayloadBits, fam.B9Payload);
    }

    /// <summary>Block with a per-player param region between const regions of its tail.</summary>
    private static void WriteGuidBlockWithParam(Ue5BitWriter w, int hasRep, FIntrepidNetworkGUID guid,
        byte[] preConst, int preBits, byte[] param, int paramBits, byte[]? postConst, int postBits)
    {
        PawnSpawnTemplate.WriteGuidBlock(w, hasRep, guid, preConst, preBits);
        PawnSpawnTemplate.WriteBlob(w, param, paramBits);
        if (postConst is not null && postBits > 0)
        {
            PawnSpawnTemplate.WriteBlob(w, postConst, postBits);
        }
    }
}