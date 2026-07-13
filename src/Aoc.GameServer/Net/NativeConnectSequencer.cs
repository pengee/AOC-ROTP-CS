using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using System.Diagnostics;
using Aoc.GameServer.Net;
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
        // Keep sending keep-alives throughout so the connection doesn't time out.
        _ = Task.Run(async () =>
        {
            const int loadWaitTimeoutMs = 120_000;
            const int spawnReadyDelayMs = 5000;
            Stopwatch stopWatch = Stopwatch.StartNew();
            try
            {
                while (stopWatch.ElapsedMilliseconds < loadWaitTimeoutMs
                       && !_cancellationToken.IsCancellationRequested
                       && (!session.MapLoaded || stopWatch.ElapsedMilliseconds < spawnReadyDelayMs))
                {
                    await Task.Delay(500, _cancellationToken.Token);
                    try { SendKeepAlive(session); }
                    catch (Exception kaEx) { Console.Error.WriteLine($"[Sequencer] !! keepalive failed: {kaEx}"); }
                }
            }
            catch (OperationCanceledException) { /* shutting down */ }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Sequencer] !! poll task faulted for {session.ClientKey}: {ex}");
                return;
            }
            try
            {
                OnHandshakeComplete(session);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Sequencer] !! OnHandshakeComplete faulted for {session.ClientKey}: {ex}");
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

        PlayerNetGuidBlock block;
        SpawnProfile profile;
        PlayerPawnSequence sequence;
        try
        {
            block = _alloc.AllocatePlayerBlock(session.ClientKey);
            profile = new SpawnProfile { CharacterName = ResolveCharacterName(session) };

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
            Console.Error.WriteLine($"[Sequencer] >> assembled {sequence.AllBunches().Count} bunches; PC={block.PlayerController} Pawn={block.Pawn} PS={block.PlayerState}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Sequencer] !! Assemble failed for {session.ClientKey}: {ex}");
            throw;
        }

        // Store on the session for Phase F transport framing.
        session.PendingSpawnBunches.Clear();
        session.PendingSpawnBunches.AddRange(sequence.AllBunches());

        // Frame each Session-G bunch into a proper S>C game packet and send it.
        // The outer (packet-level) sequence number is advanced inside
        // GamePacketBuilder.BuildGamePacket (mirrors C++ wrap_and_send_with_state).
        if (session.RemoteEndpoint == null)
        {
            Console.Error.WriteLine($"[Sequencer] >> no RemoteEndpoint; skipping send for {session.ClientKey}");
        }
        else
        {
            int i = 0;
            try
            {
                foreach (byte[] bunch in sequence.AllBunches())
                {
                    byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunch);
                    _transport.Send(session.RemoteEndpoint, packet);
                    Console.Error.WriteLine($"[Sequencer] >> spawn bunch #{i} ({bunch.Length}B) -> {session.RemoteEndpoint}");
                    i++;
                }
                Console.Error.WriteLine($"[Sequencer] >> sent {i} spawn bunches to {session.ClientKey} (MapLoaded={session.MapLoaded})");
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
    /// Returns the canned "MyHero" only when no store/selection is available.
    /// </summary>
    private string ResolveCharacterName(ClientSession session)
    {
        if (_store == null) { return "MyHero"; }
        Selection? selection = null;

        if (!string.IsNullOrEmpty(session.Token))
        {
            selection = _store.GetSelectionByToken(session.Token);
        }
        
        selection ??= _store.GetLatestSelection();

        if (selection == null)
        {
            return "MyHero";
        }
        
        Character? character = _store.GetCharacter(selection.CharacterId);
        
        return character?.Name ?? "MyHero";
    }

    /// <summary>
    /// Cancel the MapLoaded polling task and release resources.
    /// </summary>
    public void Dispose() => _cancellationToken.Cancel();
}
