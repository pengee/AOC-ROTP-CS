// Phase E — NativeConnectSequencer (port of net/native_connect_sequencer.*).
// On handshake-complete, allocate a NetGUID player block, build the
// PC/Pawn/PlayerState/NameUpdate spawn bunches via SpawnEmitters +
// PlayerPawnSplicer + NameUpdateBunch, store them on the ClientSession, and
// (if a remote endpoint is known) send them via the UdpGameTransport.

using System;
using System.IO;
using System.Net;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Store;

namespace Aoc.GameServer.Net;

public sealed class NativeConnectSequencer
{
    private readonly GameServer _server;
    private readonly NetGuidAllocator _alloc;
    private readonly UdpGameTransport _transport;
    private readonly IEmulatorStore? _store;
    private bool _subscribed;

    public NativeConnectSequencer(GameServer server, NetGuidAllocator alloc, UdpGameTransport transport, IEmulatorStore? store = null)
    {
        _server = server;
        _alloc = alloc;
        _transport = transport;
        _store = store;
    }

    /// <summary>Wire to GameServer.HandshakeComplete (idempotent).</summary>
    public void WireHandshake()
    {
        if (_subscribed) return;
        _subscribed = true;
        _server.HandshakeComplete += HandleHandshakeComplete;
    }

    /// <summary>Allocate the block + build the 4 Session-G bunches for one client.</summary>
    public PlayerPawnSequence OnHandshakeComplete(ClientSession cs)
    {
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
        return seq;
    }

    private void HandleHandshakeComplete(ClientSession cs) => OnHandshakeComplete(cs);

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
}
