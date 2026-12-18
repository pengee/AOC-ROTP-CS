// r135 (2026-12-18): pins for the REACTIVE ServerRequestStorageData answer. The genuine session's
// client calls ServerRequestStorageData once per attempt (PlayerCharacter RPC on the pawn's
// client-opened actor channel, 21.4B - our runs already send it bit-parity, s1-cs-parity.md), and
// the genuine server's ONLY recorded answer is the capture's ch19 chSeq-985 bunch at t=+7268 ms -
// 3.35 s after the 959-971 push burst, a SINGLE plain reliable bunch whose content is BYTE-EXACT
// EQUAL to the tail's 971 ResourceStorage push (r101 oracle proof, Oracle/PawnPostInitDeltaProbe;
// the timing columns of output/storage-value-index.tsv separate the three waves). The reply here
// reproduces that window generatively; the GameServer trigger fires it on the decoded RPC name.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class StorageReplyBunchTests
{
    /// <summary>Unwrap the ActorRootNoRepLayout envelope the way the capture diag does
    /// (ContentBlockReader): the payload starts at the [handle][SIP valueBits][value] block.</summary>
    private static ContentBlockReader.ContentBlock Unwrap(byte[] content, int bits)
    {
        var outer = new Ue5BitReader(content, bits);
        outer.SetBunchEnd(bits);
        ContentBlockReader.ContentBlock? b =
            ContentBlockReader.ReadBlock(ref outer, capturePayload: true, forceUnconditionalGuid: true);
        Assert.NotNull(b);
        Assert.False(b!.Value.HardOverflow);
        return b.Value;
    }

    [Fact]
    public void ReplyContent_IsTheKind3Window_AndTheLawWalksEveryBit()
    {
        byte[] content = StoragePayloadEmitter.BuildCh19ResourceWindow(out int bits);
        Assert.Equal(5150, bits);

        ContentBlockReader.ContentBlock blk = Unwrap(content, bits);
        var r = new Ue5BitReader(blk.PayloadBytes!, blk.PayloadBits);
        r.SetBunchEnd(blk.PayloadBits);
        Assert.Equal(StoragePayloadEmitter.Ch19StoragePayloadHandle, r.ReadSerializeInt(StoragePayloadEmitter.Ch19HandleSpaceMax));
        ulong? valueBits = r.ReadSip();
        Assert.Equal((ulong)StoragePayloadEmitter.ValueBitsFor(3), valueBits);
        StorageLawReader.Value v = StorageLawReader.ReadValue(ref r, (int)valueBits!.Value);
        Assert.Equal(24, v.SlotCount);
        Assert.Empty(v.Items);
        Assert.Equal(6.0, v.DimX);   // the capture's only non-zero Dimension (the resource grid)
        Assert.Equal(4.0, v.DimY);
    }

    [Fact]
    public void ReplyBunch_IsOnePlainReliableCh19Bunch_CarryingTheWindowVerbatim()
    {
        byte[] content = StoragePayloadEmitter.BuildCh19ResourceWindow(out int bits);
        byte[] bunch = PawnPostInitDeltaEmitter.BuildStorageReplyBunch(1001);

        var r = new Ue5BitReader(bunch, bunch.Length * 8);
        ParsedBunch? p = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
        Assert.NotNull(p);
        Assert.True(p!.IsReliable);
        Assert.False(p.IsOpen);          // the pawn channel is long open - a PLAIN reliable bunch
        Assert.False(p.IsClose);
        Assert.False(p.IsPartial);       // 5150 bits fit one bunch (the < 7616 cap)
        Assert.Equal(PawnPostInitDeltaEmitter.Channel, p.Channel);
        Assert.Equal(1001u, p.CheckSequence);
        Assert.Equal((uint)bits, p.BunchDataBits);

        // the content follows the header bit-for-bit (no re-encoding, no head)
        for (int i = 0; i < bits; i++)
        {
            Assert.True(((content[i >> 3] >> (i & 7)) & 1) == r.ReadBit(), $"content bit {i}");
        }
    }

    [Fact]
    public void GenerativeValueRegion_MatchesTheCaptured971AndThe985RepushByteForByte()
    {
        // The strongest reply pin: the generated window's value region equals BOTH genuine
        // pushes (StorageOccupiedNodesDiag artifacts) - so the reply is what the real server
        // re-sent, and the r101 dup-proof (971 == 985) is re-verified against the capture.
        string outDir = FindOutputDir();
        string p971 = Path.Combine(outDir, "storage-value-ch19-971.bin");
        string p985 = Path.Combine(outDir, "storage-value-ch19-985.bin");
        Assert.True(File.Exists(p971) && File.Exists(p985),
            "regenerate: dotnet test --filter StorageOccupiedNodesDiag");
        byte[] w971 = File.ReadAllBytes(p971);
        byte[] w985 = File.ReadAllBytes(p985);
        Assert.Equal(w971, w985);

        byte[] content = StoragePayloadEmitter.BuildCh19ResourceWindow(out int bits);
        ContentBlockReader.ContentBlock blk = Unwrap(content, bits);
        var r = new Ue5BitReader(blk.PayloadBytes!, blk.PayloadBits);
        r.SetBunchEnd(blk.PayloadBits);
        r.ReadSerializeInt(StoragePayloadEmitter.Ch19HandleSpaceMax);
        int valueBits = (int)r.ReadSip()!.Value;
        var gen = new byte[(valueBits + 7) / 8];
        for (int i = 0; i < valueBits; i++)
        {
            if (r.ReadBit() != 0) { gen[i >> 3] |= (byte)(1 << (i & 7)); }
        }
        Assert.Equal(w985, gen);
    }

    private static string FindOutputDir()
    {
        // Anchor on the solution (same law as StorageOccupiedNodesDiag.ResolveOutput): an upward
        // "Debugging" search alone lands on src\Debugging (which exists but holds no artifacts).
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
            {
                if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                {
                    return Path.Combine(d.FullName, "Debugging", "output");
                }
            }
        }
        return Path.Combine(AppContext.BaseDirectory, "Debugging", "output");
    }
}
