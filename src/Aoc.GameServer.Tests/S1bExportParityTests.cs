using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Sweep S1b (2026-12-17) — validates <see cref="PartialReassembler.StripExportSection"/> against the
    /// CLIENT's own export-section accounting at whole-capture scale.
    ///
    /// The genuine session ran with <c>LogNetPackageMap</c> at VeryVerbose, so the client logged every
    /// <c>UPackageMapClient::ReceiveNetGUIDBunch … ChIndex C</c> window and its terminator
    /// <c>ReceiveNetGUIDBunch end. BitPos: N</c> — the exact number of bits the client spent on that bunch's
    /// NetGUID export section. <see cref="Debugging/s1_log_channel_map.py"/> harvests those into
    /// <c>Debugging/output/s1-log-guidbunch-bitpos.tsv</c> (channel, packet id, ch sequence, num guids,
    /// export bits). Joining that on (channel, ch sequence) against the bits our own
    /// <see cref="GtContentPath.WalkReplay"/> records as <see cref="GtBunchRecord.ExportBits"/> compares
    /// ~2.8k independent client measurements against our parser — the byte-side half of
    /// <c>docs/plans/PLAN - Offline Post-Spawn Evidence Sweep.md</c> S1b.
    /// </summary>
    public sealed class S1bExportParityTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private static string ResolveRepoPath(params string[] parts)
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        string p = Path.Combine(new[] { d.FullName }.Concat(parts).ToArray());
                        return File.Exists(p) ? p : "";
                    }
                }
            }
            return "";
        }

        [Fact]
        public void StripExportSection_MatchesClientReportedBitPos()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            string oraclePath = ResolveRepoPath("Debugging", "output", "s1-log-guidbunch-bitpos.tsv");
            Assert.True(oraclePath.Length > 0,
                "oracle missing: Debugging/output/s1-log-guidbunch-bitpos.tsv (generate with Debugging/s1_log_channel_map.py)");

            // oracle: (channel, chSequence) -> client-reported export-section bits
            var client = new Dictionary<(int Ch, int Seq), int>();
            foreach (string line in File.ReadLines(oraclePath).Skip(1))
            {
                string[] f = line.Split('\t');
                if (f.Length < 5) continue;
                if (!int.TryParse(f[0], out int ch) || !int.TryParse(f[2], out int seq)) continue;
                if (!int.TryParse(f[4], out int bits)) continue;   // windows without a logged terminator
                client[(ch, seq)] = bits;
            }
            Assert.NotEmpty(client);

            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);
            List<GtPacketWalk> walks = GtContentPath.WalkReplay(replay!);

            int compared = 0, exact = 0;
            long clientBitTotal = 0, ourBitTotal = 0;
            var mismatchSamples = new List<string>();
            foreach (GtPacketWalk w in walks)
            {
                foreach (GtBunchRecord b in w.Bunches)
                {
                    if (b.CheckSeq <= 0) continue;
                    if (!client.TryGetValue((b.Channel, b.CheckSeq), out int expected)) continue;
                    compared++;
                    clientBitTotal += expected;
                    ourBitTotal += b.ExportBits;
                    if (b.ExportBits == expected) { exact++; continue; }
                    if (mismatchSamples.Count < 15)
                        mismatchSamples.Add(
                            $"ch{b.Channel} chSeq={b.CheckSeq} client={expected} ours={b.ExportBits} " +
                            $"(pktIdx {b.PktIdx}, declaredBDB {b.DeclaredBDB}, blocks {b.BlockCount})");
                }
            }

            double rate = compared == 0 ? 0 : (double)exact / compared;
            output.WriteLine($"client windows={client.Count}  compared={compared}  exact={exact}  rate={rate:P2}");
            output.WriteLine($"client bits={clientBitTotal:N0}  ours={ourBitTotal:N0}");
            foreach (string s in mismatchSamples) output.WriteLine("MISMATCH " + s);

            // The documented anchor (docs/wire/ReplicationGrammar.md: ch3 seq954 consumes exactly 3545 bits).
            Assert.True(client.TryGetValue((3, 954), out int anchor), "oracle lost the ch3/954 anchor window");
            Assert.Equal(3545, anchor);

            Assert.True(compared > 500,
                $"only {compared} bunches joined against {client.Count} client windows - the join key broke");
            Assert.True(rate >= 0.95,
                $"StripExportSection matches the client's own BitPos on only {rate:P2} of {compared} bunches");
        }

        /// <summary>
        /// S1b acceptance (3): the export PATHS the bytes carry must be the paths the client logged
        /// (<c>Debugging/output/s1-log-channel-map.tsv</c>), and the channel naming S1a got from the log must
        /// be reproducible from the capture alone. This is the half that survives when there is no log.
        /// </summary>
        [Fact]
        public void ExportPaths_FromBytes_MatchClientLoggedPaths()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            string mapPath = ResolveRepoPath("Debugging", "output", "s1-log-channel-map.tsv");
            Assert.True(mapPath.Length > 0,
                "oracle missing: Debugging/output/s1-log-channel-map.tsv (generate with Debugging/s1_log_channel_map.py)");

            // Client-logged per-channel path names (register_path rows).
            var logged = new Dictionary<int, HashSet<string>>();
            foreach (string line in File.ReadLines(mapPath).Skip(1))
            {
                string[] f = line.Split('\t');
                if (f.Length < 9) continue;
                if (f[1] != "register_path") continue;
                if (!int.TryParse(f[0], out int ch)) continue;
                string name = f[5].Trim();
                if (name.Length == 0) continue;
                if (!logged.TryGetValue(ch, out HashSet<string>? set)) logged[ch] = set = new HashSet<string>();
                set.Add(name);
            }
            Assert.NotEmpty(logged);

            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var bytePaths = new Dictionary<int, HashSet<string>>();
            void Sink(int channel, ContentBlockReader.NetworkGuid g)
            {
                if (string.IsNullOrEmpty(g.Path)) return;
                if (!bytePaths.TryGetValue(channel, out HashSet<string>? set)) bytePaths[channel] = set = new HashSet<string>();
                set.Add(g.Path!);
            }

            _ = GtContentPath.WalkReplay(replay!, null, Sink);

            // The four local channels S1a named, checked by the distinguishing names the client logged.
            (int Ch, string[] MustHave)[] anchors =
            {
                (3,    new[] { "AoCPlayerControllerBP", "GlobalGMCommands" }),
                (6,    new[] { "AoCGameStateBP" }),
                (19,   new[] { "PlayerPawn", "BaseCharacterInfo", "OwnerInfo", "EquipmentComponent" }),
                (193,  new[] { "AoCPlayerStateBP" }),
            };
            foreach ((int ch, string[] must) in anchors)
            {
                Assert.True(bytePaths.TryGetValue(ch, out HashSet<string>? got),
                    $"ch{ch}: the byte-side walk captured no export paths at all");
                foreach (string needle in must)
                    Assert.Contains(got!, p => p.Contains(needle, StringComparison.Ordinal));
            }

            // Whole-corpus agreement: how much of each channel's logged path set the bytes reproduce.
            int comparedChannels = 0, fullyCovered = 0, missingNames = 0;
            var worst = new List<string>();
            foreach ((int ch, HashSet<string> logSet) in logged)
            {
                bytePaths.TryGetValue(ch, out HashSet<string>? got);
                got ??= new HashSet<string>();
                comparedChannels++;
                int hit = logSet.Count(n => got.Contains(n));
                if (hit == logSet.Count) fullyCovered++;
                int miss = logSet.Count - hit;
                missingNames += miss;
                if (miss > 0 && worst.Count < 12)
                    worst.Add($"ch{ch}: {hit}/{logSet.Count} reproduced, e.g. "
                              + string.Join(", ", logSet.Where(n => !got.Contains(n)).Take(3)));
            }
            output.WriteLine($"channels with logged paths={comparedChannels}  fully reproduced={fullyCovered}  "
                             + $"missing names={missingNames}  byte-side channels={bytePaths.Count}");
            foreach (string w in worst) output.WriteLine("GAP " + w);

            Assert.True(fullyCovered >= comparedChannels * 0.5,
                $"only {fullyCovered}/{comparedChannels} channels reproduce their logged export paths exactly");
        }
    }
}
