using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using System.Diagnostics;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Plays a captured S→C packet stream (ReplayData) to one client after NMT
    /// completes, with the same window-aware pacing the parent C++ replay_loop uses.
    /// Byte-faithful port of replay_loop (game_server.h:6367-6913).
    ///
    /// Design invariants ported from the C++:
    ///   - Map-load wait (Fix #36): hold with keep-alive until the client's game
    ///     thread signals load complete (ClientSession.MapLoaded), else the OS UDP
    ///     receive buffer fills while the client loads and PC ActorOpen is dropped.
    ///   - Window-aware pacing: never let ahead exceed MAX_WINDOW (200, below UE5's
    ///     256 hard limit). Old code let ahead reach 4000; packets 257+ were silently
    ///     dropped → client stops ACKing. While blocked we send keep-alive every 2s.
    ///   - Stall detection: if ahead ≥ STALL_AHEAD and the client has not acked for
    ///     STALL_TIMEOUT_S, the client is dead — stop.
    ///   - Tiered delay within the window: 1ms burst below ahead 50; 5/15/50ms tiers
    ///     above. This keeps actor channels fed even during slow client ticks.
    ///   - out_seq advances ONLY on successful build (advancing on failure causes
    ///     phantom `ahead` growth and premature throttle).
    ///   - After the stream ends, enter a post-replay keep-alive loop (every 200ms)
    ///     gated on the cancellation token so the UE5 connection survives.
    ///
    /// Env gates:
    ///   AOC_SPAWN_REPLAY_MAX_PACKETS — cap the replay at N packets (0 = all).
    /// </summary>
    public static class ReplayLoop
    {
        private const int MaxWindow = 200;      // send ceiling (below UE5 256)
        private const int StallAhead = 150;     // start stall timer here
        private const int StallTimeoutS = 120;  // give up after 120s of no ack
        private const int LoadWaitTimeoutS = 120;

        /// <summary>Start the replay loop for one client. Fire-and-forget; uses its own task.</summary>
        public static void Start(ClientSession session, ReplayData replay, UdpGameTransport transport, CancellationToken token) => _ = Task.Run(() => RunAsync(session, replay, transport, token), token);

        private static async Task RunAsync(ClientSession session, ReplayData replay, UdpGameTransport transport, CancellationToken token)
        {
            if (replay.Packets.Count == 0)
            {
                await Console.Error.WriteLineAsync("[Replay] No replay data!");
                return;
            }

            // ── Fix #36: wait for the client to finish loading the map ────
            // Keep the connection alive with keep-alive; only start once MapLoaded.
            await Console.Error.WriteLineAsync("[Replay]  Waiting for client to finish map load (Fix #36)...");
            {
                Stopwatch wait = Stopwatch.StartNew();
                while (!token.IsCancellationRequested && !session.MapLoaded)
                {
                    if (wait.Elapsed.TotalSeconds >= LoadWaitTimeoutS)
                    {
                        await Console.Error.WriteLineAsync($"[Replay]  Map-load wait timeout ({LoadWaitTimeoutS}s) — starting anyway");
                        break;
                    }
                    if (session.RemoteEndpoint == null)
                    {
                        await Console.Error.WriteLineAsync("[Replay]  Client gone during map-load wait — aborting");
                        return;
                    }
                    SendKeepAlive(session, transport);
                    await Task.Delay(500, token);
                }
            }
            if (token.IsCancellationRequested) { return; }
            await Console.Error.WriteLineAsync("[Replay]  Map load complete — starting replay now");

            // Honor AOC_SPAWN_REPLAY_MAX_PACKETS: truncate the replay after N packets.
            int maxPackets = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SPAWN_REPLAY_MAX_PACKETS, replay.Packets.Count);
            await Console.Error.WriteLineAsync($"[Replay]  AOC_SPAWN_REPLAY_MAX_PACKETS: truncating to {maxPackets} packets");
            
            int sentCount = 0;
            int skipCount = 0;
            int errorCount = 0;
            DateTime lastKeepaliveTime = DateTime.UtcNow;
            ushort lastClientAck = 0;
            bool lastAckSet = false;
            DateTime lastAckTime = DateTime.UtcNow;
            ReplayPacketBuilder builder = new();

            for (int i = 0; i < maxPackets && !token.IsCancellationRequested; i++)
            {
                ReplayPacket rpkt = replay.Packets[i];

                // ── Hard window block + stall detection ───────────────────
                // Reduce ahead to < MAX_WINDOW BEFORE sending the data packet.
                {
                    bool stop = false;
                    while (!token.IsCancellationRequested)
                    {
                        int aheadNow = Ahead(session);

                        // Stall detection: game thread frozen (EAC popup, etc.)
                        if (!lastAckSet || session.ClientAckOfServerSeq != lastClientAck)
                        {
                            lastClientAck = session.ClientAckOfServerSeq;
                            lastAckSet = true;
                            lastAckTime = DateTime.UtcNow;
                        }
                        if (aheadNow >= StallAhead)
                        {
                            double stallS = (DateTime.UtcNow - lastAckTime).TotalSeconds;
                            if (stallS >= StallTimeoutS)
                            {
                                await Console.Error.WriteLineAsync($"[Replay] Client stalled (ahead={aheadNow}, {stallS:F0}s no ack), stopping");
                                stop = true;
                                break;
                            }
                        }

                        if (aheadNow < MaxWindow) { break; } // safe to send next packet

                        // Window full — send keep-alive and wait
                        if ((DateTime.UtcNow - lastKeepaliveTime).TotalMilliseconds >= 2000)
                        {
                            SendKeepAlive(session, transport);
                            lastKeepaliveTime = DateTime.UtcNow;
                        }
                        await Task.Delay(50, token);
                    }
                    if (stop) { break; }

                    // ── Fine-grained delay within the window ─────────────
                    int ahead = Ahead(session);
                    
                    int delayMs = ahead switch
                    {
                        >= 150 => 50,
                        >= 100 => 15,
                        >= 50 => 5,
                        _ => 1
                    };
                    // < 50: 1ms burst

                    // keep-alive at slow tiers (extra safety)
                    if (delayMs >= 50 && (DateTime.UtcNow - lastKeepaliveTime).TotalMilliseconds >= 2000)
                    {
                        SendKeepAlive(session, transport);
                        lastKeepaliveTime = DateTime.UtcNow;
                    }

                    await Task.Delay(delayMs, token);
                }

                // ── Build + send ─────────────────────────────────────────
                byte[]? packet;
                ushort pktSeq;
                try
                {
                    packet = builder.Build(session, rpkt);
                    pktSeq = session.OutSeq;
                }
                catch (Exception ex)
                {
                    await Console.Error.WriteLineAsync($"[Replay] Build failed at #{i}: {ex.Message}");
                    skipCount++;
                    continue;
                }

                if (packet == null || session.RemoteEndpoint == null)
                {
                    // keep-alive (bunch_bits==0) — caller sends its own
                    skipCount++;
                    continue;
                }

                try
                {
                    transport.Send(session.RemoteEndpoint, packet);
                    // Dump the content blocks we just replayed, in the order the client
                    // parsed them (no-op unless AOC_SPAWN_V3_DUMP is set).
                    V3BlockDump.WriteReplay(rpkt);
                    // Advance out_seq ONLY on successful build (the send itself is
                    // best-effort UDP; the C++ advances before send_to_client).
                    session.OutSeq = (ushort)((session.OutSeq + 1) & GamePacketConstants.SeqMask);
                    sentCount++;
                    lastKeepaliveTime = DateTime.UtcNow;

                    int aheadAfter = Ahead(session);
                    if (sentCount <= 100 || sentCount % 500 == 0)
                    {
                        await Console.Error.WriteLineAsync($"[REPLAY] >> #{i + 1} {packet.Length}B seq={pktSeq} ack={session.InAckSeq} cliAck={session.ClientAckOfServerSeq} ahead={aheadAfter} total={sentCount}");
                    }
                }
                catch (Exception ex)
                {
                    errorCount++;
                    if (errorCount <= 5)
                    {
                        await Console.Error.WriteLineAsync($"[Replay] Send failed at #{i}: {ex.Message}");
                    }
                }
            }

            await Console.Error.WriteLineAsync("[Replay] ========================================");
            await Console.Error.WriteLineAsync($"[Replay]  REPLAY COMPLETE (sent {sentCount}, skipped {skipCount}, errors {errorCount})");
            await Console.Error.WriteLineAsync("[Replay] ========================================");

            // Flush + close the content-block dump once the replay stream ends.
            V3BlockDump.Close();

            // ── Post-replay keep-alive loop ────────────────────────────────
            // After the replay finishes the world state is frozen but the client is
            // still connected and running client-side movement prediction. Keep the
            // UE5 connection alive with an empty data packet every 200ms. Gated on
            // the cancellation token (server lifetime), NOT on replay completion.
            int kaCount = 0;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(200, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (session.RemoteEndpoint == null)
                {
                    break;
                }
                SendKeepAlive(session, transport);
                kaCount++;
                if (kaCount % 150 == 0) // every 30s
                {
                    await Console.Error.WriteLineAsync($"[Replay] Post-replay: alive, {kaCount} keep-alive sent (~{kaCount / 5}s)");
                }
            }
        }

        /// <summary>
        /// Signed ahead = (OutSeq - ClientAckOfServerSeq) under 14-bit wraparound.
        /// ClientAckOfServerSeq is the client's ack of OUR S>C seq (the C++ uses
        /// cs.out_ack_seq); it is updated in GameServer.HandleGameData.
        /// </summary>
        private static int Ahead(ClientSession session)
        {
            int ahead = (session.OutSeq - session.ClientAckOfServerSeq) & GamePacketConstants.SeqMask;
            if (ahead > 8192)
            {
                ahead -= 16384;
            }
            return ahead;
        }

        private static void SendKeepAlive(ClientSession session, UdpGameTransport transport)
        {
            if (session.RemoteEndpoint == null)
            {
                return;
            }
            byte[] packet = new GamePacketBuilder().BuildKeepAlive(session);
            transport.Send(session.RemoteEndpoint, packet);
        }
    }
}
