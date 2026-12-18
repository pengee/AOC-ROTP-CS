using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.World;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// STORAGE-A artifact generator (2026-12-17, honest law) — every genuine <c>ClientReceiveStoragePayload</c>
/// window in the capture, walked through <see cref="StorageLawReader"/> (the same law the production writer
/// implements) and dumped for offline reading: Debugging/output/storage-occupied-nodes-dump.txt,
/// storage-value-ch{channel}-{chSeq}.bin (the full declared value region, LSB-first) and storage-value-index.tsv.
///
/// THE LAW (v81d property narration + the bit-exact re-encode in <see cref="ItemStorageLawTests"/>):
///
///     valueBits = 837 + 178 x SlotCount + 1095 x nItems        (nodes start at value bit 692)
///     node      = [1b has-item]([1095b FItemInstance])[i32 Slot][FGuid 4x32][1b loot-perm][u16 count]
///
/// This REPLACES the r85 "grid law" (valueBits = 837 + 89 x SlotCount, "89-bit nodes", a doubled slot
/// count read through a 1-bit-shifted lens, which reported 140/166/200/48 slots and 14 phantom items). The
/// honest walk covers every captured window with ZERO surplus: 70/0, 83/13, 100/0 and 24/0 slots/items.
/// The 24-slot ResourceStorage window is also the only container whose tail <c>Dimension</c> is non-zero
/// (6 x 4) - the resource grid size, which the emitter now carries (<see cref="StoragePayloadEmitter.DimXFor"/>).
/// </summary>
public sealed class StorageOccupiedNodesDiag(ITestOutputHelper output)
{
    private static readonly string FixturePath =
        Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

    private readonly record struct Window(
        int Channel, int ChSeq, long Handle, int ValueBits, byte[] Payload,
        StorageLawReader.Value Law, int Kind, int PktIdx, uint TimestampMs)
    {
        public int ValueStart => Law.StartBit;
        public int Slots => Law.SlotCount;
        public int Items => Law.Items.Length;
        public long LawBits => StoragePayloadEmitter.WindowFixedValueBits
                               + (long)StoragePayloadEmitter.NodeBits * Slots
                               + (long)StoragePayloadEmitter.ItemBits * Items;
        public long Surplus => ValueBits - LawBits;
    }

    [Fact]
    public void IdentifyStorageWindows_AndDumpOccupiedClusters()
    {
        ReplayData? replay = ReplayData.TryLoad(FixturePath);
        Assert.NotNull(replay);

        var seen = new HashSet<(int, int, long)>();
        var windows = new List<Window>();
        // The reassembler callback fires during Feed(), so the walk's current packet identity is
        // threaded through these (storage pushes are matched against the client log's retry timing).
        int curPktIdx = -1;
        uint curTimestampMs = 0;
        var reasm = new PartialReassembler(
            region =>
            {
                if (region.Channel is not (3 or 19) || region.ContentBits <= 0) return;
                var r = new Ue5BitReader(region.Content!, region.ContentBits);
                while (true)
                {
                    ContentBlockReader.ContentBlock? b =
                        ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
                    if (b is null) break;
                    ContentBlockReader.ContentBlock blk = b.Value;
                    if (blk.PayloadBits > 2_000 && blk.PayloadBytes is { Length: > 0 })
                    {
                        Window? maybe = TryParseWindow(region.Channel, region.ChSeq, blk, curPktIdx, curTimestampMs);
                        if (maybe.HasValue && seen.Add((maybe.Value.Channel, maybe.Value.ChSeq, maybe.Value.ValueBits)))
                            windows.Add(maybe.Value);
                    }
                    if (blk.HardOverflow) break;
                }
            },
            filterNonActorChannels: true);

        foreach (ReplayPacket pkt in replay!.Packets)
        {
            curPktIdx++;
            curTimestampMs = pkt.TimestampMs;
            if (pkt.BunchBits == 0) continue;
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                reasm.Feed(chunk, pkt.Raw);
        }
        reasm.AbandonAll();

        var sb = new StringBuilder();
        sb.AppendLine("=== STORAGE-A - genuine storage windows in replay_data.bin (2026-12-17, honest law) ===");
        sb.AppendLine($"law: valueBits = {StoragePayloadEmitter.WindowFixedValueBits} "
                      + $"+ {StoragePayloadEmitter.NodeBits} x SlotCount + {StoragePayloadEmitter.ItemBits} x nItems; "
                      + $"nodes start at value bit {StoragePayloadEmitter.NodesStartValueBits}, "
                      + $"count is a u16 at value bit {StoragePayloadEmitter.StorageCountValueBit}");
        sb.AppendLine($"walked through StorageLawReader (the mirror of StoragePayloadEmitter.WriteValueRegion); "
                      + $"every window below passed it to the last bit");
        uint baseMs = replay.Packets.Count > 0 ? replay.Packets[0].TimestampMs : 0;
        sb.AppendLine($"\nstorage windows found = {windows.Count} (tMs = packet timestamp - first packet, ms; "
                      + $"genuine log: first payload push raced at T+0, ServerRequestStorageData 1.4 s later)");
        sb.AppendLine("ch   chSeq   handle kind  slots  items  valueBits   lawBits  surplus  Dimension      tMs      TargetStorage");
        foreach (Window w in windows.OrderBy(w => w.Kind).ThenBy(w => w.Channel).ThenBy(w => w.ChSeq))
            sb.AppendLine($"{w.Channel,-4} {w.ChSeq,-7} {w.Handle,6} {w.Kind,4} {w.Slots,6} {w.Items,6} "
                          + $"{w.ValueBits,10} {w.LawBits,10} {w.Surplus,8}  ({w.Law.DimX:0.#},{w.Law.DimY:0.#})  "
                          + $"{w.TimestampMs - baseMs,-8} {w.Law.Obj}|{w.Law.ServerId}|{w.Law.Randomizer:X8}");

        // The law IS the assertion: nothing may sit outside the tiled fields.
        Assert.NotEmpty(windows);
        Assert.All(windows, w => Assert.Equal(0, w.Surplus));
        Assert.Contains(windows, w => w.Kind == 1 && w.Items == 13);       // the gear window
        Assert.Contains(windows, w => w.Kind == 3 && w.Law.DimX == 6.0 && w.Law.DimY == 4.0);

        sb.AppendLine("\n== per-window item rows (design record ids; instance guids are per-capture) ==");
        foreach (Window w in windows.OrderBy(w => w.Kind).ThenBy(w => w.Channel).ThenBy(w => w.ChSeq))
        {
            sb.AppendLine($"\nch{w.Channel} chSeq {w.ChSeq} kind {w.Kind} ({StoragePayloadEmitter.SlotCountFor(w.Kind)} "
                          + $"law slots) slots={w.Slots} items={w.Items} valueBits={w.ValueBits} "
                          + $"tail=({w.Law.DimX:0.#},{w.Law.DimY:0.#}) target={w.Law.Obj}");
            foreach (StorageLawReader.Node n in w.Law.Nodes.Where(n => n.HasItem))
            {
                ItemInstanceRow it = n.Item;
                sb.AppendLine($"   slot {n.Slot,3}: record 0x{it.RecordId:X16}  tag 0x{it.FormatTag:X}  "
                              + $"f32@128 {it.Field128:0.###}  guid {it.GuidA:X8}-{it.GuidB:X8}-{it.GuidC:X8}-{it.GuidD:X8}  "
                              + $"created {new DateTime(it.CreationTimeTicks, DateTimeKind.Utc):O}");
            }
        }

        sb.AppendLine("\n== transcription check: the captured Equipment rows vs ItemStorageTable.StartingEquipment ==");
        StorageLawReader.Value? gear = windows.Where(w => w.Kind == 1)
            .Select(w => (StorageLawReader.Value?)w.Law).FirstOrDefault();
        Assert.NotNull(gear);
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(e => e.Slot), gear!.Value.Items.Select(i => i.Slot));
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(e => e.RecordId),
                     gear.Value.Items.Select(i => i.Item.RecordId));
        Assert.Equal(ItemStorageTable.StartingEquipment.Select(e => e.Field128),
                     gear.Value.Items.Select(i => i.Item.Field128));
        sb.AppendLine("   slots / record ids / f32@128 all match the table the emitter writes generatively");

        string outPath = ResolveOutput("storage-occupied-nodes-dump.txt");
        File.WriteAllText(outPath, sb.ToString());
        output.WriteLine($"windows = {windows.Count}; dump -> {outPath} ({new FileInfo(outPath).Length:N0} bytes)");

        // Raw bit-packed value regions for offline analysis (LSB-first, exactly as Ue5BitReader reads them).
        var index = new StringBuilder(
            "file\tchannel\tchSeq\thandle\tkind\tvalueBits\tslots\titems\tnodeStartInValue\tsurplus\tdimension"
            + "\ttargetStorage\tpktIdx\ttMs\n");
        foreach (Window w in windows)
        {
            string binPath = ResolveOutput($"storage-value-ch{w.Channel}-{w.ChSeq}.bin");
            var bytes = new byte[(w.ValueBits + 7) / 8];
            for (int i = 0; i < w.ValueBits; i++)
            {
                int abs = w.ValueStart + i;
                if (((w.Payload[abs >> 3] >> (abs & 7)) & 1) != 0) bytes[i >> 3] |= (byte)(1 << (i & 7));
            }
            File.WriteAllBytes(binPath, bytes);
            index.AppendLine($"{Path.GetFileName(binPath)}\t{w.Channel}\t{w.ChSeq}\t{w.Handle}\t{w.Kind}\t"
                             + $"{w.ValueBits}\t{w.Slots}\t{w.Items}\t{StoragePayloadEmitter.NodesStartValueBits}\t"
                             + $"{w.Surplus}\t{w.Law.DimX:0.#}x{w.Law.DimY:0.#}\t"
                             + $"{w.Law.Obj}|{w.Law.ServerId}|{w.Law.Randomizer}\t{w.PktIdx}\t{w.TimestampMs - baseMs}");
        }
        File.WriteAllText(ResolveOutput("storage-value-index.tsv"), index.ToString());
        output.WriteLine($"wrote {windows.Count} raw value bins + storage-value-index.tsv");
    }

    /// <summary>Head-decodes a content block as a storage payload and walks its value through the law
    /// reader (which asserts the whole structure). Null when the block is not a storage payload.</summary>
    private static Window? TryParseWindow(int channel, int chSeq, ContentBlockReader.ContentBlock blk,
                                          int pktIdx, uint timestampMs)
    {
        byte[] p = blk.PayloadBytes!;
        int bits = blk.PayloadBits;
        // ch3 = the PC-channel flattened command space (bounded 1040), ch19 = the pawn space (7-bit read).
        foreach (uint spaceMax in new uint[] { StoragePayloadEmitter.HandleSpaceMax,
                                               StoragePayloadEmitter.Ch19HandleSpaceMax })
        {
            try
            {
                var r = new Ue5BitReader(p, bits);
                r.SetBunchEnd(bits);
                long handle = (long)r.ReadSerializeInt(spaceMax);
                ulong? valueBits = r.ReadSip();
                if (valueBits is null || valueBits < StoragePayloadEmitter.WindowFixedValueBits) continue;
                StorageLawReader.Value v = StorageLawReader.ReadValue(ref r, (int)valueBits.Value);
                int kind = v.Obj switch
                {
                    10341546 => 0, 10341548 => 1, 10341550 => 2, 10341556 => 3, _ => -1,
                };
                if (kind < 0) continue;
                return new Window(channel, chSeq, handle, (int)valueBits!.Value, p, v, kind, pktIdx, timestampMs);
            }
            catch (Exception)
            {
                // Not a storage window under this spaceMax (the law reader's own asserts, or the
                // block simply not being an RPC payload) - try the next flattened command space.
                continue;
            }
        }
        return null;
    }

    private static string ResolveOutput(string fileName)
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
            {
                if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                {
                    string dir = Path.Combine(d.FullName, "Debugging", "output");
                    Directory.CreateDirectory(dir);
                    return Path.Combine(dir, fileName);
                }
            }
        }
        return Path.Combine(Path.GetTempPath(), fileName);
    }
}
