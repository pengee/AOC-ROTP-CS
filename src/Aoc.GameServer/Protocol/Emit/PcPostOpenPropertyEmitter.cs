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
        private const uint StreamingStatusHandle = 69;      // ClientUpdateMultipleLevelsStreamingStatusCompressed
        private const uint SetTimeHandle = 260;             // ClientSetTime
        private const uint ClientRestartHandle = 45;        // ClientRestart
        private const uint SetCameraModeHandle = 50;        // ClientSetCameraMode

        // The genuine's verbatim value bits (phased_d1_constants.txt). r73 INSPECTION: the blob is
        // a shift-1-packed-ASCII list of the CAPTURED world's streaming-object/level paths
        // ("Game/...NodeWorld...Platforms..." + delimiters) trailed by a per-entry state table -
        // i.e. the real server's streaming-REGION state, not a session-independent constant. The
        // full compressed-codec decode did not close; the honest fresh-session state is "nothing
        // streamed by the server" -> retire-gate AOC_SEND_H69_STATUS (P2, live A/B decides).
        private const string StreamingStatusHex = "5B031A0400004A030000181500023E11033A07000000580100000002705E8EC2DACA5E8A9CAC5E9CDEC8CAE65E9CDEC8CAE6BE9AC2E6E8CAE4BEA6EAC4D8CAECCAD8E65E98C2DCC8E6C6C2E0CABEA0D8C2E8CCDEE4DAE65E98C2F2DEEAE8BE8CD8C2E8BE888CBE88BE6064BE88CAE6CAE4E890D2CED0D8BE5A68686A667072666A66666A6E646472666C6066BE60BE6268BE5A68686A6472666C6672726266627068626A6264BE62BE6000FEFFFFFF03000000020000000000000000000000FEA4C2C690EA96C2CAD8C266BE685E9C66BEACD2D8D8C2CECA5E98BED2DCE6E8C2DCBE96C2CABE9C66BEA6DAD2E8D0F26672606E726A726460686A6068686462BE64BE6068706E626C70686E667270686E62646CBE602AA7C6D2CADCE8D2CCD2C6BEBEA8F2E0CA5EA6C6D29CA8BE98926A626A726E726672686E686262726872646A666A6262000000020000000000000000000000020000620E0F0F5F0E0F0F0F0F0FB532750E0F4300D0366F0E0F456E0E5F0E0F5D0E0FF980F3F1F1F1310F490E5B405490AE0F0FA321001A00440092008E008801800196015800FC0032002E012403BC01620128015A010000001200";
        private const int StreamingStatusBits = 3449;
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

        /// <summary>The captured-value debt this emitter ships per login (the r63
        /// ConversionLedger measurement point). SetTime (130b) converted at r63 G1b;
        /// the camera FName (18b) converted at r103 (decomposed law-form, bit-identical).
        /// Remaining listed: h69 (3,449 - compressed TArray&lt;uint8&gt; codec, SDK-pinned r63)
        /// behind the retired-by-default AOC_SEND_H69_STATUS gate, until G5 field deletion.</summary>
        internal static long CapturedValueBitsTotal => StreamingStatusBits;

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

        private static void WriteHexValue(Ue5BitWriter w, string hex, int valueBits)
        {
            byte[] bytes = Convert.FromHexString(hex);
            for (int i = 0; i < valueBits; i++)
            {
                w.WriteBit((bytes[i >> 3] >> (i & 7)) & 1);
            }
        }

        /// <summary>Bunch 1 (the genuine chSeq-958 shape): the voice pair + the streaming-status
        /// push. <paramref name="sendStreamingStatus"/>=false is the P2 RETIRE A/B (gate
        /// AOC_SEND_H69_STATUS, r73): the h69 value is the genuine's streaming-REGION list -
        /// decoded inspection (r73) shows shift-1-packed ASCII level/streaming-object paths of the
        /// captured world ("Game/...NodeWorld...Platforms...") + a per-entry state table; the full
        /// compressed-codec decode did NOT close (and the region list is capture-session map state
        /// we cannot honestly regenerate) - the plan's decided fallback: retire behind the gate and
        /// A/B one live run (the blob predates the r49 in-world milestone; the voice pair stays -
        /// value-less grammar RPCs).</summary>
        public static (byte[] Content, int BitCount) BuildVoiceAndStatusContent(bool sendStreamingStatus = true)
        {
            Ue5BitWriter w = new(512);
            WriteRpcBlock(w, VoiceHandshakeHandle, null, 0);
            WriteRpcBlock(w, EnableNetworkVoiceHandle, x => x.WriteBit(0), 1);
            if (sendStreamingStatus)
            {
                WriteRpcBlock(w, StreamingStatusHandle, x => WriteHexValue(x, StreamingStatusHex, StreamingStatusBits), StreamingStatusBits);
                // The provenance metric v2: the streaming-status VALUE = captured bits (the
                // envelope + the voice pair values are writer-built). G1b converts it
                // (decode-or-retire, docs/plans/PLAN - Generative Emission Conversion.md).
                EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch3LoginConstants, StreamingStatusBits);
            }
            return (w.ToArray(), w.BitPosition);
        }

        // ── ClientSetTime: GENERATIVE (r63 G1b) ────────────────────────────────────
        // The value grammar decoded from the SDK signature (GameSystemsPlugin_classes.hpp
        // :15066 - ClientSetTime(double NewGameTime, double NewSynchronizedTime)) plus the
        // fixture: two FFloatProperty-net doubles, each carrying its 1-bit raw-value flag:
        //   [bit 1][f64 NewGameTime][bit 1][f64 NewSynchronizedTime] = 130 bits exactly.
        // The captured fixture decodes clean at this layout - game=174,944,068.06996086,
        // sync=15,061,647.01444424 - which is what pinned it. Our server's own state:
        // sync = session uptime seconds; game = uptime x GameTimeScalar. The client reads
        // these only for the world clock / day-night modulo (no prior value exists at
        // login to conflict with).

        private static readonly System.Diagnostics.Stopwatch _sessionClock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>The session world clock (r99, P5-i5): the same uptime seconds ClientSetTime
        /// sends in its sync domain; the ch6 GameState ReplicatedWorldTimeSecondsDouble head
        /// entry (GameStateRootBlockEmitter) reads this so the two clock deliveries agree.</summary>
        public static double SessionUptimeSeconds => _sessionClock.Elapsed.TotalSeconds;

        /// <summary>The UWorldService config GameTimeScalar (repo-root AGENTS.md: game time
        /// passes 6x faster).</summary>
        public const double GameTimeScalar = 6.0;

        /// <summary>Bunch 2 (the genuine chSeq-959 shape): ClientSetTime - built from our
        /// session clock, zero captured bytes.</summary>
        public static (byte[] Content, int BitCount) BuildSetTimeContent()
        {
            double syncSeconds = _sessionClock.Elapsed.TotalSeconds;
            double gameSeconds = syncSeconds * GameTimeScalar;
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
        /// baseSeq..+2: (1) voice + streaming status, (2) ClientSetTime, (3) ClientRestart +
        /// ClientSetCameraMode. The caller places baseSeq after every lower sequence.</summary>
        public static (byte[] Bunch, ushort Seq, string Label)[] BuildLoginResponseBunches(SpawnProfile profile, PlayerNetGuidBlock block, ushort baseSeq,
            bool sendStreamingStatus = true)
        {
            (byte[] Content, int BitCount) c1 = BuildVoiceAndStatusContent(sendStreamingStatus);
            (byte[] Content, int BitCount) c2 = BuildSetTimeContent();
            (byte[] Content, int BitCount) c3 = BuildRestartCameraContent(profile, block);

            (byte[], ushort, string) At(int n, (byte[] Content, int BitCount) c, string label) =>
                (BuildDeltaRpcBunch(profile, (ushort)((baseSeq + n) & 0x3FF), c.Content, c.BitCount), (ushort)((baseSeq + n) & 0x3FF), label);

            return
            [
                At(0, c1, "voice+streaming-status RPCs (h70/h27/h69)"),
                At(1, c2, "ClientSetTime (h260)"),
                At(2, c3, "ClientRestart+ClientSetCameraMode (h45/h50)"),
            ];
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
