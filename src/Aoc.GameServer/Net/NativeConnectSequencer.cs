using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using System.Diagnostics;
using System.Text;
using System.Numerics;
using Aoc.Store;

/// <summary>
/// On handshake-complete we do NOT emit the player spawn immediately — wait for the client to finish
/// LoadMap (signaled by the first non-control game-data bunch; GameServer.HandleGameData records on
/// ClientSession.MapLoaded). Send keep-alive in the meantime so the client's NetConnection doesn't
/// time out during the 10-30s level load. Only once MapLoaded is set do we build + frame the
/// PC/Pawn/PlayerState/NameUpdate spawn bunches and register the client with the BroadcastManager
/// (via OnClientWorldReady) so live replication begins once the world is actually ready.
/// </summary>
public sealed class NativeConnectSequencer : IDisposable
{
    private enum AocSpawnSources
    {
        Verbatim,
        Generated
    }
    
    // The game server instance for NMT state tracking.
    private readonly GameServer _server;
    
    // NetGuidAllocator: allocates per-player NetGUID blocks.
    private readonly NetGuidAllocator _alloc;
    
    // UdpGameTransport: sends game packets to the client.
    private readonly UdpGameTransport _transport;
    
    // Optional persistent store for character/selection lookup.
    private readonly IEmulatorStore? _store;
    
    // Cancellation token source for the MapLoaded polling task.
    private readonly CancellationTokenSource _cancellationToken = new();
    
    // Whether we have subscribed to NmtComplete (idempotent guard).
    private bool _subscribed;

    /// <summary>
    /// Fired once a client's spawn bunches have been delivered and the world is ready.
    /// The host wires this to BroadcastManager.AddClient.
    /// </summary>
    public Action<ClientSession>? OnClientWorldReady;

    /// <summary>
    /// Create a new NativeConnectSequencer wired to the given server, NetGuidAllocator,
    /// and transport. Optionally accepts a persistent store for character lookup.
    /// </summary>
    /// <param name="server">The GameServer instance.</param>
    /// <param name="alloc">The NetGuidAllocator for player block allocation.</param>
    /// <param name="transport">The UdpGameTransport for sending packets.</param>
    /// <param name="store">Optional IEmulatorStore for character/selection lookup.</param>
    public NativeConnectSequencer(GameServer server, NetGuidAllocator alloc, UdpGameTransport transport, IEmulatorStore? store = null)
    {
        _server = server;
        _alloc = alloc;
        _transport = transport;
        _store = store;
    }

    /// <summary>
    /// Wire to GameServer.NmtComplete (idempotent). The spawn sequencer
    /// only starts once the client has finished the NMT handshake
    /// </summary>
    public void WireHandshake()
    {
        if (_subscribed) { return; }
        
        _subscribed = true;
        _server.NmtComplete += HandleHandshakeComplete;
    }

    /// <summary>
    /// Handle the NmtComplete callback. If the session has no transport endpoint (unit test),
    /// spawns immediately. Otherwise, polls MapLoaded in a background task, sending keep-alive
    /// every 500ms, with a 120s safety timeout.
    /// </summary>
    /// <param name="session">The client session that completed the NMT handshake.</param>
    private void HandleHandshakeComplete(ClientSession session)
    {
        // No transport endpoint (e.g. a bare session in a unit test) → spawn now.
        if (session.RemoteEndpoint == null)
        {
            OnHandshakeComplete(session);
            return;
        }

        // poll MapLoaded, sending keep-alive in between. MapLoaded fires on the
        // client's FIRST non-control bunch, which can arrive BEFORE Verra finishes
        // streaming. AOC drops ActorOpens whose level/outer isn't ready yet, so we
        // must also wait a fixed window after MapLoaded for the level to come up.
        // Keep sending keep-alive throughout so the connection doesn't time out.
        _ = Task.Run(async () =>
        {
            const int loadWaitTimeoutMs = 120_000;
            const int spawnReadyDelayMs = 5000;
            Stopwatch stopWatch = Stopwatch.StartNew();
            
            try
            {
                while (stopWatch.ElapsedMilliseconds < loadWaitTimeoutMs && !_cancellationToken.IsCancellationRequested && (!session.MapLoaded || stopWatch.ElapsedMilliseconds < spawnReadyDelayMs))
                {
                    await Task.Delay(500, _cancellationToken.Token);
                    try
                    {
                        SendKeepAlive(session);
                    }
                    catch (Exception kaEx)
                    {
                        await Console.Error.WriteLineAsync($"[Sequencer] !! keep-alive failed: {kaEx}");
                    }
                }
            }
            catch (OperationCanceledException) { /* shutting down */ }
            catch (Exception ex)
            {
                await Console.Error.WriteLineAsync($"[Sequencer] !! poll task faulted for {session.ClientKey}: {ex}");
                return;
            }
            
            try
            {
                OnHandshakeComplete(session);
            }
            catch (Exception ex)
            {
                await Console.Error.WriteLineAsync($"[Sequencer] !! OnHandshakeComplete faulted for {session.ClientKey}: {ex}");
            }
        }, _cancellationToken.Token);
    }

    /// <summary>
    /// Allocate the block + build the 4 Session-G bunches for one client,
    /// frame them into S&gt;C game packets, send them, and signal world-ready.
    /// Safe to call once per client (guarded by ClientPhase).
    /// </summary>
    public PlayerPawnSequence OnHandshakeComplete(ClientSession session)
    {
        if (session.Phase == ClientPhase.Connected)
        {
            Console.Error.WriteLine($"[Sequencer] >> OnHandshakeComplete skipped (already Connected) {session.ClientKey}");
            return new PlayerPawnSequence();
        }

        Console.Error.WriteLine($"[Sequencer] >> OnHandshakeComplete start {session.ClientKey} Phase={session.Phase} RemoteEndpoint={session.RemoteEndpoint}");

        PlayerNetGuidBlock block = _alloc.AllocatePlayerBlock(session.ClientKey);
        SpawnProfile profile = new SpawnProfile { CharacterName = ResolveCharacterName(session) };
        PlayerPawnSequence sequence;
        List<byte[]> spawnBunches = [];

        // "Verbatim" (default) replays the captured, known-good PC/Pawn/Possession
        // bunches byte-for-byte so the client parses the actor-open exactly as the real
        // server's capture did. "Generated" uses the schema-driven emitter (kept intact)
        // and is the eventual fully-generated path. Toggle via AOC_SPAWN_SOURCE.
        string spawnSource = Environment.GetEnvironmentVariable("AOC_SPAWN_SOURCE") ?? AocSpawnSources.Verbatim.ToString();
        try
        {
            if (spawnSource == AocSpawnSources.Generated.ToString())
            {
                // PC RepLayout tail (captured), spliced verbatim; tolerant if missing.
                byte[] pcTail;
                int pcTailBits;
                try
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_tail_bytes.bin");
                    pcTail = File.ReadAllBytes(path);
                    pcTailBits = pcTail.Length * 8;
                }
                catch (FileNotFoundException)
                {
                    pcTail = Array.Empty<byte>();
                    pcTailBits = 0;
                }
                sequence = PlayerPawnSplicer.Assemble(block, profile, pcTail, pcTailBits);
            }
            else
            {
                string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
                // Verbatim replays the captured PC/Pawn/Possession and generates a
                // PlayerState ActorOpen with the minted block.PlayerState (the captured
                // PS forward-ref is remapped to it inside AssembleVerbatim).
                sequence = PlayerPawnSplicer.AssembleVerbatim(resDir, profile, block);
                // Name-update is generated so the full 5-bunch set stays available
                // (AOC_SPAWN_MINIMAL=0).
                sequence.NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, profile.PcChSequence + 2, profile.CharacterName, 0x6A);
            }

            spawnBunches = SpawnBunchesToEmit(sequence, spawnSource);
            Console.Error.WriteLine($"[Sequencer] >> assembled {sequence.AllBunches().Count} bunches (emitting {spawnBunches.Count}, source={spawnSource}); PC={block.PlayerController} Pawn={block.Pawn} PS={block.PlayerState}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Sequencer] !! Assemble failed for {session.ClientKey}: {ex}");
            throw;
        }

        // Store on the session for Phase F transport framing.
        session.PendingSpawnBunches.Clear();
        session.PendingSpawnBunches.AddRange(spawnBunches);

        // Frame each Session-G bunch into a proper S>C game packet and send it.
        // The outer (packet-level) sequence number is advanced inside
        // GamePacketBuilder.BuildGamePacket (mirrors C++ wrap_and_send_with_state).
        DumpSpawnState(session, sequence, bunch => new GamePacketBuilder().BuildGamePacket(session, bunch));

        if (session.RemoteEndpoint == null)
        {
            Console.Error.WriteLine($"[Sequencer] >> no RemoteEndpoint; skipping send for {session.ClientKey}");
        }
        else
        {
                int i = 0;
                List<ushort> spawnSequence = [];
                
                try
                {
                    foreach (byte[] bunch in spawnBunches)
                    {
                        byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunch);
                        _transport.Send(session.RemoteEndpoint, packet);
                        spawnSequence.Add(session.OutSeq);
                        Console.Error.WriteLine($"[Sequencer] >> spawn bunch #{i} ({bunch.Length}B payload) seq={session.OutSeq} -> {session.RemoteEndpoint}");
                        i++;
                    }
                    Console.Error.WriteLine($"[Sequencer] >> sent {i} spawn bunches to {session.ClientKey} (MapLoaded={session.MapLoaded})");

                    // Optional SpawnLocationOverride (APlayerController.SpawnLocation) delta bunch,
                    // sent on the PC channel AFTER the actor-open / possession / name-update bunches
                    // so the possessed pawn is repositioned off V(0). Gated by AOC_SPAWN_LOCATION;
                    // additive — if the wire encoding is wrong the client drops only this one bunch.
                    Vector3? spawnLocation = ParseSpawnLocationOverride();
                    if (spawnLocation.HasValue)
                    {
                        bool emitNameUpdate = Environment.GetEnvironmentVariable("AOC_SPAWN_MINIMAL") == "0";
                        uint spawnLocSeq = profile.PcChSequence + (emitNameUpdate ? 3u : 2u);
                        uint spawnLocCmd = ParseSpawnLocationCmd();
                        byte[] locBunch = SpawnEmitters.BuildSpawnLocationDelta(profile, spawnLocSeq, spawnLocation.Value, spawnLocCmd);
                        byte[] locPacket = new GamePacketBuilder().BuildGamePacket(session, locBunch);
                        _transport.Send(session.RemoteEndpoint, locPacket);
                        spawnSequence.Add(session.OutSeq);
                        Console.Error.WriteLine($"[Sequencer] >> spawn-location delta (cmd={spawnLocCmd}) seq={session.OutSeq} loc=({spawnLocation.Value.X},{spawnLocation.Value.Y},{spawnLocation.Value.Z}) -> {session.RemoteEndpoint}");
                    }

                    ScheduleArrivalProbe(session, spawnSequence);
                }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Sequencer] !! send failed after {i} bunches for {session.ClientKey}: {ex}");
                throw;
            }
        }

        session.Phase = ClientPhase.Connected;
        OnClientWorldReady?.Invoke(session);
        return sequence;
    }

    /// <summary>
    /// Choose which bunches to actually frame + send. By default, we emit only the
    /// minimal proven-working set (<see cref="PlayerPawnSequence.SpawnBunches"/>: PC,
    /// Pawn, Possession), matching the C++ reference's <c>kDefaultBootstrapPlan</c>
    /// with <c>AOC_OPTION_C_MINIMAL=1</c>. Set <c>AOC_SPAWN_MINIMAL=0</c> to emit the
    /// full 5-bunch sequence (PC/Pawn/PlayerState/Possession/NameUpdate) for A/B
    /// comparison against the minimal config.
    /// </summary>
    private static List<byte[]> SpawnBunchesToEmit(PlayerPawnSequence sequence, string spawnSource)
        => Environment.GetEnvironmentVariable("AOC_SPAWN_MINIMAL") == "0"
            ? sequence.AllBunches()
            : (spawnSource == "Generated" ? sequence.SpawnBunches() : sequence.VerbatimSpawnBunches());

    /// <summary>
    /// Diagnostic: dump the exact bytes the emulator sends for each spawn bunch (raw bunch +
    /// wrapped S&gt;C packet) plus the ClientSession framing state, to a temp file. This lets us
    /// byte-compare what we transmit against what the client actually receives (e.g. a loopback
    /// Wireshark capture on the game port) to locate any divergence behind a "Bunch header overflowed".
    /// The wire format has been verified byte-faithful to the real capture in isolation, so any
    /// live overflow is environmental — this dump is the artifact needed to pin it down.
    /// </summary>
    private static void DumpSpawnState(ClientSession session, PlayerPawnSequence sequence, Func<byte[], byte[]> wrap)
    {
        try
        {
            string path = Path.Combine(Path.GetTempPath(), "aoc_spawn_dump.txt");
            StringBuilder builder = new StringBuilder();
            builder.AppendLine($"=== AOC spawn send dump ({DateTime.UtcNow:u}) ===");
            builder.AppendLine($"Session: Magic=0x{session.MagicHeader:X8} SessionId={session.SessionId} ClientId={session.ClientId} " +
                          $"OutSeq={session.OutSeq} InAckSeq={session.InAckSeq} CustomFieldCaptured={session.CustomFieldCaptured} " +
                          $"CustomField=[{string.Concat(session.CustomField.Select(b => $"{b:X2} "))}] Remote={session.RemoteEndpoint} " +
                          $"MapLoaded={session.MapLoaded} NmtState={session.NmtState}");
            
            List<byte[]> bunches = sequence.AllBunches();
            
            for (int i = 0; i < bunches.Count; i++)
            {
                byte[] bunch = bunches[i];
                byte[] packet = wrap(bunch);
                builder.AppendLine();
                builder.AppendLine($"--- bunch #{i} (RAW {bunch.Length}B) ---");
                builder.AppendLine(ToHexRows(bunch));
                builder.AppendLine($"--- bunch #{i} (WRAPPED PACKET {packet.Length}B) ---");
                builder.AppendLine(ToHexRows(packet));
            }
            
            builder.AppendLine();
            builder.AppendLine("=== end dump ===");
            File.WriteAllText(path, builder.ToString());
            Console.Error.WriteLine($"[Sequencer] >> spawn dump written to {path}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Sequencer] !! spawn dump failed: {ex}");
        }
    }

    private static string ToHexRows(byte[] data)
    {
        StringBuilder builder = new StringBuilder();
        for (int r = 0; r < data.Length; r += 32)
        {
            int n = Math.Min(32, data.Length - r);
            builder.Append($"{r,5:X}: ");
            
            for (int j = 0; j < n; j++)
            {
                builder.Append($"{data[r + j]:X2} ");
            }
            
            builder.AppendLine();
        }
        return builder.ToString();
    }

    /// <summary>
    /// Arrival telemetry: sample the client's ack of our S&gt;C sequence
    /// (<see cref="ClientSession.ClientAckOfServerSeq"/>, read from the client's C&gt;S AckedSeq field)
    /// a few seconds after spawn. If <c>ClientAckOfServerSeq</c> advances past the highest spawn
    /// <c>OutSeq</c>, the client received + parsed + acked the spawn (so any remaining gap is
    /// downstream — HUD/possession logic, or the user closing early). If it stays stuck, the packets
    /// never reached the client or were dropped at parse (framing/seq), which our own parser cannot detect.
    /// NOTE: this is deliberately <see cref="ClientSession.ClientAckOfServerSeq"/> (the client's ack of
    /// OUR S&gt;C seq), NOT <see cref="ClientSession.InAckSeq"/> (which is the client's C&gt;S OutSeq and
    /// is used only to populate our outgoing AckedSeq field).
    /// </summary>
    private void ScheduleArrivalProbe(ClientSession session, IReadOnlyList<ushort> spawnSequence)
    {
        if (spawnSequence.Count == 0) { return; }

        ushort maxSpawnSeq = spawnSequence[0];
        maxSpawnSeq = spawnSequence.Aggregate(maxSpawnSeq, (current, s) => s > current ? s : current);

        foreach (int delayMs in new[] { 1000, 3000, 5000 })
        {
            _ = Task.Delay(delayMs, _cancellationToken.Token).ContinueWith(_ =>
            {
                if (_cancellationToken.IsCancellationRequested) { return; }

                bool acked = IsSeqAcked(session.ClientAckOfServerSeq, maxSpawnSeq);
                Console.Error.WriteLine($"[Sequencer] >> arrival probe +{delayMs}ms: ClientAckOfServerSeq={session.ClientAckOfServerSeq} maxSpawnSeq={maxSpawnSeq} spawnSeqs=[{string.Join(",", spawnSequence)}] acked={acked}");
            }, TaskScheduler.Default);
        }
    }

    /// <summary>
    /// True if <paramref name="targetSeq"/> is in the past or equal relative to
    /// <paramref name="ackedSeq"/> under 14-bit UE5 sequence wraparound (i.e. the client has
    /// acked <paramref name="targetSeq"/>).
    /// </summary>
    private static bool IsSeqAcked(ushort ackedSeq, ushort targetSeq)
    {
        const int mask = GamePacketConstants.SeqMask;
        int delta = (ackedSeq - targetSeq) & mask;
        return delta <= mask / 2;
    }

    /// <summary>
    /// Send a keep-alive packet to the client during the MapLoaded wait. Used by the polling
    /// task to prevent the client's NetConnection from timing out while the level loads.
    /// </summary>
    /// <param name="session">The target client session.</param>
    private void SendKeepAlive(ClientSession session)
    {
        if (session.RemoteEndpoint == null) { return; }
        
        _transport.Send(session.RemoteEndpoint, new GamePacketBuilder().BuildKeepAlive(session));
    }

    /// <summary>
    /// Resolve the spawn character name from the persistent store. The game
    /// client carries the PlayReply token into the StatelessConnect handshake;
    /// we look that up first, then fall back to the most-recent selection so a
    /// client that omits the token still spawns a real (last-selected) character.
    /// Returns the canned "StevenSharif" only when no store/selection is available.
    /// </summary>
    private string ResolveCharacterName(ClientSession session)
    {
        if (_store == null) { return "StevenSharif"; }
        Selection? selection = null;

        if (!string.IsNullOrEmpty(session.Token))
        {
            selection = _store.GetSelectionByToken(session.Token);
        }
        
        selection ??= _store.GetLatestSelection();

        if (selection == null)
        {
            return "StevenSharif";
        }
        
        Character? character = _store.GetCharacter(selection.CharacterId);
        
        return character?.Name ?? "StevenSharif";
    }

    /// <summary>
    /// Resolve the optional SpawnLocationOverride coordinate from AOC_SPAWN_LOCATION.
    /// Unset / "0" / "off" / "false" → disabled (null). "1" / "default" / "on" / "true"
    /// → the default above-ground coordinate (matches the pawn's SerializeNewActor spawn).
    /// "x,y,z" → explicit world coordinates. Unrecognized values log a warning and disable.
    /// </summary>
    private static Vector3? ParseSpawnLocationOverride()
    {
        string? raw = Environment.GetEnvironmentVariable("AOC_SPAWN_LOCATION");
        if (string.IsNullOrWhiteSpace(raw)) { return null; }

        string v = raw.Trim();
        if (v is "0" or "off" or "false") { return null; }

        // Default matches the pawn's SerializeNewActor spawn coordinate so the pawn
        // stays where it opened rather than dropping to V(0) under the terrain.
        Vector3 def = new Vector3(-7777622f, 6166111f, 159441f);
        if (v is "1" or "default" or "on" or "true") { return def; }

        string[] parts = v.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 3 && float.TryParse(parts[0], out float x) && float.TryParse(parts[1], out float y) && float.TryParse(parts[2], out float z))
        {
            return new Vector3(x, y, z);
        }

        Console.Error.WriteLine($"[Sequencer] >> AOC_SPAWN_LOCATION unrecognized '{raw}'; disabling SpawnLocationOverride");
        return null;
    }

    /// <summary>
    /// Resolve the SpawnLocation property cmd_index from AOC_SPAWN_LOC_CMD (default 16).
    /// The RE for APlayerController's property handle is unverified (the Name property is
    /// actually observed at 0x6A=106, not the catalog's 28), so this is tunable per capture.
    /// </summary>
    private static uint ParseSpawnLocationCmd()
    {
        string? raw = Environment.GetEnvironmentVariable("AOC_SPAWN_LOC_CMD");
        if (!string.IsNullOrWhiteSpace(raw) && uint.TryParse(raw, out uint cmd) && cmd > 0)
        {
            return cmd;
        }
        return 16;
    }

    /// <summary>
    /// Cancel the MapLoaded polling task and release resources.
    /// </summary>
    public void Dispose() => _cancellationToken.Cancel();
}
