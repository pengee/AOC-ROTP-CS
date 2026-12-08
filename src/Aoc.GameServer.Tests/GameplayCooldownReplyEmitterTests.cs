// r111g/r111h G2-3 Q3 TESTS: the GENERATIVE per-cast cooldown reply (GameplayCooldownReplyEmitter).
// Same arbitration pattern: walk the emitted bunches EXACTLY with the production client-side
// readers (PacketParser header + ContentBlockReader, forceUnconditionalGuid = raw-128 client
// SerializeObject) and re-parse the payload with the IDA-pinned Cooldowns delta grammar
// (clone sub_1D43620 / sub_59D6960): [1b][u32 A][u32 B][u32 C deletes][u32 D changed]
// + C x [u32 id] + D x [u32 id][FCooldownInst: i64 guid | 1b triggered (r111i ELEMENT LAW) |
// f32 initial | f64 start | f64 end | u32 charges] = 257 bits (window 418 for one op).
// r111j pins: the CANONICAL design guid law (predicted + confirmed triggers both map to it;
// blind-offset on a confirmed guid = unresolvable phantom) and the boot-seconds time basis.
// r111h pins: Cooldowns handle = 3 (net-decl sans bReplicates - the r111g live probe consumed
// handle 4 as ReplicatedActiveAbilities) and the ch19 PAWN-carrier bunches (the primary carrier:
// the component the client sends ServerTriggerAbility from) walk exact too.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.GameServer.World;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class GameplayCooldownReplyEmitterTests
{
    private const uint Srv = 42;
    private const ushort Seq = 91;
    private const uint ElementId = 3;
    private const ulong PredictedGuid = 0x1EF0199DF10F73BCUL;   // QuickWit first press (r111f run)
    private const double NowS = 123.5;

    private static (byte[] Add, byte[] Remove, FIntrepidNetworkGUID Ability) BuildPair()
    {
        var alloc = new NetGuidAllocator();
        PlayerNetGuidBlock block = alloc.AllocatePlayerBlock("p1");
        FIntrepidNetworkGUID ability = GameplayActorRegistry.ComponentGuid(block, 4, Srv);
        byte[] add = GameplayCooldownReplyEmitter.BuildCooldownAddBunch(
            ability.ObjectId, ability.ServerId, ability.Randomizer, ElementId,
            GameplayCooldownReplyEmitter.DesignGuidFromPredicted(PredictedGuid),
            NowS, GameplayCooldownReplyEmitter.DefaultCooldownSeconds, Seq);
        byte[] remove = GameplayCooldownReplyEmitter.BuildCooldownRemoveBunch(
            ability.ObjectId, ability.ServerId, ability.Randomizer, [ElementId], (ushort)(Seq + 1));
        return (add, remove, ability);
    }

    [Fact]
    public void DesignGuid_Law_Maps_The_QuickWit_Prediction_To_Its_Design_Guid()
    {
        Assert.Equal(0x3EF01A9DF10F73BCUL, GameplayCooldownReplyEmitter.DesignGuidFromPredicted(PredictedGuid));
    }

    [Fact]
    public void CanonicalGuid_Law_Confirmed_And_Predicted_Triggers_Both_Map_To_The_Design_Guid()
    {
        // r111j (the r111i live defect): the Cooldowns array is keyed by the CANONICAL design
        // guid. Triggers arrive as the predicted first-press (0x1EF0...) or ALREADY-CONFIRMED
        // design (0x3EF0...); blind-offsetting a confirmed guid produced the phantom 0x5EF01B9D
        // which the client's OnPostReplicatedCooldownAdd cannot resolve -> no cooldown painted.
        Assert.True(Abilities.TryGetCooldownDesignGuid(0x3EF01A9DF10F73BCUL, out ulong fromConfirmed));
        Assert.Equal(0x3EF01A9DF10F73BCUL, fromConfirmed);
        Assert.True(Abilities.TryGetCooldownDesignGuid(PredictedGuid, out ulong fromPredicted));
        Assert.Equal(0x3EF01A9DF10F73BCUL, fromPredicted);
        // r111i's phantom and non-bar-spell guids resolve to NOTHING - emission is gated on this
        // (never emit a Cooldowns element under a fabricated key).
        Assert.False(Abilities.TryGetCooldownDesignGuid(0x5EF01B9DF10F73BCUL, out _));
        Assert.False(Abilities.TryGetCooldownDesignGuid(0x0EF0111DF10F73BCUL, out _));   // sprint
        Assert.False(Abilities.TryGetCooldownDesignGuid(0x2EF0121DF10F73BCUL, out _));   // dodge
    }

    [Fact]
    public void SyncNowSeconds_Defaults_To_World_Clock_r119_And_Legacy_Rungs_Still_Resolve()
    {
        // r119 ONE-CLOCK LAW: default = the SharedWorldClock sync domain (base ~1.5e7 + host
        // uptime, rate 1.0, NO margin) - the same clock the h260 pushes and ch6 ord23 carry.
        // The legacy probe rungs (bootwall/boot/sync/epoch/...) stay A/B-able via the knob.
        string? prior = Environment.GetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK");
        try
        {
            // DEFAULT = the shared world clock, no margin, matching SharedWorldClock.Now.
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", null);
            double before = World.SharedWorldClock.SyncNowSeconds();
            double worldNow = GameplayCooldownReplyEmitter.SyncNowSeconds();
            double after = World.SharedWorldClock.SyncNowSeconds();
            Assert.InRange(worldNow, before - 0.5, after + 0.5);
            Assert.InRange(worldNow, 14_000_000.0, 16_000_000.0);   // genuine-family scale

            // boot rung stays reachable and backdated (the r114e semantics, now non-default).
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "boot");
            double tickBoot = Environment.TickCount64 / 1000.0;
            double bootNow = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.True(Math.Abs((tickBoot - GameplayCooldownReplyEmitter.WindowEntryMarginSeconds) - bootNow) < 5.0,
                $"boot rung {bootNow} must sit TickCount64/1000 - margin (margin = {GameplayCooldownReplyEmitter.WindowEntryMarginSeconds})");

            // sync rung (explicit, kept for the ch6-clock experiments): the SESSION-uptime source, minus margin.
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "sync");
            double syncBefore = PcPostOpenPropertyEmitter.SessionUptimeSeconds;
            double syncNow = GameplayCooldownReplyEmitter.SyncNowSeconds();
            double syncAfter = PcPostOpenPropertyEmitter.SessionUptimeSeconds;
            Assert.InRange(syncNow, syncBefore - GameplayCooldownReplyEmitter.WindowEntryMarginSeconds - 0.5,
                                syncAfter - GameplayCooldownReplyEmitter.WindowEntryMarginSeconds + 0.5);

            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "epoch");
            double epoch = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.InRange(epoch, 1_700_000_000.0, 2_200_000_000.0);

            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "boot");
            double boot = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.InRange(boot, 0.0, 31_536_000.0);
            Assert.True(boot < epoch / 100.0, $"boot={boot} epoch={epoch} - domains must be distinct");

            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "epoch_ms");
            double epochMs = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.InRange(epochMs, 1.7e12, 2.2e12);
            Assert.True(Math.Abs(epochMs - epoch * 1000.0) < 5_000.0, "epoch_ms = epoch_s x 1000");

            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "filetime_ms");
            double ftMs = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.InRange(ftMs, 1.3e13, 1.4e13);
            Assert.True(ftMs > epochMs, $"filetime_ms={ftMs} must exceed epoch_ms={epochMs}");

            // r111n third unsent scale: .NET 100ns TICKS since 1601 = 1.344e17 in Dec 2026.
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "filetime_ticks");
            double ftTicks = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.InRange(ftTicks, 1.3e17, 1.4e17);
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", prior);
        }
    }

    [Fact]
    public void Ladder_Mode_Emits_Backdated_Paint_Probes_And_Clamps_r115()
    {
        // r115: start = 0 ALWAYS (casts 1-3 proved start-above-C never gates the paint); END =
        // epoch - table[N], advancing ONE probe per emission and clamping to the last entry. The
        // verdict is PAINTS/NOT vs client-now C - the bar's rendered digits are retired as evidence.
        // Paint set = { bd < K } is MONOTONE IN bd, so the table may be coarse-to-fine in ANY order:
        // max painted bd lower-bounds K, the smallest unpainted bd upper-bounds it.
        string? priorClock = Environment.GetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK");
        string? priorLadder = Environment.GetEnvironmentVariable("AOC_CH77_COOLDOWN_LADDER");
        try
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "ladder");
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_LADDER", null);
            Assert.Equal(0.0, GameplayCooldownReplyEmitter.SyncNowSeconds());

            double epochNow = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            double[] bd = GameplayCooldownReplyEmitter.LadderBackdates();
            Assert.Equal(8, bd.Length);
            Assert.Equal(0.0, bd[0]);                       // CONTROL probe: end = epoch-now (casts 1-3 painted)
            foreach (double b in bd)
            {
                double end = GameplayCooldownReplyEmitter.DurationInClockUnits(60.0);   // arg ignored: it is a PROBE
                Assert.True(Math.Abs((epochNow - b) - end) < 5.0, $"probe end {end} must be epoch-{b}");
            }
            // Clamps at the finest probe for extra casts.
            double clamp1 = GameplayCooldownReplyEmitter.DurationInClockUnits(60.0);
            double clamp2 = GameplayCooldownReplyEmitter.DurationInClockUnits(60.0);
            Assert.True(Math.Abs((epochNow - bd[^1]) - clamp1) < 5.0);
            Assert.True(Math.Abs(clamp1 - clamp2) < 5.0);

            // Round-2 knob override parses WITHOUT a rebuild (single token, comma-separated).
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_LADDER", "0,620000,630000");
            double[] over = GameplayCooldownReplyEmitter.LadderBackdates();
            Assert.Equal(3, over.Length);
            Assert.Equal(620_000.0, over[1]);
            Assert.Equal(630_000.0, over[2]);
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", priorClock);
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_LADDER", priorLadder);
        }
    }

    [Fact]
    public void Bootwall_Clock_Is_BootWall_Plus_The_Pushed_SetTime_Sync_r116()
    {
        // THE FOUND DOMAIN (r115 ladder, 8 probes): client cooldown-now = MACHINE BOOT WALL TIME +
        // the sync double ClientSetTime h260 pushed at login (FROZEN for the session; the observed
        // cluster 1,795,915,0xx..1xx = this box's Nov-28 boot wall + the small login-time sync).
        // Server-side reproduction (same box): (UtcNow - TickCount64/1000) + LastSetTimeSyncSeconds.
        string? prior = Environment.GetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK");
        try
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "bootwall");
            double liveWallBoot = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds
                                  - Environment.TickCount64 / 1000.0;
            // r117: after the h260 push the rung uses the SAME-MOMENT anchor (r116's cast-time sample
            // ate the box-sleep term - the '0,862m' = 51,660 s live evidence); before it, fallback.
            double anchor = PcPostOpenPropertyEmitter.LastSetTimeBootWallSeconds;
            double expectedBase = anchor > 0 ? anchor : liveWallBoot;
            double s = PcPostOpenPropertyEmitter.LastSetTimeSyncSeconds;   // 0 until the first h260 push
            Assert.True(s >= 0.0);
            double v = GameplayCooldownReplyEmitter.SyncNowSeconds();
            Assert.True(Math.Abs(v - (expectedBase + s)) < 2.0,
                $"bootwall {v} must equal anchor/live-boot-wall {expectedBase} + pushed sync {s}");
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", prior);
        }
    }

    [Fact]
    public void Duration_Rides_The_Clock_Units_r111n()
    {
        // THE r111m BUG THIS PINS: end = start + 8 UNITS on the epoch_ms rung = an 8-MILLISECOND
        // cooldown -> the instant-clear verdict was vacuous. Duration must scale WITH the domain:
        // seconds-domains x1, ms-domains x1000, ticks x1e7 (InitialCooldown rides the same number).
        string? prior = Environment.GetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK");
        try
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", null);
            Assert.Equal(8.0, GameplayCooldownReplyEmitter.DurationInClockUnits(8.0), 3);
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "epoch_ms");
            Assert.Equal(8_000.0, GameplayCooldownReplyEmitter.DurationInClockUnits(8.0), 3);
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "filetime_ms");
            Assert.Equal(8_000.0, GameplayCooldownReplyEmitter.DurationInClockUnits(8.0), 3);
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "filetime_ticks");
            Assert.Equal(8e7, GameplayCooldownReplyEmitter.DurationInClockUnits(8.0), 1);
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", prior);
        }
    }

    [Fact]
    public void Bracket_Mode_Is_A_Whole_Domain_Engage_Detector_r111q()
    {
        // r111o WINDOW-SEMANTICS LAW: a dead point rung proves only "client-now NOT-IN
        // [start,end)" - start-ABOVE-now looks identical to start-BELOW-now, so the six-rung
        // ladder could never converge. A BRACKET fixes the verdict direction: [0, 1e19)
        // CONTAINS every candidate clock, so "no sweep" now genuinely means "the consumer never
        // evaluates our rows", and "sweep" bounds the domain (bracket-halving converges).
        string? prior = Environment.GetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK");
        try
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "bracket");
            double start = GameplayCooldownReplyEmitter.SyncNowSeconds();
            double dur = GameplayCooldownReplyEmitter.DurationInClockUnits(8.0);   // seconds arg IGNORED by design
            Assert.Equal(0.0, start);
            Assert.Equal(1e19, GameplayCooldownReplyEmitter.BracketWindowEnd);
            Assert.Equal(GameplayCooldownReplyEmitter.BracketWindowEnd, dur);

            // Contains EVERY candidate domain (all known/possible clock magnitudes sit inside):
            double[] candidates = [7e12, 1.344e13, 1.344e14, 1.796e15, 1.344e18, 1.796e18];
            foreach (double c in candidates)
            {
                Assert.True(c >= start && c < start + dur, $"candidate {c:E} outside bracket [{start}, {start + dur:E})");
            }
            double end = start + dur;
            Assert.True(double.IsFinite(end));                                     // not inf/nan on the wire
            Assert.Equal("0000000000000000", GameplayCooldownReplyEmitter.WireHex(start));
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", prior);
        }
    }

    [Fact]
    public void WireHex_Is_The_LittleEndian_Bytes_As_One_Pasteable_Pattern_r111o()
    {
        // The x64dbg HW-READ session searches the client heap with EXACTLY these bytes; a wrong
        // byte order here silently burns the whole manual session. 8.0 as an IEEE-754 double is
        // 40 20 00 00 00 00 00 00 big-endian -> little-endian pattern 0000000000002040.
        Assert.Equal("0000000000002040", GameplayCooldownReplyEmitter.WireHex(8.0));
        double v = 1_796_235_013_594.002;
        byte[] raw = BitConverter.GetBytes(v);
        Assert.Equal(Convert.ToHexString(raw), GameplayCooldownReplyEmitter.WireHex(v));
    }

    [Fact]
    public void Add_Bunch_Is_A_Plain_Reliable_Ch77_Bunch_Inside_The_Fragment_Cap()
    {
        (byte[] add, _, _) = BuildPair();
        Ue5BitReader r = new(add, add.Length * 8);
        ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, add.Length * 8, enforceChannelCap: false);
        Assert.NotNull(b);
        Assert.Equal(77u, b!.Channel);
        Assert.True(b.IsReliable);
        Assert.False(b.IsControl);
        Assert.False(b.IsOpen);          // the ch77 window is already open (identity half G2-2)
        Assert.False(b.IsPartial);       // plain content-block stream (r50 bunch-content law)
        Assert.False(b.HasPackageMapExports);
        Assert.Equal((uint)Seq, b.CheckSequence);
        Assert.True(b.BunchDataBits <= 7616, $"ADD content {b.BunchDataBits} b");
    }

    [Fact]
    public void Add_Content_Is_One_AbilityComponent_Block_Whose_Stream_Walks_Exact_To_The_End()
    {
        (byte[] add, _, FIntrepidNetworkGUID ability) = BuildPair();
        Ue5BitReader r = new(add, add.Length * 8);
        ParsedBunch b = PacketParser.ParseBunchHeader(ref r, add.Length * 8, enforceChannelCap: false)!;
        int contentEnd = b.DataStartBit + (int)b.BunchDataBits;
        r.Position = b.DataStartBit;

        ContentBlockReader.ContentBlock? blk = ContentBlockReader.ReadBlock(ref r, capturePayload: false,
            forceUnconditionalGuid: true);
        Assert.True(blk.HasValue);
        Assert.False(blk!.Value.HardOverflow);
        Assert.Equal(contentEnd, r.Position);                              // EXACT consumption
        Assert.Equal(ability.ObjectId, blk.Value.SubGuid.ObjectId);        // the closer's 600 mint
        Assert.Equal(Srv, blk.Value.SubGuid.ServerId);

        // Re-parse the payload with the pinned grammar.
        int payloadEnd = r.Position;
        int payloadStart = payloadEnd - blk.Value.PayloadBits;
        Ue5BitReader p = new(add, add.Length * 8);
        p.SetBunchEnd(payloadEnd);
        p.Position = payloadStart;

        Assert.Equal(GameplayCooldownReplyEmitter.CooldownsOrdinal,
                     p.ReadSerializeInt(GameplayCooldownReplyEmitter.OrdinalBound));   // h=3 (r111h)
        ulong? windowBits = p.ReadSip();
        Assert.NotNull(windowBits);
        // r111i ELEMENT SIZE PIN: header 1+4x32 + op 32+(64+1+32+64+64+32) = 418 bits - the bool's
        // single bit is the r111h->r111i Mismatch-read fix (the 8-byte form left 7 surplus bits).
        Assert.Equal(418UL, windowBits!.Value);

        Assert.Equal(1, p.ReadBit());                                     // leading window bit
        Assert.Equal(GameplayCooldownReplyEmitter.WindowAllocCount, p.ReadUInt32()); // A
        Assert.Equal(0u, p.ReadUInt32());                                  // B
        Assert.Equal(0u, p.ReadUInt32());                                  // C deletes
        Assert.Equal(1u, p.ReadUInt32());                                  // D changed
        Assert.Equal(ElementId, p.ReadUInt32());                           // element id
        Assert.Equal(0x3EF01A9DF10F73BCUL, p.ReadUInt64());                // design guid (law)
        Assert.Equal(1, p.ReadBit());                                     // bCooldownTriggered (1 bit, r111i)                                   // bCooldownTriggered
        Assert.Equal(8.0f, BitConverter.UInt32BitsToSingle((uint)p.ReadUInt32())); // InitialCooldown
        Assert.Equal(NowS, BitConverter.UInt64BitsToDouble(p.ReadUInt64()));         // SyncStart
        Assert.Equal(NowS + 8.0, BitConverter.UInt64BitsToDouble(p.ReadUInt64()));   // SyncEnd
        Assert.Equal(1u, p.ReadUInt32());                                  // Charges
        Assert.Equal(payloadEnd, p.Position);                              // window EXHAUSTED exact
    }

    [Fact]
    public void Remove_Content_Is_A_One_Delete_Zero_Change_Window_Walking_Exact()
    {
        (byte[] _, byte[] remove, FIntrepidNetworkGUID ability) = BuildPair();
        Ue5BitReader r = new(remove, remove.Length * 8);
        ParsedBunch b = PacketParser.ParseBunchHeader(ref r, remove.Length * 8, enforceChannelCap: false)!;
        int contentEnd = b.DataStartBit + (int)b.BunchDataBits;
        r.Position = b.DataStartBit;

        ContentBlockReader.ContentBlock? blk = ContentBlockReader.ReadBlock(ref r, capturePayload: false,
            forceUnconditionalGuid: true);
        Assert.True(blk.HasValue);
        Assert.Equal(contentEnd, r.Position);
        Assert.Equal(ability.ObjectId, blk!.Value.SubGuid.ObjectId);

        int payloadEnd = r.Position;
        Ue5BitReader p = new(remove, remove.Length * 8);
        p.SetBunchEnd(payloadEnd);
        p.Position = payloadEnd - blk.Value.PayloadBits;

        Assert.Equal(GameplayCooldownReplyEmitter.CooldownsOrdinal,
                     p.ReadSerializeInt(GameplayCooldownReplyEmitter.OrdinalBound));
        Assert.NotNull(p.ReadSip());
        Assert.Equal(1, p.ReadBit());
        Assert.Equal(GameplayCooldownReplyEmitter.WindowAllocCount, p.ReadUInt32()); // A
        Assert.Equal(0u, p.ReadUInt32());                                           // B
        Assert.Equal(1u, p.ReadUInt32());                                           // C deletes
        Assert.Equal(0u, p.ReadUInt32());                                           // D changed
        Assert.Equal(ElementId, p.ReadUInt32());                                    // deleted element
        Assert.Equal(payloadEnd, p.Position);                                       // exact
    }

    [Fact]
    public void Cooldowns_Handle_Law_Is_3_Net_Decl_Order_Without_bReplicates()
    {
        // jsonl dump (CPF_Net, decl order, bReplicates excluded): bIsActive=1, KnownAbilities=2
        // (v81b walk table cmdIdx 2), Cooldowns=3, ReplicatedActiveAbilities=4 (r111g LIVE: the
        // client consumed handle 4 as the ReplicatedAbilityInfo array), RecordsToLoad=5.
        // Same law reproduces XPTracker (LevelingComponent maps at 2..6) + r111f 602 h6/h10.
        Assert.Equal(3u, GameplayCooldownReplyEmitter.CooldownsOrdinal);
        Assert.Equal(19u, GameplayCooldownReplyEmitter.PawnChannel);
    }

    [Fact]
    public void Pawn_Carrier_Add_And_Remove_Are_Plain_Reliable_Ch19_Bunches_Walking_Exact()
    {
        // r111h PRIMARY carrier: the ch19 casting pawn's AbilityComponent (block+6, RandomHash
        // randomizer - the triple the client resolves the ServerTriggerAbility sender to).
        var alloc = new NetGuidAllocator();
        PlayerNetGuidBlock block = alloc.AllocatePlayerBlock("p1");
        ulong oid = block.AbilityComponent;
        uint rnd = SpawnEmitters.RandomHash(oid);

        byte[] add = GameplayCooldownReplyEmitter.BuildCooldownAddBunch(
            oid, Srv, rnd, ElementId,
            GameplayCooldownReplyEmitter.DesignGuidFromPredicted(PredictedGuid),
            NowS, GameplayCooldownReplyEmitter.DefaultCooldownSeconds, Seq,
            GameplayCooldownReplyEmitter.PawnChannel);
        Ue5BitReader r = new(add, add.Length * 8);
        ParsedBunch b = PacketParser.ParseBunchHeader(ref r, add.Length * 8, enforceChannelCap: false)!;
        Assert.Equal(19u, b.Channel);
        Assert.True(b.IsReliable);
        Assert.False(b.IsControl);
        Assert.False(b.IsPartial);
        int contentEnd = b.DataStartBit + (int)b.BunchDataBits;
        r.Position = b.DataStartBit;

        ContentBlockReader.ContentBlock? blk = ContentBlockReader.ReadBlock(ref r, capturePayload: false,
            forceUnconditionalGuid: true);
        Assert.True(blk.HasValue);
        Assert.Equal(contentEnd, r.Position);                                   // EXACT consumption
        Assert.Equal(oid, blk!.Value.SubGuid.ObjectId);                         // block+6, not +36

        int payloadEnd = r.Position;
        Ue5BitReader p = new(add, add.Length * 8);
        p.SetBunchEnd(payloadEnd);
        p.Position = payloadEnd - blk.Value.PayloadBits;
        Assert.Equal(3u, p.ReadSerializeInt(GameplayCooldownReplyEmitter.OrdinalBound));
        Assert.NotNull(p.ReadSip());
        Assert.Equal(1, p.ReadBit());
        Assert.Equal(GameplayCooldownReplyEmitter.WindowAllocCount, p.ReadUInt32());
        Assert.Equal(0u, p.ReadUInt32());
        Assert.Equal(0u, p.ReadUInt32());
        Assert.Equal(1u, p.ReadUInt32());
        Assert.Equal(ElementId, p.ReadUInt32());
        Assert.Equal(0x3EF01A9DF10F73BCUL, p.ReadUInt64());
        Assert.Equal(1, p.ReadBit());                                     // bCooldownTriggered (1 bit, r111i)
        Assert.Equal(8.0f, BitConverter.UInt32BitsToSingle((uint)p.ReadUInt32()));
        Assert.Equal(NowS, BitConverter.UInt64BitsToDouble(p.ReadUInt64()));
        Assert.Equal(NowS + 8.0, BitConverter.UInt64BitsToDouble(p.ReadUInt64()));
        Assert.Equal(1u, p.ReadUInt32());
        Assert.Equal(payloadEnd, p.Position);                                   // window EXHAUSTED

        byte[] remove = GameplayCooldownReplyEmitter.BuildCooldownRemoveBunch(
            oid, Srv, rnd, [ElementId], (ushort)(Seq + 1), GameplayCooldownReplyEmitter.PawnChannel);
        Ue5BitReader r2 = new(remove, remove.Length * 8);
        ParsedBunch b2 = PacketParser.ParseBunchHeader(ref r2, remove.Length * 8, enforceChannelCap: false)!;
        Assert.Equal(19u, b2.Channel);
        int end2 = b2.DataStartBit + (int)b2.BunchDataBits;
        r2.Position = b2.DataStartBit;
        ContentBlockReader.ContentBlock? blk2 = ContentBlockReader.ReadBlock(ref r2, capturePayload: false,
            forceUnconditionalGuid: true);
        Assert.True(blk2.HasValue);
        Assert.Equal(end2, r2.Position);
        Assert.Equal(oid, blk2!.Value.SubGuid.ObjectId);
        Ue5BitReader p2 = new(remove, remove.Length * 8);
        p2.SetBunchEnd(end2);
        p2.Position = end2 - blk2.Value.PayloadBits;
        Assert.Equal(3u, p2.ReadSerializeInt(GameplayCooldownReplyEmitter.OrdinalBound));
        Assert.NotNull(p2.ReadSip());
        Assert.Equal(1, p2.ReadBit());
        Assert.Equal(GameplayCooldownReplyEmitter.WindowAllocCount, p2.ReadUInt32());
        Assert.Equal(0u, p2.ReadUInt32());
        Assert.Equal(1u, p2.ReadUInt32());                                      // C deletes
        Assert.Equal(0u, p2.ReadUInt32());                                      // D changed
        Assert.Equal(ElementId, p2.ReadUInt32());
        Assert.Equal(end2, p2.Position);
    }

    // r112 (2026-12-04): the DESIGN-ABILITYID trigger form. The user's clarification + the client's
    // LogNetTraffic proved the server received EVERY cast as a ch19 reliable ServerTriggerAbility; the
    // r29 byte-grep (BC 73 0F F1) went blind because this form names Quick Wit by its DESIGN AbilityId
    // (0x5429E58601CD0000, the i64 AbilityGuid PARAM at a variable offset), not the runtime-guid family.
    [Fact]
    public void DesignAbilityId_Trigger_Form_Detected_At_Variable_Offset_r112()
    {
        // The real 613-bit sweeping cast the user pasted (2026-12-04 client LogNetTraffic), verbatim.
        byte[] cast = Convert.FromHexString(
            "1808000400000000F00000007CB40A239C1AF03E830000CD0186E52954030000000600000004000000000000000000000000000000300060F005591FFA69D18307000040E7ECD1CAFFFFFF7F18");
        Assert.True(Abilities.TryDetectBarTriggerAbilityId(cast, out ulong abilityId, out int off));
        Assert.Equal(0x5429E58601CD0000UL, abilityId);          // Quick Wit DESIGN AbilityId
        Assert.Equal(21, off);                                  // the observed byte offset (variable packing)
        Assert.Equal(3, BitConverter.ToInt32(cast, off + 8));   // instance id right after (steps 3/5/7/9/11)
        Assert.Equal("Quick Wit", Abilities.GetDesignAbilityName(abilityId));

        // Why the r29 detector went blind IN THIS SESSION: the BC 73 0F F1 family bytes are absent from
        // this capture (its runtime guid is 0x3EF01A9C230AB47C at byte 12 - see the r113 session-
        // variability pin below; the family's low dword is per-session).
        Assert.False(ContainsSeq(cast, new byte[] { 0xBC, 0x73, 0x0F, 0xF1 }));

        // A pure runtime-guid bunch (no design id present) does NOT match the design-AbilityId scan -
        // the fallback path (guid loop) claims those.
        byte[] guid = new byte[16];
        BitConverter.TryWriteBytes(guid.AsSpan(4), 0x1EF0199DF10F73BCUL);
        Assert.False(Abilities.TryDetectBarTriggerAbilityId(guid, out _, out _));
    }

    // r113 (2026-12-04): THE COEXISTENCE + SESSION-VARIABILITY LAWS, pinned from the user's r112 LIVE
    // server console captures. (1) A real bar cast carries BOTH ids in the SAME 613-bit bunch: the
    // runtime ability guid at byte 12 AND the stable DESIGN AbilityId at byte 21. (2) The runtime guid's
    // LOW DWORD IS SESSION-VARIABLE (0x3EF01A9C230AB47C in the earlier client-log session vs
    // 0x3EF01A9DF10F73BC in this one) - the hard-coded BC 73 0F F1 grep is session-fragile. (3) The r112
    // handler checked the guid form first, so whenever the family matched it SHADOWED the design-AbilityId
    // emission (both r112 legs logged key=0x3EF01A9DF10F73BC designGuid) - the "key = client's own
    // AbilityId" hypothesis was never exercised; r113 inverts the priority. These pins make that
    // regression permanent.
    [Fact]
    public void RealBarCast_Carries_Both_Ids_And_Runtime_Guid_Is_SessionVariable_r113()
    {
        // The three casts from the r112 LIVE server console (seq 862/863 + Leg B seq 918), verbatim.
        byte[][] casts =
        {
            Convert.FromHexString("1800000400000000F0000000BC730FF19D1AF03E830000CD0186E529540500000006000000040000000000000000000000000000003000A0F5C10EB1DEDED785070000203754D5D9FFFFFF7F18"),
            Convert.FromHexString("1800000400000000F0000000BC730FF19D1AF03E830000CD0186E529540700000006000000040000000000000000000000000000003000A0F5C10EB1DEDED785070000203754D5D9FFFFFF7F18"),
            Convert.FromHexString("1800000400000000F0000000BC730FF19D1AF03E830000CD0186E529540B00000006000000040000000000000000000000000000003000A0F5C10EB1DEDED785070000203754D5D9FFFFFF7F18"),
        };
        int[] instances = { 5, 7, 11 };   // step-2/press law, re-confirmed deep in the session
        foreach ((byte[] cast, int inst) in casts.Zip(instances))
        {
            Assert.Equal(0x3EF01A9DF10F73BCUL, BitConverter.ToUInt64(cast, 12));  // runtime guid @ byte 12
            Assert.True(ContainsSeq(cast, new byte[] { 0xBC, 0x73, 0x0F, 0xF1 })); // r29 grep WOULD hit
            Assert.True(Abilities.TryDetectBarTriggerAbilityId(cast, out ulong abilityId, out int off));
            Assert.Equal(0x5429E58601CD0000UL, abilityId);                        // stable design id @ 21
            Assert.Equal(21, off);
            Assert.Equal(inst, BitConverter.ToInt32(cast, off + 8));
            // The r112 SHADOWING: the guid loop claims this bunch first (canonical design guid == the
            // runtime guid itself); r113 must check the design AbilityId FIRST.
            Assert.True(Abilities.TryGetCooldownDesignGuid(BitConverter.ToUInt64(cast, 12), out _));
        }

        // Session variability: the earlier client-log session's identical-position guid (old469 above)
        // is 0x3EF01A9C230AB47C - same high-dword family, DIFFERENT low dword. Same RPC, same offsets,
        // different per-session value.
        byte[] old469 = Convert.FromHexString(
            "1808000400000000F00000007CB40A239C1AF03E830000CD0186E52954030000000600000004000000000000000000000000000000300060F005591FFA69D18307000040E7ECD1CAFFFFFF7F18");
        Assert.Equal(0x3EF01A9C230AB47CUL, BitConverter.ToUInt64(old469, 12));
        Assert.NotEqual(BitConverter.ToUInt64(old469, 12), BitConverter.ToUInt64(casts[0], 12));
    }

    [Fact]
    public void CooldownSeconds_Defaults_To_8_And_The_Knob_Overrides_r112_r114()
    {
        // r114: the knob is a COMMAND-LINE ARG first ("AOC_CH77_COOLDOWN_SECONDS 60"); the env-var
        // route stays as the documented fallback (GetCommandLineArg precedence CLI > env > default),
        // which is what the in-process test can exercise.
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_SECONDS", null);
        Assert.Equal(8.0, GameplayCooldownReplyEmitter.CooldownSeconds(), 3);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_SECONDS", "60");   // the discriminator window
        Assert.Equal(60.0, GameplayCooldownReplyEmitter.CooldownSeconds(), 3);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_SECONDS", "0");    // non-positive -> default
        Assert.Equal(8.0, GameplayCooldownReplyEmitter.CooldownSeconds(), 3);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_SECONDS", null);   // leave the env clean
    }

    // r114 CALIBRATION KNOB: the r113 live run showed the client's synchronized "now" sits BELOW Unix
    // epoch (epoch start + 60 s displayed "9644m"). SyncNowSeconds subtracts EpochOffsetSeconds scaled
    // to the clock domain, so offset = displayed*60 - duration lands the window on the client clock.
    // Bracket mode is the engagement detector - the window IS the domain, offset MUST NOT apply.
    [Fact]
    public void EpochOffsetSeconds_Defaults_0_Shifts_The_Sync_Clock_Bracket_Ignores_r114()
    {
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_EPOCH_OFFSET", null);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "epoch");  // explicit rung (r114d default is 'sync')
        Assert.Equal(0.0, GameplayCooldownReplyEmitter.EpochOffsetSeconds(), 3);
        double plain = GameplayCooldownReplyEmitter.SyncNowSeconds();            // epoch domain, no offset
        double nowEpoch = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        Assert.True(Math.Abs(plain - nowEpoch) < 10.0);                         // sanity: epoch seconds

        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_EPOCH_OFFSET", "578580"); // the r113 Leg B K
        Assert.Equal(578580.0, GameplayCooldownReplyEmitter.EpochOffsetSeconds(), 3);
        double shifted = GameplayCooldownReplyEmitter.SyncNowSeconds();
        Assert.True(Math.Abs((plain - shifted) - 578580.0) < 10.0);             // epoch: raw-seconds shift

        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "epoch_ms");
        double shiftedMs = GameplayCooldownReplyEmitter.SyncNowSeconds();        // ms domain: offset x1000
        Assert.True(Math.Abs(shiftedMs - (nowEpoch * 1000.0 - 578580.0 * 1000.0)) < 20000.0);

        // r114e: the sync rung is seconds-scale - the offset subtracts raw seconds (on top of the
        // window-entry margin; r114e's DEFAULT is 'boot', covered in SyncNowSeconds_Defaults_To_...).
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "sync");
        double syncAnchor = PcPostOpenPropertyEmitter.SessionUptimeSeconds;
        double syncShifted = GameplayCooldownReplyEmitter.SyncNowSeconds();
        Assert.True(Math.Abs((syncAnchor - syncShifted) - (578580.0 + GameplayCooldownReplyEmitter.WindowEntryMarginSeconds)) < 10.0);

        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", "bracket");
        Assert.Equal(0.0, GameplayCooldownReplyEmitter.SyncNowSeconds());        // bracket ignores the offset
        Assert.Equal(GameplayCooldownReplyEmitter.BracketWindowEnd,
            GameplayCooldownReplyEmitter.DurationInClockUnits(60.0), 3);

        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_EPOCH_OFFSET", "0"); // non-positive -> 0
        Assert.Equal(0.0, GameplayCooldownReplyEmitter.EpochOffsetSeconds(), 3);
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_EPOCH_OFFSET", null); // leave the env clean
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_CLOCK", null);
    }

    [Fact]
    public void CooldownKeyPrefersGuid_Default_False_And_Guid_Forces_The_Fallback_r113()
    {
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_KEY", null);
        Assert.False(GameplayCooldownReplyEmitter.CooldownKeyPrefersGuid());     // default = AbilityId first
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_KEY", "guid");     // force the runtime-guid key
        Assert.True(GameplayCooldownReplyEmitter.CooldownKeyPrefersGuid());
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_KEY", "anything"); // exact-match only
        Assert.False(GameplayCooldownReplyEmitter.CooldownKeyPrefersGuid());
        Environment.SetEnvironmentVariable("AOC_CH77_COOLDOWN_KEY", null);       // leave the env clean
    }

    private static bool ContainsSeq(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (hay[i + j] != needle[j]) { ok = false; break; }
            }
            if (ok) return true;
        }
        return false;
    }
}
