// THE ch19 REGION-955 STRUCTURAL WRAPPER, GENERATIVE (G3c, r105, 2026-11-20) - the last
// captured emission on the live path (~2.3Kb after the morph block went generative at r104d).
//
// THE LAW (decoded 2026-11-20, three oracles):
//  * the TILE: Debugging/output/g3c_wrapper_tile.md (G3cRegionWrapperTriageTests) - the SNA
//    (487b) then 9 content blocks tiling the remaining 28,863 bits exactly;
//  * the LEAF NAMES: Debugging/output/v81b_walk_table_ch19_region.md (v81b_parse_ch19_region.py
//    over the r96 trace - the region's 10 HDR lines tot=29603 bracket the same stream);
//  * the WIDTHS: G3cWrapperLawTests (anchored solver; the ordinals are the walk-chain SIPs:
//    root [1,7,8,15,16], BaseCharacterInfo [3,4,5,6,8,61], CombatInfo [5,23] - 23 solves the
//    90b payload to uniqueness with bIsDead = the live-proven visit-5 bool).
//
// Emission (everything from OUR code + OUR session state; zero probe bytes on this path):
//   SNA      = actor/pawn-CDO-archetype/PersistentLevel triples + the spawn transform through
//              SpawnHeaderWriter.WriteSpawnTransformTail (the reader-mirrored codec - proven
//              bit-identical over the fixture window by G3cWrapperLawTests);
//   block 0  = [1][1][SIP] actor-root chain: [0][SIP1 u32 AuthServerID=0][SIP7 ReplicatedMovement
//              117b spawn-point constant][SIP8 RemoteRole 3b=1][SIP15 Owner = PC triple]
//              [SIP16 Role 3b=4 (ROLE_AutonomousProxy - semantically consistent)][SIP0];
//   block 1  = [1][0][BCI triple][stably][SIP] chain: [0][SIP3..6 = the appearance-instance
//              FGuid (the r94 alignment-rec2 pair, the same default-character constant)][SIP8
//              FString CharacterName = the profile's][SIP61 CurrentBreathingTime f32 30.0][SIP0];
//   block 2  = [1][0][Combat triple][stably][SIP 90] chain: [0][SIP5 bIsDead=false][SIP23
//              PrimaryClassId i64 (default-character constant)][SIP0];
//   blocks 3..7 = the five storage MARKER blocks [0][0][triple][stably=1][SIP 0] under the
//              SAME minted ids Ch19StorageExports registers (ContainerObj + RandomHash);
//   bind     = the ResourceStorage creation block (ResourceStorageBind.WriteCreationBlock);
//   block 8  = the morph block [1][0][Appearance triple][stably][SIP][the synthesized payload].
//
// Constants' epistemic status: same as r93's RootVisit1Value52 / r94's alignment records -
// default-character/session-point values re-asserted through our own writers, never copied
// from the probe at runtime. The SNA spawn point + ReplicatedMovement describe OUR fixed
// spawn point; a per-session spawn-position program would replace both from one source.
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class Ch19WrapperEmitter
{
    // The SNA statics: archetype = Default__PlayerPawn_C, level = PersistentLevel (both
    // sid=0 rnd=0, resolved from the client's own asset data / warm-up registration).
    public const ulong PawnArchetypeObj = 0x817231B97E0AE84BUL;
    public const ulong PersistentLevelObj = 0x0E42F6AFE6AC5E219UL;   // 0xE42F6AFE6AC5E219

    // THE SPAWN POINT (session constant - the point every run spawns the pawn at; decoded
    // from the fixture SNA by SpawnHeaderReader and re-emitted through the mirrored writer
    // bit-identically: G3cWrapperLawTests.Root_332b ... "SNA transform round-trip").
    public static readonly SpawnHeaderTransform SpawnTransform = new(
        new OptionalVector3(true, -777664.5, 616578.7, 15952.0),
        new OptionalVector3(true, 0.0, 90.911865234375, 0.0),
        new OptionalVector3(false, 0, 0, 0),
        new OptionalVector3(false, 0, 0, 0));

    // block-0 constants: the AuthServerID (0), the ReplicatedMovement spawn-point form
    // (117 bits, split 64+53), RemoteRole (3b = 1) and Role (3b = 4 = AutonomousProxy).
    public const uint RootAuthServerId = 0;
    public const ulong MovementLo = 0xD66986DAEB0675C0UL;
    public const ulong MovementHi = 0x01048300C2BA29UL;      // 53 bits
    public const int RemoteRole = 1;
    public const int Role = 4;

    // block-1 constants: the appearance-instance FGuid u32 parts (the same pair r94 canonized
    // as the Alignment default-record-2 instance guid) + CurrentBreathingTime = 30.0f.
    public static readonly uint[] AppearanceInstanceGuid = [0xD8B2FE19, 0x95FB4DF9, 0x9B1E3958, 0x6C2B2BD4];
    public const uint BreathingTimeRaw = 0x41F00000;         // f32 30.0

    // block-2 constants: bIsDead = false; PrimaryClassId (the CLASS-DISPLAY ROW - STATUS
    // 2026-10-12e tracked it as the raw LSB-first visit-23 i64; r139 D3.2 answered WHAT it
    // is: the design row key of the client's SEC44 class-display table - this constant is
    // the BARD row, the value the genuine capture rode for the Bard fixture. Per-profile
    // rows: World.ArchetypeProfile.PrimaryClassRowFor; Build's primaryClassId parameter
    // swaps the row, null = this constant = byte-identical pre-r139 emission).
    public const bool DefaultIsDead = false;
    public const ulong PrimaryClassId = 0x0000_62CEC20F_5679UL;

    // The captured-family constants the test oracle (BuildCaptureForm) uses.
    public const ulong CapturedActorObj = 10341538;
    public const uint CapturedRandomizer = 1860730596;

    /// <summary>The triple set the wrapper references (one place - the production factory and
    /// the capture-form oracle both fill this).</summary>
    public readonly record struct Triples(
        FIntrepidNetworkGUID Actor, FIntrepidNetworkGUID Owner,
        FIntrepidNetworkGUID Bci, FIntrepidNetworkGUID Combat,
        FIntrepidNetworkGUID[] Markers, FIntrepidNetworkGUID Appearance);

    /// <summary>The session triples; mirrors the fragA registration + ApplyGuidRemaps exactly
    /// (genStorage: the trio registers/mints under ContainerObj, the other two stay captured-form).</summary>
    public static Triples ForSession(PlayerNetGuidBlock block, bool genStorage)
    {
        FIntrepidNetworkGUID T(ulong obj) => new()
        {
            ObjectId = obj, ServerId = 60, Randomizer = SpawnEmitters.RandomHash(obj),
        };
        FIntrepidNetworkGUID Marker(ulong captured)
        {
            ulong reg = genStorage ? StoragePayloadEmitter.ContainerObj(block, captured) : captured;
            return new FIntrepidNetworkGUID
            {
                ObjectId = reg, ServerId = 60,
                Randomizer = genStorage && reg != captured ? SpawnEmitters.RandomHash(reg) : CapturedRandomizer,
            };
        }
        return new Triples(T(block.Pawn), T(block.PlayerController), T(block.BaseCharacterInfo),
            T(block.CombatComponent),
            [Marker(10341544), Marker(10341546), Marker(10341548), Marker(10341550), Marker(10341552)],
            T(block.Appearance));
    }

    /// <summary>The bit-exact-vs-probe oracle: the capture's own triples (the swap test calls
    /// this with name "RandomChar" + the rung-2 morph payload and demands the probe's bits).</summary>
    public static Triples ForCaptureForm()
    {
        FIntrepidNetworkGUID C(ulong obj) => new()
        {
            ObjectId = obj, ServerId = 60, Randomizer = CapturedRandomizer,
        };
        return new Triples(C(10341538), C(10341530), C(10341540), C(10341542),
            [C(10341544), C(10341546), C(10341548), C(10341550), C(10341552)], C(10341554));
    }

    /// <summary>Build the region-955 content (SNA + the 9 blocks). includeBind adds the
    /// ResourceStorage creation block after the five markers (the live emission; the
    /// capture-form swap oracle passes false to compare against the raw probe).
    /// r123 W5 THE WORLD CARRIER (D4.2 BASE BODY LAW): when bciRace/bciGender are passed
    /// (sequencer arms them only with AOC_BCI_IDENTITY_WORLD on + resolved values) block 1's
    /// BaseCharacterInfo chain extends ASCENDING between the name and breathing with
    /// [SIP raceOrdinal + 4b] [SIP genderOrdinal + 2b] - the IDENTICAL grammar of the proven
    /// r122h ch3-route chain (PawnV3BlockGenerator.WriteBciNameBlock) - landing on the BCI THE
    /// PAWN BINDS, inside the initial state that applies BEFORE the window-final init burst
    /// (r22/r23), where the appearance-component construction-time seed reads the mirror bytes
    /// (W1: the ONLY in-world write of Race/Gender is that seed; no OnRep ever re-pushes).
    /// Nulls = sparse skip = byte-identical to the pre-r123 emission (the genuine fixture
    /// carries neither ordinal - default-race pawn, UE skips CDO-default initial state).
    /// r139 D3.2 primaryClassId: the SEC44 class-display row block 2 replicates as
    /// CombatInfo's visit-23 i64 (the in-world class label's carrier); null = the captured
    /// BARD-row constant = byte-identical to every pre-r139 emission.</summary>
    public static byte[] Build(Triples g, string characterName, byte[] morphPayload, int morphPayloadBits,
        bool includeBind, out int contentBits, int? bciRace = null, int? bciGender = null,
        int raceOrdinal = 10, int genderOrdinal = 11, ulong? primaryClassId = null)
    {
        Ue5BitWriter w = new(4096);

        // ---- the SNA ----
        WriteGuid(w, g.Actor);
        WriteGuid(w, new FIntrepidNetworkGUID { ObjectId = PawnArchetypeObj, ServerId = 0, Randomizer = 0 });
        WriteGuid(w, new FIntrepidNetworkGUID { ObjectId = PersistentLevelObj, ServerId = 0, Randomizer = 0 });
        SpawnHeaderWriter.WriteSpawnTransformTail(w, SpawnTransform);

        // ---- block 0: the actor root ----
        {
            Ue5BitWriter p = new(512);
            p.WriteBit(0);                                   // chain flag
            p.WriteSip(1); p.WriteUInt32(RootAuthServerId);
            p.WriteSip(7); p.WriteBits(MovementLo, 64); p.WriteBits(MovementHi, 53);
            p.WriteSip(8); p.WriteBits((ulong)RemoteRole, 3);
            p.WriteSip(15); WriteGuid(p, g.Owner);
            p.WriteSip(16); p.WriteBits((ulong)Role, 3);
            p.WriteSip(0);
            w.WriteBit(1); w.WriteBit(1);                    // ActorRootRepLayout
            w.WriteSip((uint)p.BitPosition);
            w.WriteBitWindow(p.ToArray(), 0, (int)p.BitPosition);
        }

        // ---- block 1: BaseCharacterInfo (the name rides the profile) ----
        {
            Ue5BitWriter p = new(512);
            p.WriteBit(0);
            for (int i = 0; i < AppearanceInstanceGuid.Length; i++)
            {
                p.WriteSip(3u + (uint)i);                    // FGuid parts ride SIP ords 3,4,5,6
                p.WriteUInt32(AppearanceInstanceGuid[i]);
            }
            p.WriteSip(8);
            byte[] nameAscii = System.Text.Encoding.ASCII.GetBytes(characterName);
            p.WriteUInt32((uint)(nameAscii.Length + 1));     // FString incl NUL
            foreach (byte b in nameAscii) p.WriteBits(b, 8);
            p.WriteBits(0, 8);
            if (bciRace is { } rv)                           // r123 W5 WORLD CARRIER (D4.2): the
            {                                                // r122h law entries on the BOUND BCI -
                p.WriteSip((ulong)raceOrdinal);              // ascending, sparse, before SIP 61
                p.WriteBits((ulong)rv, 4);
            }
            if (bciGender is { } gv)
            {
                p.WriteSip((ulong)genderOrdinal);
                p.WriteBits((ulong)gv, 2);
            }
            p.WriteSip(61); p.WriteBits(BreathingTimeRaw, 32);
            p.WriteSip(0);
            WriteStablyNamed(w, g.Bci, p);
        }

        // ---- block 2: CombatInfo ----
        {
            Ue5BitWriter p = new(128);
            p.WriteBit(0);
            p.WriteSip(5); p.WriteBit(DefaultIsDead ? 1 : 0);
            // r139 D3.2: the class-display row rides per-profile (null = the captured Bard
            // constant = byte-identical; the chain caller passes ArchetypeProfile.Current's
            // row, and with AOC_ARCHETYPE_DRIVE off Current IS Bard, so default runs change
            // not one bit - and the in-world class label finally follows the Mage profile).
            p.WriteSip(23); p.WriteUInt64(primaryClassId ?? PrimaryClassId);
            p.WriteSip(0);
            WriteStablyNamed(w, g.Combat, p);
        }

        // ---- blocks 3..7: the five storage marker blocks (empty, stably) ----
        foreach (FIntrepidNetworkGUID m in g.Markers)
        {
            w.WriteBit(0); w.WriteBit(0);                    // DynamicSubObject
            WriteGuid(w, m);
            w.WriteBit(1);                                   // stably-named
            w.WriteSip(0);                                   // empty payload
        }

        // ---- the ResourceStorage bind creation block (after the markers) ----
        if (includeBind) ResourceStorageBind.WriteCreationBlock(w);

        // ---- block 8: the morph block (payload = MorphBlockSynthesizer.Build) ----
        WriteStablyNamed(w, g.Appearance, morphPayload, morphPayloadBits);

        contentBits = (int)w.BitPosition;
        return w.ToArray();
    }

    private static void WriteStablyNamed(Ue5BitWriter w, FIntrepidNetworkGUID sub, Ue5BitWriter payload)
        => WriteStablyNamed(w, sub, payload.ToArray(), (int)payload.BitPosition);

    private static void WriteStablyNamed(Ue5BitWriter w, FIntrepidNetworkGUID sub, byte[] payloadBits, int bits)
    {
        w.WriteBit(1); w.WriteBit(0);                        // StablyNamedSubObject
        WriteGuid(w, sub);
        w.WriteBit(1);                                       // stably-named
        w.WriteSip((uint)bits);
        w.WriteBitWindow(payloadBits, 0, bits);
    }

    private static void WriteGuid(Ue5BitWriter w, FIntrepidNetworkGUID g)
    {
        w.WriteUInt32((uint)(g.ObjectId & 0xFFFFFFFF));
        w.WriteUInt32((uint)(g.ObjectId >> 32));
        w.WriteUInt32(g.ServerId);
        w.WriteUInt32(g.Randomizer);
    }
}
