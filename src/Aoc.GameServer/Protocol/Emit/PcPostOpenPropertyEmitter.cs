using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// The PC post-open command bunches (2026-10-12, rounds 35-36): the [0][1] field-stream
    /// entries the genuine server replicates on ch3 right after the open window. IDA + the
    /// capture solver (round 36, TmpPcFieldReaderSolve) pinned the grammar: each [0][1]
    /// block payload = ONE field entry [handle][NumPayloadBits][value bits]; the handle =
    /// the client's EARLY-STOP bounded read (sub_14F5520, Max ~= the class-chain total, all
    /// genuine handles exactly 10 bits), and the block's SIP consumes the WRITE's bit 0 -
    /// so the emitter writes <c>handle << 1</c> in the full-2048 form and the client
    /// reads the handle back shifted right (the live-proven possession: write 90 -> the
    /// client reads 45 = ClientRestart; the genuine chSeq-956 window: write 106 -> 53).
    /// The value = [NumPayloadBits window]: for a guid param, [1][128-bit guid] = 129 bits.
    /// </summary>
    public static class PcPostOpenPropertyEmitter
    {
        // Wire handle of the HUD-setup RPC in the client's field space (the genuine
        // chSeq-956 [0][1] entry decoded: h=53, len=129, [1][128-bit BP_AOCHUD_C guid]).
        // Written as 53<<1 = 106: the client's early-stop read reconstructs 53.
        private const uint HudSetupRpcHandle = 53;

        // Wire handle of PC.PlayerState — THE TRUE INDEX (r45, the v45 field-space dump):
        // the segment-list chain = the CLASS HIERARCHY (child.start = parent.start +
        // parent.count): AActor [0,13) -> AController [13,17) -> APlayerController [17,98)
        // (live-verified: ClientRestart=45, ClientSetHUD=53) -> AAoCPlayerController -> the
        // BP class [1025,1031), so the handle-read Max = 1032. AController's two props =
        // PlayerState (h13) and Pawn (h14) in declaration order (PcSchema's SDK-derived
        // list, 1-based 14/15 == wire 0-based 13/14); the UFunctions ClientSetLocation(15)
        // and ClientSetRotation(16) complete the node (the v45 map, Debugging/output/
        // v45_field_space_map.txt). THE R46 LIVE LAW (h13 = the TRUE index, and it STILL
        // killed the connection): the [0][1] delta path is RPC-ONLY. The gate's disasm
        // (@0x3F2FCB1: mov rax,[entry+8]; mov ecx,[rax+10h]; shr rcx,14h; test cl,1)
        // rejects ANY FProperty entry whose *(DWORD)(FProperty+0x10) lacks bit 0x100000
        // — and EVERY property we have touched fails it (h13 AND h14 both died with
        // "Invalid replicated field"; the genuine's post-open ch3 writes are 100%
        // UFunctions — it never writes properties this way). PROPERTY VALUES RIDE THE
        // ROOT BLOB ONLY (the r41 PreInit ordinal-chain initial state). The handle
        // constant stays TRUE for the Phase-A root-blob work; the bunch is gated OFF
        // (AOC_SEND_PS_LINK) until then. Written as 13<<1 = 26 (bit0 = 0, so the shared
        // SIP(155) envelope still holds).
        private const uint PlayerStateHandle = 13;

        // FRepLayout property-count bound for the 11-bit structural write (the live-proven
        // possession form; the block SIP consumes bit 0, the client reads the rest).
        private const uint PcMaxHandle = 2048;

        /// <summary>
        /// Build the HUD-setup RPC content (no bunch header) — the genuine chSeq-956 [0][1]
        /// entry verbatim: [0][1]+SIP(155) + [handle 53 via the 53<<1 write][SIP(129)]
        /// + [1][the 128-bit BP_AOCHUD_C class guid]. The client's field reader resolves the
        /// handle to the HUD-creation client RPC and the guid to the class our HUD exports
        /// bunch registered (HudClassObj, ServerId 0, Randomizer 0 — the export-registered form).
        /// </summary>
        public static (byte[] Content, int BitCount) BuildHudSetupRpcContent()
        {
            FIntrepidNetworkGUID hudClassGuid = new()
            {
                ObjectId = SpawnEmitters.HudClassObj,
                ServerId = 0,
                Randomizer = 0,
            };

            Ue5BitWriter w = new(64);

            // The live-proven 17-bit structural envelope (shared with the possession; its
            // trailing bits + the handle write's bit 0 form the block SIP's last chunk).
            foreach (char c in PossessionEmitter.V3PropertyHeaderBits)
            {
                w.WriteBit(c == '1' ? 1 : 0);
            }

            // The handle write: 53<<1 = 106 — the block SIP consumes bit 0 and the client's
            // early-stop read reconstructs 53 (the genuine 956 bits, mechanically verified).
            w.WriteSerializeIntFull(HudSetupRpcHandle << 1, PcMaxHandle);
            w.WriteSip(129);            // NumPayloadBits: 1 export bit + 128-bit GUID
            w.WriteBit(1);              // export flag (the possession-verified form)
            IntrepidNetGuid.Write(w, hudClassGuid);

            return (w.ToArray(), w.BitPosition);
        }

        /// <summary>
        /// Build the full ch3 HUD-setup RPC bunch: a delta (non-open, reliable) header
        /// wrapping the content. MUST follow the BP_AOCHUD class exports bunch on ch3
        /// (the guid parameter resolves through the export registration) and every lower
        /// ch3 sequence (the client drops out-of-order reliable bunches).
        /// </summary>
        // ─────────────────────────────────────────────────────────────────────────────
        // PHASE D (2026-10-12): the genuine's LOGIN-RESPONSE cluster — the ch3 [0][1] RPC
        // bunches the real server sends right after the open, decoded bit-exact from the
        // capture (TmpPhaseDResponsesDecode -> Debugging/output/phased_responses_decode.txt;
        // every block walks CLEAN under the solved ch3 Max window 773..1040):
        //   chSeq 958: ClientVoiceHandshakeComplete (h70, len 0) + ClientEnableNetworkVoice
        //              (h27, len 1, value 0) + ClientUpdateMultipleLevelsStreamingStatus
        //              Compressed (h69, len 3449 — the genuine's streaming-status blob
        //              verbatim; the top environment-activation candidate)
        //   chSeq 959: ClientSetTime (h260, len 130 — the genuine's world-clock value)
        //   chSeq 992: ClientRestart (h45, len 129 = [flag 1][the PAWN guid]; the genuine's
        //              value decodes to 0x9DCCA2/60/1860730596 = the session-family pawn)
        //              + ClientSetCameraMode (h50, len 18, the genuine's value verbatim)
        // THE BLOCK FORM (verified against ALL six genuine blocks: 18/19/3475/156/155/36
        // payload bits exactly): [0][1] + the block SIP whose FINAL chunk's LAST bit is
        // SHARED with the handle write's bit 0 (h<<1 so the shared bit = 0; V = 10 handle
        // bits + the len-SIP chunks + len). NO phase-in RPC exists anywhere in the capture
        // (ch4 is SILENT post-open; the client self-completes the phase-in once the
        // server's data arrives — the r48 live run showed it waiting at
        // ServerClientIsReadyToPhaseIn with no server traffic to consume).
        // ─────────────────────────────────────────────────────────────────────────────

        private const uint VoiceHandshakeHandle = 70;       // ClientVoiceHandshakeComplete
        private const uint EnableNetworkVoiceHandle = 27;   // ClientEnableNetworkVoice
        private const uint SetTimeHandle = 260;             // ClientSetTime
        private const uint ClientRestartHandle = 45;        // ClientRestart
        private const uint SetCameraModeHandle = 50;        // ClientSetCameraMode

        private const int SetTimeBits = 130;

        // r63 G1b: SetTimeHex DELETED - ClientSetTime is generative now (BuildSetTimeContent).
        // r103: SetCameraModeHex DELETED - the camera ships as the decomposed law-form below.
        private const int SetCameraModeBits = 18;

        /// <summary>The Default camera mode's compact-FName wire field (17 bits, v81c/v81d-verified
        /// to resolve in-client to FName index 759 = "Default"; index->field composition = the
        /// banked IntrepidNet compact-FName-codec IDA sub-job).</summary>
        internal const ulong CameraDefaultModeWireField = 1331;

        /// <summary>r103: the ClientSetCameraMode value region = [1b has][17b compact FName].</summary>
        internal static void WriteCameraModeValue(Ue5BitWriter x)
        {
            x.WriteBit(1);                                // the FName param presence bit (v81d SIMP at pos 1)
            x.WriteBits(CameraDefaultModeWireField, 17);  // the compact FName field ("Default")
        }


        /// <summary>
        /// Write one [0][1] delta block carrying a single RPC entry: the shared-SIP envelope
        /// + [handle via the h<<1 write][SIP(len)][value bits]. The block SIP's final
        /// chunk shares its last bit with the handle write's bit 0 (the r36 bit-sharing law).
        /// </summary>
        internal static void WriteRpcBlock(Ue5BitWriter w, uint handle, Action<Ue5BitWriter>? writeValue, int valueBits)
        {
            // The block's payload = the 10-bit handle read + the len SIP + the value.
            int lenSipBits = valueBits >= 128 ? 16 : 8;
            int blockBits = 10 + lenSipBits + valueBits;

            w.WriteBit(0);   // bHasRepLayout = 0 (the [0][1] delta-block tags)
            w.WriteBit(1);   // bIsActor = 1
            if (blockBits < 128)
            {
                // single chunk: cont(0) + 6 value bits written; the handle's bit0 = the 7th value bit (0 for V < 64)
                w.WriteBits((uint)((blockBits & 0x3F) << 1), 7);
            }
            else
            {
                w.WriteBits((uint)(((blockBits & 0x7F) << 1) | 1), 8);       // chunk1 (cont = 1)
                w.WriteBits((uint)(((blockBits >> 7) & 0x3F) << 1), 7);      // the last chunk: cont(0) + 6 of its 7 value bits
            }
            w.WriteSerializeIntFull(handle << 1, PcMaxHandle);          // bit0 = the shared bit; the client reads h
            w.WriteSip((ulong)valueBits);
            writeValue?.Invoke(w);
        }

        /// <summary>Bunch 1 (the genuine chSeq-958 shape): the value-less voice grammar pair
        /// (h70 handshake + h27 enable=false). G5 (2026-11-21): the h69 streaming-status push is
        /// DELETED - its value was the CAPTURE session's streaming-REGION state (shift-1-packed
        /// level paths, r73 inspection; the compressed codec never closed), retired live-proven
        /// by the r73/r74 A/B and now removed with the blob. The oracle keeps the bytes for the
        /// decode tests.</summary>
        public static (byte[] Content, int BitCount) BuildVoiceAndStatusContent()
        {
            Ue5BitWriter w = new(512);
            WriteRpcBlock(w, VoiceHandshakeHandle, null, 0);
            WriteRpcBlock(w, EnableNetworkVoiceHandle, x => x.WriteBit(0), 1);
            return (w.ToArray(), w.BitPosition);
        }

        // ── ClientSetTime: GENERATIVE (r63 G1b) ────────────────────────────────────
        // The value grammar decoded from the SDK signature (GameSystemsPlugin_classes.hpp
        // :15066 - ClientSetTime(double NewGameTime, double NewSynchronizedTime)) plus the
        // fixture: two FFloatProperty-net doubles, each carrying its 1-bit raw-value flag:
        //   [bit 1][f64 NewGameTime][bit 1][f64 NewSynchronizedTime] = 130 bits exactly.
        // The captured fixture decodes clean at this layout - game=174,944,068.06996086,
        // sync=15,061,647.01444424 - which is what pinned it.
        // r119 ONE-CLOCK LAW (supersedes 'sync = session uptime, game = uptime x 6'): ALL 8 genuine
        // h260 pushes in replay_data.bin fit sync = server-world-uptime seconds (~15.06e6, rate 1.0)
        // and game = 9.0 x sync + 39,389,244.94, re-pushed every EXACTLY 120 s; the same sync domain
        // is replicated in ch6 ord 23 (15,055,990.515) and embedded in the gameplay StatInt32InstRep
        // stamps (15,061,647.568). We now ride World.SharedWorldClock at that scale EVERYWHERE
        // (h260 x2, ch6 ord23, the CooldownInst doubles) so end - clientNow == duration by
        // construction - see World/SharedWorldClock.cs for the full excavation.

        private static readonly System.Diagnostics.Stopwatch _sessionClock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>The session world clock (r99, P5-i5): the same uptime seconds ClientSetTime
        /// sends in its sync domain; the ch6 GameState ReplicatedWorldTimeSecondsDouble head
        /// entry (GameStateRootBlockEmitter) reads this so the two clock deliveries agree.</summary>
        public static double SessionUptimeSeconds => _sessionClock.Elapsed.TotalSeconds;

        /// <summary>The UWorldService config GameTimeScalar (repo-root AGENTS.md: game time
        /// passes 6x faster).</summary>
        public const double GameTimeScalar = 6.0;

        /// <summary>r116: the sync double ACTUALLY pushed in ClientSetTime h260 at login (0 until the
        /// first push). THE r115 LADDER FOUND THE CLIENT'S COOLDOWN COMPARATOR CLOCK: 8 backdate
        /// probes put client-now at 1,795,915,0xx-1,795,915,1xx FROZEN for the whole session =
        /// MACHINE BOOT WALL TIME + this pushed sync value (boot wall = UtcNow - TickCount64 on the
        /// shared box; the r113-r114 'K' 578-640k cluster = machine uptime - this anchor, growing only
        /// while the box stays awake - the 4.63h/11h K growth was sleep). GameplayCooldownReplyEmitter
        /// clock 'bootwall' reproduces it server-side: (UtcNow - TickCount64/1000) + this value.</summary>
        public static double LastSetTimeSyncSeconds { get; private set; }

        /// <summary>r117: machine boot wall-time (UtcNow - TickCount64/1000) SAMPLED AT THE h260 PUSH.
        /// THE r116 LIVE RUN SHARPENED THE LAW: the client freezes wall-QPC at ITS OWN start moment
        /// (process launch ~= this login push), and the cast-time sampling r116 used ate all sleep
        /// since boot - the display read '0,862m' = 862 MINUTES (the bar prints zero-filled 'N,NNNm')
        /// = exactly the 14h21m the box slept between client launch and cast. Same-moment sampling
        /// (send vs launch differ by minutes of awake wall-clock only) cancels the term: a 60 s
        /// cooldown then reads '0,001m' and clears at 60 s.</summary>
        public static double LastSetTimeBootWallSeconds { get; private set; }

        /// <summary>r118: seconds between periodic ClientSetTime re-pushes after world entry
        /// (AOC_SETTIME_PUSH_SECONDS). THE GENUINE PUSHES h260 REPEATEDLY - the fixture's 8 pushes
        /// are 120.0 s apart EXACTLY (r119: pkts 23/5128/8807/12400/15994/19587/23179/26773), so the
        /// DEFAULT is now the genuine 120 (r118's guessed 10 superseded; 0 = off, a positive int
        /// overrides). Re-anchor: every BuildSetTimeContent call re-records LastSetTime*; hook:
        /// NativeConnectSequencer post-spawn keepalive pump.</summary>
        public static int PushIntervalSeconds()
        {
            string s = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SETTIME_PUSH_SECONDS, string.Empty);
            return int.TryParse(s, out int v)
                ? (v > 0 ? v : 0)
                : World.SharedWorldClock.PushPeriodSecondsGenuine;
        }

        /// <summary>Bunch 2 (the genuine chSeq-959 shape): ClientSetTime - built from our
        /// session clock, zero captured bytes.</summary>
        public static (byte[] Content, int BitCount) BuildSetTimeContent()
        {
            // r119 ONE-CLOCK LAW: the genuine domains (world-uptime sync, game = 9 x sync + offset).
            double syncSeconds = World.SharedWorldClock.SyncNowSeconds();
            LastSetTimeSyncSeconds = syncSeconds;   // r116 A/B anchor (legacy bootwall rung reads it)
            LastSetTimeBootWallSeconds = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds
                                         - (double)Environment.TickCount64 / 1000.0;   // r117: same-moment anchor
            double gameSeconds = World.SharedWorldClock.GameSecondsFromSync(syncSeconds);   // r122c: SAME sample - paired law
            Ue5BitWriter w = new(64);
            WriteRpcBlock(w, SetTimeHandle, x =>
            {
                x.WriteBit(1);   // raw (unquantized) double
                x.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(gameSeconds)));
                x.WriteBit(1);
                x.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(syncSeconds)));
            }, SetTimeBits);
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3LoginConstants, SetTimeBits);
            return (w.ToArray(), w.BitPosition);
        }

        /// <summary>Bunch 3 (the genuine chSeq-992 shape): ClientRestart ([1][the pawn guid]) +
        /// ClientSetCameraMode (the genuine's value verbatim).</summary>
        public static (byte[] Content, int BitCount) BuildRestartCameraContent(SpawnProfile profile, PlayerNetGuidBlock block)
        {
            FIntrepidNetworkGUID pawnGuid = new()
            {
                ObjectId = block.Pawn,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.Pawn),
            };
            Ue5BitWriter w = new(128);
            WriteRpcBlock(w, ClientRestartHandle, x =>
            {
                x.WriteBit(1);                        // the export flag (the ClientSetHUD-proven form)
                IntrepidNetGuid.Write(x, pawnGuid);   // the 128-bit pawn guid
            }, 129);
            WriteRpcBlock(w, SetCameraModeHandle, WriteCameraModeValue, SetCameraModeBits);
            // r103 LAW-FORM (v81d-narrated + v81c/v81d RPCRET double-pinned): the value region is
            // [1b param-has][17b compact-FName field] - the SIMP line read at pos 1 with tot 18
            // (width straight from the trace) and RPCRET p0 = 759 = the in-memory FName "Default"
            // in BOTH instrument runs. The 759 -> 1331 index composition is IntrepidNet's compact
            // FName codec (the r63/r73 dictionary hunt stayed offline-blocked: sparse dictionary,
            // no entry at 665/1331/2663; sub_1637EE0 was FField::GetFName, not the unpacker) - the
            // composition rule is a banked IDA sub-job for FULL semantic closure. We encode the
            // mode CONSTANT Default on the narrated frame - bit-identical to the captured 0x0A67
            // window (identity test + the r45-era golden test LoginResponse_RestartCamera_...).
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch3LoginConstants, SetCameraModeBits);
            return (w.ToArray(), w.BitPosition);
        }

        /// <summary>The ch3 reliable delta-bunch envelope (the same form as the live-proven
        /// HUD RPC bunch) around arbitrary content.</summary>
        public static byte[] BuildDeltaRpcBunch(SpawnProfile profile, ushort chSeq, byte[] content, int contentBits)
        {
            uint bits = (uint)contentBits;
            EmitContext context = new()
            {
                Channel = profile.PcChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ExplicitHasPme = false,
                HasPmeValue = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,     // Actor
            };

            Ue5BitWriter writer = new(content.Length + 32);
            ActorBuilder.WriteBunchHeader(writer, context, bits);
            for (int i = 0; i < contentBits; i++)
            {
                int bit = (content[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>Build the full ch3 login-response bunch set (Phase D), riding ch3 at
        /// baseSeq..+2: (1) the voice pair, (2) ClientSetTime, (3) ClientRestart +
        /// ClientSetCameraMode. The caller places baseSeq after every lower sequence.</summary>
        public static (byte[] Bunch, ushort Seq, string Label)[] BuildLoginResponseBunches(SpawnProfile profile, PlayerNetGuidBlock block, ushort baseSeq)
        {
            (byte[] Content, int BitCount) c1 = BuildVoiceAndStatusContent();
            (byte[] Content, int BitCount) c2 = BuildSetTimeContent();
            (byte[] Content, int BitCount) c3 = BuildRestartCameraContent(profile, block);

            (byte[], ushort, string) At(int n, (byte[] Content, int BitCount) c, string label) =>
                (BuildDeltaRpcBunch(profile, (ushort)((baseSeq + n) & 0x3FF), c.Content, c.BitCount), (ushort)((baseSeq + n) & 0x3FF), label);

            return
            [
                At(0, c1, "voice RPCs (h70/h27)"),
                At(1, c2, "ClientSetTime (h260)"),
                At(2, c3, "ClientRestart+ClientSetCameraMode (h45/h50)"),
            ];
        }

        // ── W10 (2026-12-13): THE RACE-REPAINT RPC PROBE (AOC_W10_RACE_RPC, default OFF) ──────
        // AAoCPlayerController::ServerSetRace(ECharacterRace) = field-cache handle 902 - read
        // from the v45 RUNTIME field-space dump (Debugging/output/v45_field_space_map.txt,
        // node start=98 = the AAoCPlayerController segment; same node: ServerSetAppearancePreset
        // =848, ServerSetGender=867; ABaseCharacter::ServerSetGender=180 at node start=84).
        // THE CONSUMER CHAIN (IDA dba19ff0, W7f/W10): the exec wrapper sub_6C490C0 calls the
        // pawn-level SetRace (sub_6B61A30, writes the BCI byte) then the COMPONENT SetRace
        // (sub_5FFC8F0) - whose gate sub_56F0EC0 accepts roles {1,2,0} and our live sessions log
        // the pawn at Role:1 = PASSES -> mirror @0x782/0x783 written + repaint sub_5FE9BB0 =
        // keyBuilder @0x4E0 preset -> map slot by the NEW mirror -> body re-resolve. The genuine
        // race-change flow uses exactly this RPC (W7f). THE OPEN QUESTION this probe answers:
        // whether the client EXECUTES a delivered Server* RPC or re-sends it (UHT direction
        // check) - semantics pre-declared in the run card. Value = the ECharacterRace underlying
        // u8 (FEnumProperty SerializeItem): Kaelar=0, Vaelune=1, Vek=2, Renkai=3, Empyrean=4,
        // Pyrai=5, Dunir=6, Nikua=7, Tulnar=8.
        private const uint ServerSetRaceHandle = 902;

        /// <summary>W10 probe statics (host-parsed; null = OFF). AOC_W10_RACE_RPC: the enum
        /// VALUE to deliver (e.g. 2 = Vek).</summary>
        public static byte? W10RaceRpc;

        /// <summary>W10: one [0][1] RPC block = ServerSetRace (h902), 8-bit enum value.</summary>
        public static (byte[] Content, int BitCount) BuildRaceRpcContent(byte raceValue)
        {
            Ue5BitWriter w = new(64);
            WriteRpcBlock(w, ServerSetRaceHandle, x => x.WriteBits(raceValue, 8), 8);
            return (w.ToArray(), w.BitPosition);
        }

        /// <summary>W10: the reliable ch3 delta bunch carrying the ServerSetRace probe.</summary>
        public static byte[] BuildRaceRpcBunch(SpawnProfile profile, ushort chSeq)
        {
            (byte[] content, int bits) = BuildRaceRpcContent(W10RaceRpc!.Value);
            return BuildDeltaRpcBunch(profile, chSeq, content, bits);
        }

        public static byte[] BuildHudSetupRpcBunch(SpawnProfile profile, ushort chSeq)
        {
            (byte[] content, int bitCount) = BuildHudSetupRpcContent();
            uint contentBits = (uint)bitCount;

            EmitContext context = new()
            {
                Channel = profile.PcChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ExplicitHasPme = false,
                HasPmeValue = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,     // Actor
            };

            Ue5BitWriter writer = new(content.Length + 32);
            ActorBuilder.WriteBunchHeader(writer, context, contentBits);
            for (int i = 0; i < contentBits; i++)
            {
                int bit = (content[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// Build the PlayerState-link content (no bunch header) — the r41 root-decode
        /// payload delivered via the proven delta-block field grammar instead of the root
        /// blob: [0][1]+SIP(155) + [handle 13 via the 13<<1 write][SIP(129)]
        /// + [1][the 128-bit PlayerState guid]. The genuine open sets PC.PlayerState in
        /// the root's initial state (the 128-bit ref at root-payload bits 71..198, obj =
        /// PC-2, the session PS); our 9-bit root can't carry it, so this post-open [0][1]
        /// write is the delta equivalent. The guid MUST match the ch5 PS open's SNA
        /// registration exactly (ObjectId = block.PlayerState, ServerId = profile.ServerId,
        /// Randomizer = RandomHash — the same minting as BuildPlayerStateSpawn).
        /// </summary>
        public static (byte[] Content, int BitCount) BuildPsLinkContent(PlayerNetGuidBlock block, SpawnProfile profile)
        {
            FIntrepidNetworkGUID psGuid = new()
            {
                ObjectId = block.PlayerState,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.PlayerState),
            };

            Ue5BitWriter w = new(64);

            // The shared structural envelope — bit-identical in length to the possession and
            // HUD forms: the handle write's bit 0 is 0 (28 = 0b11100), so the block SIP stays
            // SIP(155) = 10 handle bits + the 16-bit len SIP + the 129-bit value.
            foreach (char c in PossessionEmitter.V3PropertyHeaderBits)
            {
                w.WriteBit(c == '1' ? 1 : 0);
            }

            // The handle write: 13<<1 = 26 (bit0 = 0, keeping the shared SIP(155) envelope)
            // — the block SIP consumes bit 0 and the client's early-stop read reconstructs
            // 13 (the r36 handle rule; the r43/r44 14<<1 write resolved h14 = PAWN, whose
            // FProperty lacks CPF_Net — the connection-killing gate, retired r45).
            w.WriteSerializeIntFull(PlayerStateHandle << 1, PcMaxHandle);
            w.WriteSip(129);            // NumPayloadBits: 1 flag bit + 128-bit GUID
            w.WriteBit(1);              // the object-ref flag (the RPC-param-proven form)
            IntrepidNetGuid.Write(w, psGuid);

            return (w.ToArray(), w.BitPosition);
        }

        /// <summary>
        /// Build the full ch3 PlayerState-link bunch: a delta (non-open, reliable) header
        /// wrapping the content. MUST follow the ch5 PlayerState open pair on the wire
        /// route (the guid resolves through the PS open's registration) and every lower
        /// ch3 sequence (the client drops out-of-order reliable bunches).
        /// </summary>
        public static byte[] BuildPsLinkBunch(SpawnProfile profile, PlayerNetGuidBlock block, ushort chSeq)
        {
            (byte[] content, int bitCount) = BuildPsLinkContent(block, profile);
            uint contentBits = (uint)bitCount;

            EmitContext context = new()
            {
                Channel = profile.PcChannel,
                ChSequence = chSeq,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ExplicitHasPme = false,
                HasPmeValue = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,     // Actor
            };

            Ue5BitWriter writer = new(content.Length + 32);
            ActorBuilder.WriteBunchHeader(writer, context, contentBits);
            for (int i = 0; i < contentBits; i++)
            {
                int bit = (content[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }
    }
}
