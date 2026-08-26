// ReSharper disable UnusedMember.Global
// ReSharper disable InconsistentNaming
// ReSharper disable IdentifierTypo

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// UE5 control-channel message opcodes (NMT = NetConnection Message Type).
    /// Wire values are taken verbatim from UE5 Engine/Source/Runtime/Engine/
    /// </summary>
    public enum NmtOpcode : byte
    {
        // Hello (0) — client opens the control channel.
        Hello = 0,
        // Welcome (1) — server: FString level + FString gameMode + FString redirectUrl.
        Welcome = 1,
        // Upgrade (2) — version mismatch; server may reject.
        Upgrade = 2,
        // Challenge (3) — server: FString challenge token.
        Challenge = 3,
        // NetSpeed (4) — client advertises its net speed.
        Netspeed = 4,
        // Login (5) — client: URL with ?name / ?online_id / auth token.
        Login = 5,
        // Failure (6) — connection failure with FString reason.
        Failure = 6,
        // Join (9) — NOT 7. Client is ready to receive actor replication.
        Join = 9,
        // JoinSplit (10) — client joins a split actor channel.
        JoinSplit = 10,
        // Skip (12) — client requests the server skip an actor.
        Skip = 12,
        // Abort (13) — NOT 10. Abort an in-progress join.
        Abort = 13,
        // PCSwap (15) — player controller swap.
        PCSwap = 15,
        // ActorChannelFailure (16) — actor channel open failed.
        ActorChannelFailure = 16,
        // DebugText (17) — debug text payload.
        DebugText = 17,
        // NetGUIDAssign (18) — NOT 14. FNetworkGUID + FString path.
        /// AoC also repurposes code 18 as its post-load "world ready" signal.
        NetGUIDAssign = 18,
        // SecurityViolation (19) — FString violation description.
        SecurityViolation = 19,
        // GameSpecific (20) — stock UE5 game-specific data.
        GameSpecific = 20,
        // EncryptionAck (21) — client acknowledges channel encryption.
        EncryptionAck = 21,
        // DestructionInfo (22) — actor destruction info.
        DestructionInfo = 22,
        // CloseReason (23) — FString reason for closing the connection.
        CloseReason = 23,
        // NetPing (24) — latency probe.
        NetPing = 24,
    }
}
