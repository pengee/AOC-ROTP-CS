using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// Live-run RPC hunt (2026-08-25): ground the ordinal→wire-handle rule for
    /// AAoCPlayerController RPCs from ONE live client run, then answer the possession
    /// handshake.
    ///
    /// Grounded ordinals (.rdata FClassFunctionLinkInfo scan —
    /// Debugging/scan_function_links.py + function_link_scan_full.json):
    ///   APlayerController (165 fns): ClientRestart=36, ServerAcknowledgePossession=112,
    ///     ServerUpdateLevelVisibility=132  ← CALIBRATION ANCHOR: inbound SULV bunches are
    ///     already identified by their "/Verra_World_Master…" FString cells, so
    ///     observed_sulv_handle − 132 pins the scheme's base offset offline.
    ///   AAoCPlayerController (1935 fns, alphabetical): ClientInitializeCharacter=181,
    ///     RequestInitializeCharacter=941 — both PARAMETERLESS per SDK, so a call is just
    ///     [handle][SIP(0)] on channel 3 (the tiny pre-SULV-flood bunch seen in run logs).
    ///
    /// Env gates:
    ///   AOC_RPC_HUNT=1      dump every post-bootstrap reliable C→S bunch to
    ///                       Debugging/output/live_rpc_hunt_&lt;ts&gt;.log (no cap; console keeps
    ///                       short lines). Pure observation — send nothing.
    ///   AOC_CIC_HANDLE=n    after bootstrap, on the FIRST inbound ch3 bunch, emit ONE reliable
    ///                       ch3 bunch [SI(handle,max)][SIP(0)] = parameterless
    ///                       ClientInitializeCharacter. Candidate n values once the SULV anchor
    ///                       is decoded: 181+offset variants (e.g. 346 if engine-base functions
    ///                       precede own-array ordinals).
    ///   AOC_CIC_MAXHANDLE=m SerializeInt max for the handle field (default 512 ⇒ 9-bit width);
    ///                       the client's reader Max is unknown until the first capture decodes.
    /// </summary>
    public static class PcRpcProbe
    {
        public static bool HuntEnabled =>
            Environment.GetEnvironmentVariable("AOC_RPC_HUNT") == "1";

        /// <summary>One-line echo of the probe env config — printed at server startup so a
        /// misconfigured env (var set in the wrong shell / after launch) is visible instantly.</summary>
        public static string DescribeConfig() =>
            $"AOC_RPC_HUNT={(HuntEnabled ? "1" : "unset")} " +
            $"AOC_CIC_HANDLE={(CicHandleOverride?.ToString() ?? "<UNSET>")} " +
            $"AOC_CIC_SWEEP={(Sweep is var sw && sw.HasValue ? $"{sw.Value.Start}:{sw.Value.Count}" : "<UNSET>")} " +
            $"AOC_CIC_MAXHANDLE={CicMaxHandle}";

        public static uint? CicHandleOverride
        {
            get
            {
                string? s = Environment.GetEnvironmentVariable("AOC_CIC_HANDLE");
                return uint.TryParse(s, out uint v) ? v : null;
            }
        }

        public static uint CicMaxHandle
        {
            get
            {
                string? s = Environment.GetEnvironmentVariable("AOC_CIC_MAXHANDLE");
                return uint.TryParse(s, out uint v) && v >= 2 ? v : 512u;
            }
        }

        /// <summary>
        /// AOC_CIC_SWEEP="start:count" — send <paramref/> count candidate handles starting at
        /// start (step 1), one per qualifying inbound ch3 bunch. Safe because a wrong-but-
        /// in-range handle is silently applied to whatever field/RPC it lands on (proven live
        /// with 183), while the TRUE ClientInitializeCharacter flips the client out of
        /// "waiting for async loading". Watch the client AND AOC.log.
        /// </summary>
        public static (uint Start, uint Count)? Sweep
        {
            get
            {
                string? s = Environment.GetEnvironmentVariable("AOC_CIC_SWEEP");
                if (string.IsNullOrWhiteSpace(s)) return null;
                var parts = s.Split(':');
                if (parts.Length != 2 ||
                    !uint.TryParse(parts[0], out uint start) ||
                    !uint.TryParse(parts[1], out uint count) || count == 0)
                    return null;
                return (start, count);
            }
        }

        /// <summary>
        /// AOC_CIC_PACE_MS (default 400): minimum milliseconds between sweep probes. The dsp
        /// grammar is proven (handles 1..84 dispatched cleanly); the observed ~40 s disconnects
        /// correlate with TIME, not handles (client logged constant
        /// "Bunch data overflowed … 8219/204" from t+1s — its reliable-send window toward us),
        /// so pacing stretches session lifetime per run.
        /// </summary>
        public static int PaceMs
        {
            get
            {
                string? s = Environment.GetEnvironmentVariable("AOC_CIC_PACE_MS");
                return int.TryParse(s, out int v) && v >= 0 ? v : 400;
            }
        }

        private static string? _huntLogPath;

        /// <summary>
        /// Append one captured reliable C→S bunch to the hunt log. Never throws — logging
        /// must not take down the transport path mid-run.
        /// </summary>
        public static void LogBunch(int channel, uint seq, bool open, uint bits, byte[] payload)
        {
            try
            {
                _huntLogPath ??= Path.Combine(ResolveOutDir(),
                    $"live_rpc_hunt_{DateTime.Now:yyyyMMdd_HHmmss}.log");
                string line = $"ch={channel} seq={seq} open={open} bits={bits} " +
                    $"hex={Convert.ToHexString(payload)}" + (bits <= 64 ? "  TINY" : "");
                File.AppendAllText(_huntLogPath, line + Environment.NewLine);
            }
            catch { /* diagnostics only */ }
        }

        /// <summary>
        /// AOC_CIC_ENVELOPE=dsp|si|sip — probe body encoding:
        ///   "dsp" (DEFAULT, IDA-grounded): [bDelete=0][SIP(handle)][SIP(0)] — exactly the
        ///         dispatcher command-reader grammar (sub_44E4620: version-gated delete bit,
        ///         then vtable+408 SerializeIntPacked handle). Wrapped payloads go to that
        ///         dispatcher, so this is the native form.
        ///   "si"            = full-width SerializeInt(handle, MAX) + SIP(0)  [legacy A/B]
        ///   "sip"           = SIP(handle) + SIP(0) without delete bit  [legacy A/B — KNOWN
        ///                     BAD: first bit eaten as delete flag → giant index → crash]
        /// </summary>
        public static string CicEnvelope
        {
            get
            {
                string? s = Environment.GetEnvironmentVariable("AOC_CIC_ENVELOPE")?.Trim().ToLowerInvariant();
                return s switch { "si" => "si", "sip" => "sip", _ => "dsp" };
            }
        }

        /// <summary>
        /// AOC_CIC_WRAP=root|raw (default <c>root</c>). LIVE PROOF (sweep run): raw bodies are
        /// reinterpreted by the client's V3 content-block walker — most candidates misparse
        /// silently, but unlucky handle bit patterns declare oversized block payloads and kill
        /// the connection (ContentBlockPayloadBitsFail / forced close at handle≈384). "root"
        /// wraps the body as a channel-actor block [1][1][SIP(len)][body] — the exact shape of
        /// the genuine PC root block that the walker provably consumes cleanly — so the handle
        /// bits can never be misread as block headers.
        /// </summary>
        public static bool WrapRoot =>
            Environment.GetEnvironmentVariable("AOC_CIC_WRAP")?.Trim().ToLowerInvariant() != "raw";

        /// <summary>
        /// Build a parameterless client-RPC bunch on channel 3:
        /// [reliable bunch header][SI(handle, maxHandle)][SIP(0)].
        /// Returns the full bunch payload bytes ready for GamePacketBuilder.BuildGamePacket.
        /// </summary>
        public static byte[] BuildParameterlessRpcBunch(uint handle, ushort chSequence)
        {
            uint maxHandle = CicMaxHandle;
            bool sipMode = CicEnvelope == "sip";
            if (!sipMode && handle >= maxHandle)
                throw new ArgumentOutOfRangeException(nameof(handle),
                    $"handle {handle} >= maxHandle {maxHandle}: the client's reader would decode " +
                    "it as stream terminator. Raise AOC_CIC_MAXHANDLE (e.g. 1024/2048) for " +
                    "large offset-adjusted candidates.");

            int bodyBits = sipMode ? SipBitCount(handle) + 8 : BitsFor(maxHandle) + 8;

            var ctx = new EmitContext
            {
                Channel = 3,
                ChSequence = chSequence,
                IsReliable = true,
                IsControl = false,
                BOpen = false,
                BClose = false,
                IsPartial = false,
            };

            var w = new Ue5BitWriter();
            ActorBuilder.WriteBunchHeader(w, ctx, (uint)bodyBits);
            if (sipMode) w.WriteSip(handle);
            else w.WriteSerializeIntFull(handle, maxHandle);
            w.WriteSip(0);
            return w.ToArray();
        }

        /// <summary>
        /// Build the probe bunch with the body wrapped as a channel-actor block
        /// [bHasRepLayout=1][bIsChannelActor=1][SIP(len)][body] — the genuine PC root-block
        /// shape the client's block walker provably consumes cleanly. Use this for sweeps;
        /// raw mode is retained only for A/B diagnosis.
        /// </summary>
        public static byte[] BuildParameterlessRpcBunchWrapped(uint handle, ushort chSequence)
        {
            // inner body bits per envelope
            uint maxHandle = CicMaxHandle;
            string env = CicEnvelope;
            bool sipMode = env == "sip";
            bool dspMode = env == "dsp";
            if (!sipMode && !dspMode && handle >= maxHandle)
                throw new ArgumentOutOfRangeException(nameof(handle),
                    $"handle {handle} >= maxHandle {maxHandle}: raise AOC_CIC_MAXHANDLE.");

            var inner = new Ue5BitWriter();
            if (dspMode)
            {
                // dispatcher native: [bDelete=0][SIP(handle)][SIP(0 params)]
                inner.WriteBit(0);
                inner.WriteSip(handle);
                inner.WriteSip(0);
                int innerBits = 1 + SipBitCount(handle) + 8;

                return WrapAndBuild(inner, innerBits, chSequence);
            }
            if (sipMode) inner.WriteSip(handle);
            else inner.WriteSerializeIntFull(handle, maxHandle);
            inner.WriteSip(0);
            int bits = sipMode ? SipBitCount(handle) + 8 : BitsFor(maxHandle) + 8;
            return WrapAndBuild(inner, bits, chSequence);
        }

        private static byte[] WrapAndBuild(Ue5BitWriter inner, int innerBits, ushort chSequence)
        {
            int outerBits = 2 + 8 + innerBits; // [1][1] + SIP(len) single group + inner

            var ctx = new EmitContext
            {
                Channel = 3,
                ChSequence = chSequence,
                IsReliable = true,
                IsControl = false,
                BOpen = false,
                BClose = false,
                IsPartial = false,
            };

            var w = new Ue5BitWriter();
            ActorBuilder.WriteBunchHeader(w, ctx, (uint)outerBits);
            w.WriteBit(1);              // bHasRepLayout = 1
            w.WriteBit(1);              // bIsChannelActor = 1
            w.WriteSip((ulong)innerBits);
            byte[] ib = inner.ToArray();
            for (int i = 0; i < innerBits; i++)
                w.WriteBit((ib[i >> 3] >> (i & 7)) & 1);
            return w.ToArray();
        }

        private static int BitsFor(uint max) { int b = 1; while ((1u << b) < max) b++; return b; }

        private static int SipBitCount(uint v)
        {
            int bits = 0;
            do { bits += 8; v >>= 7; } while (v > 0);
            return bits;
        }

        private static string ResolveOutDir()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                        return Path.Combine(d.FullName, "Debugging", "output");
            return Directory.GetCurrentDirectory();
        }
    }
}
