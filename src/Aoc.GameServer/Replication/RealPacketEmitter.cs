using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;
using System.Numerics;

namespace Aoc.GameServer.Replication
{
    /// <summary>
    /// Real emitter: builds replication bunches and sends them to the client over the UDP game-world
    /// transport. Replaces the no-op <see cref="RecordingEmitter"/> so the 20 Hz tick actually drives
    /// the real client (spawns NPCs / world objects, etc.). Phase 6a emission spine.
    /// </summary>
    public sealed class RealPacketEmitter : IPacketEmitter
    {
        private readonly IGameTransport _transport;
        private readonly Func<string, ClientSession?> _resolveSession;
        private readonly NetGuidAllocator _alloc;
        private readonly SchemaRegistry _schemas;
        private readonly ChannelAllocator _channels;

        public RealPacketEmitter(IGameTransport transport, Func<string, ClientSession?> resolveSession,
            NetGuidAllocator alloc, SchemaRegistry schemas, ChannelAllocator channels)
        {
            _transport = transport;
            _resolveSession = resolveSession;
            _alloc = alloc;
            _schemas = schemas;
            _channels = channels;
        }

        public void EmitSpawn(string clientKey, SimulationActor actor)
        {
            ClientSession? session = _resolveSession(clientKey);
            if (session == null)
            {
                Console.Error.WriteLine($"[EmitSpawn] !! session NOT FOUND for clientKey={clientKey} guid={actor.NetGuid} — drop (the visibility clientKey does not match a live session)");
                return;
            }
            if (session.RemoteEndpoint == null)
            {
                Console.Error.WriteLine($"[EmitSpawn] !! session for clientKey={clientKey} has NO RemoteEndpoint — drop");
                return;
            }
            Console.Error.WriteLine($"[EmitSpawn] >> spawning guid={actor.NetGuid} type={actor.Type} to {clientKey}");

            uint channel = _channels.Allocate(clientKey, actor.NetGuid);
            ushort chSeq = session.NextReliableChSeq(channel);
            Console.Error.WriteLine($"[EmitSpawn]    channel={channel} chSeq={chSeq}");

            // Register the NPC's actor NetGUID with the client (class path) before the spawn bunch,
            // mirroring the player's NetGUIDAssign pre-registration in NativeConnectSequencer.
            FIntrepidNetworkGUID actorGuid = new FIntrepidNetworkGUID
            {
                ObjectId = actor.NetGuid,
                ServerId = 60,
                Randomizer = SpawnEmitters.RandomHash(actor.NetGuid),
            };
            
            SendNetGuidAssign(session, actorGuid, AssetStrings.AssetPaths.PlayerPawn);

            ActorSchema schema = _schemas.GetSchema(actor.Type) ?? new ActorSchema { Type = actor.Type };

            EmitContext context = new EmitContext
            {
                Channel = channel,
                ChSequence = chSeq,
                IsReliable = true,
                IsControl = true,
                BOpen = true,
                ExplicitHasPme = true,
                HasPmeValue = true,
                PackageMapExports = SpawnEmitters.BuildPawnArchetypeExportEntries(),
            };

            Ue5BitWriter bunch = new Ue5BitWriter(2048);
            new ActorBuilder().BuildSpawn(schema, actor.Runtime, context, bunch);

            // S1: fresh packet per bunch + resend-until-acked (the 2026-09-30 ledger showed the
            // NPC spawn bunch lost with chSeq 0 and never retransmitted).
            byte[] bunchBytes = bunch.ToArray();
            ReliableDelivery.SendReliable(session,
                pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                channel, chSeq, bunchBytes, Environment.TickCount64);
            Console.Error.WriteLine($"[EmitSpawn] << sent {bunchBytes.Length}B spawn bunch for guid={actor.NetGuid} (ch={channel}, bunchBits={bunch.BitPosition})");
        }

        public void EmitDestroy(string clientKey, ulong netGuid)
        {
            ClientSession? session = _resolveSession(clientKey);
            if (session?.RemoteEndpoint == null) { return; }

            uint channel = _channels.GetChannel(clientKey, netGuid);
            if (channel == 0) { return; }

            ushort chSeq = session.NextReliableChSeq(channel);

            EmitContext context = new EmitContext
            {
                Channel = channel,
                ChSequence = chSeq,
                IsReliable = true,
                IsControl = true,
                BClose = true,
            };

            Ue5BitWriter bunch = new Ue5BitWriter(256);
            new ActorBuilder().BuildDestroy(context, bunch);

            byte[] bunchBytes = bunch.ToArray();
            ReliableDelivery.SendReliable(session,
                pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                channel, chSeq, bunchBytes, Environment.TickCount64);
        }

        /// <summary>
        /// Phase 6b: wire ActorBuilder.BuildDelta here. For 6a the spine only needs spawns.
        /// </summary>
        /// <param name="clientKey"></param>
        /// <param name="actor"></param>
        /// <param name="state"></param>
        public void EmitPropertyDelta(string clientKey, SimulationActor actor, ActorState state)
        {
            
        }

        /// <summary>
        /// Phase 6b: emit an FRepMovement delta. Not needed for the 6a proof-of-loop.
        /// </summary>
        /// <param name="clientKey"></param>
        /// <param name="netGuid"></param>
        /// <param name="newLocation"></param>
        /// <param name="velocity"></param>
        public void EmitMovement(string clientKey, ulong netGuid, Vector3 newLocation, Vector3 velocity)
        {
            
        }

        private void SendNetGuidAssign(ClientSession session, FIntrepidNetworkGUID netGuid, string path)
        {
            if (session.RemoteEndpoint == null) { return; }

            ushort seq = (ushort)(session.ReliableSeq & 0x3FF);
            var ctx = new NmtBunchContext { ChSequence = seq, OpensChannel = false };
            session.ReliableSeq = (ushort)((session.ReliableSeq + 1) & 0xFFF);

            Ue5BitWriter bunch = NmtBuilder.BuildNetGuidAssign(ctx, netGuid, path);
            byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunch.ToArray());
            _transport.Send(session.RemoteEndpoint, packet);
        }
    }
}
