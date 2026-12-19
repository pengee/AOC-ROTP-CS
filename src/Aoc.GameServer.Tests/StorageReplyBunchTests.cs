// r135 (2026-12-18): pins for the REACTIVE ServerRequestStorageData answer. The genuine session's
// client calls ServerRequestStorageData once per attempt (PlayerCharacter RPC on the pawn's
// client-opened actor channel, 21.4B - our runs already send it bit-parity, s1-cs-parity.md), and
// the genuine server's ONLY recorded answer is the capture's ch19 chSeq-985 bunch at t=+7268 ms -
// 3.35 s after the 959-971 push burst, a SINGLE plain reliable bunch whose content is BYTE-EXACT
// EQUAL to the tail's 971 ResourceStorage push (r101 oracle proof, Oracle/PawnPostInitDeltaProbe;
// the timing columns of output/storage-value-index.tsv separate the three waves). The reply here
// reproduces that window generatively; the GameServer trigger fires it on the decoded C→S RPC
// HANDLE (r135b - the head is the v45 bounded-SI function index, NOT an FName; see §2.9).
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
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

    /// <summary>
    /// r135b: the TRIGGER decode, pinned against the banked hunt-log bytes
    /// (Debugging/output/live_rpc_hunt_20261218_165820.log). The C→S head is the v45 bounded-SI
    /// function head, NOT an FName: the 171-bit ServerRequestStorageData bunch head (raw 2254) is
    /// the banked trigger and prints h177, ServerTriggerAbility is the raw-24 name-pair, and
    /// unmatched heads print as h&lt;n&gt; tokens. The raw head values are session-stable (identical
    /// in the 2026-09-28, 12-18 and 12-19 hunts).
    /// </summary>
    [Fact]
    public void CsRpcHead_TheBanked171BitStorageRequestDecodesToHandle177()
    {
        static (uint? Handle, string? Name) Decode(string hex)
        {
            byte[] payload = Convert.FromHexString(hex);
            var r = new Ue5BitReader(payload, payload.Length * 8);
            return Ch3FNameDecoder.ReadCsRpcHandle(ref r);
        }

        // ServerRequestStorageData (ch19 seq 849, 171 bits - the exact bunch the 2026-12-18 boot
        // received and failed to name): head CE 08 = raw 2254 -> banked v45 h177.
        (uint? handle, string? name) = Decode("CE08C40E08A465EE0400000000E001000020F7437703");
        Assert.Equal(177u, handle);
        Assert.Equal("ServerRequestStorageData", name);

        // ServerTriggerAbility (ch19, 437 bits): raw head 24 - banked NAME pair, the v45 h28
        // coincidence does not print directly (the guid rides at byte 12, behind the 12 head+pad
        // bytes; the ability reply path keys on the guid itself, not this head).
        (handle, name) = Decode("1800000400000000F0000000BC730FF11D11F00E8278568C1B8D6100001600000004000000000080FF0100000000000000C0FFFFFF7F18");
        Assert.Equal(24u, handle);
        Assert.Equal("ServerTriggerAbility", name);

        // Unmatched heads stay diagnostic tokens (calibration accumulates in the hunt logs):
        // the ServerMovePacked 214-bit flood head (raw 2598) is banked as nothing.
        (handle, name) = Decode("260AB06409BC11005EB9E40982EB0CD6B50DD3AC53748501400000");   // ch19/214 ServerMovePacked
        Assert.Equal(2598u, handle);
        Assert.Equal("h2598", name);
    }

    /// <summary>
    /// r135b2: the reply FLUSH gate. Live 2026-12-18 and 12-19 x2 the decoded 171-bit
    /// ServerRequestStorageData bunch arrives MID SPAWN ROUTE - after the ch19 open bunches, before
    /// MarkWorldBootstrapComplete sets WorldBootstrapComplete - so HandleGameData only LATCHES the
    /// request (ClientSession.StorageRequestSeen) and GameServer.TrySendStorageReply answers once
    /// the route finished, exactly once per session (the genuine server's single chSeq-985 re-push).
    /// Route end is also the sequence-clean seam: the appearance tail + post-init track own the ch19
    /// reliable counter (chSeq 61..93 live), so the reply continues the space at 94 instead of
    /// colliding with them.
    /// </summary>
    [Fact]
    public void StorageReplyFlush_MidRouteRequestWaitsForBootstrapCompleteAndFiresOnce()
    {
        Aoc.GameServer.Net.GameServer server = new();
        ClientSession session = new()
        {
            MagicHeader = 0x500c7696u,
            SessionId = 0,
            ClientId = 1,
            OutSeq = 2126,
            InAckSeq = 2125,
            ReliableSeq = 50,
            CustomFieldCaptured = true,
            CustomField = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 },
        };
        session.SeedReliableChSeq(PawnPostInitDeltaEmitter.Channel, 93);   // the live route: tail 66..92 + post-init 93

        int sends = 0;
        server.SendPacket = (_, _) => sends++;

        // MID ROUTE - the live arrival point: latched only, nothing on the wire.
        session.StorageRequestSeen = true;
        server.TrySendStorageReply(session, "test-mid-route");
        Assert.False(session.StorageReplySent);
        Assert.Equal(0, sends);

        // Route finished (the sequencer's MarkWorldBootstrapComplete flush): the reply goes out and
        // continues the ch19 reliable space right after the post-init track.
        session.WorldBootstrapComplete = true;
        server.TrySendStorageReply(session, "test-bootstrap-complete");
        Assert.True(session.StorageReplySent);
        ClientSession.UnackedReliableBunch reply =
            Assert.Single(session.SnapshotUnackedReliable(), b => b.Channel == PawnPostInitDeltaEmitter.Channel);
        Assert.Equal((ushort)94, reply.ChSeq);

        // Once per session - a retransmitted request never re-pushes (r135 retransmit guard).
        server.TrySendStorageReply(session, "test-again");
        Assert.Equal(1, sends);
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
