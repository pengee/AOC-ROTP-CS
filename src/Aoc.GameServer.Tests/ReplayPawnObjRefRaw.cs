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
    /// v4: walk the ENTIRE ch=78 post-V3 handle stream (ReadPropertyChangeHeader grammar:
    /// SerializeInt(handle,31) + SIP(payloadBits) + value) and dump every property. Object
    /// handles (15=PlayerState, 16=Controller) carry a 72-bit value — a COMPRESSED package-map
    /// NetGUID (NOT the 128-bit FIntrepidNetworkGUID of SNA/InternalLoadObject). We capture the
    /// full 72 bits (low-64 + high-8, no >>64 UB) plus the clean-terminator tail so the exact
    /// bit layout can be cracked against the known oracle GUIDs.
    ///
    /// Output -> Debugging/output/pawn_objref_raw.txt
    /// </summary>
    public sealed class ReplayPawnObjRefRaw
    {
        private readonly ITestOutputHelper _output;
        public ReplayPawnObjRefRaw(ITestOutputHelper output) => _output = output;

        private const int TargetChannel = 78;
        private const int MaxHandle = 31;

        private static string ReportPath
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output", "pawn_objref_raw.txt");
                return Path.Combine(Path.GetTempPath(), "pawn_objref_raw.txt");
            }
        }

        [Fact]
        public void Dump()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            byte[]? content = null;
            int contentBits = 0;

            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: false);
            void OnRegion(CompletedRegion region)
            {
                if (region.Channel != TargetChannel) return;
                if (content is not null) return;
                if (region.ContentBits < 384) return;
                content = region.Content;
                contentBits = region.ContentBits;
            }

            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();
            Assert.NotNull(content);

            var r = new Ue5BitReader(content, contentBits);
            r.SetBunchEnd(contentBits);
            IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r);
            SpawnHeaderReader.ReadSpawnTransformTail(ref r);
            while (true)
            {
                var block = ContentBlockReader.ReadBlock(ref r, forceUnconditionalGuid: true);
                if (block is null) break;
            }

            var sb = new StringBuilder();
            sb.AppendLine($"ch={TargetChannel} postV3 start bit={r.Position} of {contentBits}");
            sb.AppendLine($"handle 15 = PlayerState, handle 16 = Controller (APlayerPawnSchema)");
            sb.AppendLine();

            var rv = new Ue5BitReader(content, contentBits);
            rv.Position = r.Position; rv.SetBunchEnd(contentBits);

            int idx = 0;
            bool cleanTerm = false;
            var all = new List<string>();
            while (rv.Position + 8 < contentBits)
            {
                int startBit = rv.Position;
                uint handle = rv.ReadSerializeIntFull((uint)MaxHandle);
                if (handle >= MaxHandle) { all.Add($"  [TERMINATOR handle={handle} @bit {startBit}]"); cleanTerm = true; break; }
                ulong? sip = rv.ReadSip();
                if (sip is null) { all.Add($"  h{handle} SIP-overflow @bit {startBit}"); break; }
                int payloadBits = (int)sip;
                if (payloadBits > 4096 || rv.Position + payloadBits > contentBits) { all.Add($"  h{handle} payload={payloadBits} OVERFLOW @bit {startBit}"); break; }

                ulong lo = rv.ReadBits(Math.Min(payloadBits, 64));
                ulong hi = 0;
                if (payloadBits > 64) hi = rv.ReadBits(payloadBits - 64);
                idx++;
                string name = handle == 15 ? "PlayerState" : handle == 16 ? "Controller" : "";
                string raw = BytesLE(lo, hi, payloadBits);
                bool obj = payloadBits is >= 40 and <= 80;
                string line = $"prop#{idx} h{handle} {(name.Length > 0 ? $"({name}) " : "")}bits={payloadBits} @{startBit} rawLE(72max)={raw}";
                all.Add(line);
                if (obj) sb.AppendLine("--- " + line);
            }

            sb.AppendLine();
            sb.AppendLine($"=== FULL WALK (cleanTerminator={cleanTerm}) ===");
            foreach (var l in all) sb.AppendLine(l);

            File.WriteAllText(ReportPath, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }

        private static string BytesLE(ulong lo, ulong hi, int n)
        {
            var bytes = new List<string>();
            for (int b = 0; b * 8 < n; b++)
            {
                byte x = 0;
                if (b < 8) x = (byte)(lo >> (b * 8));
                else x = (byte)(hi >> ((b - 8) * 8));
                bytes.Add($"0x{x:X2}");
            }
            return string.Join(" ", bytes);
        }
    }
}
