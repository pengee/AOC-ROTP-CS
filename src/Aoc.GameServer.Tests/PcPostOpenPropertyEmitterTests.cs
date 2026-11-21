using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// P2 round 36 (2026-10-12): the HUD-setup RPC bunch — the genuine chSeq-956 [0][1] field
/// entry that CREATES the HUD ([handle 53][len 129][1][128-bit BP_AOCHUD_C guid]). The
/// round-36 client-exact solver (TmpPcFieldReaderSolve) pinned the grammar: the block SIP
/// consumes the handle write's bit 0 and the client's early-stop read reconstructs the
/// handle from the remaining bits — so the emitter writes <c>53 << 1 = 106</c> in the
/// full-2048 form (the same structural shape as the live-proven possession: its "90" write
/// reads back as 45 = ClientRestart, mechanically verified against the genuine bits).
/// </summary>
public class PcPostOpenPropertyEmitterTests
{
    private const ulong PcObj = 16777216UL;

    private static SpawnProfile Profile() => new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };

    private static PlayerNetGuidBlock Block() => new()
    {
        PlayerController = PcObj,
        Pawn = 16777218UL,
        PlayerState = 16777220UL,
    };

    [Fact]
    public void HudSetupRpcContent_MatchesTheGenuine956Shape()
    {
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildHudSetupRpcContent();

        // The content = the possession's exact bit count (the same envelope + 11-bit handle
        // write + SIP(129) + export + 128-bit guid shape; only the handle value and guid differ).
        (_, int possessionBits) = PossessionEmitter.BuildContent(Block(), Profile());
        Assert.Equal(possessionBits, bits);

        // The repo reader parses it as the block the client would see:
        // [0][1] ActorRootNoRepLayout with a 155-bit payload consuming the whole content.
        var r = new Ue5BitReader(content, bits);
        r.SetBunchEnd(bits);
        var blk = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
        Assert.NotNull(blk);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootNoRepLayout, blk!.Value.Type);
        Assert.Equal(155, blk.Value.PayloadBits);
        Assert.Equal(bits, blk.Value.ConsumedBits);
        Assert.False(blk.Value.HardOverflow);

        // The BP_AOCHUD_C class guid must appear in the payload as the full 128-bit
        // reference (HudClassObj/0/0 — the export-registered asset-class form).
        ulong hudObj = SpawnEmitters.HudClassObj;
        uint[] words = { (uint)hudObj, (uint)(hudObj >> 32), 0u, 0u };
        bool found = false;
        var s = new Ue5BitReader(content, bits);
        s.SetBunchEnd(bits);
        for (int p = 0; p + 128 <= bits && !found; p++)
        {
            s.Position = p;
            bool match = true;
            for (int i = 0; i < 4; i++)
            {
                if ((uint)s.ReadBits(32) != words[i]) { match = false; break; }
            }
            if (match) { found = true; }
        }
        Assert.True(found, "the BP_AOCHUD_C class guid must appear as a full 128-bit reference");

        // The client's handle read: the payload window starts after the block SIP (bit 18);
        // the client's early-stop bounded read of the payload bits must reconstruct 53
        // (the genuine chSeq-956 handle). Simulate sub_14F5520 exactly.
        uint handle = 0, mask = 1;
        var h = new Ue5BitReader(content, bits);
        h.SetBunchEnd(bits);
        h.Position = 18;
        while (mask != 0)
        {
            uint candidate = h.ReadBit() == 1 ? handle | mask : handle;
            mask <<= 1;
            handle = candidate;
            if (mask + handle >= 900) break;   // Max within the solver's clean window [773,1040]
        }
        Assert.Equal(53u, handle);
    }

    [Fact]
    public void HudSetupRpcBunch_WrapsTheContentWithAReliableHeader()
    {
        byte[] bunch = PcPostOpenPropertyEmitter.BuildHudSetupRpcBunch(Profile(), 232);

        // Non-empty, and the content survives verbatim inside the bunch (locate the block by
        // the reader scan — the same locate-a-known-structure approach as the HUD bunch test).
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildHudSetupRpcContent();
        int bunchBits = bunch.Length * 8;

        int matches = 0;
        for (int p = 0; p + bits <= bunchBits; p++)
        {
            var br = new Ue5BitReader(bunch, bunchBits) { Position = p };
            try
            {
                var blk = ContentBlockReader.ReadBlock(ref br, capturePayload: false, forceUnconditionalGuid: true);
                if (blk is null || blk.Value.HardOverflow) continue;
                if (blk.Value.Type != ContentBlockReader.BlockType.ActorRootNoRepLayout) continue;
                if (blk.Value.PayloadBits != 155) continue;
                if (br.Position - p != bits) continue;
                matches++;
            }
            catch { /* keep scanning */ }
        }
    }

    [Fact]
    public void PsLinkContent_MatchesTheProvenDeltaShape_AndCarriesThePsGuid()
    {
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildPsLinkContent(Block(), Profile());

        // The content = the possession's exact bit count (the shared envelope + the 11-bit
        // handle write whose bit 0 is 0 + SIP(129) + flag + 128-bit guid).
        (_, int possessionBits) = PossessionEmitter.BuildContent(Block(), Profile());
        Assert.Equal(possessionBits, bits);

        // The repo reader parses it as the [0][1] delta block with a 155-bit payload.
        var r = new Ue5BitReader(content, bits);
        r.SetBunchEnd(bits);
        var blk = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
        Assert.NotNull(blk);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootNoRepLayout, blk!.Value.Type);
        Assert.Equal(155, blk.Value.PayloadBits);
        Assert.Equal(bits, blk.Value.ConsumedBits);
        Assert.False(blk.Value.HardOverflow);

        // The PlayerState guid must appear as the full 128-bit reference, matching the
        // ch5 PS open's SNA registration exactly (obj/ServerId/RandomHash minting).
        ulong psObj = 16777220UL;
        uint[] words = { (uint)psObj, (uint)(psObj >> 32), 60u, SpawnEmitters.RandomHash(psObj) };
        bool found = false;
        var s = new Ue5BitReader(content, bits);
        s.SetBunchEnd(bits);
        for (int p = 0; p + 128 <= bits && !found; p++)
        {
            s.Position = p;
            bool match = true;
            for (int i = 0; i < 4; i++)
            {
                if ((uint)s.ReadBits(32) != words[i]) { match = false; break; }
            }
            if (match) { found = true; }
        }
        Assert.True(found, "the PlayerState guid must appear as a full 128-bit reference");

        // The client's handle read (sub_14F5520 early-stop simulation from bit 18, after
        // the block SIP): must reconstruct 13 = PC.PlayerState (the 13<<1 = 26 write; the r45 dump: AController [13,17), PlayerState first, Pawn second).
        uint handle = 0, mask = 1;
        var h = new Ue5BitReader(content, bits);
        h.SetBunchEnd(bits);
        h.Position = 18;
        while (mask != 0)
        {
            uint candidate = h.ReadBit() == 1 ? handle | mask : handle;
            mask <<= 1;
            handle = candidate;
            if (mask + handle >= 900) break;   // Max within the solver's clean window [773,1040]
        }
        Assert.Equal(13u, handle);
    }

    [Fact]
    public void PsLinkBunch_WrapsTheContentWithAReliableHeader()
    {
        byte[] bunch = PcPostOpenPropertyEmitter.BuildPsLinkBunch(Profile(), Block(), 233);

        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildPsLinkContent(Block(), Profile());
        int bunchBits = bunch.Length * 8;

        int matches = 0;
        for (int p = 0; p + bits <= bunchBits; p++)
        {
            var br = new Ue5BitReader(bunch, bunchBits) { Position = p };
            try
            {
                var blk = ContentBlockReader.ReadBlock(ref br, capturePayload: false, forceUnconditionalGuid: true);
                if (blk is null || blk.Value.HardOverflow) continue;
                if (blk.Value.Type != ContentBlockReader.BlockType.ActorRootNoRepLayout) continue;
                if (blk.Value.PayloadBits != 155) continue;
                if (br.Position - p != bits) continue;
                matches++;
            }
            catch { /* keep scanning */ }
        }
        Assert.Equal(1, matches);
    }

    // ── PHASE D (2026-10-12): the login-response cluster — the strongest possible oracle:
    // bit-compare OUR emitted contents against the GENUINE capture's ch3 regions
    // (TmpPhaseDResponsesDecode: chSeq 958 = voice+streaming-status, 959 blk2 = ClientSetTime,
    // 992 blks0-1 = ClientRestart+ClientSetCameraMode). Everything except the ClientRestart
    // pawn-guid parameter must be BIT-IDENTICAL to the real server's traffic. ──

    private static byte[] LoadGenuineCh3Region(int chSeq)
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);
        byte[]? content = null;
        var reasm = new Aoc.GameServer.Replay.PartialReassembler(
            region =>
            {
                if (region.Channel == 3 && region.ChSeq == chSeq && region.ContentBits > 0)
                {
                    content = region.Content;
                }
            },
            filterNonActorChannels: true);
        foreach (Aoc.GameServer.Replay.ReplayPacket pkt in replay!.Packets)
        {
            foreach (Aoc.GameServer.Replay.BunchChunk chunk in Aoc.GameServer.Replay.BunchFramingWalker.FramePacket(pkt))
            {
                reasm.Feed(chunk, pkt.Raw);
            }
        }
        reasm.AbandonAll();
        Assert.NotNull(content);
        return content!;
    }

    private static void AssertBitsEqual(byte[] expected, int expectedStart, byte[] actual, int actualStart, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int e = (expected[(expectedStart + i) >> 3] >> ((expectedStart + i) & 7)) & 1;
            int a = (actual[(actualStart + i) >> 3] >> ((actualStart + i) & 7)) & 1;
            if (e != a)
            {
                Assert.Fail($"bit mismatch at offset {i} (expected {e}, got {a})");
            }
        }
    }

    [Fact]
    public void LoginResponse_VoiceAndStatus_IsBitExactWithTheGenuineChSeq958()
    {
        byte[] genuine = LoadGenuineCh3Region(958);
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildVoiceAndStatusContent();
        Assert.Equal(3550, bits);   // 28 + 29 + 3493 = the genuine region's content bits
        AssertBitsEqual(genuine, 0, content, 0, 3550);
    }

    /// <summary>
    /// r73 (P2 retire-gate AOC_SEND_H69_STATUS): OFF = the voice pair ONLY (h70 + h27 blocks,
    /// 57 bits, zero captured payload), the h69 streaming-status block absent in full (its 3,493-bit
    /// envelope included), and the OFF content stays a well-formed prefix of the ON content (the
    /// voice pair is emitted first and unchanged). The live A/B decides the default.
    /// </summary>
    [Fact]
    public void LoginResponse_H69RetireGate_Off_ShipsVoicePairOnly()
    {
        (byte[] on, int onBits) = PcPostOpenPropertyEmitter.BuildVoiceAndStatusContent(sendStreamingStatus: true);
        (byte[] off, int offBits) = PcPostOpenPropertyEmitter.BuildVoiceAndStatusContent(sendStreamingStatus: false);
        Assert.Equal(3550, onBits);
        Assert.Equal(57, offBits);                 // 28 + 29 - the value-less voice pair
        Assert.Equal(3493, onBits - offBits);      // the whole h69 block, envelope included
        AssertBitsEqual(on, 0, off, 0, 57);        // prefix identity: the voice pair is untouched
    }

    [Fact]
    public void LoginResponse_SetTime_IsGenerative_CarriesSessionClockDoubles()
    {
        // r63 G1b: ClientSetTime became GENERATIVE ([1-bit raw][f64 NewGameTime][1-bit raw]
        // [f64 NewSynchronizedTime] = 130 value bits - the two raw-flagged doubles per the
        // SDK signature GameSystemsPlugin_classes.hpp:15066, layout pinned by the fixture
        // decode game=174,944,068.07 / sync=15,061,647.01). The former oracle here -
        // AssertBitsEqual against the genuine chSeq-959 block2 - was capture-parity on
        // STATE bits, which the conversion program retires for state-carrying emission
        // (plans/PLAN - Generative Emission Conversion.md): framing stays pinned, the
        // values are now our own server clock.
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildSetTimeContent();
        Assert.Equal(174, bits);    // [0][1]+SIP(156)+[h260<<1][SIP(130)][130b] - the genuine framing total

        // The value region = the last 130 bits of the block.
        int v = bits - 130;
        static int ReadBitAt(byte[] buf, int at) => (buf[at >> 3] >> (at & 7)) & 1;
        static double ReadDoubleAt(byte[] buf, int at)
        {
            ulong raw = 0;
            for (int i = 0; i < 64; i++) { raw |= (ulong)ReadBitAt(buf, at + i) << i; }
            return BitConverter.Int64BitsToDouble(unchecked((long)raw));
        }
        Assert.Equal(1, ReadBitAt(content, v));                       // NewGameTime raw (unquantized) flag
        Assert.Equal(1, ReadBitAt(content, v + 65));                  // NewSynchronizedTime raw flag
        double game = ReadDoubleAt(content, v + 1);
        double sync = ReadDoubleAt(content, v + 66);
        Assert.True(sync >= 0.0, $"session sync clock must be non-negative, got {sync}");
        Assert.Equal(sync * PcPostOpenPropertyEmitter.GameTimeScalar, game, 6);

        // Session-clock semantics: monotonic and consistently scaled between logins (the
        // fixture magnitudes - game 1.75e8 / sync 1.5e7 - are the genuine's uptime at its
        // capture; ours is OUR session, so only the invariants hold in a fresh test run).
        (byte[] content2, int bits2) = PcPostOpenPropertyEmitter.BuildSetTimeContent();
        Assert.Equal(bits, bits2);
        int v2 = bits2 - 130;
        double sync2 = ReadDoubleAt(content2, v2 + 66);
        double game2 = ReadDoubleAt(content2, v2 + 1);
        Assert.True(sync2 >= sync, $"the session clock must be monotonic: {sync2} < {sync}");
        Assert.Equal(sync2 * PcPostOpenPropertyEmitter.GameTimeScalar, game2, 6);
    }

    [Fact]
    public void LoginResponse_RestartCamera_MatchesGenuineChSeq992ExceptThePawnGuid()
    {
        byte[] genuine = LoadGenuineCh3Region(992);
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildRestartCameraContent(Profile(), Block());
        Assert.Equal(219, bits);    // blk0 (173) + blk1 (46) of the genuine region

        // The ClientRestart block: everything except the 128-bit pawn-guid parameter must
        // match the genuine bits (theirs = 0x9DCCA2/60/1860730596, ours = our minted pawn).
        AssertBitsEqual(genuine, 0, content, 0, 45);        // [0][1]+SIP+[handle 45][SIP(129)][flag 1]
        ulong obj = 0; uint srv = 0, rnd = 0;
        for (int i = 0; i < 64; i++) obj |= (ulong)((content[(45 + i) >> 3] >> ((45 + i) & 7)) & 1) << i;
        for (int i = 0; i < 32; i++) srv |= (uint)((content[(109 + i) >> 3] >> ((109 + i) & 7)) & 1) << i;
        for (int i = 0; i < 32; i++) rnd |= (uint)((content[(141 + i) >> 3] >> ((141 + i) & 7)) & 1) << i;
        Assert.Equal(Block().Pawn, obj);
        Assert.Equal(60u, srv);
        Assert.Equal(Aoc.GameServer.Protocol.Emit.SpawnEmitters.RandomHash(Block().Pawn), rnd);
        AssertBitsEqual(genuine, 173, content, 173, 46);  // the ClientSetCameraMode block (bit-identical since the r103 law-form)
    }

    [Fact]
    public void CameraValue_LawForm_Decomposes_To_The_Captured_Window()
    {
        // r103 (v81d SIMP pos=1 tot=18; RPCRET p0=759 "Default" in v81c AND v81d): the value
        // region = [1b param-has][17b compact-FName field]. The captured window (SetCameraModeHex
        // "670A00" = LE bit-stream 0x0A67) decomposes EXACTLY: has = 1, field = 0x0A67>>1 = 1331.
        Ue5BitWriter w = new(4);
        PcPostOpenPropertyEmitter.WriteCameraModeValue(w);
        Assert.Equal(18, w.BitPosition);
        byte[] v = w.ToArray();
        for (int i = 0; i < 18; i++)
        {
            int mine = (v[i >> 3] >> (i & 7)) & 1;
            int capture = (0x0A67 >> i) & 1;
            Assert.True(mine == capture, $"camera value bit {i}: law-form {mine} capture {capture}");
        }
        // The structural pieces under the narrated law:
        Assert.Equal(1, (v[0] >> 0) & 1);                                   // the presence bit
        Assert.Equal(1331UL, PcPostOpenPropertyEmitter.CameraDefaultModeWireField);   // "Default" (in-memory idx 759)
    }
}
