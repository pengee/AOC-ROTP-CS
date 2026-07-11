// Phase B — UE5 control-channel (NMT) message opcodes.
// Port of src/net/nmt_opcodes.h (canonical UE5 DataChannel.h wire codes).

namespace Aoc.GameServer.Net;

/// <summary>
/// UE5 control-channel message opcodes (NMT = NetConnection Message Type).
/// Wire values are taken verbatim from UE5 Engine/Source/Runtime/Engine/
/// Public/Net/DataChannel.h DEFINE_CONTROL_CHANNEL_MESSAGE declarations.
/// </summary>
public enum NmtOpcode : byte
{
    /// <summary>Hello (0) — client opens the control channel.</summary>
    Hello = 0,
    /// <summary>Welcome (1) — server: FString level + FString gameMode + FString redirectUrl.</summary>
    Welcome = 1,
    /// <summary>Upgrade (2) — version mismatch; server may reject.</summary>
    Upgrade = 2,
    /// <summary>Challenge (3) — server: FString challenge token.</summary>
    Challenge = 3,
    /// <summary>Netspeed (4) — client advertises its net speed.</summary>
    Netspeed = 4,
    /// <summary>Login (5) — client: URL with ?name / ?online_id / auth token.</summary>
    Login = 5,
    /// <summary>Failure (6) — connection failure with FString reason.</summary>
    Failure = 6,
    /// <summary>Join (9) — NOT 7. Client is ready to receive actor replication.</summary>
    Join = 9,
    /// <summary>JoinSplit (10) — client joins a split actor channel.</summary>
    JoinSplit = 10,
    /// <summary>Skip (12) — client requests the server skip an actor.</summary>
    Skip = 12,
    /// <summary>Abort (13) — NOT 10. Abort an in-progress join.</summary>
    Abort = 13,
    /// <summary>PCSwap (15) — player controller swap.</summary>
    PCSwap = 15,
    /// <summary>ActorChannelFailure (16) — actor channel open failed.</summary>
    ActorChannelFailure = 16,
    /// <summary>DebugText (17) — debug text payload.</summary>
    DebugText = 17,
    /// <summary>NetGUIDAssign (18) — NOT 14. FNetworkGUID + FString path.
    /// AoC also repurposes code 18 as its post-load "world ready" signal.</summary>
    NetGUIDAssign = 18,
    /// <summary>SecurityViolation (19) — FString violation description.</summary>
    SecurityViolation = 19,
    /// <summary>GameSpecific (20) — stock UE5 game-specific data.</summary>
    GameSpecific = 20,
    /// <summary>EncryptionAck (21) — client acknowledges channel encryption.</summary>
    EncryptionAck = 21,
    /// <summary>DestructionInfo (22) — actor destruction info.</summary>
    DestructionInfo = 22,
    /// <summary>CloseReason (23) — FString reason for closing the connection.</summary>
    CloseReason = 23,
    /// <summary>NetPing (24) — latency probe.</summary>
    NetPing = 24,
}
