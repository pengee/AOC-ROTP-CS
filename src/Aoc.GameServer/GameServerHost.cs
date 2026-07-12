// Phase F — composition root for the live game server. Binds the UDP game
// transport (7229), drives the StatelessConnect handshake, and on handshake
// completion triggers the native connect sequencer (which builds + frames the
// PC/Pawn/PlayerState/NameUpdate spawn bunches). Runs the replication tick.

using System;
using System.Net;
using System.Threading;
using Aoc.GameServer.Net;
using Aoc.GameServer.Replication;
using Aoc.GameServer.World;
using Aoc.GameServer.Wire;
using Aoc.Store;

namespace Aoc.GameServer;

public sealed class GameServerHost : IDisposable
{
    private readonly NetGuidAllocator _alloc = new();
    private readonly Net.GameServer _server;
    private readonly UdpGameTransport _transport;
    private readonly NativeConnectSequencer _sequencer;
    private readonly WorldClock _clock = new();
    private readonly EventBus _bus = new();
    private readonly ActorRegistry _registry;
    private readonly VisibilityManager _visibility = new();
    private readonly BroadcastManager _broadcast;
    private Timer? _replicationTick;
    private bool _started;

    public GameServerHost(GameServerConfig? config = null, IEmulatorStore? store = null)
    {
        _server = new Net.GameServer(config ?? new GameServerConfig());
        _transport = new UdpGameTransport(_server);
        _sequencer = new NativeConnectSequencer(_server, _alloc, _transport, store);
        _registry = new ActorRegistry(_bus, _clock);
        _broadcast = new BroadcastManager(_bus, _registry, _visibility, new RecordingEmitter());
        _broadcast.InstallSubscriptions();
        // NMT control-channel replies / keepalives are pushed via this callback
        // (the server is otherwise a pure request/response handler).
        _server.SendPacket = (cs, bytes) =>
        {
            if (cs.RemoteEndpoint != null) _transport.Send(cs.RemoteEndpoint, bytes);
        };
        _sequencer.WireHandshake();
        // Register clients with the broadcast manager only once the world is
        // ready (after the player spawn is delivered), so property/movement
        // deltas fan out after LoadMap — not before. Spawn bunches are delivered
        // directly by the sequencer; OnClientWorldReady fires at that point.
        _sequencer.OnClientWorldReady += cs => _broadcast.AddClient(cs.ClientKey);
    }

    public int Port => _transport.Port;

    public void Start()
    {
        if (_started) return;
        _started = true;
        _transport.Start();
        // Replication tick at the configured cadence (default 20 Hz).
        var tick = new TickConfig();
        int intervalMs = (int)(1_000_000 / tick.ReplicationHz / 1000);
        _replicationTick = new Timer(_ => _broadcast.Tick(), null, 0, intervalMs);
    }

    public void Stop()
    {
        _replicationTick?.Dispose();
        _replicationTick = null;
        _sequencer.Dispose();
        if (_started)
        {
            _transport.Stop();
            _started = false;
        }
    }

    public void Dispose() => Stop();
}
