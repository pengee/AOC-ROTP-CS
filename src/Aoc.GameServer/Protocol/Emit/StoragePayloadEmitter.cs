// r76 (P4a) + r85 (P6-b): the storage payload windows, GENERATIVE, on BOTH channels.
// Grammar (rounds 75/75b, T15/T16 + the 971 precedent in Debugging/output/tail_structural_decode.txt +
// docs/wire/ReplicationGrammar.md §2.8): each window = ActorRootNoRepLayout block
//   [0][1] + SIP(blockBits) + [SerializeInt(h, max) = ClientReceiveStoragePayload: h237/max1040 in the
//   PC-channel flattened command space, h108/max128 in the PAWN space (7-bit read - bound pinned
//   [109,236])] + SIP(valueBits) + [flag 1][TargetStorage 128-bit guid][FItemStorageData].
// THE P6-b GRID LAW (r85, triple-point verified on the captures - TmpP6bGrid):
//   valueBits = 837 + 89 x SlotCount   ([flag 1][guid 128] + [fixed body 708] + [SlotCount x 89-bit
//   FItemStorageNode records - the server sends ONE node per slot, an EMPTY node = 89 zero bits]).
//   W1 13,297 = 837+89x140; W3 18,637 = 837+89x200; 971 5,109 = 837+89x48. Occupied slots add
//   variable item payload ON TOP (captured Equipment 29,846 = 15,611 + 14,235 = 14 item records).
//   The client's FItemStorageData read consumes EXACTLY 837+89xcount - declaring the captured
//   item-inflated length over a zero grid leaves 14,235 bits over -> ReceivePropertiesForRPC
//   Mismatch read -> the actor's ClientReceiveStoragePayload field cache goes bIncompatible and
//   every later storage RPC is silently skipped (the r82 live verdict, both channels).
//   => an empty-but-valid container ships its OWN shorter window at the law length (the genuine
//   server's geometry law, not the captured fixture's bytes). f1 (@body+64) == f2 (@body+546) ==
//   SlotCount in every capture - the r75 "41" for Equipment was a read artifact (correct r85: 166).
// The SDK skeleton (GameSystemsPlugin_structs.hpp:17677 FItemStorageData / :11623 FItemStorageNode =
// {FItemInstance ItemData; int32 Slot; FGuid TransactionIDLock; bool; TArray<FGuid>}) confirms the
// per-node variable payload + the RepSkip TMap tail.
// The body grid (bit-exact on the empty captures): [i32 ContainerName len=1]['\0'][24 zeros]
// [u32 f1 @body+64][450 zeros][u32 f2 @body+546][zeros to value end] - f1/f2 = the slot count,
// everything else ZERO = the empty-node grid (W1/W3/971 captures ARE this shape - live-parsed clean
// generatively since r76c/r82-rerun).
// The TargetStorage triple is the MINTED block id (r76: block.BackpackComponent/Equipment/
// QuestStorage + base+20/22/24) EXCEPT ResourceStorage 10341556 - the r40 bind contract's fixed id
// (ResourceStorageBind.CapturedObjId/CapturedRandomizer). AppearanceChainEmitter registers the trio
// paths (Ch19StorageExports) so every reference session-wide lands on one minted object.
// Unconditional-generative since G5 (r106; was AOC_STORAGE_GENERATIVE ch3 r77 / AOC_STORAGE_CH19_GENERATIVE ch19 r84).
// r85: BOTH channels gained the corrected generative Equipment + the generative 971 push.
using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class StoragePayloadEmitter
{
    public const uint Channel = 3;

    /// <summary>Changelist ordinal of ClientReceiveStoragePayload on the PC channel (T16: the
    /// bounded-1040 read yields 237 in all three windows; 971's ch19 counterpart = 108).</summary>
    public const uint StoragePayloadHandle = 237;

    /// <summary>The PC-channel flattened command-space bound for the bounded SerializeInt read
    /// (T16 matrix: max=1040 is the unique value that splits header/len and tiles len-to-end in
    /// all three windows; the r45 PC field-space map = 1032 handles + slack).</summary>
    public const uint HandleSpaceMax = 1040;

    /// <summary>P6-a (r82): the same RPC in the PAWN's flattened command space (the ch19 tail's
    /// four pushes decode h=108 - Debugging/output/tail_structural_decode.txt, 959/962/967/971).</summary>
    public const uint Ch19StoragePayloadHandle = 108;

    /// <summary>Changelist bound used for the h108 read. The interleaved SerializeInt form
    /// (Ue5BitWriter.SerializeIntBitCount) consumes bits until mask+written &gt;= max; the written
    /// accumulation of 108 (bits 2/3/5/6) reaches 108, so the stop at mask=128 (128+108=236) and
    /// the continuation at mask=64 (64+44=108) pin the 7-bit read to max in [109,236] - and the
    /// window tiling of ALL FOUR ch19 pushes (13,338 / 29,903 / 18,694 / 5,150 = 2 + SIP +
    /// hBits + SipBitCount(len) + valueBits, exact) proves the client's pawn-space bound falls in
    /// that range, where every value writes the IDENTICAL 7 bits for handle 108 (test-pinned in
    /// Ch19StorageWindowsTests). (vs the PC space: hBits(237,1040) = 10 - the source of the
    /// ch3-vs-ch19 3-bit window deltas.)</summary>
    public const uint Ch19HandleSpaceMax = 128;

    /// <summary>The P6-b grid law: valueBits = GridFixedValueBits + GridSlotBits x SlotCount.</summary>
    public const int GridSlotBits = 89;
    public const int GridFixedValueBits = 837;          // [flag 1][guid 128][fixed body 708]

    internal readonly record struct Container(
        ulong CapturedObj, string Name, uint F1, uint F2, int ValueBits, int[] Split);

    /// <summary>Splits for an EMPTY-but-valid window: the genuine pInit head size, then 7616-conts
    /// + remainder at the LAW length (not the captured item-inflated length).</summary>
    private static int[] EmptySplit(int pInitBits, int processedBits)
    {
        var parts = new List<int> { pInitBits };
        int left = processedBits;
        while (left > 7616) { parts.Add(7616); left -= 7616; }
        parts.Add(left);
        return parts.ToArray();
    }

    /// <summary>Window processed length = 2 + SIP(blockBits) + blockBits with
    /// blockBits = hBits + SipBitCount(valueBits) + valueBits.</summary>
    private static int ProcessedBits(uint handle, uint spaceMax, int valueBits)
    {
        int blockBits = Ue5BitWriter.SerializeIntBitCount(handle, spaceMax) + SipBitCount((ulong)valueBits) + valueBits;
        return 2 + SipBitCount((ulong)blockBits) + blockBits;
    }

    // Per-container fresh-character emission (EMPTY nodes - the law-geometry zero grid). Splits
    // derive from the law lengths at the genuine pInit head sizes. Split[0] = the head's BUFFER
    // span (zeros, geometry-pinned); on the wire the head is emitted as a 0-bit initial (r128 -
    // see BuildWindows; the old odd-bit heads tripped the client's alignment check every session).
    private static readonly Container[] Containers =
    [
        new(10341546, "BackpackComponent", 140, 140, 13297, [513, 7616, 5725]),                    // law == capture (empty)
        new(10341548, "EquipmentComponent", 166, 166, 15611, EmptySplit(521, ProcessedBits(StoragePayloadHandle, HandleSpaceMax, 15611))),
        new(10341550, "QuestStorageComponent", 200, 200, 18637, [545, 7616, 7616, 3465]),          // law == capture (empty)
    ];

    // P6-a (r82) / r85: the SAME law-geometry windows on the ch19 PAWN channel (tail chSeq
    // 959/962/967). pInit heads keep the captured sizes; conts/finals follow the law (the 3-bit/
    // window total delta vs ch3 = the 7-bit h108 read).
    private static readonly Container[] Ch19Containers =
    [
        new(10341546, "BackpackComponent", 140, 140, 13297, [513, 7616, 5722]),
        new(10341548, "EquipmentComponent", 166, 166, 15611, EmptySplit(521, ProcessedBits(Ch19StoragePayloadHandle, Ch19HandleSpaceMax, 15611))),
        new(10341550, "QuestStorageComponent", 200, 200, 18637, [545, 7616, 7616, 3462]),
    ];

    /// <summary>The ch19 tail generative emission kinds by captured chSeq: 0..2 = the trio windows
    /// (959/962/967), 3 = the 971 single-bunch ResourceStorage push (48 empty slots - law-exact at
    /// 5,109 value bits => a 5,150-bit window == the captured single bunch size). -1 = not a
    /// generative initial fragment.</summary>
    public static int Ch19WindowIndex(int capturedChSeq) => capturedChSeq switch
    {
        959 => 0, 962 => 1, 967 => 2, 971 => 3, _ => -1,
    };

    /// <summary>The CAPTURED fragment count a generative ch19 window replaces in the probe stream
    /// (W2's law window is 3 bunches; the capture carried 5 - the extra 2 probe fragments vanish,
    /// shrinking the tail's chSeq range; the sequencer continues from the tail's LAST emitted chSeq
    /// so the stream stays gap-free - the r76c seed law is honored by construction).</summary>
    public static int Ch19CapturedSpan(int windowIdx) => windowIdx switch
    {
        0 => 3, 1 => 5, 2 => 4, 3 => 1, _ => 0,
    };

    public static int[] Ch19WindowSplit(int windowIdx) => windowIdx == 3
        ? [5150]
        : Ch19Containers[windowIdx].Split;

    /// <summary>Build one ch19 window's bit stream (sacrificial pInit head + processed stream),
    /// pawn-space envelope h108/128. Same shape as <see cref="BuildWindow"/>. Kind 3 (971) has NO
    /// head - it is the full reliable single bunch.</summary>
    public static byte[] BuildCh19Window(PlayerNetGuidBlock block, int windowIdx, out int totalBits)
    {
        if (windowIdx == 3)
        {
            const int resValue = GridFixedValueBits + GridSlotBits * 48;      // 5109, the captured lens
            byte[] single = BuildProcessed(Ch19StoragePayloadHandle, Ch19HandleSpaceMax,
                ResourceStorageBind.CapturedObjId, ResourceStorageBind.CapturedRandomizer,
                48, 48, resValue, out totalBits);
            if (totalBits != 5150)
            {
                throw new InvalidOperationException($"971 geometry {totalBits} != 5150");
            }
            return single;
        }
        return BuildWindowFrom(Ch19Containers, windowIdx, block,
            Ch19StoragePayloadHandle, Ch19HandleSpaceMax, out totalBits);
    }

    /// <summary>Build the 12 partial bunches (3+5+4) sequenced from <paramref name="seq"/>
    /// (incremented per bunch). Header/writer forms = the proven PcPostInitWindowEmitter ones.</summary>
    public static List<byte[]> BuildWindows(PlayerNetGuidBlock block, ref ushort seq)
    {
        var bunches = new List<byte[]>(12);
        for (int ci = 0; ci < Containers.Length; ci++)
        {
            Container c = Containers[ci];
            byte[] window = BuildWindow(block, ci, out int bits);
            int offset = 0;
            for (int i = 0; i < c.Split.Length; i++)
            {
                int chunk = c.Split[i];
                if (i == 0 && c.Split.Length > 1)
                {
                    // THE INITIAL-PARTIAL LAW (r128, decoded from the client binary, sub_3F32E00):
                    // an initial partial with bits > 0 and no package-map exports is DROPPED unless
                    // its declared size is byte-aligned ("Corrupt partial bunch... BitsLeft = 513" +
                    // "Received corrupted packet data", one pair per window head, chronic since r28b).
                    // The chain SURVIVED because the engine creates the pending bunch BEFORE the
                    // check - the head bits died, the conts assembled clean (13338 = Completed, live-
                    // proven). The head content was always sacrificial ZEROS, so the zero-warning form
                    // is a 0-bit initial: bits <= 0 skips the check entirely (the engine's "It only
                    // contained NetGUIDs" path - the pattern our ch19 wrapper heads already run).
                    bunches.Add(PcPostInitWindowEmitter.BuildFragment(seq++, [], 0, true, false));
                    offset += chunk;   // skip the sacrificial zeros - the client discarded them anyway
                    continue;
                }
                byte[] frag = new byte[(chunk + 7) / 8];
                for (int b = 0; b < chunk; b++)
                {
                    if (((window[(offset + b) >> 3] >> ((offset + b) & 7)) & 1) != 0)
                    {
                        frag[b >> 3] |= (byte)(1 << (b & 7));
                    }
                }
                bunches.Add(PcPostInitWindowEmitter.BuildFragment(
                    seq++, frag, chunk, i == 0, i == c.Split.Length - 1));
                offset += chunk;
            }
            if (offset != bits)
            {
                throw new InvalidOperationException($"window {c.Name}: split {offset} != stream {bits}");
            }
        }
        return bunches;
    }

    /// <summary>Assemble one window's bit stream (pInit head + conts + final = the full split).</summary>
    /// <summary>Builds the window's buffer: the sacrificial pInit head (zeros - the wire head bunch
    /// is a 0-bit initial, r128; these bits exist only so split[0] keeps the captured geometry)
    /// followed by the processed stream (envelope + block). The split covers the whole buffer;
    /// conts+final = the processed stream.</summary>
    public static byte[] BuildWindow(PlayerNetGuidBlock block, int containerIdx, out int totalBits)
        => BuildWindowFrom(Containers, containerIdx, block, StoragePayloadHandle, HandleSpaceMax, out totalBits);

    private static byte[] BuildWindowFrom(Container[] table, int containerIdx, PlayerNetGuidBlock block,
        uint handle, uint spaceMax, out int totalBits)
    {
        Container c = table[containerIdx];
        byte[] processed = BuildProcessed(block, c, handle, spaceMax, out int processedBits);
        int pInit = c.Split[0];
        totalBits = pInit + processedBits;
        var w = new Ue5BitWriter(totalBits / 8 + 64);
        WriteZeros(w, pInit);
        for (int i = 0; i < processedBits; i++)
        {
            w.WriteBit((processed[i >> 3] >> (i & 7)) & 1);
        }
        return w.ToArray();
    }

    private static byte[] BuildProcessed(PlayerNetGuidBlock block, Container c,
        uint handle, uint spaceMax, out int totalBits)
        => BuildProcessed(handle, spaceMax, ContainerObj(block, c.CapturedObj),
            SpawnEmitters.RandomHash(ContainerObj(block, c.CapturedObj)), c.F1, c.F2, c.ValueBits, out totalBits,
            c.Name, c.Split);

    /// <summary>The window core: envelope + [flag 1][TargetStorage triple][the empty-grid body].
    /// Tiles the declared value to the last bit (geometry asserted against the split sum when a
    /// split is provided).</summary>
    private static byte[] BuildProcessed(uint handle, uint spaceMax, ulong obj, uint guidRandomizer,
        uint f1, uint f2, int valueBits, out int totalBits, string? name = null, int[]? split = null)
    {
        if (valueBits != GridFixedValueBits + GridSlotBits * (int)f2)
        {
            throw new InvalidOperationException(
                $"{name}: valueBits {valueBits} violates the grid law 837 + 89 x {f2}");
        }
        int hBits = Ue5BitWriter.SerializeIntBitCount(handle, spaceMax);
        int lenBits = SipBitCount((ulong)valueBits);
        int blockBits = hBits + lenBits + valueBits;
        totalBits = 2 + SipBitCount((ulong)blockBits) + blockBits;

        if (split is not null)
        {
            int processedTotal = split.Sum() - split[0];   // conts + final = the processed stream
            if (totalBits != processedTotal)
            {
                throw new InvalidOperationException(
                    $"{name}: computed geometry {totalBits} != split total {processedTotal}");
            }
        }

        var w = new Ue5BitWriter(totalBits / 8 + 64);
        w.WriteBit(0);                                     // bHasRepLayout = 0
        w.WriteBit(1);                                     // bIsActor = 1  (ActorRootNoRepLayout)
        w.WriteSip((ulong)blockBits);
        w.WriteSerializeInt(handle, spaceMax);
        w.WriteSip((ulong)valueBits);

        // value: [flag 1][TargetStorage triple]
        w.WriteBit(1);
        w.WriteUInt32((uint)(obj & 0xFFFFFFFF));
        w.WriteUInt32((uint)(obj >> 32));
        w.WriteUInt32(60);
        w.WriteUInt32(guidRandomizer);

        // FItemStorageData body grid: [i32 len=1][NUL][24b zeros][u32 f1][450 zeros][u32 f2]
        // [zeros to value end - SlotCount x 89 empty-node records, the P6-b law]
        w.WriteUInt32(1);                                  // ContainerName "" (len incl NUL)
        w.WriteUInt8(0);                                   // the NUL
        WriteZeros(w, F1Offset - 40);
        w.WriteUInt32(f1);
        WriteZeros(w, F2Offset - F1Offset - 32);
        w.WriteUInt32(f2);
        WriteZeros(w, valueBits - 129 - (F2Offset + 32));

        if (w.BitPosition != totalBits)
        {
            throw new InvalidOperationException($"{name}: wrote {w.BitPosition} != {totalBits}");
        }
        return w.ToArray();
    }

    /// <summary>Mapped minted container object id: captured 10341546/48/50 -> block +20/+22/+24.
    /// The same map the AppearanceChainEmitter registration + remaps use (kept consistent).
    /// Resource 10341556 / Reward 10341552 stay at their captured ids (the bind contract / unused).</summary>
    public static ulong ContainerObj(PlayerNetGuidBlock block, ulong capturedObj) => capturedObj switch
    {
        10341546 => block.BackpackComponent,
        10341548 => block.EquipmentComponent,
        10341550 => block.QuestStorageComponent,
        _ => capturedObj,
    };

    /// <summary>Bits consumed by <see cref="Ue5BitWriter.WriteSip"/> for the value (8 per
    /// 7-value-bit chunk).</summary>
    public static int SipBitCount(ulong value)
    {
        int chunks = 1;
        value >>= 7;
        while (value != 0 && chunks < 5) { chunks++; value >>= 7; }
        return chunks * 8;
    }

    /// <summary>Body offsets (bits, relative to the body = after the guid): the two u32 pins.</summary>
    public const int F1Offset = 64;
    public const int F2Offset = 546;

    private static void WriteZeros(Ue5BitWriter w, int bits)
    {
        while (bits > 0)
        {
            int n = Math.Min(bits, 64);
            w.WriteBits(0, n);
            bits -= n;
        }
    }
}
