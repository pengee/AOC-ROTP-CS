using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// Structured per-channel JSON emitter (Phase 2d). Mirrors the channel_open_schema.json
    /// shape: a top-level object keyed by channel index, each value carrying
    /// ch_index/type/actor_class/actor_path/net_guid/destroyed/open_close/fixture_bunches/blocks.
    /// Not byte-equal to the schema fixture — the fixture's events/anchor/rpcs fields come
    /// from AOC.log correlation (Phase 3); this is the emulator-side structured record.
    ///
    /// The full replay run (FullReplayReader) feeds one <see cref="ChannelRecord"/> per channel
    /// (accumulated in stream order), then <see cref="Finish"/> serializes to
    /// Debugging/output/replay_full.json (System.Text.Json, BCL only).
    /// </summary>
    public sealed class ReplayJsonEmitter
    {
        private readonly Dictionary<int, ChannelRecord> _channels = new();

        /// <summary>Number of channels recorded so far (verification metric: ≈359 target).</summary>
        public int ChannelCount => _channels.Count;

        /// <summary>
        /// Optional machine-comparable metrics for one full-replay run. Set by
        /// <see cref="FullReplayReader.Run"/> before <see cref="Finish"/>; when non-null,
        /// <see cref="Finish"/> also writes a companion <c>replay_metrics.json</c> into the
        /// same output directory so the Phase 3 oracle can diff counts instead of scraping
        /// console output. Kept separate from <c>replay_full.json</c> (which is keyed by
        /// channel index) so the channel-keyed shape stays schema-compatible.
        /// </summary>
        public ReplayMetrics? Metrics { get; set; }

        /// <summary>Machine-comparable verification metrics for one full-replay run.</summary>
        public sealed record ReplayMetrics(
            [property: JsonPropertyName("channels")] int Channels,
            [property: JsonPropertyName("regions")] int Regions,
            [property: JsonPropertyName("blocks")] int Blocks,
            [property: JsonPropertyName("entries")]int Entries,
            [property: JsonPropertyName("malformed")] int Malformed,
            [property: JsonPropertyName("opened_channels")] int OpenedChannels);

        /// <summary>Record one channel's accumulated lifecycle + bunches + blocks.</summary>
        public void EmitChannel(ChannelRecord channel) => _channels[channel.ChIndex] = channel;

        /// <summary>
        /// Serialize all recorded channels to <paramref name="path"/> (default
        /// Debugging/output/replay_full.json via repo-root walk) and return the path written.
        /// </summary>
        public string Finish(string? path = null)
        {
            path ??= ResolveRepoOutput("replay_full.json");

            var root = new Dictionary<string, ChannelDto>();
            foreach ((int ch, ChannelRecord rec) in _channels.OrderBy(kv => kv.Key))
            {
                root[ch.ToString()] = ChannelDto.From(rec);
            }

            string json = JsonSerializer.Serialize(root, new JsonSerializerOptions
            {
                WriteIndented = true,
            });

            File.WriteAllText(path, json);

            // Companion machine-comparable metrics file (Phase 3 oracle input).
            if (Metrics is not null)
            {
                string metricsPath = Path.Combine(Path.GetDirectoryName(path) ?? ".", "replay_metrics.json");
                string mjson = JsonSerializer.Serialize(Metrics, new JsonSerializerOptions
                {
                    WriteIndented = true,
                });
                File.WriteAllText(metricsPath, mjson);
            }

            return path;
        }

        // ─── JSON DTOs (snake_case keys matching the schema fixture) ───

        private sealed record ChannelDto(
            [property: JsonPropertyName("ch_index")] int ChIndex,
            [property: JsonPropertyName("type")] string Type,
            [property: JsonPropertyName("actor_class")] string? ActorClass,
            [property: JsonPropertyName("actor_path")] string? ActorPath,
            [property: JsonPropertyName("net_guid")] string? NetGuid,
            [property: JsonPropertyName("destroyed")] bool Destroyed,
            [property: JsonPropertyName("open_close")] List<OpenCloseDto> OpenClose,
            [property: JsonPropertyName("fixture_bunches")] List<BunchDto> FixtureBunches,
            [property: JsonPropertyName("blocks")] List<BlockDto> Blocks,
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            [property: JsonPropertyName("actor_class_path")] string? ActorClassPath = null,
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            [property: JsonPropertyName("decoded_bunches")] List<DecodedBunchDto>? DecodedBunches = null)
        {
            public static ChannelDto From(ChannelRecord r) => new(
                r.ChIndex, r.Type, r.ActorClass, r.ActorPath, r.NetGuid, r.Destroyed,
                r.OpenClose.Select(OpenCloseDto.From).ToList(),
                r.Bunches.Select(BunchDto.From).ToList(),
                r.Blocks.Select(BlockDto.From).ToList(),
                r.ActorClassPath,
                r.DecodedBunches?.Select(DecodedBunchDto.From).ToList());
        }

        private sealed record DecodedBunchDto(
            [property: JsonPropertyName("bunch_idx")] int BunchIdx,
            [property: JsonPropertyName("pkt_seq")] ushort PktSeq,
            [property: JsonPropertyName("handle")] uint Handle,
            [property: JsonPropertyName("name")] string Name,
            [property: JsonPropertyName("type")] string TypeName,
            [property: JsonPropertyName("payload_bits")] int PayloadBits,
            [property: JsonPropertyName("value_bits_consumed")] int ValueBitsConsumed,
            [property: JsonPropertyName("value")] string Value)
        {
            public static DecodedBunchDto From(DecodedBunchProperty r) => new(
                r.BunchIdx, r.PktSeq, r.Handle, r.Name, r.TypeName, r.PayloadBits, r.ValueBitsConsumed, r.Value);
        }

        private sealed record OpenCloseDto(
            [property: JsonPropertyName("event_type")] string EventType,
            [property: JsonPropertyName("channel_index")] int ChannelIndex,
            [property: JsonPropertyName("ch_seq")] int ChSeq,
            [property: JsonPropertyName("packet_seq")] ushort PacketSeq)
        {
            public static OpenCloseDto From(OpenCloseRecord r) => new(r.EventType, r.ChannelIndex, r.ChSeq, r.PacketSeq);
        }

        private sealed record BunchDto(
            [property: JsonPropertyName("fixture_pkt_idx")] int FixturePktIdx,
            [property: JsonPropertyName("fixture_seq")] ushort FixtureSeq,
            [property: JsonPropertyName("bunch_idx")] int BunchIdx,
            [property: JsonPropertyName("kind")] string Kind,
            [property: JsonPropertyName("bits")] int Bits,
            [property: JsonPropertyName("ch_seq")] int ChSeq)
        {
            public static BunchDto From(BunchRecord r) => new(r.FixturePktIdx, r.FixtureSeq, r.BunchIdx, r.Kind, r.Bits, r.ChSeq);
        }

        private sealed record BlockDto(
            [property: JsonPropertyName("index")] int Index,
            [property: JsonPropertyName("type")] string Type,
            [property: JsonPropertyName("sub_guid")] string SubGuid,
            [property: JsonPropertyName("payload_bits")] int PayloadBits,
            [property: JsonPropertyName("properties")] List<PropertyDto>? Properties,
            // Stage 5 (2026-09-03) — per-bunch block index. Included only when non-zero
            // so existing JSON consumers (which use Index as a per-channel block index)
            // continue to work. New consumers (the dual-run diff) can use BunchIdx +
            // Index to align per-bunch block lists.
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            [property: JsonPropertyName("bunch_idx")] int BunchIdx = 0)
        {
            public static BlockDto From(ContentBlockRecord r) => new(
                r.Index, r.Type, r.SubGuid, r.PayloadBits,
                r.Properties?.Select(PropertyDto.From).ToList(),
                r.BunchIdx);
        }

        private sealed record PropertyDto(
            [property: JsonPropertyName("cmd_index")] uint CmdIndex,
            [property: JsonPropertyName("element_count")] uint ElementCount,
            [property: JsonPropertyName("value_bits")] int ValueBits,
            [property: JsonPropertyName("bits_consumed")] int BitsConsumed,
            [property: JsonPropertyName("nested")] List<PropertyDto>? Nested,
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            [property: JsonPropertyName("name")] string? Name = null,
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            [property: JsonPropertyName("type")] string? TypeName = null,
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            [property: JsonPropertyName("value")] string? Value = null)
        {
            public static PropertyDto From(PropertyRecord r) => new(
                r.CmdIndex, r.ElementCount, r.ValueBits, r.BitsConsumed,
                r.Nested?.Select(From).ToList(),
                r.Name, r.TypeName, r.Value);
        }

        /// <summary>
        /// Resolve output into the repo's Debugging/output directory (anchors on
        /// AOC-ROTP-CS.sln, walking up from the current directory then the assembly base
        /// directory; falls back to %TEMP% if the repo cannot be located).
        /// </summary>
        private static string ResolveRepoOutput(string fileName)
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (!File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln"))) { continue; }
                
                    string outDir = Path.Combine(d.FullName, "Debugging", "output");
                    Directory.CreateDirectory(outDir);
                    return Path.Combine(outDir, fileName);
                }
            }
        
            return Path.Combine(Path.GetTempPath(), fileName);
        }
    }
}
