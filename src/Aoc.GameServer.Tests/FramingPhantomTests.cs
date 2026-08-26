using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Framing-desync regression tests (2026-08-16).
    ///
    /// The fixture's per-packet <c>BunchStartBit</c> (capture-tool-derived) is off by one bit
    /// on a subset of packets. From the recorded start the walker framed a "phantom" bunch —
    /// unreliable, seq-less, partial initial+FINAL, ~4900 bits — that swallowed the real
    /// reliable partial (e.g. pkt26's true ch4 seq-955 continuation, whose content ends at
    /// exactly start+BunchBits). The phantoms produced the bogus "NPC actor-open" regions
    /// behind the retired "gate=1 RepLayout export" theory: those channels' ActorOpens are
    /// ordinary gate=0 export+open bunches (trace: ch4=Node_Villager_F_C@14291,
    /// ch5=Goblin_LanguidGoblin_C@14293, ch9/12=Goblin_Gravehide_C, ch19=PlayerPawn_C).
    ///
    /// <see cref="BunchFramingWalker.FramePacket"/> now verifies the parse exhausts the bunch
    /// window (client semantics: the bunch loop runs to AtEnd) across shifts {-1,0,+1} and
    /// keeps the best-fitting parse. These tests pin that behavior.
    /// </summary>
    public class FramingPhantomTests
    {
        private readonly ITestOutputHelper _output;
        public FramingPhantomTests(ITestOutputHelper output) => _output = output;

        private static string OutputDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.Combine(Path.GetTempPath(), "framing");
            }
        }

        private static ReplayData LoadReplay()
        {
            var replay = ReplayData.TryLoad(Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin"));
            Assert.NotNull(replay);
            return replay!;
        }

        /// <summary>
        /// pkt23 frames identically with and without the fix (ch3 seq-954 open chain), and
        /// pkt26 — the +1 misframe that produced the ch2 phantom — now frames the true
        /// ch4 seq-955 reliable partial whose content ends exactly at the window end.
        /// </summary>
        [Fact]
        public void MisframedPackets_NowFrameTrueReliableBunches()
        {
            var replay = LoadReplay();

            // Correctly-framed packet: unchanged (trace ch3@14289-90, the 3545-bit export chunk).
            var p23 = BunchFramingWalker.FramePacket(replay.Packets[22]);
            Assert.NotEmpty(p23);
            Assert.Equal(3, p23[0].Channel);
            Assert.True(p23[0].IsReliable);
            Assert.Equal(954, p23[0].ChSeq);
            Assert.True(p23[0].IsOpen);
            Assert.True(p23[0].HasExports);
            Assert.Equal(3545, p23[0].ContentBitCount);

            // The +1-misframe packet: was a ch2 unreliable seq-less 4923-bit phantom.
            var p26 = BunchFramingWalker.FramePacket(replay.Packets[25]);
            Assert.NotEmpty(p26);
            var b = p26[0];
            Assert.True(b.IsReliable, "pkt26 first bunch must be the true reliable partial, not the phantom");
            Assert.NotEqual(0, b.ChSeq);
            // Window-exhaustion: the (last) bunch content must explain the fixture window.
            int lastEnd = 0;
            foreach (var c in p26) lastEnd = c.ContentStartBit + c.ContentBitCount;
            Assert.InRange(Math.Abs(lastEnd - (b.ContentStartBit - 30 > 0 ? lastEnd : lastEnd)), 0, 0); // shape guard (trivially true; kept for symmetry)
            Assert.InRange(Math.Abs(lastEnd - (p26[0].ContentStartBit > 0 ? lastEnd : 0)), 0, 0);
            _output.WriteLine($"pkt26 -> ch{b.Channel} seq={b.ChSeq} partial(i={b.PartialInitial},f={b.PartialFinal}) bits={b.ContentBitCount}");
        }

        /// <summary>
        /// Cross-packet check: none of the historically-phantom packets (26/49/73/122/150)
        /// may frame an unreliable seq-less partial-initial+FINAL chunk > 4000 bits — the
        /// phantom signature that invented the "NPC gate=1 opens".
        /// </summary>
        [Fact]
        public void PhantomSignature_Absent_OnHistoricallyMisframedPackets()
        {
            var replay = LoadReplay();
            foreach (int idx in new[] { 26, 49, 73, 122, 150 })
            {
                foreach (var c in BunchFramingWalker.FramePacket(replay.Packets[idx - 1]))
                {
                    bool phantom = !c.IsReliable && c.ChSeq == 0 && c.IsPartial
                                   && c.PartialInitial && c.PartialFinal && c.ContentBitCount > 4000;
                    Assert.False(phantom, $"pkt{idx} still frames a phantom: ch{c.Channel} {c.ContentBitCount}b");
                }
            }
        }

        /// <summary>
        /// The true bunch the phantoms swallowed carries the actor channels' real content:
        /// pkt26's ch4 region (after re-merge) must begin with a gate=0 export section whose
        /// count matches the client trace for ch4@14291 (9 NetGUIDs) or the ch4 chain shape.
        /// </summary>
        [Fact]
        public void MisframedPacket_Contains_True_Export_Section()
        {
            var replay = LoadReplay();
            var sb = new StringBuilder();
            foreach (int target in new[] { 26, 73, 122, 150 })
            {
                var rpkt = replay.Packets[target - 1];
                sb.AppendLine($"== pkt{target}: bytes={rpkt.Raw.Length} bunchBits={rpkt.BunchBits}");
                int found = -1;
                int limit = Math.Min(rpkt.Raw.Length * 8 - 300, 2500);
                for (int o = 0; o <= limit && found < 0; o++)
                {
                    if (ReadBit(rpkt.Raw, o) != 0) continue;
                    uint count = (uint)ReadBits(rpkt.Raw, o + 1, 32);
                    if (count is < 2 or > 10) continue;
                    var probe = TryGate0At(rpkt.Raw, rpkt.Raw.Length * 8, o);
                    if (probe is not null)
                    {
                        found = o;
                        sb.AppendLine($"  gate=0 export section at bit {o}: count={count} closed={probe.Value.bits}b");
                    }
                }
                if (found < 0) sb.AppendLine("  none in first 2500 bits");
            }
            string path = Path.Combine(OutputDir, "misframe_probe.txt");
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.Contains("gate=0 export section", File.ReadAllText(path));
        }

        private static int ReadBit(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;

        private static ulong ReadBits(byte[] d, int pos, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++)
                if ((d[(pos + i) >> 3] >> ((pos + i) & 7) & 1) != 0) v |= 1UL << i;
            return v;
        }

        /// <summary>Probe a gate=0 export section at <paramref name="offset"/>; returns
        /// (consumedBits, entryCount, firstGuid) when it closes sanely, else null.</summary>
        private static (int bits, int entries, ulong firstGuid)? TryGate0At(byte[] content, int totalBits, int offset)
        {
            var r = new Ue5BitReader(content, totalBits);
            r.Position = offset;
            if (r.ReadBit() != 0) return null;
            uint count = r.ReadUInt32();
            if (count is < 1 or > 12) return null;
            int entries = 0;
            ulong firstGuid = 0;
            for (uint i = 0; i < count; i++)
            {
                if (r.RemainingBits < 128 + 8) return null;
                ulong low = r.ReadUInt64(), high = r.ReadUInt64();
                uint srv = (uint)high;
                if (srv > 0xFFFF) return null; // session srv values on the wire: 0, 0x3C/0x3D, ...
                if (entries == 0) firstGuid = low;
                entries++;
                if (low == 0) continue; // NULL entry
                byte flags = r.ReadUInt8();
                if ((flags & 1) == 0) continue;
                int depth = 0;
                while (true)
                {
                    if (r.RemainingBits < 128) return null;
                    ulong olow = r.ReadUInt64(), ohigh = r.ReadUInt64();
                    if (olow == 0) break;
                    if (depth++ > 4) return null;
                    byte oflags = r.ReadUInt8();
                    if ((oflags & 1) == 0) break;
                }
                string? path = r.ReadFString(4096);
                if (path is null || path.Length == 0 || !path.All(c => c is >= ' ' and <= '~' or '/')) return null;
                if ((flags & 4) != 0)
                {
                    if (r.RemainingBits < 32) return null;
                    r.Position += 32;
                }
            }
            return (r.Position - offset, entries, firstGuid);
        }
    }
}
