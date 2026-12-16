// G2-3 r111g (2026-11-30): the GENERATIVE per-cast COOLDOWN REPLY on the open ch77 window -
// docs/archive/PLAN - Gameplay Reply ch77.md Q3 CRACKED. The r111f live run proved the ch77 pulse
// plumbing (every per-cast bunch parsed clean: LogNetFastTArray New->Changed, profile=baseline)
// but the stat pair was a SESSION-START SNAPSHOT (SDK: FStatInt32InstRep = {i64 Record;
// FStatPackedInt32 Value} - plain replicated stat rows), not a cast recipe. The actual cooldown
// machinery is the AbilityComponent's `Cooldowns` fast array:
//   FCooldownInst : FFastArraySerializerItem {
//       int64  AbilityGuid;                    // design guid of the ability
//       bool   bCooldownTriggered;             // native bool = 1 BIT (r111i; r111h proved the 8-byte
//                                              //  form leaves 7 surplus bits = the Mismatch read)
//       float  InitialCooldown;                // seconds (drives the bar's max sweep)
//       double CooldownSynchronizedStartTime;  // world-seconds bookkeeping (synced clock)
//       double CooldownSynchronizedEndTime;    // sweep end: remaining = End - worldTime
//       int32  Charges; }                      // + RepSkipped client-only bExpiredOnClient/PredictionState
//   ELEMENT BIT LAYOUT (r111i law): ALL numerics are FIXED RAW widths - no zero-bit optimizations:
//   the r90-era stat fixture rows pin it (128-bit op = id32 + i64 + i32 EXACT; 112-bit = id32 + i64
//   + u16 EXACT, consumed clean by this same engine). The r111h LIVE run consumed our 264-bit
//   element WITHOUT IsError but FRepLayout logged 'NetDeltaSerialize - Mismatch read. Property:
//   Cooldowns' = the reader STOPPED 7 BITS SHORT = exactly bool(8 written -> 1 read); the op loop
//   is COUNT-driven (D ops, sub_59D0030) so surplus bits at the RePlayout layer = property REJECTED
//   (field cache marked incompatible) with no other error. Element = 64+1+32+64+64+32 = 257 bits.
// (SDK GameSystemsPlugin_structs.hpp:43598; RepNotifies OnPostReplicatedCooldownAdd/Change/Remove
// GameSystemsPlugin_classes.hpp:5031; the pawn's RPC path "AbilityComponent::ServerTriggerAbility"
// is the SAME component class the ch77 design actor replicates as block 600.) The stuck-at-max 8s
// sweep is the client's PREDICTED cooldown waiting for a server entry that never came; the genuine
// server answers per cast on this array.
//
// THE WIRE LAW (reader = sub_59D6960 clone of the engine wrapper sub_1D43620, imagebase 0):
//   window  = [1b][u32 A Max][u32 B][u32 C NumDeletes][u32 D NumChanged]
//             + C x [u32 deletedElementId]          (resolved through the client's rep-id hash)
//             + D x [u32 elementId][element struct]  (ops loop to SIP-window EXHAUSTION)
//   B is advisory ("Received [A/B]"); C is bounded by the deletes-per-update cvar, D by the
//   changes-per-update cvar; a NEW elementId inserts, an existing one changes (live tells:
//   "New. ID: n. New Element!" / "Changed. ID: n -> Idx: k", r111f).
//   The elementId is server-assigned; the client tracks MaxAssignedId (sub_59D0030 LABEL_260:
//   MaxAssignedId = max(existing, received)), so a fresh per-cast id is safe.
//   Block + payload framing = the r111f LIVE-PROVEN form (bHasRepLayout 0 + raw-128 stably guid
//   + SIP'd property stream of [SerializeInt(ordinal, bound)][SIP(windowBits)][window] entries).
//   Cooldowns handle = 3 (r111g LIVE EXPERIMENT + class dump, three sources AGREE): the property-
//   stream handle space = CPF_Net DECLARATION order WITHOUT bReplicates (bIsActive=1). jsonl
//   dump order: bIsActive(1), KnownAbilities(2), Cooldowns(3), ReplicatedActiveAbilities(4),
//   ReplicatedRecordsToLoad(5). Confirmations: v81b walk table puts KnownAbilities at cmdIdx 2
//   (AbilityVisitKnownAbilities=3 was the WALK visit-count, NOT the handle - the r111g off-by-one
//   source); and r111g live: handle 4 was consumed by the client as the ReplicatedActiveAbilities
//   array ("FastArrayDeltaSerialize for ReplicatedAbilityInfo" + contained NetSerializeStruct
//   IsError - exactly the predicted containment, profile = baseline, zero fatal families). The
//   same law reproduces the XPTracker anchors (LevelingComponent Experience..SkillTreePurchases =
//   handles 2..6) and r111f's 602 StatsComponent h6/h10. Bound 24: the early-exit bucket (20,36]
//   covers the client's bound for handles 2..14 (v80 builder cnt 0x1E/0x1C -> 28/30, in-bucket).
//
//   CARRIER (r111g LIVE): the ch77 design-actor component is WRITABLE (CreateReplicator + window
//   read proved) but the action bar binds the CASTING pawn's component - the client sends the RPC
//   from PlayerPawn_C_*.AbilityComponent (the ch19 pawn component, NetGUID block+6). r111h fires
//   BOTH carriers per cast: ch19 (the pawn - the binding candidate) + ch77 (the ghost - control).
//   The same handle space applies (same class). Whichever drives the sweep, the other is inert;
//   a later trim can drop the unused carrier.
//
// TIME BASIS: CooldownSynchronized* doubles ride the client's world seconds; our reference is
// the ch77 window arm instant (session epoch) -> start=(now-epoch)/1000, end=start+duration.
// A wrong basis shows as an instant-clear or a frozen sweep (visible, self-reporting) - the run
// arbitrates; the sweep ratio only needs the two doubles consistent with the client clock.
//
// ZERO captured bits (G5 law): every byte derives from the struct law + minted guids + the
// echoed ability identity. The prediction->design guid step is the PREDICTION TRAP law
// (designGuid = predictedGuid + 0x2000010000000000; QuickWit 0x1EF0199DF10F73BC -> 0x3EF01A9DF10F73BC).

using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Builds the per-cast ch77 Cooldowns-array reply (G2-3 Q3). The caller owns sequencing
/// (<c>NextReliableChSeq(Channel)</c>) and the delayed REMOVE; both fire only after the r111
/// window opened ch77 (the AbilityComponent block is client-registered by the closer).
/// NEVER re-sequence after build (baked-seq law).
/// </summary>
public static class GameplayCooldownReplyEmitter
{
    /// <summary>The gameplay-state channel - same open window as <see cref="GameplayActorEmitter"/>.</summary>
    public const uint Channel = GameplayActorEmitter.Channel;

    /// <summary>The pawn channel (the casting component lives there - the r111g-proven RPC sender;
    /// the r111h primary carrier).</summary>
    public const uint PawnChannel = PawnPostInitDeltaEmitter.Channel; // 19

    /// <summary>Property-stream handle of AbilityComponent.Cooldowns. Handle space = CPF_Net decl
    /// order WITHOUT bReplicates: bIsActive=1, KnownAbilities=2 (v81b cmdIdx), Cooldowns=3,
    /// ReplicatedActiveAbilities=4 (r111g live probe). See the header law.</summary>
    public const uint CooldownsOrdinal = 3;

    /// <summary>SerializeInt bound for the property-stream dialect (bucket-safe for handles
    /// 2..14 against any client bound >= 21; see the header law note).</summary>
    public const uint OrdinalBound = 24;

    /// <summary>Window A/Max bookkeeping (advisory, logged only). The client never bounds-checks
    /// it; 8 = a plausible small cooldown array.</summary>
    public const uint WindowAllocCount = 8;

    /// <summary>The QuickWit cooldown the user measured (8 s). Per-cast duration rides here until
    /// the per-ability design table ever resolves (PLAN Q3 second half - display-only: the sweep
    /// length IS this value on the bar).</summary>
    public const float DefaultCooldownSeconds = 8.0f;

    /// <summary>r112/r114: sweep length knob AOC_CH77_COOLDOWN_SECONDS (r114: COMMAND-LINE ARG first,
    /// env fallback - the r114 unification; "NAME value" pair). The DISCRIMINATOR for
    /// server-authoritative vs client-prediction: the bar's native sweep is 8 s (Quick Wit design);
    /// emit a row keyed by the client's own AbilityId with SECONDS 60 and WATCH THE BAR - 60 s on the
    /// bar = OUR replicated row is driving the sweep (server authority + the clock domain is right).
    /// Default = DefaultCooldownSeconds when unset or non-positive.</summary>
    public static double CooldownSeconds()
    {
        string s = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_SECONDS, string.Empty);
        return double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out double v) && v > 0
            ? v
            : DefaultCooldownSeconds;
    }

    /// <summary>r121 GENERIC ABILITY CATALOG gate (PLAN - Generic Ability Catalog.md): the
    /// per-cast duration + the extended bar-trigger set come from the catalog. DEFAULT FALSE;
    /// =0 (or unset) keeps the byte-identical baseline.</summary>
    public static bool FromCatalogEnabled() =>
        GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_FROM_CATALOG, false);

    /// <summary>THE PURE RESOLUTION CORE (r121, testable without env mutation): the per-cast
    /// sweep length. PRECEDENCE (the r121 law): EXPLICIT knob > catalog > default - the
    /// operator knob stays the live discriminator (the r119 120 s proof rides it), the catalog
    /// fills the default. Gate off (or no catalog row / no resolved base / non-positive) =
    /// exactly today's CooldownSeconds(). Returns the value AND its source for the marker line.
    /// r122 STATE: the catalog ships NO cooldown bases (every base null) - r121 D2 disproved
    /// the primary-expr attribution (QW's true 8 s = the character GlobalCoolDown; the real
    /// Cooldown field is a compiled FAoCExpression, PLAN - Generic Ability Catalog sec 5a).
    /// With every base null this resolves to knob/default for ALL abilities even with the gate
    /// ON; per-ability catalog seconds return ONLY if the D3 provider-schema dig re-establishes
    /// the field law and the exporter re-pins them.</summary>
    public static (double Seconds, string Source) CooldownSecondsResolved(
        Aoc.GameServer.World.AbilityCatalog? catalog, ulong designGuid, bool gateEnabled, double knobExplicitOrZero)
    {
        if (knobExplicitOrZero > 0) { return (knobExplicitOrZero, "knob"); }
        if (gateEnabled && catalog is not null)
        {
            double? cat = catalog.GetCooldownSeconds(designGuid);
            if (cat is > 0) { return (cat.Value, "catalog"); }
        }
        return (DefaultCooldownSeconds, "default");
    }

    /// <summary>r121 call-site wrapper: reads the gate + knob exactly once (CLI &gt; env &gt;
    /// default), then delegates to the pure core.</summary>
    public static (double Seconds, string Source) CooldownSecondsResolved(
        Aoc.GameServer.World.AbilityCatalog? catalog, ulong designGuid)
    {
        string knob = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_SECONDS, string.Empty);
        double knobValue = double.TryParse(knob, System.Globalization.CultureInfo.InvariantCulture, out double v) && v > 0
            ? v : 0.0;
        return CooldownSecondsResolved(catalog, designGuid, FromCatalogEnabled(), knobValue);
    }

    /// <summary>r113: env override AOC_CH77_COOLDOWN_KEY=guid FORCES the CooldownInst key back to the
    /// runtime ability guid (the r29 loop's canonical-design-guid path), skipping the design-AbilityId
    /// priority. One-console access to the OTHER keying hypothesis (the client may key its Cooldowns by
    /// its session runtime guid, which r111i-l and the r112 run DID echo correctly whenever the
    /// BC730FF1 family matched) - bracket-mode engagement under the guid key needs no code change.
    /// Default (unset or any other value) = the r113 design-AbilityId-first priority - which the r113
    /// LIVE BRACKET PAIR CONFIRMED (AbilityId key: cooldown painted + held + cleared by our REMOVE;
    /// guid key: nothing). r114: CLI arg AOC_CH77_COOLDOWN_KEY guid (env fallback).</summary>
    public static bool CooldownKeyPrefersGuid() =>
        GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_KEY, string.Empty) == "guid";

    /// <summary>PREDICTION TRAP law: confirmed/design guid = predicted + 0x20000100 &lt;&lt; 32.
    /// ONLY valid on a predicted first-press guid - confirmed triggers arrive carrying the design
    /// guid itself, so the CALL SITE canonicalizes through Abilities.TryGetCooldownDesignGuid
    /// (r111j: blind-offset on a confirmed guid = phantom 0x5EF01B9D... = unresolvable by the
    /// client's OnPostReplicatedCooldownAdd = no cooldown painted).</summary>
    public static ulong DesignGuidFromPredicted(ulong predictedGuid) => predictedGuid + (0x20000100UL << 32);

    /// <summary>TIME BASIS (r111m, LADDER MODE - the in-process probe program is CLOSED-FAILED:
    /// seven UE4SS iterations, two deterministic AVs at UE4SS+0xB0C10E on game-thread object access
    /// during world entry; see PLAN post-mortem. No more client-side measurement tooling).
    /// The element sync doubles compare, on the client, against UAoCGameplayStatics::
    /// GetSynchronizedTimeSeconds (a server-issued clock; InteractableActor replicates
    /// StartSynchronizedTimeStamp). DOMAIN ELIMINATION, all LIVE (every round: elements consumed
    /// clean, zero Mismatch, cooldown cleared instantly): session-~0 (r111i) &lt; boot-seconds
    /// 740,630 (r111j) &lt; EPOCH SECONDS 1.796e9 (r111k) &lt; FILETIME SECONDS 1.337e10 (r111l)
    /// - the client's "now" exceeds ALL FOUR. THE UNSENT FAMILY: MILLISECONDS. Every observation
    /// is equally consistent with a MS-scale domain (all four seconds-scale domains ARE the past
    /// at ms-now): epoch-ms 1.796e12 (JS/ICS-backend flavored - the launcher's entire web API is
    /// ms-stamped) and filetime-ms 1.337e13. r111m ladder: run with epoch_ms first; if dead,
    /// filetime_ms (env-only). If BOTH ms domains also clear, the wire-value hypothesis space is
    /// EXHAUSTED - then NOTHING more ships on faith: the next instrument is the offline IDA dig
    /// for the bExpiredOnClient writer (no log-string breadcrumbs exist; anchor via the known
    /// Cooldowns delta serializer sub_59D0030's caller chain) and at most ONE x64dbg BP session.
    /// env AOC_CH77_COOLDOWN_CLOCK = epoch (default) | boot | filetime | epoch_ms | filetime_ms |
    /// bracket. (r114: filetime_ticks + all four now CLI-arg-readable, CLI > env.)
    ///
    /// r113 LIVE VERDICT (2026-12-05) + r114 CALIBRATION: the bracket run WITH the design-AbilityId
    /// key PAINTED the cooldown and cleared it exactly on our REMOVE - the consumer DOES evaluate our
    /// rows when keyed by AbilityId (the guid-keyed bracket shows nothing: key law CLOSED, P1). And
    /// Leg B (epoch + 60 s) painted "9644m" instead of "1m" - the client's synchronized "now" sits
    /// BELOW Unix epoch by K ~ 9643 min (fits boot-epoch anchoring: displayed = uptime + duration).
    /// r114 knob AOC_CH77_COOLDOWN_EPOCH_OFFSET (seconds, CLI): SyncStart/End -= offset - cast once at
    /// 0 to READ K from the bar, rerun with offset = displayed_minutes*60 - duration to sweep it.
    ///
    /// r111o WINDOW-SEMANTICS LAW (ladder RETIRED): a dead rung proves only
    /// "client-now NOT-IN [start,end)". A start ABOVE the client clock ("not started yet") paints
    /// nothing too, so a point-sampled window can never converge on the domain - six rungs
    /// (session-~0, boot-s, epoch-s, FT-s, epoch_ms, filetime_ticks) bought only exclusions.
    /// r111q REPLACEMENT = BRACKET MODE ("bracket"): start = 0, end = <see cref="BracketWindowEnd"/>,
    /// a window CONTAINING EVERY FINITE CANDIDATE CLOCK (QPC/TSC ~7e12-2e15, FT-ms 1.344e13,
    /// FT-us 1.344e14, epoch-us 1.796e15, FT-ns 1.344e18, epoch-ns 1.796e18). The verdict is
    /// now TWO-SIDED: bar reacts (grays / ring at max) = the consumer DOES evaluate our rows and
    /// the domain is merely unknown (bracket-halving then bounds it); bar unchanged = the consumer
    /// never looks at replicated Cooldowns rows at all (the bExpiredOnClient=0 heap datum leans
    /// this way) - then the sweep source is elsewhere (resource/stamina theory stays banked).
    ///
    /// r114d DOMAIN ROOT-CAUSE (the EPOCH_OFFSET chase is SUPERSEDED): the clipped LEADING digits
    /// meant the "K ~ 10,4xx m" readings were actually 8-DIGIT displays ~ (epoch_end - C)/60 = 30M
    /// min - C was always ~small, and every epoch value painted only because C < end. FIX TRIED
    /// r114d clock "sync" (start = SessionUptimeSeconds, the source our ClientSetTime h260 pushes):
    /// CAST 4 RAN 2026-12-06 (params PROVEN on the server again, CLOCK=sync EPOCH_OFFSET=0) =
    /// NOTHING PAINTED. Sync domain ELIMINATED. THE SURVIVING MODEL, fits ALL FOUR ABILITYID-KEYED
    /// CASTS (the only rounds with a live key - every r111i-l verdict was measured guid-keyed = INERT
    /// and moot): C ~= MACHINE BOOT SECONDS (FPlatformTime::Seconds = QPC since boot; this box booted
    /// ~622k s before cast 1). epoch [1.796e9, +60] -> C < end -> PAINTS, display (end-C)/60 ~ 29.9M
    /// min = the clipped 8-digit tails (offset shifts invisible in them - cast 3 was "offset-invariant"
    /// because it STAYS 8 digits); sync [~uptime~200, +260] -> C >> end -> instantly expired, no paint;
    /// bracket [0, 1e19] -> paints, REMOVE-only clear. THE BOOT RUNG WAS NEVER VALIDLY TESTED: r111j
    /// ran boot-seconds under the INERT guid key. r114e = re-test boot UNDER THE WORKING KEY
    /// (the DEFAULT now) + WindowEntryMarginSeconds backdate so a client clock running slightly ahead
    /// of our sample can never read "not started yet". Verdict table (60 s): ~1m TICKING to ready =
    /// BOOT IS THE DOMAIN -> G2-4; clipped wall of digits = C > boot (filetime ladder, now key-valid);
    /// nothing = C < start (report - window semantics revisit).</summary>
    /// <summary>r119 THE ONE-CLOCK LAW (the new default, rung "world"): the element doubles ride
    /// World.SharedWorldClock - the SAME sync domain our h260 pushes and the ch6 GameState ord-23
    /// double carry, at the genuine scale (~1.5e7 world-uptime seconds; the capture proves the
    /// genuine server stamps its gameplay records in exactly this domain - StatInt32InstRep carries
    /// 15,061,647.568 in the same second as the login h260's 15,061,647.014). end - clientNow ==
    /// duration by CONSTRUCTION, whatever anchor the client picks up from our pushes. The legacy
    /// rungs (bootwall/boot/sync/epoch/...) stay for A/B via AOC_CH77_COOLDOWN_CLOCK.</summary>
    public static double SyncNowSeconds()
    {
        string clock = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_CLOCK, "world");
        // r111q bracket + r115 LADDER: start = 0 - casts 1-3 PROVED start-above-C does NOT gate the
        // paint (epoch windows painted with C far below start), so 0 is the safe probe base.
        if (clock is "bracket" or "ladder") return 0.0;
        double now = clock switch
        {
            "world" => World.SharedWorldClock.SyncNowSeconds(),   // r119: the shared sync clock
            // r116 THE FOUND DOMAIN (r115 ladder: 8 probes -> client-now = 1,795,915,0xx..1xx FROZEN
            // for the whole session = frozen (wall - QPC) + the sync double our ClientSetTime h260
            // pushed at login). r117 REFINEMENT (live-proven error term): the client freezes wall-QPC
            // at ITS process start; sampling it at CAST time (r116) eats every second the box slept
            // since - the r116 display '0,862m' = 862 min = 51,660 s = the overnight sleep exactly.
            // Use the anchor SAMPLED AT THE h260 SEND (same wake window as the client's launch; the
            // remaining send-vs-launch sleep is minutes-at-most while the session is running).
            // No margin: start-above-C never gates the paint; display should land ON the duration
            // (60 s -> '0,001m' in the bar's zero-filled 'N,NNNm' format). THE 'K' SAGA DECODED:
            // K = machine-awake-time - anchor, why no wall/epoch/boot/sync rung ever matched.
            "bootwall" => (PcPostOpenPropertyEmitter.LastSetTimeBootWallSeconds > 0
                              ? PcPostOpenPropertyEmitter.LastSetTimeBootWallSeconds
                              : (DateTime.UtcNow - UnixEpoch).TotalSeconds - Environment.TickCount64 / 1000.0)
                          + PcPostOpenPropertyEmitter.LastSetTimeSyncSeconds,
            "sync" => PcPostOpenPropertyEmitter.SessionUptimeSeconds,
            "boot" => Environment.TickCount64 / 1000.0,
            "filetime" => DateTime.UtcNow.ToFileTimeUtc() / 1e7,
            "epoch_ms" => (DateTime.UtcNow - UnixEpoch).TotalMilliseconds,
            "filetime_ms" => DateTime.UtcNow.ToFileTimeUtc() / 1e4,
            "filetime_ticks" => DateTime.UtcNow.ToFileTimeUtc(),
            _ => (DateTime.UtcNow - UnixEpoch).TotalSeconds,
        };
        // r114e WINDOW-ENTRY MARGIN: open the window slightly in the PAST on the near-now rungs so
        // the receipt instant can never fall before start ("not started yet" paints nothing -
        // r111o law). Costs display precision only (a 60 s sweep shows ~50 s).
        if (clock is "boot" or "sync") now -= WindowEntryMarginSeconds;
        // r114: subtract the calibrated offset (scaled to the domain) so end - client_now ~= duration.
        return now - DurationInClockUnits(EpochOffsetSeconds());
    }

    /// <summary>r114e: how far the boot/sync window start is backdated (see SyncNowSeconds).</summary>
    public const double WindowEntryMarginSeconds = 10.0;

    // ─────────────────────────────────────────────────────────────────────────────
    // r115 PROBE LADDER (clock "ladder") - the PAINT-SEMANTICS BISECTION of the client's cooldown-now.
    // After five rounds the bar-text channel is UNTRUSTED (clipped digits, transcription error, the
    // anchor re-seats per session) - but "does the row PAINT" is a single COMPARISON of client-now C
    // against our end, immune to all display problems. Casts 1-3 also proved start-above-C never
    // gates the paint, so start = 0 always and end alone decides: PAINT set = { backdate < epoch - C }.
    // The Nth cast emits end = epoch_now - LadderBackdates[N]; the LARGEST backdate that still paints
    // bounds K = epoch - C between it and the next larger no-paint probe - no arithmetic against the
    // rendered number at all. Default table bisections the cast 1-3 anchor zone (K ~ 578k..640k).
    // Protocol (runbook r115): SECONDS=60 keeps the scheduled REMOVE clearing the row at 60.2 s, so
    // each cast probes fresh; report the Y/N sequence. Round 2 needs NO rebuild:
    // AOC_CH77_COOLDOWN_LADDER=comma-separated-backdates.
    // ─────────────────────────────────────────────────────────────────────────────

    /// <summary>The r115 probe table (seconds back from epoch-now per successive cast), overridable
    /// via AOC_CH77_COOLDOWN_LADDER ("0,400000,..." - single token, no spaces).</summary>
    public static double[] LadderBackdates()
    {
        string s = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_LADDER, string.Empty);
        if (string.IsNullOrWhiteSpace(s))
            return [0, 400_000, 700_000, 550_000, 625_000, 660_000, 640_000, 630_000];
        string[] parts = s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        double[] table = new double[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            table[i] = double.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture);
        return table;
    }

    private static int _ladderProbeIndex;

    /// <summary>The END the next ladder cast emits (advances once per emission; clamps to the last
    /// table entry so extra casts repeat the finest probe).</summary>
    public static double LadderProbeEnd()
    {
        double[] table = LadderBackdates();
        int i = System.Threading.Interlocked.Increment(ref _ladderProbeIndex) - 1;
        double backdate = table[Math.Clamp(i, 0, table.Length - 1)];
        return (DateTime.UtcNow - UnixEpoch).TotalSeconds - backdate;
    }

    /// <summary>r114: AOC_CH77_COOLDOWN_EPOCH_OFFSET (seconds; CLI arg, env fallback; default 0,
    /// non-positive ignored). RETIRED BY r114d: the "K" it compensated for was the gap between our
    /// own epoch-scaled cooldown doubles and the sync value our ClientSetTime h260 pushes (= session
    /// uptime) - clock "sync" aligns the two directly and the offset stays 0. Kept as a knob for
    /// deliberate epoch-rung diagnostics only.</summary>
    public static double EpochOffsetSeconds()
    {
        string s = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_EPOCH_OFFSET, string.Empty);
        return double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out double v) && v > 0
            ? v
            : 0.0;
    }

    /// <summary>r114c TRUTH LINE: the RESOLVED cooldown knob set (after the full CLI > env > default
    /// precedence) printed once at host startup next to [HOST] CMDLINE:. The r114b cast-2 incident:
    /// the bar showed the UNSHIFTED K because the args never reached the server process (they were set
    /// client-side) - from the wire that is indistinguishable from an unparsed knob; this line makes
    /// both failures loud (and exposes stale env leaks).</summary>
    public static string EffectiveSettingsLine() =>
        "EFFECTIVE COOLDOWN: " +
        $"GENERATIVE={GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_GENERATIVE, true)} " +   // r120: default ON (G2-4)
        $"SECONDS={CooldownSeconds().ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} " +
        $"CLOCK={GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_CLOCK, "world")} " +
        $"KEY={(CooldownKeyPrefersGuid() ? "guid" : "abilityId")} " +
        $"REMOVE={(GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_REMOVE, string.Empty) != "0" ? "scheduled" : "resident")} " +
        $"FROM_CATALOG={(FromCatalogEnabled() ? "ON" : "off")} " +
        $"EPOCH_OFFSET={EpochOffsetSeconds().ToString("F0", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>r111q bracket upper bound: finite, ~1e19 - above EVERY candidate clock magnitude
    /// (epoch-ns 1.796e18 is the largest plausible) yet far from double overflow so end arithmetic
    /// stays exact-to-representable. Display is nonsense (initial = 1e19 units) by design: the
    /// bracket tests ENGAGEMENT, not sweep length.</summary>
    public const double BracketWindowEnd = 1e19;

    /// <summary>r111n CRITICAL FIX: the duration must ride the SAME UNITS as the clock. The r111m
    /// epoch_ms round shipped end = start + 8.0 UNITS = an 8 MILLISECOND cooldown -> instant-clear
    /// was EXPECTED regardless of domain truth -> that round did NOT test the epoch-ms hypothesis.
    /// A .NET-flavored server can equally hand out 100ns TICKS (FDateTime ticks = 1.344e17 in Dec-2026), so
    /// filetime_ticks joins the ladder as the third unsent scale. env unit multipliers:
    /// epoch/boot/filetime x1; epoch_ms/filetime_ms x1000; filetime_ticks x1e7.
    /// r111q bracket mode IGNORES the seconds argument: the window IS the whole candidate domain
    /// ([0, BracketWindowEnd)), engagement test not sweep-length test.
    /// r114e: default clock "boot" is seconds-scale (x1) like sync/epoch - unchanged below.</summary>
    public static double DurationInClockUnits(double durationSeconds)
    {
        string clock = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_CLOCK, "world");   // r119
        return clock switch
        {
            "bracket" => BracketWindowEnd,
            "ladder" => LadderProbeEnd(),   // r115: the seconds arg is the PROBE INDEX stepping
            "epoch_ms" or "filetime_ms" => durationSeconds * 1000.0,
            "filetime_ticks" => durationSeconds * 1e7,
            _ => durationSeconds,
        };
    }

    private static readonly DateTime UnixEpoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>r111o x64dbg instrument: little-endian wire bytes of a sync double, so the operator
    /// can memory-SEARCH the client heap for the replicated element and set a HARDWARE READ
    /// breakpoint on the CooldownSynchronizedEndTime field (the IDA dig proved the consumer reaches
    /// the doubles through AbilityComponent vtable slots 0x648/0x650 whose bodies are resolved at
    /// runtime - the reflection registration tables carry names, class getters and meta only, NO
    /// native pointers, so the comparator cannot be pinned statically). The value + its byte form
    /// ride the marker line: paste-ready search pattern.</summary>
    public static string WireHex(double value)
    {
        Span<byte> b = stackalloc byte[8];
        BitConverter.TryWriteBytes(b, value);
        return Convert.ToHexString(b); // buffer order preserved = exactly the x64dbg search pattern
    }

    /// <summary>Build the per-cast Cooldowns ADD bunch: one element, id = the caller-issued
    /// fresh id, Triggered=1, Charges=1; start/end from SyncNowSeconds (r111k: the synchronized
    /// clock domain - see its doc). A plain reliable bunch on an open actor channel (the
    /// r110/r111f-proven plain form): ch19 = the casting pawn's AbilityComponent (r111h
    /// primary), ch77 = the design-actor control (default).</summary>
    public static byte[] BuildCooldownAddBunch(ulong abilityObjectId, uint serverId, uint randomizer,
        uint elementId, ulong abilityDesignGuid, double syncSecondsNow, double durationUnits, ushort chSeq,
        uint channel = Channel)
    {
        Ue5BitWriter content = new(128);

        Ue5BitWriter element = new(64);
        element.WriteUInt64(abilityDesignGuid);          // AbilityGuid (i64)
        element.WriteBit(1);                             // bCooldownTriggered (native bool = 1 BIT, r111i)
        // r111n: durationUnits is ALREADY in the clock's units (DurationInClockUnits at the call
        // site) - InitialCooldown and SyncEnd ride the same domain as SyncStart or the sweep math
        // is wrong (the r111m 8-ms bug).
        element.WriteUInt32(BitConverter.SingleToUInt32Bits((float)durationUnits)); // InitialCooldown (f32)
        element.WriteUInt64(BitConverter.DoubleToUInt64Bits(syncSecondsNow));        // SyncStart (f64)
        element.WriteUInt64(BitConverter.DoubleToUInt64Bits(syncSecondsNow + durationUnits)); // SyncEnd (f64)
        element.WriteUInt32(1);                          // Charges

        var ops = new List<(uint ElementId, byte[] Bytes)> { (elementId, element.ToArray()) };
        int elementBits = element.BitPosition;
        WriteCooldownsBlock(content, abilityObjectId, serverId, randomizer,
            deletes: [], opsWithBits: ops, elementBits: elementBits);

        byte[] bunch = BuildBunch(channel, chSeq, content.ToArray(), content.BitPosition);
        EmissionProvenance.AddGenerated(RegionFor(channel), content.BitPosition + 49);
        return bunch;
    }

    /// <summary>Ledger region by carrier channel (both carriers are 100% generated law-form).</summary>
    private static string RegionFor(uint channel) =>
        channel == Channel ? EmissionProvenance.Regions.Ch77GameplayActor
                           : EmissionProvenance.Regions.Ch19PawnDelta;

    /// <summary>Build the delayed Cooldowns REMOVE bunch (expiry): NumDeletes=1, NumChanged=0 +
    /// the element id list (resolved through the client's rep-id hash; OnPreReplicatedCooldownRemove).</summary>
    public static byte[] BuildCooldownRemoveBunch(ulong abilityObjectId, uint serverId, uint randomizer,
        IReadOnlyList<uint> elementIds, ushort chSeq, uint channel = Channel)
    {
        Ue5BitWriter content = new(64);
        WriteCooldownsBlock(content, abilityObjectId, serverId, randomizer,
            deletes: elementIds, opsWithBits: [], elementBits: 0);

        byte[] bunch = BuildBunch(channel, chSeq, content.ToArray(), content.BitPosition);
        EmissionProvenance.AddGenerated(RegionFor(channel), content.BitPosition + 49);
        return bunch;
    }

    /// <summary>Block = [0][0][raw-128 guid][stably 1][SIP payload]; payload = one entry
    /// [SI(4,24)][SIP windowBits][window]. Window = [1b][A][0][C deletes][D changed]
    /// + deletes + ops (clone sub_1D43620 order: all four u32s first, then the delete ids,
    /// then the ops).</summary>
    private static void WriteCooldownsBlock(Ue5BitWriter w, ulong abilityObjectId, uint serverId,
        uint randomizer, IReadOnlyList<uint> deletes, IReadOnlyList<(uint ElementId, byte[] Bytes)> opsWithBits,
        int elementBits)
    {
        Ue5BitWriter window = new(128);
        window.WriteBit(1);                              // the leading window bit (r111f live-proven)
        window.WriteUInt32(WindowAllocCount);            // A - Max/alloc (advisory)
        window.WriteUInt32(0);                           // B - "Received [A/B]" second field
        window.WriteUInt32((uint)deletes.Count);         // C - NumDeletes
        window.WriteUInt32((uint)opsWithBits.Count);     // D - NumChanged
        foreach (uint id in deletes)
        {
            window.WriteUInt32(id);
        }
        foreach ((uint id, byte[] bytes) in opsWithBits)
        {
            window.WriteUInt32(id);
            for (int i = 0; i < elementBits; i++)
            {
                window.WriteBit((bytes[i >> 3] >> (i & 7)) & 1);
            }
        }

        Ue5BitWriter payload = new(256);
        payload.WriteSerializeInt(CooldownsOrdinal, OrdinalBound);
        payload.WriteSip((ulong)window.BitPosition);
        for (int i = 0; i < window.BitPosition; i++)
        {
            payload.WriteBit((window.RawBytes[i >> 3] >> (i & 7)) & 1);
        }

        w.WriteBit(0);                                   // bHasRepLayout = 0 -> property stream
        w.WriteBit(0);                                   // bIsActor = 0
        w.WriteUInt32((uint)(abilityObjectId & 0xFFFFFFFF));   // raw-128 guid (sub_141E960 form)
        w.WriteUInt32((uint)(abilityObjectId >> 32));
        w.WriteUInt32(serverId);
        w.WriteUInt32(randomizer);
        w.WriteBit(1);                                   // bStablyNamed = 1 (closer-registered)
        w.WriteSip((ulong)payload.BitPosition);
        for (int i = 0; i < payload.BitPosition; i++)
        {
            w.WriteBit((payload.RawBytes[i >> 3] >> (i & 7)) & 1);
        }
    }

    /// <summary>A PLAIN reliable bunch on an open actor channel (the r111f/r110b-live-proven
    /// shape - ch19 and ch77 use the identical header form).</summary>
    private static byte[] BuildBunch(uint channel, ushort chSeq, byte[] frag, int bits)
    {
        EmitContext context = new()
        {
            Channel = channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsControl = false,
            BOpen = false,
            BClose = false,
            IsPartial = false,
            PartialInitial = false,
            PartialCustomExportsFinal = false,
            PartialFinal = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = false,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new((bits + 7) / 8 + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        EmissionProvenance.AddGenerated(RegionFor(channel), writer.BitPosition);
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((frag[i >> 3] >> (i & 7)) & 1);
        }
        return writer.ToArray();
    }
}
