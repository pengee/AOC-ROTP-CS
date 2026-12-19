// P5 (r98->r99, 2026-11-16) - the generative ch6 GameState ActorRootRepLayout block
// (docs/archive/PLAN - Generative Emission Conversion.md, G4 item 4 / P5).
//
// The captured ch6 join window (GameStateChainRegionProbe, 127,314b) = exports trio
// [0,3473) + SNA [3473,3861) + ONE ActorRootRepLayout block [3861,127314)
// (bHasRepLayout=1 bIsActor=1, SIP 123,427, exact flush). Its payload is the FRepLayout
// walk chain, same family as the ch19 actor-root block (ComponentChainEmitter.
// WritePawnRootBlock, r93-verified): [flag 0][SIP wire-ordinal][typed value]...[SIP 0]
// (flag ONLY at chain start; inter-entry framing is the self-delimiting SIP).
//
// R99 HEAD INCREMENT (P5-i5). The r98 sparse twin (GameTimeScalar only) LOST the live A/B:
// the client entered a broken world (environment missing, pawn without mesh, UI disabled)
// while the window completed cleanly - world entry is CONTENT-dependent, not completion-only.
// The v81b ch6 anchor table (Debugging/v81b_parse_ch6.py -> output/v81b_ch6_walk_table.md +
// p5_ch6_head_verify2.py) decoded the omitted head: the chain starts with the ENGINE-STATE
// properties - without them the client GameState sits at Role/RemoteRole = unset,
// bReplicatedHasBegunPlay = false and has no world clock, so the BeginPlay-gated activation
// (HUD, mesh finalization, environment streaming) never completes.
//
// THE WIRE ORDINALS ARE THE ANNOUNCED c-CHAIN (r136 law, docs/wire/ReplicationGrammar.md 2.10:
// each CNTB c = the ordinal of the NEXT visit, c=0 terminates; the head's first ordinal is the
// root WALK exp - the old "CNTB idx+1" phrasing coincided here but is NOT the law, see 2.10;
// the LEAF cmd low-16 is garbage in this archive). The head chain values 1,8,16,19,
// 21,23,28,30,33 match the SIP reads at the LEAF-derived boundaries exactly (v81b_ord_map_ch6.py
// re-validates 124/127 announced ords vs the capture SIPs). The head map
// (Debugging/p5_ch6_head_roundtrip.py re-encodes the capture head through the Ue5BitWriter
// semantics with ZERO diff through bit 360; the production deviation is the RWTSD slot only):
//
//   ord 1  AuthServerIDReplicated        u32 32b  = 0                  (no online id - ours unset)
//   ord 8  RemoteRole                    3b       = 1                  (ROLE_SimulatedProxy)
//   ord 16 Role                          3b       = 4                  (AOC ERole constant - NOT the
//                                                                      stock ROLE_Authority=3; capture
//                                                                      writes 4 for the client-authority view)
//   ord 19 GameMode (ObjectPtr)          triple   = 0xF417B1429E1749E1|0|0 = the AoCGameModeBaseBP_C
//                                                                      static CDO - already exported by
//                                                                      our export trio (same id, r98)
//   ord 21 bReplicatedHasBegunPlay       1b       = 1
//   ord 23 ReplicatedWorldTimeSecondsDouble f64   = our session uptime seconds (engine world clock;
//                                                                      capture 1,593,462.46 = real uptime -
//                                                                      NOT the x6 game time; same clock
//                                                                      as ClientSetTime's sync domain)
//   ord 28 GameTimeScalar                f32      = 6.0                (DefaultGame.ini, UWorldService)
//   ord 30 GameTimeNightAccelerationScalar f32    = 6.0                (capture parity at the v81b anchor;
//                                                                      v79 trace FName h23, hash 0xE33D6FD0)
//   ord 33+ CombatSettings interior + the FFMap containers - STILL OMITTED (r78 sparse decision:
//   per-session world state; the r97b CDO-default sparse-skip precedent; containers ride defaults).
//
// The r98 GameTimeScalar ordinal (22) was WRONG - 22 is not GameTimeScalar in wire space (it is
// 28); the capture's v78 handle h22 lives in a different numbering (walk-space inserts engine
// props). Fixed here; the old value would have bound a client fallback property.
namespace Aoc.GameServer.Protocol.Emit;

using Aoc.Protocol.Wire;

/// <summary>The generative ActorRootRepLayout block for the ch6 GameState join window:
/// the engine-state head (r99) + terminator. Everything world-state stays omitted.</summary>
public static class GameStateRootBlockEmitter
{
    // ── wire ordinals (v81b announced c-chain, ReplicationGrammar 2.10; chain order is strictly ascending) ──
    public const uint OrdAuthServerId = 1;
    public const uint OrdRemoteRole = 8;
    public const uint OrdRole = 16;
    public const uint OrdGameMode = 19;
    public const uint OrdBegunPlay = 21;
    public const uint OrdWorldTimeDouble = 23;
    public const uint OrdGameTimeScalar = 28;
    public const uint OrdNightScalar = 30;

    // ── values (ours; capture-parity proven except the RWTSD clock) ───────────────────
    /// <summary>ROLE_SimulatedProxy - the client's view of a server-owned GameState.</summary>
    public const uint RemoteRoleValue = 1;

    /// <summary>The AOC ERole wire constant (3 bits). The capture writes 4 - AOC's cooked enum
    /// value for the authority side of a client-simulated actor; not the stock
    /// ROLE_Authority=3. Re-asserted as an engine constant like RootVisit1Value52.</summary>
    public const uint RoleValue = 4;

    /// <summary>The GameMode reference: the AoCGameModeBaseBP_C static CDO guid
    /// (ObjectId 0xF417B1429E1749E1, ServerId 0, Randomizer 0 - the standard static-ref triple
    /// form). Same id the export trio registers (GameStateChainEmitter.WriteGameStateExportHead).</summary>
    public const ulong GameModeObj = 0xF417B1429E1749E1UL;

    /// <summary>GameTimeScalar = 6.0 (DefaultGame.ini, UWorldService; time runs 6x). Capture
    /// f32 0x40C00000 at chain bit 288 (p5_ch6_head_verify2.py).</summary>
    public const float GameTimeScalarValue = 6.0f;

    /// <summary>GameTimeNightAccelerationScalar = 6.0 - capture parity at wire ord 30
    /// (f32 0x40C00000 at chain bit 328); property named by the v79 field-space capture
    /// (h23, trace FName hash 0xE33D6FD0, Debugging/output/v78_gamestate_handles.txt).</summary>
    public const float GameTimeNightScalarValue = 6.0f;

    /// <summary>Chain payload bits: flag 1 + (8+32) + (8+3) + (8+3) + (8+128) + (8+1) +
    /// (8+64) + (8+32) + (8+32) + terminator 8 = 368.</summary>
    public const int PayloadBits = 1 + 40 + 11 + 11 + 136 + 9 + 72 + 40 + 40 + 8;   // 368

    /// <summary>SIP(368) spans two 8-bit groups (368 > 127).</summary>
    public const int SipPayloadBits = 16;

    /// <summary>Total block bits: [1 bHasRepLayout][1 bIsActor] + SIP(368) + payload.</summary>
    public const int BlockBits = 2 + SipPayloadBits + PayloadBits;   // 386

    /// <summary>Write the complete generative GameState root block: the engine-state head
    /// (roles, begun-play, GameMode ref, world clock, time scalars) + the walk terminator.
    /// <paramref name="worldTimeSeconds"/> = the session world clock (uptime seconds, the
    /// same clock the ClientSetTime sync domain uses).</summary>
    public static void WriteGameStateRootBlock(Ue5BitWriter w, double worldTimeSeconds)
    {
        w.WriteBit(1);                                   // bHasRepLayout = 1 -> walk chain
        w.WriteBit(1);                                   // bIsActor = 1 (channel actor root)
        w.WriteSip(PayloadBits);                         // NumPayloadBits = 368

        w.WriteBit(0);                                   // chain flag (start of chain only)

        w.WriteSip(OrdAuthServerId);                     // AuthServerIDReplicated
        w.WriteBits(0, 32);                              //   unset online id (capture = 0)

        w.WriteSip(OrdRemoteRole);
        w.WriteBits(RemoteRoleValue, 3);

        w.WriteSip(OrdRole);
        w.WriteBits(RoleValue, 3);

        w.WriteSip(OrdGameMode);                         // GameMode ObjectPtr - static ref triple
        w.WriteUInt32((uint)(GameModeObj & 0xFFFFFFFF));
        w.WriteUInt32((uint)(GameModeObj >> 32));
        w.WriteUInt32(0);                                //   ServerId = 0 (static)
        w.WriteUInt32(0);                                //   Randomizer = 0 (static)

        w.WriteSip(OrdBegunPlay);
        w.WriteBit(1);

        w.WriteSip(OrdWorldTimeDouble);                  // ReplicatedWorldTimeSecondsDouble
        w.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(worldTimeSeconds)));

        w.WriteSip(OrdGameTimeScalar);                   // GameTimeScalar
        w.WriteBits(unchecked((uint)BitConverter.SingleToInt32Bits(GameTimeScalarValue)), 32);

        w.WriteSip(OrdNightScalar);                      // GameTimeNightAccelerationScalar
        w.WriteBits(unchecked((uint)BitConverter.SingleToInt32Bits(GameTimeNightScalarValue)), 32);

        w.WriteSip(0);                                   // walk terminator
    }
}
