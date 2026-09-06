// Stage 6 (2026-09-03) — unit tests for the x64dbg TraceExecLogger parser.
// Tests the regex matchers + the engine-JSON classification without
// requiring a live trace capture. The fixture `Resources/x64dbg_sample.txt`
// contains both engine DebugString: lines and direct BP log lines from
// a simulated session; the parser must classify them correctly and
// produce ClientTraceEvent records.

using System.Linq;
using Aoc.GameServer.Tracing;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class ClientTraceReaderTests
    {
        [Fact]
        public void ParseLine_EngineDebugString_ExtractsFields()
        {
            // Real trace lines look like: DebugString: "{...json...}"
            // The inner JSON uses "..."; the outer string is delimited by ".
            // Use verbatim-ish @-string with manual escaping.
            string line = "DebugString: "
                + '"' + '{'
                + "\"timestamp\":\"2026-08-24T05:33:08.786Z\","
                + "\"frame\":966,"
                + "\"category\":\"LogCloudServicesXClient\","
                + "\"message\":\"hello\""
                + '}' + '"';
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.OtherEngineLog, ev!.Kind);
            Assert.Equal(966L, ev.EngineFrame);
            Assert.Equal("LogCloudServicesXClient", ev.EngineCategory);
            Assert.Equal("hello", ev.EngineMessage);
        }

        [Fact]
        public void ParseLine_EngineMessageStartingWithRcpClassifiesAsEngineRcp()
        {
            string line = "DebugString: "
                + '"' + '{'
                + "\"message\":\"=== RCP (entry) === reader=123 pos=4 total=8 buf=abc\""
                + '}' + '"';
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.EngineRcpEntry, ev!.Kind);
        }

        [Fact]
        public void ParseLine_EngineMessageStartingWithHdrClassifiesAsEngineBunchHeader()
        {
            string line = "DebugString: "
                + '"' + '{'
                + "\"message\":\"HDR Ch=3 Seq=42 Pos=100\""
                + '}' + '"';
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.EngineBunchHeader, ev!.Kind);
        }

        [Fact]
        public void ParseLine_DirectBpLogRcpEntry_ParsesAllFields()
        {
            string line = "=== RCP (entry) === reader=7ffd12345678 pos=200 total=4096 buf=7ffdabcdef00";
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.RcpEntry, ev!.Kind);
            Assert.Equal(0x7ffd12345678UL, ev.ReaderAddress);
            Assert.Equal(200UL, ev.Pos);
            Assert.Equal(4096UL, ev.Total);
            Assert.Equal(0x7ffdabcdef00UL, ev.Buf);
            Assert.True(ev.IsPerRegion);
        }

        [Fact]
        public void ParseLine_DirectBpLogBlockPayload_ParsesAllFields()
        {
            string line = "=== Block payload === numBits=128 reader=7ffd12345678 pos=200 total=4096";
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.BlockPayload, ev!.Kind);
            Assert.Equal(128u, ev.NumBits);
            Assert.Equal(0x7ffd12345678UL, ev.ReaderAddress);
            Assert.True(ev.IsPerBlockPayload);
        }

        [Fact]
        public void ParseLine_DirectBpLogApplyContentBlock_ParsesAllFields()
        {
            string line = "=== ApplyContentBlock === reader=7ffd12345678 pos=200 total=4096 err=0";
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.ApplyContentBlock, ev!.Kind);
            Assert.Equal(200UL, ev.Pos);
        }

        [Fact]
        public void ParseLine_DirectBpLogBunchHeader_ParsesAllFields()
        {
            // The HDR BP (0x4231CAB) logs the full field set: parsed Ch/Seq/flags
            // from the RBP frame plus bunch TotalBits/Pos and the reader pointer.
            string line = "HDR Ch=3 Seq=42 F=1 B=1 Pos=100 Total=8192 R=7ffd12345678";
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.BunchHeader, ev!.Kind);
            Assert.Equal(3u, ev.Channel);
            Assert.Equal(42u, ev.Sequence);
            Assert.Equal(1u, ev.Flags);
            Assert.Equal(1u, ev.BunchFlags);
            Assert.Equal(100UL, ev.Pos);
            Assert.Equal(8192UL, ev.Total);
            Assert.Equal(0x7ffd12345678UL, ev.ReaderAddress);
        }

        [Fact]
        public void ParseLine_DirectBpLogRepLayoutWalk_ParsesAllFields()
        {
            string line = "=== RepLayoutWalk === idx=10 cnt=20 node=7ffd00";
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.RepLayoutWalk, ev!.Kind);
            Assert.Equal(10UL, ev.Pos);
            Assert.Equal(20UL, ev.Total);
            Assert.Equal(0x7ffd00UL, ev.ReaderAddress);
        }

        [Fact]
        public void ParseLine_DirectBpLogFieldHeader_ParsesAllFields()
        {
            string line = "=== FieldHeader (a5=reader) === pos=400 total=8192 obj=7ffd00";
            var ev = ClientTraceReader.ParseLine(1, line);
            Assert.NotNull(ev);
            Assert.Equal(ClientTraceKind.FieldHeader, ev!.Kind);
            Assert.Equal(400UL, ev.Pos);
            Assert.Equal(8192UL, ev.Total);
            Assert.Equal(0x7ffd00UL, ev.Buf);
            Assert.True(ev.IsPerFieldHeader);
        }

        [Fact]
        public void ParseLine_UnparseableLineReturnsNull()
        {
            var ev = ClientTraceReader.ParseLine(1, "this is not a trace line");
            Assert.Null(ev);
        }

        [Fact]
        public void ParseLine_BlankLineReturnsNull()
        {
            var ev = ClientTraceReader.ParseLine(1, "   ");
            Assert.Null(ev);
        }

        [Fact]
        public void ParseFileWithStats_SampleFixture_ReportsCounts()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Resources", "x64dbg_sample.txt");
            Assert.True(File.Exists(path), $"fixture missing: {path}");
            var (events, stats) = ClientTraceReader.ParseFileWithStats(path);
            int count = events.Count();
            Assert.True(count > 0, "expected at least one parsed event");
            Assert.Equal(count, stats.Total);
            // The fixture contains both engine DebugString: lines and direct BP log lines.
            Assert.True(stats.EngineDebugStrings + stats.OtherEngineLogs > 0,
                "expected at least one engine DebugString or other engine log line");
            Assert.True(stats.RcpEntries > 0, "expected at least one RCP entry");
            Assert.True(stats.BunchHeaders > 0, "expected at least one bunch header");
            Assert.True(stats.BlockPayloads > 0, "expected at least one block payload");
            Assert.True(stats.ApplyBlocks > 0, "expected at least one ApplyContentBlock");
            Assert.True(stats.RepLayoutWalks > 0, "expected at least one RepLayoutWalk");
        }
    }
}

