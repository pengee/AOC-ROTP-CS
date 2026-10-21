using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// ROUND 23 (2026-10-20f): the ch6 GameState join-window extraction.
    ///
    /// The v53/v54 replay runs proved the world-completion driver fires only when the
    /// genuine's ch6 actor (AoCGameStateBP_C_2147477842, NetGUID ObjectId:4608|60|1860730596)
    /// receives its join window: the 3473-bit partial-initial (chSeq 954, the client logs it
    /// as "Size 6.4+434.1" — the client's size log is in BYTES) + 16 x 7616-bit partial-conts
    /// (955..970, "952.0" bytes each) + the 1985-bit partial-final (971, "248.1"), merged by
    /// the client into the GameState's open payload — the FastArray maps (int64FGuidMapElement,
    /// int64FClientNodeDataMapElement, uint8uint8/32MapElements, GlobalNarrativeInstance)
    /// whose application triggers the catch-up driver (sub_47BB130) that dispatches
    /// BeginPlay on the channel actors and then SetActorsInitialized(world, true).
    /// Our live sessions never spawn this actor — THE root cause of the universal
    /// BeginPlay 0-hit law (STATUS 2026-10-20e).
    ///
    /// Extraction anchors (verified in this test):
    ///   - chSeq 954 (the partial-initial) lives in FIXTURE PACKET #28, bunch header at bit
    ///     151 of that packet's Raw (direct ParseBunchHeader: ch=6 chSeq=954 bdb=3473
    ///     open=1 rel=1 pInit=1, dataStart=202). BunchFramingWalker MISFRAMES this packet
    ///     (lands at 187 -> ch=85 garbage) — the legacy fixture-metadata bias; the direct
    ///     parse at 151 is the verified ground truth (151 = the walker's 200-bit data start
    ///     minus the 51-bit header, and the same anchor parses ch5's initial in #26 at 151).
    ///   - chSeq 955..970 (7616 bits each, packets #29..#44) and chSeq 971 (1985 bits,
    ///     packet #45) frame correctly via BunchFramingWalker (data start 200).
    ///
    /// The test reassembles the merged window (the emitter's byte source), dumps it to
    /// Debugging/output, and walks the head: the export section + the SNA (the actor's
    /// guid identity, for the remap table).
    /// </summary>
    public sealed class GameStateCh6WindowTests
    {
        private readonly ITestOutputHelper _output;
        public GameStateCh6WindowTests(ITestOutputHelper output) => _output = output;

        private sealed record WindowBunch(int ChSeq, int Bits, byte[] Src, int StartBit, bool PInit, bool PFinal);

        [Fact]
        public void Carve_Ch6_GameState_JoinWindow()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            if (!File.Exists(fx)) { _output.WriteLine("fixture missing"); return; }
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var window = new List<WindowBunch>();

            // 1) The initial: fixture packet #28, direct header parse at bit 151.
            {
                var rpkt = replay!.Packets[28];
                var rr = new Ue5BitReader(rpkt.Raw, rpkt.Raw.Length * 8);
                rr.Position = 151;
                var b = PacketParser.ParseBunchHeader(ref rr, rpkt.Raw.Length * 8, enforceChannelCap: false);
                Assert.NotNull(b);
                Assert.Equal(6u, b!.Channel);
                Assert.Equal(954u, b.CheckSequence);
                Assert.Equal(3473u, b.BunchDataBits);
                Assert.True(b.IsOpen, "the initial must be bOpen");
                Assert.True(b.IsReliable);
                Assert.True(b.PartialInitial && !b.PartialFinal);
                window.Add(new WindowBunch(954, (int)b.BunchDataBits, rpkt.Raw, b.DataStartBit, b.PartialInitial, b.PartialFinal));
                _output.WriteLine($"  ch6 chSeq=954  pkt#28 bits={b.BunchDataBits} open=True rel=True pInit=True (direct parse @151, data@{b.DataStartBit})");
            }

            // 2) The continuations + final: walker-framed ch=6 chunks, chSeq 955..971.
            var walkerChunks = new List<(int ChSeq, int Bits, byte[] Src, int StartBit, bool PInit, bool PFinal)>();
            foreach (var rpkt in replay.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (c.Channel != 6 || c.ChSeq is < 955 or > 971) continue;
                    walkerChunks.Add((c.ChSeq, c.ContentBitCount, rpkt.Raw, c.ContentStartBit, c.PartialInitial, c.PartialFinal));
                }
            }
            walkerChunks.Sort((a, b) => a.ChSeq.CompareTo(b.ChSeq));
            foreach (var c in walkerChunks)
            {
                window.Add(new WindowBunch(c.ChSeq, c.Bits, c.Src, c.StartBit, c.PInit, c.PFinal));
                _output.WriteLine($"  ch6 chSeq={c.ChSeq} bits={c.Bits} pInit={c.PInit} pFinal={c.PFinal}");
            }
            Assert.Equal(17, walkerChunks.Count);
            Assert.Equal(952 * 8, window[1].Bits);
            Assert.All(window[1..16], w => Assert.Equal(952 * 8, w.Bits));
            Assert.True(window[^1].PFinal);
            Assert.Equal(971, window[^1].ChSeq);

            // 3) Reassemble the merged window by plain bit concatenation (per-packet buffers).
            int totalBits = window.Sum(w => w.Bits);
            Assert.Equal(3473 + 16 * 7616 + 1985, totalBits);
            byte[] merged = new byte[(totalBits + 7) / 8];
            int dstBit = 0;
            foreach (var w in window)
            {
                for (int i = 0; i < w.Bits; i++)
                {
                    int srcBit = w.StartBit + i;
                    int bit = (w.Src[srcBit >> 3] >> (srcBit & 7)) & 1;
                    if (bit != 0) merged[(dstBit + i) >> 3] |= (byte)(1 << ((dstBit + i) & 7));
                }
                dstBit += w.Bits;
            }
            _output.WriteLine($"[Ch6] window: {window.Count} bunches, {totalBits} bits ({merged.Length}B) CRC=0x{Crc32(merged):X8}");

            // 4) Dump for the emitter probe + inspection (Debugging/output, never %TEMP%).
            string outDir = Path.Combine(AppContext.BaseDirectory, "Debugging", "output");
            Directory.CreateDirectory(outDir);
            string dumpPath = Path.Combine(outDir, "gamestate_ch6_window.bin");
            File.WriteAllBytes(dumpPath, merged);
            _output.WriteLine($"[Ch6] wrote {dumpPath}");

            // 5) Walk the merged head: the export section, then the SNA.
            var r = new Ue5BitReader(merged, window[0].Bits);
            int hasRepLayout = r.ReadBit();
            uint count = r.ReadUInt32();
            _output.WriteLine($"[Ch6] export section: bHasRepLayoutExport={hasRepLayout} count={count} @bit{r.Position}");
            for (uint i = 0; i < count && r.Position < window[0].Bits; i++)
            {
                int entryStart = r.Position;
                try
                {
                    var e = ReadExportEntry(ref r, 0);
                    _output.WriteLine($"    [{i}] @bit{entryStart} ({r.Position - entryStart}b) {DescribeChain(e)}");
                }
                catch (Exception ex)
                {
                    _output.WriteLine($"    [{i}] @bit{entryStart} DECODE FAILED: {ex.Message}");
                    break;
                }
            }
            int exportEnd = r.Position;
            _output.WriteLine($"[Ch6] export section end @bit{exportEnd}");

            // 6) The SNA at the export end (the merged payload's spawn header).
            try
            {
                var sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                _output.WriteLine($"[Ch6] SNA: actor={sna.Actor.ObjectId:X}|{sna.Actor.ServerId} " +
                                  $"archetype={sna.Archetype.ObjectId:X}|{sna.Archetype.ServerId} " +
                                  $"level={sna.Level.ObjectId:X}|{sna.Level.ServerId} pos={r.Position}");
            }
            catch (Exception ex)
            {
                _output.WriteLine($"[Ch6] SNA walk failed at bit {r.Position}: {ex.Message}");
            }

            // 7) The remainder head (first 96 bits as hex) — the property/FastArray stream.
            int remStart = r.Position;
            var hex = new StringBuilder();
            for (int i = 0; i + 8 <= Math.Min(totalBits, remStart + 96); i += 8)
            {
                int v = 0;
                for (int k = 0; k < 8; k++) v = (v << 1) | ((merged[(remStart + i + k) >> 3] >> ((remStart + i + k) & 7)) & 1);
                hex.Append(v.ToString("X2")).Append(' ');
            }
            _output.WriteLine($"[Ch6] remainder @bit{remStart}: {hex}");

            // 8) The SNA at the +2-bit-corrected position (the export walk's underrun): the
            // actor guid reads 4608<<2 at bit 3473 => the true SNA starts at 3475. Verify.
            {
                var s = new Ue5BitReader(merged, totalBits);
                s.Position = 3475;
                var actor = IntrepidNetGuid.Read(ref s);
                var arch = IntrepidNetGuid.Read(ref s);
                var lvl = IntrepidNetGuid.Read(ref s);
                _output.WriteLine($"[Ch6] SNA@3475: actor={actor.ObjectId}|{actor.ServerId}|{actor.Randomizer} " +
                    $"archetype={arch.ObjectId}|{arch.ServerId} level={lvl.ObjectId}|{lvl.ServerId} (expect actor=4608|60)");
            }

            // 9) Guid-pattern scan: every [u64 obj][u32 sid=60][u32 rnd=1860730596] occurrence
            // (the genuine session's guid family — the remap candidates) + the known E-C set.
            var hits = new SortedDictionary<ulong, int>();
            for (int start = 0; start + 128 <= totalBits; start++)
            {
                // Match bits 64..127 == (ServerId=60, Randomizer=1860730596).
                ulong sid = 0, rnd = 0, obj = 0;
                bool ok = true;
                for (int i = 0; i < 64 && ok; i++)
                    if (((merged[(start + i) >> 3] >> ((start + i) & 7)) & 1) != 0) obj |= 1UL << i;
                for (int i = 0; i < 32 && ok; i++)
                    if (((merged[(start + 64 + i) >> 3] >> ((start + 64 + i) & 7)) & 1) != 0) sid |= 1UL << i;
                for (int i = 0; i < 32 && ok; i++)
                    if (((merged[(start + 96 + i) >> 3] >> ((start + 96 + i) & 7)) & 1) != 0) rnd |= 1UL << i;
                if (sid == 60 && rnd == 1860730596 && obj != 0)
                    hits[obj] = hits.GetValueOrDefault(obj) + 1;
            }
            _output.WriteLine($"[Ch6] session-family guids (sid=60 rnd=1860730596) in the window: {hits.Count} distinct");
            foreach (var (obj, n) in hits)
                _output.WriteLine($"    obj=0x{obj:X} ({obj}) occurrences={n}");
        }

        /// <summary>Export entry: [GUID 128b][flags byte][if hasPath: outer chain, then path FString][if ck: u32].</summary>
        private static ExportEntry ReadExportEntry(ref Ue5BitReader r, int depth)
        {
            var guid = IntrepidNetGuid.Read(ref r);
            var e = new ExportEntry { Guid = guid };
            if (guid.ObjectId == 0 || depth > 16) return e;
            byte flags = r.ReadUInt8();
            e.HasPath = (flags & 0x01) != 0;
            e.NoLoad = (flags & 0x02) != 0;
            e.HasChecksum = (flags & 0x04) != 0;
            if (!e.HasPath) return e;
            e.Outer = ReadExportEntry(ref r, depth + 1);
            e.Path = r.ReadFString();
            if (e.HasChecksum) e.Checksum = r.ReadUInt32();
            return e;
        }

        private static string DescribeChain(ExportEntry e)
        {
            if (e.Guid.ObjectId == 0) return "NULL";
            string self = $"guid=[obj 0x{e.Guid.ObjectId:X} sid={e.Guid.ServerId} rnd={e.Guid.Randomizer}] " +
                          $"flags=[path={e.HasPath} noLoad={e.NoLoad} ck={e.HasChecksum}]";
            if (!e.HasPath) return self + " (no path)";
            string outer = e.Outer is null ? "outer=<absent!>" : "outer<-" + DescribeChain(e.Outer);
            return $"{self} path=\"{e.Path}\"" + (e.HasChecksum ? $" ck=0x{e.Checksum:X}" : "") + " " + outer;
        }

        private static uint Crc32(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            foreach (byte b in data)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++)
                    crc = (crc >> 1) ^ (0xEDB88320 & (0u - (crc & 1)));
            }
            return ~crc;
        }
    }
}
