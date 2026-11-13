// r76 (P4a): the THREE ch3 storage windows, GENERATIVE. Grammar (rounds 75/75b, T15/T16 + the
// 971 precedent in Debugging/output/tail_structural_decode.txt + docs/wire/ReplicationGrammar.md
// §2.8): each window = ActorRootNoRepLayout block
//   [0][1] + SIP(blockBits) + [SerializeInt(237, max 1040) = ClientReceiveStoragePayload in the
//   PC-channel flattened command space (the ch19 pawn-space counterpart = h108)] + SIP(valueBits)
//   + [flag 1][TargetStorage 128-bit guid][FItemStorageData].
// blockBits = hBits + lenSipBits + valueBits — tiles the window to the last bit (capture:
// 13323/29880/18671, ours computes to the SAME). The body grid (bit-exact anchor scan on all four
// captured payloads incl. the 985 ResourceStorage): [i32 ContainerName len=1]['\0'][24 zeros]
// [u32 f1 @body+64][450 zeros][u32 f2 @body+546][zeros to value end]. f2 = MaximumItems (the G4
// pins: Backpack 140 / Equipment 166 / QuestStorage 200; Resource 48 precedent); f1 = the sibling
// config field (140 / 41 / 200). Everything else is ZERO = empty containers: a fresh character's
// storage genuinely IS this shape (the captured Backpack/QuestStorage/ResourceStorage are
// item-free with identical grids - the client parsed them clean, the r28b live runs).
// The TargetStorage triple is the MINTED block id (r76: block.BackpackComponent/Equipment/
// QuestStorage + base+20/22/24); AppearanceChainEmitter registers those paths (Ch19StorageExports)
// and remaps the captured trio everywhere in the ch19 region/tail bytes when the gate is on, so
// every reference session-wide lands on one minted object. The tails (per-container zero regions)
// keep the captured GEOMETRY (sizes = static container capacity shape; values = our zeros).
// Gate AOC_STORAGE_GENERATIVE (r77: DEFAULT ON - live-proven on r76c; 0 = the captured replay).
// r82 (P6-a): the SAME grammar on the ch19 PAWN channel - the tail's three storage windows
// (chSeq 959/962/967, Ch19Containers) behind gate AOC_STORAGE_CH19_GENERATIVE (DEFAULT OFF,
// live A/B pending): envelope h108/128 (pawn space, 7-bit handle read - see Ch19HandleSpaceMax),
// identical value grids, the tail fragment flags kept from the probe (all reliable+partial),
// pInit pme suppressed (the minted-trio registration rides the ch19 open's Ch19StorageExports).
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

    internal readonly record struct Container(
        ulong CapturedObj, string Name, uint F1, uint F2, int ValueBits, int[] Split);

    // Per-container fresh-character emission (the captured geometry + config pins; EMPTY item
    // arrays - the zero grid). Splits = the genuine fragment boundaries (the pInit heads are the
    // client-dropped sacrificial first fragments, the r28b byte-alignment law - content there is
    // ours either way).
    private static readonly Container[] Containers =
    [
        // Splits mirror the genuine: pInit (513/521/545 - CLIENT-DROPPED per the r28b
        // byte-alignment law, our heads = zeros) then 7616-conts + final. conts+final sum =
        // the PROCESSED stream (13,341 / 29,906 / 18,697) = envelope(18) + blockBits.
        new(10341546, "BackpackComponent", 140, 140, 13297, [513, 7616, 5725]),
        new(10341548, "EquipmentComponent", 41, 166, 29846, [521, 7616, 7616, 7616, 7058]),
        new(10341550, "QuestStorageComponent", 200, 200, 18637, [545, 7616, 7616, 3465]),
    ];

    // P6-a (r82): the SAME three containers pushed on the ch19 PAWN channel (the tail's windows
    // chSeq 959/962/967, AppearanceChainTailProbe). The value grids are IDENTICAL to ch3 (lens
    // 13,297/29,846/18,637, the same f1/f2 pins - tail_structural_decode.txt decodes all three
    // with the 971-identical envelope); only the changelist handle (108 pawn space, 7 bits vs
    // 237's 10) differs - the 3-bit-per-window processed-total delta (13,338/29,903/18,694).
    private static readonly Container[] Ch19Containers =
    [
        new(10341546, "BackpackComponent", 140, 140, 13297, [513, 7616, 5722]),
        new(10341548, "EquipmentComponent", 41, 166, 29846, [521, 7616, 7616, 7616, 7055]),
        new(10341550, "QuestStorageComponent", 200, 200, 18637, [545, 7616, 7616, 3462]),
    ];

    /// <summary>The ch19 tail window at a captured chSeq (959/967), or -1 (not a generative
    /// window initial). The windows ride the pawn channel with their own fragment flag pattern;
    /// AppearanceChainEmitter keeps the probe flags and swaps only the content.
    /// r83 (live A/B verdict): 962 (Equipment) does NOT map - its captured value length is
    /// CONTENT-shaped (1,563 non-zero runs of item records, TmpW2Diff; the client's FItemStorageData
    /// read consumes header + records, so zero-filling comes up SHORT vs the declared valueBits ->
    /// ReceivePropertiesForRPC MISMATCH READ -> poisons the pawn's RPC field cache and silently
    /// skips every later storage RPC (the 971 push). W1/W3 parsed the zero grid clean (their
    /// captures ARE empty = the grid we emit). Equipment's EMPTY geometry (delta header + per-slot
    /// grammar) = the P6-b decode; until then 962 rides the verbatim remapped replay.</summary>
    public static int Ch19WindowIndex(int capturedChSeq) => capturedChSeq switch
    {
        959 => 0, 967 => 2, _ => -1,
    };

    public static int[] Ch19WindowSplit(int windowIdx) => Ch19Containers[windowIdx].Split;

    /// <summary>Build one ch19 window's bit stream (sacrificial pInit head + processed stream),
    /// pawn-space envelope h108/128. Same shape as <see cref="BuildWindow"/>.</summary>
    public static byte[] BuildCh19Window(PlayerNetGuidBlock block, int windowIdx, out int totalBits)
        => BuildWindowFrom(Ch19Containers, windowIdx, block, Ch19StoragePayloadHandle, Ch19HandleSpaceMax, out totalBits);

    /// <summary>Body offsets (bits, relative to the body = after the guid): the two u32 pins.</summary>
    public const int F1Offset = 64;
    public const int F2Offset = 546;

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
    /// <summary>Builds the window's buffer: the sacrificial pInit head (zeros - the client drops
    /// the non-byte-aligned initial fragment, r28b) followed by the processed stream
    /// (envelope + block). The split covers the whole buffer; conts+final = the processed stream.</summary>
    public static byte[] BuildWindow(PlayerNetGuidBlock block, int containerIdx, out int totalBits)
        => BuildWindowFrom(Containers, containerIdx, block, StoragePayloadHandle, HandleSpaceMax, out totalBits);

    private static byte[] BuildWindowFrom(Container[] table, int containerIdx, PlayerNetGuidBlock block,
        uint handle, uint spaceMax, out int totalBits)
    {
        Container c = table[containerIdx];
        byte[] processed = BuildWindowInner(block, c, handle, spaceMax, out int processedBits);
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

    private static byte[] BuildWindowInner(PlayerNetGuidBlock block, Container c,
        uint handle, uint spaceMax, out int totalBits)
    {
        int hBits = Ue5BitWriter.SerializeIntBitCount(handle, spaceMax);
        int lenBits = SipBitCount((ulong)c.ValueBits);
        int blockBits = hBits + lenBits + c.ValueBits;
        totalBits = 2 + SipBitCount((ulong)blockBits) + blockBits;

        int processedTotal = c.Split.Sum() - c.Split[0];   // conts + final = the processed stream
        if (totalBits != processedTotal)
        {
            throw new InvalidOperationException(
                $"{c.Name}: computed geometry {totalBits} != captured processed total {processedTotal}");
        }

        var w = new Ue5BitWriter(totalBits / 8 + 64);
        w.WriteBit(0);                                     // bHasRepLayout = 0
        w.WriteBit(1);                                     // bIsActor = 1  (ActorRootNoRepLayout)
        w.WriteSip((ulong)blockBits);
        w.WriteSerializeInt(handle, spaceMax);
        w.WriteSip((ulong)c.ValueBits);

        // value: [flag 1][TargetStorage minted triple]
        w.WriteBit(1);
        ulong obj = ContainerObj(block, c.CapturedObj);
        w.WriteUInt32((uint)(obj & 0xFFFFFFFF));
        w.WriteUInt32((uint)(obj >> 32));
        w.WriteUInt32(60);
        w.WriteUInt32(SpawnEmitters.RandomHash(obj));

        // FItemStorageData body grid: [i32 len=1][NUL][24b zeros][u32 f1][450 zeros][u32 f2][zeros]
        w.WriteUInt32(1);                                  // ContainerName "" (len incl NUL)
        w.WriteUInt8(0);                                   // the NUL
        WriteZeros(w, F1Offset - 40);
        w.WriteUInt32(c.F1);
        WriteZeros(w, F2Offset - F1Offset - 32);
        w.WriteUInt32(c.F2);
        WriteZeros(w, c.ValueBits - 129 - (F2Offset + 32));

        if (w.BitPosition != totalBits)
        {
            throw new InvalidOperationException($"{c.Name}: wrote {w.BitPosition} != {totalBits}");
        }
        return w.ToArray();
    }

    /// <summary>Mapped minted container object id: captured 10341546/48/50 -> block +20/+22/+24.
    /// The same map the AppearanceChainEmitter registration + remaps use (kept consistent).</summary>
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
