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
        public uint? NumBits { get; init; }
        public uint? Channel { get; init; }
        public uint? Sequence { get; init; }
        // 2026-09-05 identity/SNA/export set:
        public uint? Flags { get; init; }        // parsed bunch flags byte (HDR F=, [rbp+0x78])
        public uint? BunchFlags { get; init; }   // bunch struct flags byte @ +0xE8 (HDR/PB entry B=)
        public ulong? ChannelPtr { get; init; }  // UActorChannel* (PB entry / SetChannelActor)
        public ulong? ActorAddress { get; init; } // actor pointer (PB entry / SNA ret / SetChannelActor)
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
        private static readonly Regex ApplyContentBlockRx = new(
            @"^=== ApplyContentBlock ===\s+reader=(?<reader>[0-9A-Fa-f]+)\s+pos=(?<pos>\d+)\s+total=(?<total>\d+)\s+err=(?<err>\d+)",
            RegexOptions.Compiled);
        // 2026-09-05: the identity BP moved from the dead 0x991C93 to merge point 0x4231CAB
        // and now carries the full per-bunch identity (Ch/Seq/parsed flags/bunch flags/Pos/Total/reader).
        // Old-trace compatibility is a non-concern: the old BP had 0 hits, so old traces contain no HDR lines.
        private static readonly Regex BunchHeaderRx = new(
            @"^HDR\s+Ch=(?<ch>\d+)\s+Seq=(?<seq>\d+)\s+F=(?<f>\d+)\s+B=(?<b>\d+)\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex RepLayoutWalkRx = new(
            @"^=== RepLayoutWalk ===\s+idx=(?<idx>\d+)\s+cnt=(?<cnt>\d+)\s+node=(?<node>[0-9A-Fa-f]+)",
            RegexOptions.Compiled);
        private static readonly Regex PbEntryRx = new(
            @"^=== PB entry ===\s+Ch=(?<ch>[0-9A-Fa-f]+)\s+Actor=(?<actor>[0-9A-Fa-f]+)\s+B=(?<b>\d+)\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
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
            @"^=== PB preBlock ===\s+Pos=(?<pos>\d+)\s+Total=(?<total>\d+)\s+R=(?<reader>[0-9A-Fa-f]+)",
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
                return ParseWithRx(lineNo, line, PbPreBlockRx, ClientTraceKind.PbPreBlock);
            if (line.StartsWith("=== Export entry ==="))
                return ParseExportEntry(lineNo, line);
            if (line.StartsWith("=== Export exit ==="))
                return ParseWithRx(lineNo, line, ExportExitRx, ClientTraceKind.ExportExit);
            if (line.StartsWith("=== SetChannelActor ==="))
                return ParseSetChannelActor(lineNo, line);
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
            return new ClientTraceEvent
            {
                Kind = ClientTraceKind.BunchHeader,
                LineNumber = lineNo,
                RawLine = line,
                Channel = uint.Parse(m.Groups["ch"].Value, CultureInfo.InvariantCulture),
                Sequence = uint.Parse(m.Groups["seq"].Value, CultureInfo.InvariantCulture),
                Flags = uint.Parse(m.Groups["f"].Value, CultureInfo.InvariantCulture),
                BunchFlags = uint.Parse(m.Groups["b"].Value, CultureInfo.InvariantCulture),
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
