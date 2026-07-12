// Phase E — NativeConnectSequencer (port of net/native_connect_sequencer.*).
// On handshake-complete we do NOT emit the player spawn immediately. We mirror
// C++ do_await_nmt_join() (Fix #36 / M1.4.d): wait for the client to finish
// LoadMap — signaled by the first non-control game-data bunch, which
// GameServer.HandleGameData records on ClientSession.MapLoaded — and send
// keepalives in the meantime so the client's NetConnection doesn't time out
// during the 10-30s level load. Only once MapLoaded is set do we build + frame
// the PC/Pawn/PlayerState/NameUpdate spawn bunches and register the client
// with the BroadcastManager (via OnClientWorldReady) so live replication
// begins once the world is actually ready.

using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Store;

namespace Aoc.GameServer.Net;

public sealed class NativeConnectSequencer : IDisposable
{
    private readonly GameServer _server;
    private readonly NetGuidAllocator _alloc;
    private readonly UdpGameTransport _transport;
    private readonly IEmulatorStore? _store;
    private readonly CancellationTokenSource _cts = new();
    private bool _subscribed;

    /// <summary>Fired once a client's spawn bunches have been delivered and the
    /// world is ready. The host wires this to BroadcastManager.AddClient.</summary>
    public Action<ClientSession>? OnClientWorldReady;

    public NativeConnectSequencer(GameServer server, NetGuidAllocator alloc, UdpGameTransport transport, IEmulatorStore? store = null)
    {
        _server = server;
        _alloc = alloc;
        _transport = transport;
        _store = store;
    }

    /// <summary>Wire to GameServer.NmtComplete (idempotent). The spawn sequencer
    /// only starts once the client has finished the NMT handshake, mirroring
    /// C++ native_sequencer_->start() at nmt_state>=4.</summary>
    public void WireHandshake()
    {
        if (_subscribed) return;
        _subscribed = true;
        _server.NmtComplete += HandleHandshakeComplete;
    }

    private void HandleHandshakeComplete(ClientSession cs)
    {
        // No transport endpoint (e.g. a bare session in a unit test) → spawn now.
        if (cs.RemoteEndpoint == null)
        {
            OnHandshakeComplete(cs);
            return;
        }

        // Mirror C++ do_await_nmt_join(): poll MapLoaded, sending keepalives in
        // between. A 120s safety timeout advances anyway rather than hanging.
        _ = Task.Run(async () =>
        {
            const int loadWaitTimeoutMs = 120_000;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                while (!cs.MapLoaded && sw.ElapsedMilliseconds < loadWaitTimeoutMs
                       && !_cts.IsCancellationRequested)
                {
                    await Task.Delay(500, _cts.Token);
                    if (cs.MapLoaded) break;
                    SendKeepalive(cs);
                }
            }
            catch (OperationCanceledException) { /* shutting down */ }
            OnHandshakeComplete(cs);
        }, _cts.Token);
    }

    /// <summary>Allocate the block + build the 4 Session-G bunches for one client,
    /// frame them into S&gt;C game packets, send them, and signal world-ready.
    /// Safe to call once per client (guarded by ClientPhase).</summary>
    public PlayerPawnSequence OnHandshakeComplete(ClientSession cs)
    {
        if (cs.Phase == ClientPhase.Connected) return new PlayerPawnSequence();

        var block = _alloc.AllocatePlayerBlock(cs.ClientKey);
        var profile = new SpawnProfile { CharacterName = ResolveCharacterName(cs) };

        // PC RepLayout tail (captured), spliced verbatim; tolerant if missing.
        byte[] pcTail;
        int pcTailBits;
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_tail_bytes.bin");
            pcTail = File.ReadAllBytes(path);
            pcTailBits = pcTail.Length * 8;
        }
        catch (FileNotFoundException)
        {
            pcTail = Array.Empty<byte>();
            pcTailBits = 0;
        }

        var seq = PlayerPawnSplicer.Assemble(block, profile, pcTail, pcTailBits);

        // Store on the session for Phase F transport framing.
        cs.PendingSpawnBunches.Clear();
        cs.PendingSpawnBunches.AddRange(seq.AllBunches());

        // Frame each Session-G bunch into a proper S>C game packet and send it.
        // The outer (packet-level) sequence number is advanced inside
        // GamePacketBuilder.BuildGamePacket (mirrors C++ wrap_and_send_with_state).
        if (cs.RemoteEndpoint != null)
        {
            foreach (var bunch in seq.AllBunches())
            {
                var packet = new GamePacketBuilder().BuildGamePacket(cs, bunch);
                _transport.Send(cs.RemoteEndpoint, packet);
            }
        }

        cs.Phase = ClientPhase.Connected;
        OnClientWorldReady?.Invoke(cs);
        return seq;
    }

    private void SendKeepalive(ClientSession cs)
    {
        if (cs.RemoteEndpoint == null) return;
        var packet = new GamePacketBuilder().BuildKeepalive(cs);
        _transport.Send(cs.RemoteEndpoint, packet);
    }

    /// <summary>
    /// Resolve the spawn character name from the persistent store. The game
    /// client carries the PlayReply token into the StatelessConnect handshake;
    /// we look that up first, then fall back to the most-recent selection so a
    /// client that omits the token still spawns a real (last-selected) character.
    /// Returns the canned "MyHero" only when no store/selection is available.
    /// </summary>
    private string ResolveCharacterName(ClientSession cs)
    {
        if (_store == null) return "MyHero";
        Aoc.Store.Selection? sel = null;
        if (!string.IsNullOrEmpty(cs.Token)) sel = _store.GetSelectionByToken(cs.Token);
        sel ??= _store.GetLatestSelection();
        if (sel == null) return "MyHero";
        var ch = _store.GetCharacter(sel.CharacterId);
        return ch?.Name ?? "MyHero";
    }

    public void Dispose() => _cts.Cancel();
}
