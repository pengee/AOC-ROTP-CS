using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Ordered sequence of spawn bunch payloads for one player: PC spawn, Pawn spawn, PlayerState spawn, Name update.
/// Produced by PlayerPawnSplicer.Assemble() and consumed by NativeConnectSequencer.
/// </summary>
public sealed class PlayerPawnSequence
{
    // The PC spawn bunch bytes.
    public byte[] PcSpawn = Array.Empty<byte>();
    
    // The Pawn spawn bunch bytes.
    public byte[] PawnSpawn = Array.Empty<byte>();
    
    // The PlayerState spawn bunch bytes.
    public byte[] PlayerStateSpawn = Array.Empty<byte>();
    
    // The Name-update bunch bytes.
    public byte[] NameUpdate = Array.Empty<byte>();
    
    // The Possession bunch bytes (ClientRestart RPC + CIC + PC.PlayerState link).
    public byte[] Possession = Array.Empty<byte>();

    /// <summary>
    /// Return all bunches in the correct spawn order. The Possession bunch (chSeq
    /// PcChSequence+1 = 955 on the PC channel) must be emitted BEFORE the Name-update
    /// bunch (chSeq PcChSequence+2 = 956 on the same channel) so the PC channel's
    /// reliable sequence stays strictly increasing (954 → 955 → 956). Sending them in
    /// the wrong order makes the client drop the out-of-order Possession bunch — which
    /// is what raises the HUD — so the player falls back to a level spawn at V(0).
    /// </summary>
    /// <returns>A list of byte arrays in spawn order.</returns>
    public List<byte[]> AllBunches() => [PcSpawn, PawnSpawn, PlayerStateSpawn, Possession, NameUpdate];

    /// <summary>
    /// The minimal, proven-working spawn set that matches the C++ reference's
    /// <c>kDefaultBootstrapPlan</c> (<c>AOC_OPTION_C_MINIMAL=1</c>): only the
    /// PC ActorOpen, the Pawn ActorOpen, and the Possession (ClientRestart) bunch
    /// on the PC channel. The captured PC RepLayout tail, the PlayerState ActorOpen,
    /// and the Name-update bunch are NOT sent by the working C++ baseline and are
    /// omitted here by default. Set <c>AOC_SPAWN_MINIMAL=0</c> to emit the full
    /// 5-bunch sequence for comparison.
    /// </summary>
    /// <returns>The minimal ordered bunch list.</returns>
    public List<byte[]> SpawnBunches() => [PcSpawn, PawnSpawn, Possession];

    /// <summary>
    /// The verbatim spawn set: PC, Pawn, the generated PlayerState ActorOpen, and the
    /// Possession bunch. The captured PC payload + possession inner carry a forward
    /// reference to the captured session's PlayerState NetGUID (<c>10341532</c>) that is
    /// remapped to the minted <c>block.PlayerState</c> inside <c>AssembleVerbatim</c>, so
    /// the PlayerState ActorOpen MUST be emitted (with the same minted GUID) for the
    /// <c>ClientRestart</c> PC.PlayerState link to resolve and the HUD to raise.
    /// </summary>
    /// <returns>The ordered verbatim bunch list including PlayerState.</returns>
    public List<byte[]> VerbatimSpawnBunches() => [PcSpawn, PawnSpawn, PlayerStateSpawn, Possession];
}

/// <summary>
/// Assembles the full Session G bootstrap sequence for one player: PC spawn (with substituted GUIDs),
/// Pawn spawn, PlayerState spawn, and Name-update bunch. Remaps captured NetGUIDs to per-player minted block.
/// </summary>
public static class PlayerPawnSplicer
{
    /// <summary>
    /// Build the full Session G bootstrap sequence for one player. The captured
    /// RepLayout tails (PC / Pawn / PlayerState) are spliced verbatim where the
    /// property stream is not yet understood. Returns the ordered bunches;
    /// callers frame each into a game packet via GamePacketBuilder.
    /// </summary>
    public static PlayerPawnSequence Assemble(PlayerNetGuidBlock block, SpawnProfile profile, byte[]? pcTailBits = null, 
        int pcTailBitsCount = 0, byte[]? pawnTailBits = null, int pawnTailBitsCount = 0, byte[]? psTailBits = null, int psTailBitsCount = 0)
    {
        PlayerPawnSequence seq = new PlayerPawnSequence();

        // PC spawns first on its own channel (opens the channel).
        ulong pcObj = block.PlayerController;
        
        // The captured PC tail CREATES sub-objectS of the PC (GlobalGMCommands,
        // etc.) that reference the CAPTURED session's dynamic NetGUIDs (103415xx range).
        // When substituted to our safe-range GUIDs (16777300 + i*2) those sub-object
        // GUIDs are NOT assigned anywhere the client can resolve them, so the real
        // client drops the PC actor-open bunch. The proven-working C++ baseline
        // (world_bootstrap_plan.cpp AOC_OPTION_C_MINIMAL=1, pc_emitter.cpp default
        // tail_mode=0) sends the PC ActorOpen WITHOUT the tail. We match that by
        // default; set AOC_PC_TAIL_SPLICE=1 to re-enable the substituted tail (debug).
        byte[]? substPcTail = null;
        
        if (pcTailBits != null && pcTailBitsCount > 0 && PcTailSpliceEnabled())
        {
            substPcTail = SubstitutePcTailGuids(pcTailBits, pcTailBitsCount);
        }
        
        int substTailBits = substPcTail == null ? 0 : pcTailBitsCount;
        seq.PcSpawn = SpawnEmitters.BuildPcSpawn(pcObj, profile.ServerId, SpawnEmitters.RndFor(pcObj), profile, substPcTail, substTailBits);

        // Pawn opens on the next channel, references the same ServerId.
        seq.PawnSpawn = SpawnEmitters.BuildPawnSpawn(block, profile, pawnTailBits, pawnTailBitsCount);

        // PlayerState follows.
        seq.PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile, psTailBits, psTailBitsCount);

        // Name-update bunch on the PC channel (single-fragment delta).
        // TODO: V2 cmd_index is the observed 0x6A; live client acceptance TBD.
        // Name-update bunch on the PC channel (single-fragment delta). Sent AFTER
        // the possession bunch (chSeq 955) so a possible ContentBlockFail on this
        // V2 bunch cannot stall the reliable window and block possession (chSeq 956
        // vs the proven 955). The C++ proven config skips this entirely.
        seq.NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, profile.PcChSequence + 2, profile.CharacterName, 0x6A);

        // Possession bunch (ClientRestart RPC) — AOC requires this explicit RPC to
        // possess our pawn (raise HUD + use the pawn's actor-open location as spawn).
        seq.Possession = PossessionBunch.Build(profile, block);

        return seq;
    }

    /// <summary>
    /// Verbatim spawn assembly: emit the captured, known-good PC / Pawn / Possession
    /// bunches byte-for-byte (our generated bunch HEADER + the captured PAYLOAD bytes),
    /// so the actor-open parses on the real client exactly as the genuine server's
    /// capture did. The schema-driven generator (<c>SpawnEmitters</c> /
    /// <c>BuildPcSpawn</c> / <c>PossessionBunch.Build</c>) is preserved untouched for
    /// the eventual fully-generated path (<c>AOC_SPAWN_SOURCE=Generated</c>); this mode
    /// is the fastest route to in-game and keeps our per-player NetGUID block unused
    /// for the spawn (reconciled later when live replication is restored in Phase 2).
    /// </summary>
    public static PlayerPawnSequence AssembleVerbatim(string resourcesDir, SpawnProfile profile, PlayerNetGuidBlock block)
    {
        PlayerPawnSequence seq = new PlayerPawnSequence();

        byte[] pcPayload = File.ReadAllBytes(Path.Combine(resourcesDir, "captured_pc_spawn_reassembled.bin"));
        byte[] pawnPayload = File.ReadAllBytes(Path.Combine(resourcesDir, "captured_pawn_actor_open.bin"));
        byte[] possessionInner = File.ReadAllBytes(Path.Combine(resourcesDir, "captured_pc_tail_bytes.bin"));

        // The captured PC payload and possession inner both forward-reference the captured
        // session's PlayerState NetGUID (objLo=10341532, ServerId=60, rnd=1860730596). Remap
        // that exact GUID to our minted block.PlayerState so the generated PlayerStateSpawn
        // (same GUID) resolves the ClientRestart PC.PlayerState link. Surgical exact-match
        // (1 occurrence each) so the pawn GUID inside the possession is left untouched.
        ulong psObj = block.PlayerState;
        uint psRnd = SpawnEmitters.RndFor(psObj);
        SubstituteCapturedPsGuid(pcPayload, psObj, profile.ServerId, psRnd);
        SubstituteCapturedPsGuid(possessionInner, psObj, profile.ServerId, psRnd);

        seq.PcSpawn = WriteActorOpen(profile.PcChannel, profile.PcChSequence, pcPayload);
        seq.PawnSpawn = WriteActorOpen(profile.PcChannel + 1, profile.PcChSequence + 1, pawnPayload);
        seq.Possession = PossessionBunch.BuildVerbatim(profile, possessionInner);
        seq.PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile, null, 0);

        return seq;
    }

    /// <summary>
    /// Build a verbatim actor-open bunch: our generated bunch header (which the real
    /// client already accepts up to the property stream) followed by the captured
    /// payload bytes (export section + SerializeNewActor + RepLayout tail). hasPme is
    /// forced on because both the PC and Pawn captures carry a PackageMap export section.
    /// </summary>
    private static byte[] WriteActorOpen(uint channel, uint chSeq, byte[] payload)
    {
        EmitContext ctx = new EmitContext
        {
            Channel = channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsPartial = false,
            IsControl = true,
            BOpen = true,
            ExplicitHasPme = true,
            HasPmeValue = true,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102,
        };

        uint payloadBits = (uint)(payload.Length * 8);
        int padAct = ActorBuilder.ComputeByteAlignmentPad(ctx, payloadBits);
        uint paddedAct = payloadBits + (uint)padAct;
        Ue5BitWriter writer = new Ue5BitWriter(payload.Length + 64);
        ActorBuilder.WriteBunchHeader(writer, ctx, paddedAct);
        
        for (int i = 0; i < payloadBits; i++)
        {
            int bit = (payload[i >> 3] >> (i & 7)) & 1;
            writer.WriteBit(bit);
        }

        if (padAct > 0)
        {
            writer.WriteBits(0, padAct);
        }
        
        return writer.ToArray();
    }

    /// <summary>
    /// Whether to splice the (substituted) captured PC RepLayout tail into the PC
    /// ActorOpen. Default OFF — matches the proven-working C++ baseline
    /// (pc_emitter.cpp default <c>tail_mode=0</c>, no captured tail). Set the
    /// <c>AOC_PC_TAIL_SPLICE</c> environment variable to <c>1</c> to re-enable the
    /// substituted tail for A/B comparison against the minimal config.
    /// </summary>
    private static bool PcTailSpliceEnabled() => Environment.GetEnvironmentVariable("AOC_PC_TAIL_SPLICE") == "1";

    /// <summary>
    /// Remap the captured session's dynamic NetGUIDs inside the PC RepLayout tail to
    /// safe, non-colliding GUIDs. Per the C++ reference (substitute_pc_tail_guids.py,
    /// PM128.1), the captured tail creates sub-objectS of the PC (GlobalGMCommands,
    /// etc.). These must NOT be substituted onto our PlayerController/Pawn/PlayerState
    /// GUIDs — doing so collides the sub-object with the actor and the client rejects
    /// the whole PC channel ("Reassigning NetGUID 16777218 (was GlobalGMCommands...)").
    /// Instead, each captured sub-object GUID is given a unique GUID in an unregistered
    /// safe range (16777300 + i*2); the spliced sub-object content blocks create them
    /// there. FIntrepidNetworkGUID is a fixed 128-bit field (ObjLo, ObjHi, ServerId,
    /// Randomizer — 4× u32 LSB-first), so a bit-level overwrite is byte/bit-safe.
    /// Only ServerId==60 fields in the captured 103415xx range are touched; static
    /// archetype GUIDs are left alone. The outer PC/Pawn/PlayerState actor GUIDs are
    /// set by the emitter's SerializeNewActor (not in the tail), so they are unaffected.
    /// </summary>
    private static byte[] SubstitutePcTailGuids(byte[] tail, int bitCount)
    {
        byte[] result = (byte[])tail.Clone();
        const ulong safeBase = 16777300;   // unique per captured sub-object; no actor collision
        int i = 0;
        for (int off = 0; off + 128 <= bitCount; off++)
        {
            ulong obj = ReadU32Le(result, off) | ((ulong)ReadU32Le(result, off + 32) << 32);
            uint srv = ReadU32Le(result, off + 64);
            if (srv != 60) continue;
            if (obj < 10341500 || obj > 10341600) continue;

            ulong newId = safeBase + (ulong)(i * 2);
            uint newRnd = SpawnEmitters.RndFor(newId);
            WriteU32Le(result, off, (uint)(newId & 0xFFFFFFFFUL));
            WriteU32Le(result, off + 32, (uint)(newId >> 32));
            WriteU32Le(result, off + 64, 60);
            WriteU32Le(result, off + 96, newRnd);
            i++;
        }
        return result;
    }

    /// <summary>
    /// Remap the captured session's PlayerState NetGUID to our minted
    /// <c>block.PlayerState</c> inside a captured payload. The captured PC payload and
    /// possession inner both reference the PlayerState via the exact 128-bit GUID
    /// (objLo=10341532, ServerId=60, Randomizer=1860730596). This is a surgical
    /// byte/16-byte-window match so any other captured GUID (e.g. the pawn link in the
    /// possession bunch) is left untouched. FIntrepidNetworkGUID is fixed 128-bit
    /// (ObjLo, ObjHi, ServerId, Randomizer — 4× u32 LSB-first), so an in-place overwrite
    /// is byte-safe.
    /// </summary>
    private static void SubstituteCapturedPsGuid(byte[] data, ulong newObjId, uint newServerId, uint newRandomizer)
    {
        // Captured PlayerState GUID, LSB-first 16-byte window: objLo=10341532 (0x009DCC9C),
        // srv=60, rnd=1860730596 (0x6EE87EE4).
        byte[] captured = [0x9C, 0xCC, 0x9D, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3C, 0x00, 0x00, 0x00, 0xE4, 0x7E, 0xE8, 0x6E];
        byte[] replaced =
        [
            (byte)(newObjId & 0xFF), (byte)((newObjId >> 8) & 0xFF), (byte)((newObjId >> 16) & 0xFF), (byte)((newObjId >> 24) & 0xFF),
            (byte)((newObjId >> 32) & 0xFF), (byte)((newObjId >> 40) & 0xFF), (byte)((newObjId >> 48) & 0xFF), (byte)((newObjId >> 56) & 0xFF),
            (byte)(newServerId & 0xFF), (byte)((newServerId >> 8) & 0xFF), (byte)((newServerId >> 16) & 0xFF), (byte)((newServerId >> 24) & 0xFF),
            (byte)(newRandomizer & 0xFF), (byte)((newRandomizer >> 8) & 0xFF), (byte)((newRandomizer >> 16) & 0xFF), (byte)((newRandomizer >> 24) & 0xFF),
        ];

        for (int i = 0; i + 16 <= data.Length; i++)
        {
            bool match = true;
            
            for (int j = 0; j < 16; j++)
            {
                if (data[i + j] == captured[j]) { continue; }
                
                match = false; break;
            }
            
            if (!match) { continue; }

            for (int j = 0; j < 16; j++)
            {
                data[i + j] = replaced[j];
            }
        }
    }

    /// <summary>
    /// Read a 32-bit little-endian unsigned integer from the byte array at the given bit offset.
    /// </summary>
    /// <param name="b">The byte array.</param>
    /// <param name="bitOff">The starting bit offset (LSB-first).</param>
    /// <returns>The 32-bit value read from the array.</returns>
    private static uint ReadU32Le(byte[] b, int bitOff)
    {
        uint v = 0;
        for (int i = 0; i < 32; i++)
        {
            int bp = bitOff + i;
            if (((b[bp >> 3] >> (bp & 7)) & 1) != 0)
            {
                v |= (uint)1 << i;
            }
        }
        return v;
    }

    /// <summary>
    /// Write a 32-bit little-endian unsigned integer to the byte array at the given bit offset.
    /// </summary>
    /// <param name="b">The byte array to write to.</param>
    /// <param name="bitOff">The starting bit offset (LSB-first).</param>
    /// <param name="val">The 32-bit value to write.</param>
    private static void WriteU32Le(byte[] b, int bitOff, uint val)
    {
        for (int i = 0; i < 32; i++)
        {
            int bp = bitOff + i;
            
            if (((val >> i) & 1) != 0)
            {
                b[bp >> 3] |= (byte)(1 << (bp & 7));
            }
            else
            {
                b[bp >> 3] &= (byte)~(1 << (bp & 7));
            }
        }
    }
}
