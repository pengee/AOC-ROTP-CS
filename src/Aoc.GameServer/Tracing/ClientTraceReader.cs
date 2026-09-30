using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aoc.GameServer.Tracing
{
    /// <summary>
    /// Discriminator for a parsed x64dbg TraceExecLoggerPlugin event.
    /// The trace file is a stream of either (a) engine <c>DebugString:</c>
    /// JSON-lines from the AOC engine's <c>UE_LOG</c> calls, or (b) x64dbg
    /// breakpoint log text emitted by the BP set in
    /// <c>Debugging/x64_breakpoints.csv</c>. This enum routes events to
    /// per-bunch, per-region, or per-block records downstream.
    /// </summary>
    public enum ClientTraceKind
    {
        Unknown = 0,
        EngineDebugString = 1,
        RcpEntry = 2,
        BlockPayload = 3,
        FieldHeader = 4,
        ApplyContentBlock = 5,
        BunchHeader = 6,
        RepLayoutWalk = 7,
        EngineRcpEntry = 8,
        EngineBlockPayload = 9,
        EngineFieldHeader = 10,
        EngineApplyContentBlock = 11,
        EngineBunchHeader = 12,
        EngineRepLayoutWalk = 13,
        OtherEngineLog = 14,
        // 2026-09-05 identity/SNA/export set (see Debugging/x64_breakpoints.csv):
        ProcessBunchEntry = 15,
        SnaEntry = 16,
        SnaRet = 17,
        SnaPostVel = 18,
        PbPreBlock = 19,
        ExportEntry = 20,
        ExportExit = 21,
        SetChannelActor = 22,
        SetDataEntry = 23,
        // 2026-09-13 v4 per-property identity (P2.2/P2.3): ReadPropertyChangeHeader
        // handle/payload BPs (0x3F2E0A6 / 0x3F2E2D4).
        FhHandle = 24,
        FhPayload = 25,
    }

    /// <summary>
    /// One parsed trace event. Only the fields relevant to <see cref="Kind"/>
    /// are populated; the rest are 0/null.
    /// </summary>
    public sealed class ClientTraceEvent
    {
        public ClientTraceKind Kind { get; init; }
        public long LineNumber { get; init; }
        public string RawLine { get; init; } = "";
        // Engine DebugString fields (populated when Kind == EngineDebugString / Engine* variants)
        public DateTime? EngineTimestamp { get; init; }
        public long? EngineFrame { get; init; }
        public string? EngineCategory { get; init; }
        public string? EngineMessage { get; init; }
        // BP-log fields (populated when Kind is one of the BP variants)
        public ulong? ReaderAddress { get; init; }
        public ulong? Pos { get; init; }
        public ulong? Total { get; init; }
        public ulong? Buf { get; init; }
        // v4 per-property identity (FH handle/payload lines, 2026-09-13): the wire
        // handle, the property's payloadBits (P), and the resolved FProperty*.
        // 2026-09-16: H is a DWORD store (sub_14F5520 `*a2 = v8`, int*); x64dbg
        // log expressions read 8 bytes (the `.4` size suffix is not honored), so
        // the parser masks to the low dword. S/C are the per-channel range
        // [rbx]/[rbx+0x28] — Max = S+1+C bounds the handle read (Mode B).
        public ulong? Handle { get; init; }
        public uint? RangeStart { get; init; }
        public uint? RangeCount { get; init; }
        public ulong? Prop { get; init; }
        public uint? NumBits { get; init; }
        public uint? Channel { get; init; }
        public uint? Sequence { get; init; }
        // 2026-09-05 identity/SNA/export set:
        public uint? Flags { get; init; }        // parsed bunch flags byte (HDR F=, [rbp+0x78])
        public uint? BunchFlags { get; init; }   // bunch struct flags byte @ +0xE8 (HDR/PB entry B=)
        // 2026-09-07: six candidate BunchDataBits uint32 fields in FInBunch,
        // logged by the HDR BP as BDB0..BDB5 at [r12+0xD0/+0xD8/+0xDC/+0xC0/+0xC8/+0xCC].
        // The aligner marks totalMatch if ANY candidate equals GT DeclaredBDB.
        // Reader Total ([r12+0xA0]) is also logged but carries the previous-bunch
        // reader state at the merge point — it is NOT used for the match.
        // 2026-09-07 frame candidates: FB0=[rbp+0x7C]=var_474, FB1=[rbp+0x174]=var_37C.
        public uint? HdrBdb0 { get; init; }
        public uint? HdrBdb1 { get; init; }
        public uint? HdrBdb2 { get; init; }
        public uint? HdrBdb3 { get; init; }
        public uint? HdrBdb4 { get; init; }
        public uint? HdrBdb5 { get; init; }
        public uint? HdrFb0 { get; init; }
        public uint? HdrFb1 { get; init; }
        // 2026-09-07 SetData BP (0x14F5CB0): logs reader ptr, incoming BDB (r8d),
        // and reader.Total ([rcx+0xA0]) before SetData overwrites it.
        public ulong? SdReader { get; init; }
        public uint? SdBdb { get; init; }
        public uint? SdPrevTotal { get; init; }
        // 2026-09-07 PB preBlock BDB: logged by the updated PB preBlock BP at 0x3F2A975
        // as BDB=[r13+0xA0] after SetData has run for the current bunch.
        public uint? PbPreBlockBdb { get; init; }
        public ulong? ChannelPtr { get; init; }  // UActorChannel* (PB entry / SetChannelActor)
        public ulong? ActorAddress { get; init; } // actor pointer (PB entry / SNA ret / SetChannelActor)
        // 2026-09-10 M1: UActorChannel::ChannelSequence @ +0x54, logged by the PB
        // entry BP as ChSeq= — makes ProcessBunch hits self-identifying without
        // HDR window attribution (see x64_breakpoints.csv 2026-09-10 note).
        public uint? ChannelSequence { get; init; }
        public ulong? PmAddress { get; init; }   // UPackageMapClient* (Export entry Pm=)
        public uint? AtEnd { get; init; }        // SetChannelActor third arg
        // Discriminator helpers
        public bool IsPerRegion => Kind is ClientTraceKind.RcpEntry or ClientTraceKind.EngineRcpEntry;
        public bool IsPerBlockPayload => Kind is ClientTraceKind.BlockPayload or ClientTraceKind.EngineBlockPayload;
        public bool IsPerFieldHeader => Kind is ClientTraceKind.FieldHeader or ClientTraceKind.EngineFieldHeader;
        public bool IsPerBunchHeader => Kind is ClientTraceKind.BunchHeader or ClientTraceKind.EngineBunchHeader;
        public bool IsPerRepLayout => Kind is ClientTraceKind.RepLayoutWalk or ClientTraceKind.EngineRepLayoutWalk;
        public bool IsPerApplyBlock => Kind is ClientTraceKind.ApplyContentBlock or ClientTraceKind.EngineApplyContentBlock;
        public bool IsProcessBunch => Kind is ClientTraceKind.ProcessBunchEntry;
        public bool IsSnaEvent => Kind is ClientTraceKind.SnaEntry or ClientTraceKind.SnaRet or ClientTraceKind.SnaPostVel;
        public bool IsExportEvent => Kind is ClientTraceKind.ExportEntry or ClientTraceKind.ExportExit;
        public bool IsEngine => Kind is ClientTraceKind.EngineDebugString or ClientTraceKind.OtherEngineLog;
    }

    /// <summary>
    /// Per-kind hit counts. Useful for the diagnostic report.
    /// </summary>
    public sealed class ClientTraceStats
    {
        public long Total { get; private set; }
        public long Unknown { get; private set; }
        public long[] ByKind { get; } = new long[24];

        public void Increment(ClientTraceKind kind)
        {
            Total++;
            int i = (int)kind;
            if (i >= 0 && i < ByKind.Length) ByKind[i]++;
            if (kind == ClientTraceKind.Unknown) Unknown++;
        }

        public long RcpEntries => ByKind[(int)ClientTraceKind.RcpEntry] + ByKind[(int)ClientTraceKind.EngineRcpEntry];
        public long BlockPayloads => ByKind[(int)ClientTraceKind.BlockPayload] + ByKind[(int)ClientTraceKind.EngineBlockPayload];
        public long FieldHeaders => ByKind[(int)ClientTraceKind.FieldHeader] + ByKind[(int)ClientTraceKind.EngineFieldHeader];
        public long ApplyBlocks => ByKind[(int)ClientTraceKind.ApplyContentBlock] + ByKind[(int)ClientTraceKind.EngineApplyContentBlock];
        public long BunchHeaders => ByKind[(int)ClientTraceKind.BunchHeader] + ByKind[(int)ClientTraceKind.EngineBunchHeader];
        public long RepLayoutWalks => ByKind[(int)ClientTraceKind.RepLayoutWalk] + ByKind[(int)ClientTraceKind.EngineRepLayoutWalk];
        public long ProcessBunchEntries => ByKind[(int)ClientTraceKind.ProcessBunchEntry];
        public long SnaEvents => ByKind[(int)ClientTraceKind.SnaEntry] + ByKind[(int)ClientTraceKind.SnaRet] + ByKind[(int)ClientTraceKind.SnaPostVel];
        public long PbPreBlocks => ByKind[(int)ClientTraceKind.PbPreBlock];
        public long ExportSections => ByKind[(int)ClientTraceKind.ExportEntry] + ByKind[(int)ClientTraceKind.ExportExit];
        public long SetChannelActorCalls => ByKind[(int)ClientTraceKind.SetChannelActor];
        public long SetDataCalls => ByKind[(int)ClientTraceKind.SetDataEntry];
        public long EngineDebugStrings => ByKind[(int)ClientTraceKind.EngineDebugString];
        public long OtherEngineLogs => ByKind[(int)ClientTraceKind.OtherEngineLog];
    }

    /// <summary>
    /// Streaming reader for the x64dbg TraceExecLoggerPlugin output. The
    /// reader is a streaming <see cref="IEnumerable{T}"/> of
    /// <see cref="ClientTraceEvent"/>; it consumes the file line-by-line so
    /// memory stays bounded for the 1-2 GB full-corpus trace.
    /// </summary>
    public static class ClientTraceReader
    {
        // x64dbg BP log text patterns (per Debugging/x64_breakpoints.csv Summary column).
        private static readonly Regex RcpEntryRx = new(
            @"^=== RCP \(entry\) ===\s+reader=(?<reader>[0-9A-Fa-f]+)\s+pos=(?<pos>\d+)\s+total=(?<total>\d+)\s+buf=(?<buf>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex BlockPayloadRx = new(
            @"^=== Block payload ===\s+numBits=(?<nb>\d+)\s+reader=(?<reader>[0-9A-Fa-f]+)\s+pos=(?<pos>\d+)\s+total=(?<total>\d+)",
            RegexOptions.Compiled);
        private static readonly Regex FieldHeaderRx = new(
            @"^=== FieldHeader \(a5=reader\) ===\s+pos=(?<pos>\d+)\s+total=(?<total>\d+)\s+obj=(?<obj>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        // v4 per-property identity (2026-09-13): handle = after the SerializeInt; payload =
        // after the SIP (pos = the value's start; P = the payload bits; prop = FProperty*).
        // 2026-09-16: S/C (per-channel range) added; optional group keeps the
        // pre-S/C trace format parseable.
        private static readonly Regex FhHandleRx = new(
            @"^=== FH handle ===\s+H=(?<h>\d+)(?:\s+S=(?<s>\d+)\s+C=(?<c>\d+))?\s+pos=(?<pos>\d+)\s+total=(?<total>\d+)",
            RegexOptions.Compiled);
        private static readonly Regex FhPayloadRx = new(
            @"^=== FH payload ===\s+P=(?<p>\d+)\s+prop=(?<prop>[0-9A-Fa-f]+)\s+pos=(?<pos>\d+)\s+total=(?<total>\d+)",
            RegexOptions.Compiled);
        private static readonly Regex ApplyContentBlockRx = new(
            @"^=== ApplyContentBlock ===\s+reader=(?<reader>[0-9A-Fa-f]+)\s+pos=(?<pos>\d+)\s+total=(?<total>\d+)\s+err=(?<err>\d+)",
            RegexOptions.Compiled);
        // 2026-09-05: the identity BP moved from the dead 0x991C93 to merge point 0x4231CAB
        // and now carries the full per-bunch identity (Ch/Seq/parsed flags/bunch flags/Pos/Total/reader).
        // Old-trace compatibility is a non-concern: the old BP had 0 hits, so old traces contain no HDR lines.
        private static readonly Regex BunchHeaderRx = new(
            @"^HDR\s+Ch=(?<ch>\d+)\s+Seq=(?<seq>\d+)\s+F=(?<f>\d+)\s+B=(?<b>\d+)\s+FB0=(?<fb0>-?\d+)\s+FB1=(?<fb1>-?\d+)\s+BDB0=(?<bdb0>-?\d+)\s+BDB1=(?<bdb1>-?\d+)\s+BDB2=(?<bdb2>-?\d+)\s+BDB3=(?<bdb3>-?\d+)\s+BDB4=(?<bdb4>-?\d+)\s+BDB5=(?<bdb5>-?\d+)\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex RepLayoutWalkRx = new(
            @"^=== RepLayoutWalk ===\s+idx=(?<idx>\d+)\s+cnt=(?<cnt>\d+)\s+node=(?<node>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex PbEntryRx = new(
            @"^=== PB entry ===\s+Ch=(?<ch>[0-9A-Fa-f]+)\s+Actor=(?<actor>[0-9A-Fa-f]+)\s+B=(?<b>\d+)\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)(?:\s+ChSeq=(?<chseq>\d+))?",
            RegexOptions.Compiled);
        private static readonly Regex SnaEntryRx = new(
            @"^=== SNA entry ===\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex SnaRetRx = new(
            @"^=== SNA ret ===\s+Actor=(?<actor>[0-9A-Fa-f]+)\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex SnaPostVelRx = new(
            @"^=== SNA postVel ===\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex PbPreBlockRx = new(
            @"^=== PB preBlock ===\s+Pos=(?<pos>\d+)\s+(?:BDB=(?<bdb>\d+)\s+)?R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex ExportEntryRx = new(
            @"^=== Export entry ===\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+Pm=(?<pm>[0-9A-Fa-f]+)\s+R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex ExportExitRx = new(
            @"^=== Export exit ===\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex SetChannelActorRx = new(
            @"^=== SetChannelActor ===\s+Ch=(?<ch>[0-9A-Fa-f]+)\s+Actor=(?<actor>[0-9A-Fa-f]+)\s+AtEnd=(?<atend>\d+)",
            RegexOptions.Compiled);
        private static readonly Regex SetDataEntryRx = new(
            @"^SD\s+R=(?<reader>[0-9A-Fa-f]+)\s+BD=(?<bd>-?\d+)\s+T=(?<t>-?\d+)\s+Pos=(?<pos>-?\d+)",
            RegexOptions.Compiled);

        // Engine DebugString: lines are JSON objects inside double quotes.
        private static readonly Regex DebugStringRx = new(
            @"^DebugString: ""(?<json>\{.*\})""\s*$",
            RegexOptions.Compiled);

        /// <summary>
        /// Enumerate the trace file. Skips non-matching lines silently.
        /// </summary>
        public static IEnumerable<ClientTraceEvent> ParseFile(string path)
        {
            using var sr = new StreamReader(path, Encoding.UTF8);
            long lineNo = 0;
            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                lineNo++;
                if (string.IsNullOrWhiteSpace(line)) continue;
                var ev = ParseLine(lineNo, line);
                if (ev != null) yield return ev;
            }
        }

        /// <summary>
        /// Enumerate the trace file and return per-kind hit stats.
        /// </summary>
        public static (IEnumerable<ClientTraceEvent> Events, ClientTraceStats Stats) ParseFileWithStats(string path)
        {
            ClientTraceStats stats = new();
            List<ClientTraceEvent> events = new();
            foreach (var ev in ParseFile(path))
            {
                events.Add(ev);
                stats.Increment(ev.Kind);
            }
            return (events, stats);
        }

        /// <summary>
        /// Parse a single line. Returns null if the line is unparseable.
        /// </summary>
        public static ClientTraceEvent? ParseLine(long lineNo, string line)
        {
            if (line.StartsWith("DebugString: "))
                return ParseDebugString(lineNo, line);
            if (line.StartsWith("=== RCP (entry) ==="))
                return ParseRcpEntry(lineNo, line, ClientTraceKind.RcpEntry);
            if (line.StartsWith("=== Block payload ==="))
                return ParseBlockPayload(lineNo, line);
            if (line.StartsWith("=== FieldHeader (a5=reader) ==="))
                return ParseFieldHeader(lineNo, line);
            if (line.StartsWith("=== FH handle ==="))
                return ParseFhHandle(lineNo, line);
            if (line.StartsWith("=== FH payload ==="))
                return ParseFhPayload(lineNo, line);
            if (line.StartsWith("=== ApplyContentBlock ==="))
                return ParseApplyContentBlock(lineNo, line);
            if (line.StartsWith("HDR "))
                return ParseBunchHeader(lineNo, line);
            if (line.StartsWith("=== PB entry ==="))
                return ParsePbEntry(lineNo, line);
            if (line.StartsWith("=== SNA entry ==="))
                return ParseWithRx(lineNo, line, SnaEntryRx, ClientTraceKind.SnaEntry);
            if (line.StartsWith("=== SNA ret ==="))
                return ParseSnaRet(lineNo, line);
            if (line.StartsWith("=== SNA postVel ==="))
                return ParseWithRx(lineNo, line, SnaPostVelRx, ClientTraceKind.SnaPostVel);
            if (line.StartsWith("=== PB preBlock ==="))
                return ParsePbPreBlock(lineNo, line);
            if (line.StartsWith("=== Export entry ==="))
                return ParseExportEntry(lineNo, line);
            if (line.StartsWith("=== Export exit ==="))
                return ParseWithRx(lineNo, line, ExportExitRx, ClientTraceKind.ExportExit);
            if (line.StartsWith("=== SetChannelActor ==="))
                return ParseSetChannelActor(lineNo, line);
            if (line.StartsWith("SD "))
                return ParseSetDataEntry(lineNo, line);
            if (line.StartsWith("=== RepLayoutWalk ==="))
                return ParseRepLayoutWalk(lineNo, line);
            // Engine-side JSON-lines without the DebugString: prefix.
            if (line.StartsWith("{") && line.EndsWith("}"))
                return ParseEngineJsonLine(lineNo, line);
            return null;
        }

        private static ClientTraceEvent? ParseDebugString(long lineNo, string line)
        {
            var m = DebugStringRx.Match(line);
            if (!m.Success) return null;
            string json = m.Groups["json"].Value;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                DateTime? ts = null;
                if (root.TryGetProperty("timestamp", out var tsEl) && tsEl.ValueKind == JsonValueKind.String)
                {
                    if (DateTime.TryParse(tsEl.GetString(), CultureInfo.InvariantCulture,
                            DateTimeStyles.RoundtripKind, out var dt))
                        ts = dt;
                }
                long? frame = null;
                if (root.TryGetProperty("frame", out var frEl) && frEl.ValueKind == JsonValueKind.Number)
                    frame = frEl.GetInt64();
                string? cat = root.TryGetProperty("category", out var cEl) && cEl.ValueKind == JsonValueKind.String
                    ? cEl.GetString() : null;
                string? msg = root.TryGetProperty("message", out var mEl) && mEl.ValueKind == JsonValueKind.String
                    ? mEl.GetString() : null;

                ClientTraceKind kind = ClassifyEngineMessage(msg);
                return new ClientTraceEvent
                {
                    Kind = kind,
                    LineNumber = lineNo,
                    RawLine = line,
                    EngineTimestamp = ts,
                    EngineFrame = frame,
                    EngineCategory = cat,
                    EngineMessage = msg,
                };
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static ClientTraceEvent? ParseEngineJsonLine(long lineNo, string line)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                string? msg = root.TryGetProperty("message", out var mEl) && mEl.ValueKind == JsonValueKind.String
                    ? mEl.GetString() : null;
                if (msg == null) return null;
                ClientTraceKind kind = ClassifyEngineMessage(msg);
                return new ClientTraceEvent
                {
                    Kind = kind,
                    LineNumber = lineNo,
                    RawLine = line,
                    EngineMessage = msg,
                };
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static ClientTraceKind ClassifyEngineMessage(string? msg)
        {
            if (msg == null) return ClientTraceKind.OtherEngineLog;
            if (msg.StartsWith("=== RCP (entry) ===")) return ClientTraceKind.EngineRcpEntry;
            if (msg.StartsWith("=== Block payload ===")) return ClientTraceKind.EngineBlockPayload;
            if (msg.StartsWith("=== FieldHeader (a5=reader) ===")) return ClientTraceKind.EngineFieldHeader;
            if (msg.StartsWith("=== ApplyContentBlock ===")) return ClientTraceKind.EngineApplyContentBlock;
            if (msg.StartsWith("HDR ")) return ClientTraceKind.EngineBunchHeader;
            if (msg.StartsWith("=== RepLayoutWalk ===")) return ClientTraceKind.EngineRepLayoutWalk;
            return ClientTraceKind.OtherEngineLog;
        }

        private static ClientTraceEvent? ParseRcpEntry(long lineNo, string line, ClientTraceKind kind)
        {
            var m = RcpEntryRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = kind,
                LineNumber = lineNo,
                RawLine = line,
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                Buf = ParseHex(m.Groups["buf"].Value),
            };
        }

        private static ClientTraceEvent? ParseBlockPayload(long lineNo, string line)
        {
            var m = BlockPayloadRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.BlockPayload,
                LineNumber = lineNo,
                RawLine = line,
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                NumBits = uint.Parse(m.Groups["nb"].Value, CultureInfo.InvariantCulture),
            };
        }

        private static ClientTraceEvent? ParseFieldHeader(long lineNo, string line)
        {
            var m = FieldHeaderRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.FieldHeader,
                LineNumber = lineNo,
                RawLine = line,
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                Buf = ParseHex(m.Groups["obj"].Value),
            };
        }

        private static ClientTraceEvent? ParseFhHandle(long lineNo, string line)
        {
            var m = FhHandleRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.FhHandle,
                LineNumber = lineNo,
                RawLine = line,
                // x64dbg reads 8 bytes (the .4 size suffix is not honored); H/S/C are
                // all DWORD slots — keep the low dword of each.
                Handle = ulong.Parse(m.Groups["h"].Value, CultureInfo.InvariantCulture) & 0xFFFFFFFF,
                RangeStart = m.Groups["s"].Success ? (uint)(ulong.Parse(m.Groups["s"].Value, CultureInfo.InvariantCulture) & 0xFFFFFFFF) : null,
                RangeCount = m.Groups["c"].Success ? (uint)(ulong.Parse(m.Groups["c"].Value, CultureInfo.InvariantCulture) & 0xFFFFFFFF) : null,
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
            };
        }

        private static ClientTraceEvent? ParseFhPayload(long lineNo, string line)
        {
            var m = FhPayloadRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.FhPayload,
                LineNumber = lineNo,
                RawLine = line,
                NumBits = uint.Parse(m.Groups["p"].Value, CultureInfo.InvariantCulture),
                Prop = ParseHex(m.Groups["prop"].Value),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
            };
        }

        private static ClientTraceEvent? ParseApplyContentBlock(long lineNo, string line)
        {
            var m = ApplyContentBlockRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.ApplyContentBlock,
                LineNumber = lineNo,
                RawLine = line,
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
            };
        }

        private static ClientTraceEvent? ParseBunchHeader(long lineNo, string line)
        {
            var m = BunchHeaderRx.Match(line);
            if (!m.Success) return null;
            var fb0Grp = m.Groups["fb0"];
            var fb1Grp = m.Groups["fb1"];
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.BunchHeader,
                LineNumber = lineNo,
                RawLine = line,
                Channel = uint.Parse(m.Groups["ch"].Value, CultureInfo.InvariantCulture),
                Sequence = uint.Parse(m.Groups["seq"].Value, CultureInfo.InvariantCulture),
                Flags = uint.Parse(m.Groups["f"].Value, CultureInfo.InvariantCulture),
                BunchFlags = uint.Parse(m.Groups["b"].Value, CultureInfo.InvariantCulture),
                HdrFb0 = fb0Grp.Success ? uint.Parse(fb0Grp.Value, CultureInfo.InvariantCulture) : null,
                HdrFb1 = fb1Grp.Success ? uint.Parse(fb1Grp.Value, CultureInfo.InvariantCulture) : null,
                HdrBdb0 = uint.Parse(m.Groups["bdb0"].Value, CultureInfo.InvariantCulture),
                HdrBdb1 = uint.Parse(m.Groups["bdb1"].Value, CultureInfo.InvariantCulture),
                HdrBdb2 = uint.Parse(m.Groups["bdb2"].Value, CultureInfo.InvariantCulture),
                HdrBdb3 = uint.Parse(m.Groups["bdb3"].Value, CultureInfo.InvariantCulture),
                HdrBdb4 = uint.Parse(m.Groups["bdb4"].Value, CultureInfo.InvariantCulture),
                HdrBdb5 = uint.Parse(m.Groups["bdb5"].Value, CultureInfo.InvariantCulture),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
            };
        }

        private static ClientTraceEvent? ParsePbEntry(long lineNo, string line)
        {
            var m = PbEntryRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.ProcessBunchEntry,
                LineNumber = lineNo,
                RawLine = line,
                ChannelPtr = ParseHex(m.Groups["ch"].Value),
                ActorAddress = ParseHex(m.Groups["actor"].Value),
                BunchFlags = uint.Parse(m.Groups["b"].Value, CultureInfo.InvariantCulture),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
                ChannelSequence = m.Groups["chseq"].Success
                    ? uint.Parse(m.Groups["chseq"].Value, CultureInfo.InvariantCulture)
                    : null,
            };
        }

        private static ClientTraceEvent? ParseSnaRet(long lineNo, string line)
        {
            var m = SnaRetRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.SnaRet,
                LineNumber = lineNo,
                RawLine = line,
                ActorAddress = ParseHex(m.Groups["actor"].Value),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
            };
        }

        private static ClientTraceEvent? ParseExportEntry(long lineNo, string line)
        {
            var m = ExportEntryRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.ExportEntry,
                LineNumber = lineNo,
                RawLine = line,
                PmAddress = ParseHex(m.Groups["pm"].Value),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
            };
        }

        private static ClientTraceEvent? ParseSetChannelActor(long lineNo, string line)
        {
            var m = SetChannelActorRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.SetChannelActor,
                LineNumber = lineNo,
                RawLine = line,
                ChannelPtr = ParseHex(m.Groups["ch"].Value),
                ActorAddress = ParseHex(m.Groups["actor"].Value),
                AtEnd = uint.Parse(m.Groups["atend"].Value, CultureInfo.InvariantCulture),
            };
        }

        private static ClientTraceEvent? ParseSetDataEntry(long lineNo, string line)
        {
            var m = SetDataEntryRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.SetDataEntry,
                LineNumber = lineNo,
                RawLine = line,
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
                SdBdb = uint.Parse(m.Groups["bd"].Value, CultureInfo.InvariantCulture),
                SdPrevTotal = uint.Parse(m.Groups["t"].Value, CultureInfo.InvariantCulture),
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
            };
        }

        private static ClientTraceEvent? ParsePbPreBlock(long lineNo, string line)
        {
            var m = PbPreBlockRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.PbPreBlock,
                LineNumber = lineNo,
                RawLine = line,
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                PbPreBlockBdb = uint.Parse(m.Groups["bdb"].Value, CultureInfo.InvariantCulture),
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
            };
        }

        // Shared shape for the pure pos/total/reader events (SNA entry/postVel, PB preBlock, Export exit).
        private static ClientTraceEvent? ParseWithRx(long lineNo, string line, Regex rx, ClientTraceKind kind)
        {
            var m = rx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = kind,
                LineNumber = lineNo,
                RawLine = line,
                Pos = ulong.Parse(m.Groups["pos"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["total"].Value, CultureInfo.InvariantCulture),
                ReaderAddress = ParseHex(m.Groups["reader"].Value),
            };
        }

        private static ClientTraceEvent? ParseRepLayoutWalk(long lineNo, string line)
        {
            var m = RepLayoutWalkRx.Match(line);
            if (!m.Success) return null;
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.RepLayoutWalk,
                LineNumber = lineNo,
                RawLine = line,
                ReaderAddress = ParseHex(m.Groups["node"].Value),
                Pos = ulong.Parse(m.Groups["idx"].Value, CultureInfo.InvariantCulture),
                Total = ulong.Parse(m.Groups["cnt"].Value, CultureInfo.InvariantCulture),
            };
        }

        private static ulong ParseHex(string s) =>
            ulong.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }
}
