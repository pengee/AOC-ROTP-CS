using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// PIN probe (schema-order-independent). From IDA: a replicated UObject* property is serialized
    /// by sub_42875A0 -> sub_42740F0 as a BARE 128-bit IntrepidNetGUID (low 64 bits = ObjectId),
    /// with NO SIP(payload) wrapper and NO control bit for normal known refs. So every object reference
    /// in the post-V3 property substream is a 128-bit GUID whose first 64 bits are the referenced actor's
    /// ObjectId (the same value that appears as the SNA actor GUID on that actor's open channel).
    ///
    /// Strategy: reassemble ALL actor-open channels, record each channel's SNA actor GUID (ObjectId) and
    /// archetype, then for each player-pawn channel scan the post-V3 bit region for a 64-bit LE window
    /// equal to ANY other channel's actor GUID. Matches reveal the Controller (-> PlayerController) and
    /// PlayerState (-> PlayerState) references. The pawn that references a NON-pawn channel is the LOCAL
    /// pawn; the referenced non-pawn channel is the local PlayerController (and the PS channel is the
    /// local PlayerState). No handle-order assumption required. Output -> Debugging/output/pawn_pin.txt
    /// </summary>
    public sealed class ReplayPawnPin
    {
        private readonly ITestOutputHelper _output;
        public ReplayPawnPin(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;

        private static string ReportPath
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output", "pawn_pin.txt");
                return Path.Combine(Path.GetTempPath(), "pawn_pin.txt");
            }
        }

        private sealed class Chan
        {
            public int Channel;
            public ulong ActorGuid;
            public ulong ArchetypeGuid;
            public uint ServerId;
            public uint Randomizer;
            public byte[]? Content;
            public int ContentBits;
            public int PostV3Start;
        }

        [Fact]
        public void PinLocalPawnAndPlayerState()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var channels = new Dictionary<int, Chan>();
            var decoded = new HashSet<int>();

            var reasm = new PartialReassembler(
                OnRegion,
                filterNonActorChannels: true,
                onExport: null);

            void OnRegion(CompletedRegion region)
            {
                if (!channels.TryGetValue(region.Channel, out var c)) return;
                if (decoded.Contains(region.Channel)) return;
                if (region.ContentBits < 384) return;

                var r = new Ue5BitReader(region.Content, region.ContentBits);
                r.SetBunchEnd(region.ContentBits);
                var g = IntrepidNetGuid.Read(ref r);
                c.ActorGuid = g.ObjectId;
                c.ServerId = g.ServerId;
                c.Randomizer = g.Randomizer;
                c.ArchetypeGuid = IntrepidNetGuid.Read(ref r).ObjectId;
                _ = IntrepidNetGuid.Read(ref r).ObjectId; // level

                // SNA -> V3 content-block start (after 3 GUIDs + transform + residual).
                SpawnHeaderReader.ReadSpawnTransformTail(ref r);
                int v3Start = r.Position;

                // Walk V3 blocks to find the post-V3 property substream start.
                var v3r = new Ue5BitReader(region.Content, region.ContentBits);
                v3r.Position = v3Start;
                int blocks = 0;
                while (true)
                {
                    var block = ContentBlockReader.ReadBlock(ref v3r, forceUnconditionalGuid: true);
                    if (block is null) break;
                    if (++blocks > 64) break;
                }
                c.PostV3Start = v3r.Position;

                c.Content = region.Content.ToArray();
                c.ContentBits = region.ContentBits;
                decoded.Add(region.Channel);
            }

            int pktIdx = 0;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) { pktIdx++; continue; }
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Kind == BunchType.ActorOpen)
                    {
                        if (!channels.TryGetValue(chunk.Channel, out var c))
                            channels[chunk.Channel] = c = new Chan { Channel = chunk.Channel };
                    }
                    reasm.Feed(chunk, rpkt.Raw);
                }
                pktIdx++;
            }
            reasm.AbandonAll();

            // Build guid -> channel map keyed by the FULL 128-bit SNA actor GUID
            // (ObjectId + ServerId + Randomizer). Matching only ObjectId produces false positives
            // because two different objects on different servers can share an ObjectId, and transform
            // region bits can coincidentally equal an ObjectId.
            var guidToChan = new Dictionary<(ulong ObjId, uint ServerId, uint Randomizer), int>();
            foreach (var c in channels.Values)
                if (c.ActorGuid != 0 && !guidToChan.ContainsKey((c.ActorGuid, c.ServerId, c.Randomizer)))
                    guidToChan[(c.ActorGuid, c.ServerId, c.Randomizer)] = c.Channel;

            var sb = new StringBuilder();
            sb.AppendLine($"Actor-open channels: {channels.Count}");
            sb.AppendLine($"Distinct actor GUIDs: {guidToChan.Count}");
            sb.AppendLine($"Pawn channels (arch=0x{PawnArchetype:X16}): {channels.Values.Count(c => c.ArchetypeGuid == PawnArchetype)}");
            sb.AppendLine();

            // Full channel topology dump (SNA actor GUID + archetype), to verify PC/PS channels exist.
            sb.AppendLine("=== ALL CHANNELS (ch, actorObjId, serverId, randomizer, archetypeObjId) ===");
            foreach (var c in channels.Values.OrderBy(c => c.Channel))
            {
                ulong obj = c.ActorGuid;
                ulong server = c.ServerId & 0xFFFFFFFFu;
                ulong rand = c.Randomizer & 0xFFFFFFFFu;
                sb.AppendLine($"  ch{c.Channel} actor=0x{obj:X16} srv=0x{server:X8} rnd=0x{rand:X8} arche=0x{c.ArchetypeGuid:X16} postV3@{c.PostV3Start} bits={c.ContentBits}");
            }
            sb.AppendLine();

            // Build the full cross-channel reference graph from every open bunch's content:
            // for each channel, scan the whole bitstream for a 64-bit LE window equal to any other
            // channel's SNA actor GUID (ObjectId). This reveals every actor->actor reference edge
            // present in the open bunches (including any PC->pawn or PlayerState->pawn link).
            var pawns = channels.Values.Where(c => c.ArchetypeGuid == PawnArchetype && c.Content is not null)
                .OrderBy(c => c.Channel).ToList();

            var edges = new List<(int from, int bit, ulong guid, int to, ulong toArch)>();
            foreach (var c in channels.Values.Where(c => c.Content is not null && c.ContentBits >= 128)
                         .OrderBy(c => c.Channel))
            {
                var r = new Ue5BitReader(c.Content!, c.ContentBits);
                r.SetBunchEnd(c.ContentBits);
                int end = c.ContentBits - 128;
                for (int off = 0; off <= end; off++)
                {
                    r.Position = off;
                    // Read the full 128-bit IntrepidNetGUID (4 x uint32 LSB-first): ObjectIdLo, ObjectIdHi, ServerId, Randomizer.
                    uint olo = (uint)r.ReadBits(32);
                    uint ohi = (uint)r.ReadBits(32);
                    uint srv = (uint)r.ReadBits(32);
                    uint rnd = (uint)r.ReadBits(32);
                    ulong objId = olo | ((ulong)ohi << 32);
                    var key = (objId, srv, rnd);
                    if (guidToChan.TryGetValue(key, out int to) && to != c.Channel)
                        edges.Add((c.Channel, off, objId, to, channels[to].ArchetypeGuid));
                }
            }

            sb.AppendLine($"=== CROSS-CHANNEL REFERENCE EDGES (from open-bunch content): {edges.Count} ===");
            foreach (var e in edges.OrderBy(e => e.from).ThenBy(e => e.bit))
            {
                string tag = e.toArch == PawnArchetype ? "[PAWN]" : "[non-pawn]";
                sb.AppendLine($"  ch{e.from} --(bit {e.bit}, 0x{e.guid:X16})--> ch{e.to} arch=0x{e.toArch:X16} {tag}");
            }
            sb.AppendLine();

            // Incoming edges to each pawn: which channels reference this pawn? The LOCAL pawn is the
            // one referenced by the PlayerController / PlayerState.
            sb.AppendLine("=== INCOMING EDGES TO PAWNS (who references each pawn) ===");
            foreach (var p in pawns)
            {
                var inc = edges.Where(e => e.to == p.Channel).ToList();
                if (inc.Count == 0)
                    sb.AppendLine($"  ch{p.Channel} actor=0x{p.ActorGuid:X16}: (no incoming refs in open bunches)");
                else
                    foreach (var e in inc)
                        sb.AppendLine($"  ch{p.Channel} actor=0x{p.ActorGuid:X16} <-- ch{e.from} (bit {e.bit})");
            }
            sb.AppendLine();

            // Edges originating from the PlayerController candidate (ch3, arch 0x309FD7F5912A3C33)
            // and from any PlayerState candidate (the most common non-pawn archetype).
            sb.AppendLine("=== EDGES FROM PC/PLAYERSTATE CANDIDATES ===");
            var pcArch = 0x309FD7F5912A3C33UL;
            var psArch = 0xC3E8EE6168429C0DUL;
            foreach (var archName in new[] { ("PC", pcArch), ("PS", psArch) })
            {
                var srcs = channels.Values.Where(c => c.ArchetypeGuid == archName.Item2).Select(c => c.Channel).ToHashSet();
                var outEdges = edges.Where(e => srcs.Contains(e.from)).ToList();
                sb.AppendLine($"  [{archName.Item1} arche=0x{archName.Item2:X16}] channels: {string.Join(",", srcs.OrderBy(x => x))}  out-edges: {outEdges.Count}");
                foreach (var e in outEdges)
                    sb.AppendLine($"    ch{e.from} --(bit {e.bit})--> ch{e.to} arch=0x{e.toArch:X16} {(e.toArch == PawnArchetype ? "[PAWN]" : "")}");
            }
            sb.AppendLine();

            File.WriteAllText(ReportPath, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(pawns.Count > 0);
        }
    }
}
