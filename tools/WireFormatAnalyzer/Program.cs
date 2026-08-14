using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

/// <summary>
/// Bit-level wire-format analyzer for chat message bunches in replay_data.bin.
///
/// WHY THIS EXISTS: byte-level greps miss the chat strings because the data is
/// bit-packed LSB-first and the strings start at non-byte-aligned bit offsets.
/// This tool parses the full packet structure (outer header -> packed header ->
/// history -> custom field -> bunch header -> bunch payload) and then walks the
/// V3 content-block grammar inside each channel-3 bunch, hunting for the UE5
/// FString that carries the chat text.
///
/// Output: for each chat packet, the bunch header fields, the V3 block headers
/// (isChannelActor/hasRep, sub-guid SIP, stably/bNew/hasPayload flags,
/// payloadBits SIP), then every FString candidate found in the payload.
/// </summary>
static class Program
{
    // Default replay path, repo-relative; override with [replayData.bin].
    const string DEFAULT_REPLAY_PATH = "src/Aoc.GameServer.Tests/Resources/replay_data.bin";

    // Packet indices confirmed to contain chat messages on channel 3.
    static readonly uint[] ChatPackets =
    {
        3649, 4052, 15298, 17216, 17923, 18361, 18967, 23888, 24399,
    };

    static void Main(string[] args)
    {
        // [replayData.bin] — repo-relative by default, resolved from the checkout
        // root (walked up from the CWD for AOC-ROTP-CS.sln).
        var replayPath = Resolve(args.Length > 0 ? args[0] : null, DEFAULT_REPLAY_PATH);
        var replay = ReplayData.TryLoad(replayPath);
        if (replay == null || !replay.IsValid)
        {
            Console.WriteLine($"ERROR: Failed to load replay data at {replayPath}");
            return;
        }
        Console.WriteLine($"Loaded {replay.Packets.Count} packets\n");

        foreach (uint idx in ChatPackets)
        {
            if (idx >= replay.Packets.Count)
            {
                Console.WriteLine($"pkt#{idx}: out of range, skipping");
                continue;
            }
            AnalyzePacket(replay, (int)idx);
        }

        Console.WriteLine("\n=== COMPARISON: channel-3 bunch structure across chat packets ===");
        CompareBunchHeaders(replay);
        Console.WriteLine("=== ANALYSIS COMPLETE ===");
    }

    static void AnalyzePacket(ReplayData replay, int idx)
    {
        ReplayPacket rp = replay.Packets[idx];
        Console.WriteLine($"\n========== Packet #{idx} ==========");
        Console.WriteLine($"  seq={rp.OriginalSeq} ack={rp.OriginalAck} ts={rp.TimestampMs}ms " +
                          $"raw={rp.Raw.Length}B bunchStartBit={rp.BunchStartBit} bunchBits={rp.BunchBits}");

        var parsed = PacketParser.ParsePacket(rp.Raw, PacketDirection.ServerToClient);
        if (parsed == null)
        {
            Console.WriteLine("  ERROR: parse failed");
            return;
        }
        Console.WriteLine($"pktSeq={parsed.Sequence} ack={parsed.AckSeq} hist={parsed.HistWordCount} " +
            $"inner=[{parsed.InnerStartBit}..{parsed.InnerEndBit}] bunches={parsed.Bunches.Count}");

        foreach (var bunch in parsed.Bunches)
        {
            Console.WriteLine($"bunch ch={bunch.Channel} name=\"{bunch.ChannelName}\" ctrl={bunch.IsControl} " +
                $"open={bunch.IsOpen} close={bunch.IsClose} rel={bunch.IsReliable} partial={bunch.IsPartial} " +
                $"dataStart={bunch.DataStartBit} dataBits={bunch.BunchDataBits} hdrBits={bunch.HeaderBits}");

            if (bunch.Channel != 3)
                continue;

            DumpBunchPayloadBits(rp.Raw, bunch);
            ScanFStrings(rp.Raw, bunch);
            DecodeActorRootPayload(rp.Raw, bunch, idx);
        }
    }

    /// <summary>
    /// Run the real ActorRootReader.Decode (ReceiveProperties_r port) on the
    /// chat actor-root payload, starting after the [0][1] block header
    /// (2 bits + SIP(payloadBits)).
    /// </summary>
    static void DecodeActorRootPayload(byte[] raw, ParsedBunch bunch, int pktIdx)
    {
        Ue5BitReader r = new(raw, raw.Length * 8);
        r.Position = bunch.DataStartBit;

        // Re-read [0][1] block header
        int ic = r.ReadBit();
        int hr = r.ReadBit();
        ulong? payloadBits = r.ReadSip();
        int payloadStart = r.Position;
        int payloadEnd = payloadStart + (int)(payloadBits ?? 0);
        Console.WriteLine($"\n--- actor-root decode pkt#{pktIdx} [{ic},{hr}] payload={payloadBits}b " +
                          $"@({payloadStart}..{payloadEnd}) ---");

        // Cap the reader at the payload end so Decode stops at the block boundary.
        var bounded = new Ue5BitReader(raw, payloadEnd);
        bounded.Position = payloadStart;
        var entries = ActorRootReader.Decode(ref bounded);
        foreach (var e in entries)
        {
            Console.WriteLine($"  cmd={e.CmdIndex} elem={e.ElementCount} valueBits={e.ValueBits} " +
                $"bits={e.BitsConsumed} nested={e.NestedEntries?.Count ?? 0} " +
                $"raw=[{ToHex(e.RawValue)}]");
            if (e.NestedEntries != null)
            {
                foreach (var n in e.NestedEntries)
                {
                    Console.WriteLine($"    sub cmd={n.CmdIndex} elem={n.ElementCount} " +
                        $"valueBits={n.ValueBits} raw=[{ToHex(n.RawValue)}]");
                }
            }
        }
        Console.WriteLine($"  decode stopped at bit {bounded.Position}, payloadEnd={payloadEnd}, " +
            $"overflowed={bounded.Overflowed} remaining={bounded.RemainingBits}");
    }

    static string ToHex(byte[] data)
    {
        if (data.Length == 0) return "";
        StringBuilder sb = new();
        foreach (byte b in data) sb.Append($"{b:X2} ");
        return sb.ToString().Trim();
    }

    /// <summary>Dump the bunch data region as a labeled bit stream (32 bits per line).</summary>
    static void DumpBunchPayloadBits(byte[] raw, ParsedBunch bunch)
    {
        Console.WriteLine($"-- payload bits ({bunch.DataStartBit}..{bunch.DataStartBit + (int)bunch.BunchDataBits}) --");
        StringBuilder line = new();
        int end = (int)(bunch.DataStartBit + bunch.BunchDataBits);
        for (int i = bunch.DataStartBit; i < end; i++)
        {
            int bit = (raw[i >> 3] >> (i & 7)) & 1;
            line.Append(bit);
            if ((i - bunch.DataStartBit + 1) % 8 == 0)
                line.Append(' ');
            if ((i - bunch.DataStartBit + 1) % 32 == 0)
            {
                Console.WriteLine($"    @{i}  {line}");
                line.Clear();
            }
        }
        if (line.Length > 0)
            Console.WriteLine($"    @{end}  {line}");
    }

    /// <summary>
    /// Scan the payload at every byte-aligned bit offset for UE5 FString
    /// candidates: int32 positive length prefix + printable ASCII + NUL.
    /// Uses a bounded reader (max 300 bits per attempt) to avoid overreads.
    /// </summary>
    static void ScanFStrings(byte[] raw, ParsedBunch bunch)
    {
        int start = bunch.DataStartBit;
        int end = bunch.DataStartBit + (int)bunch.BunchDataBits;
        Console.WriteLine($"\n--- FString scan (payload@{start}..{end}) ---");
        int found = 0;

        for (int pos = start; pos < end - 8; pos += 1)
        {
            // Bound the probe: effective bits = min(buffer, pos+260)
            int eff = Math.Min(raw.Length * 8, pos + 260);
            Ue5BitReader r = new(raw, eff);
            r.Position = pos;

            int len = (int)r.ReadUInt32();
            if (len <= 0 || len > 128)
                continue;

            var sb = new StringBuilder();
            bool printable = true;
            for (int i = 0; i < len; i++)
            {
                int c = (int)r.ReadUInt8();
                if (c == 0)
                    continue;
                if (c < 32)
                {
                    printable = false;
                    break;
                }
                sb.Append((char)c);
            }
            string s = sb.ToString();
            if (printable && s.Length >= 4)
            {
                Console.WriteLine($"  FSTRING @bit{pos} len={len}: \"{s}\"");
                found++;
            }
        }
        if (found == 0)
            Console.WriteLine("  (no FString candidates found)");
    }

    /// <summary>Resolve an optional CLI path against the checkout root.</summary>
    static string Resolve(string? arg, string defaultValue)
    {
        var p = string.IsNullOrWhiteSpace(arg) ? defaultValue : arg;
        return Path.IsPathRooted(p) ? p : Path.GetFullPath(Path.Combine(FindRepoRoot(), p));
    }

    /// <summary>Walk up from the CWD to the folder containing AOC-ROTP-CS.sln.</summary>
    static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Environment.CurrentDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Environment.CurrentDirectory;
    }

    /// <summary>Print the channel-3 bunch header sizes across all chat packets to check consistency.</summary>
    static void CompareBunchHeaders(ReplayData replay)
    {
        foreach (uint idx in ChatPackets)
        {
            if (idx >= replay.Packets.Count) { continue; }
            var rp = replay.Packets[(int)idx];
            var parsed = PacketParser.ParsePacket(rp.Raw, PacketDirection.ServerToClient);
            if (parsed == null) { Console.WriteLine($"pkt#{idx}: parse failed"); continue; }
            var ch3 = parsed.Bunches.FirstOrDefault(b => b.Channel == 3);
            if (ch3 == null) { Console.WriteLine($"pkt#{idx}: no ch3 bunch"); continue; }
            Console.WriteLine($"pkt#{idx} seq={rp.OriginalSeq} ch3 hdrBits={ch3.HeaderBits} " +
                $"data=@{ch3.DataStartBit}+{ch3.BunchDataBits} rel={ch3.IsReliable} open={ch3.IsOpen} " +
                $"name=\"{ch3.ChannelName}\"");
        }
    }
}