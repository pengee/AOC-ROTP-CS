using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Possession bunch emitter — byte-faithful port of C++ pc_emitter.cpp
    /// <c>emit_pawn_link</c>.
    ///
    /// AOC ignores the property-only <c>PC.Pawn</c> path; it requires an explicit
    /// <c>ClientRestart</c> RPC carrying the Pawn GUID on the PlayerController channel
    /// to actually possess the pawn — which is what raises the in-game HUD and makes
    /// the pawn's actor-open location the spawn point.
    ///
    /// The default path uses <c>Build</c> which generates the V3 actor-root block and
    /// three field commands (ClientRestart, CIC, PlayerState-link) using the AOC-intrepid
    /// field-loop encoding, without relying on captured template bytes.
    /// </summary>
    public static class PossessionBunch
    {
        private const uint ClientRestartHandle = 45;
        private const uint ClientInitializeCharacterHandle = 142;
        private const uint PlayerStateLinkHandle = 13;

        /// <summary>
        /// The captured PC ActorOpen tail — 106 bytes / 848 bits.
        /// Contains two V3 content blocks:
        ///   1. Empty sub-object placeholder [bhr=1,bca=0,guid=SIP(0),size=SIP(0)] (~22 bits)
        ///   2. Null sub-object [bhr=0,bca=0,guid=SIP(0)] implicit size = 838 bits of field commands
        ///
        /// Inside block 2: ClientRestart (handle 45) + CIC (handle 142) + PlayerState-link
        /// (handle 13) in AOC-intrepid field-loop format, interleaved with sub-object
        /// creation blocks referencing the PlayerState and Pawn NetGUIDs.
        /// </summary>
        private static readonly byte[] _capturedTailBytes = new byte[]
        {
            0x00, 0x00, 0x00, 0x00, 0xE0, 0x07, 0x04, 0x02,
            0x00, 0x00, 0x00, 0x00, 0x10, 0x02, 0xA1, 0x09,
            0x26, 0x73, 0x27, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x0F, 0x00, 0x00, 0x00, 0xB9, 0x1F, 0xBA, 0x1B,
            0x0B, 0x00, 0x00, 0x00, 0x40, 0xE0, 0xEE, 0x49,
            0x30, 0x00, 0x00, 0x00, 0x58, 0x41, 0xB4, 0x48,
            0x10, 0x00, 0x00, 0x00, 0x98, 0x01, 0xCA, 0x33,
            0x10, 0x0C, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0xDA, 0xEC, 0xA0, 0x70, 0x12, 0x00,
            0x9C, 0xCC, 0x9D, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x3C, 0x00, 0x00, 0x00, 0xE4, 0x7E, 0xE8, 0x6E,
            0xC4, 0x81, 0x5A, 0x74, 0xAB, 0x2F, 0xF6, 0x1A,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x04, 0x00,
        };

        /// <summary>
        /// Default possession builder. Splices per-player GUIDs into the captured
        /// tail template at fixed bit-offset markers, then emits as a non-open
        /// reliable bunch on the PC channel.
        ///
        /// The tail is a complete V3 content-block stream (null sub-object with
        /// AOC-intrepid field-loop commands). No outer block wrapper is added — the
        /// captured tail already contains its own V3 block headers. Adding a second
        /// outer wrapper (bIsChannelActor=1) would cause double-wrapping: the client
        /// would mis-parse the genuine bytes as PC RepLayout/RPC blocks and tear
        /// the channel down.
        /// </summary>
        public static byte[] BuildFromTemplate(PlayerNetGuidBlock block, SpawnProfile profile)
        {
            byte[] payload = (byte[])_capturedTailBytes.Clone();

            foreach (var (bitOffset, role) in V3BlockSplicer.TailGuidMarkers)
            {
                ulong objId = role switch
                {
                    V3BlockSplicer.TailGuidRole.PlayerState => block.PlayerState,
                    V3BlockSplicer.TailGuidRole.Pawn => block.Pawn,
                    _ => 0UL,
                };
                uint rnd = SpawnEmitters.RandomHash(objId);
                V3BlockSplicer.SpliceGuidAt(payload, bitOffset, objId, profile.ServerId, rnd);
            }

            uint payloadBits = (uint)(payload.Length * 8);

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence + 1,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(payload.Length + 32);
            ActorBuilder.WriteBunchHeader(writer, context, payloadBits);
            for (int i = 0; i < payloadBits; i++)
            {
                int bit = (payload[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// Build the V3 inner payload for the possession block: three field commands
        /// (ClientRestart handle 45, CIC handle 142, PlayerState-link handle 13)
        /// using AOC-intrepid field-loop encoding. No V3 wrapper or terminator.
        /// Used by both the standalone possession bunch (<see cref="Build"/>) and
        /// the embedded-possession PC ActorOpen path.
        ///
        /// Wire format per field (confirmed by IDA decompilation):
        ///
        ///   [SI(handle, MAX)] [SIP(numValueBits)] [numValueBits of value data]
        ///
        /// No 1-bit advance, no SIP(parameterIndex), no SIP(0) terminator between
        /// fields — ReadFieldHeaderAndPayload reads fields contiguously and
        /// terminates only when handle >= MAX or the sub-reader is exhausted.
        ///
        /// Handle 45 — ClientRestart (1 param, FIntrepidNetworkGUID = 128 bits):
        ///   SI(45, 256)  SIP(128)  128-bit Pawn GUID
        ///
        /// Handle 142 — CIC (0 params):
        ///   SI(142, 256)  SIP(0)
        ///
        /// Handle 13 — PlayerState link (128-bit GUID):
        ///   SI(13, 256)  SIP(128)  128-bit PlayerState GUID
        /// </summary>
        public static Ue5BitWriter BuildPossessionInner(SpawnProfile profile, PlayerNetGuidBlock block)
        {
            const uint HandleMax = 256;
            Ue5BitWriter inner = new Ue5BitWriter(256);

            // ── ClientRestart (handle 45, 1 param: FIntrepidNetworkGUID) ──
            inner.WriteSerializeInt(ClientRestartHandle, HandleMax);
            inner.WriteSip(128);                    // sub-reader: 128-bit GUID
            IntrepidNetGuid.Write(inner, new FIntrepidNetworkGUID
            {
                ObjectId = block.Pawn,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.Pawn),
            });

            // ── CIC (handle 142, 0 params) ──
            inner.WriteSerializeInt(ClientInitializeCharacterHandle, HandleMax);
            inner.WriteSip(0);                      // empty sub-reader

            // ── PlayerState link (handle 13, 128-bit GUID) ──
            inner.WriteSerializeInt(PlayerStateLinkHandle, HandleMax);
            inner.WriteSip(128);                    // sub-reader: 128-bit GUID
            IntrepidNetGuid.Write(inner, new FIntrepidNetworkGUID
            {
                ObjectId = block.PlayerState,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.PlayerState),
            });

            return inner;
        }

        /// <summary>
        /// Generate a standalone possession bunch for the PlayerController channel using
        /// the AOC-intrepid field-loop encoding. Emits a single V3 [0][0] dynamic
        /// sub-object block (subGuid=0, hasPayload=1) whose payload is the field-command
        /// stream from <see cref="BuildPossessionInner"/>.
        ///
        /// This matches the captured tail format which uses [0][0] blocks (not [1][0]
        /// stably-named sub-objects). The earlier [1][0] wrapper was rejected by the
        /// client with "Invalid replicated field 0" because the [1][0] block header
        /// bits were misread as field-loop handles.
        ///
        /// Wire format:
        ///   [bhr=0][bica=0] SIP(subGuid=0) bit(stable=0) bit(dyn=0) bit(hasPayload=1)
        ///     SIP(numPayloadBits)
        ///     [AOC-intrepid field commands: ClientRestart handle 45, CIC handle 142,
        ///      PlayerState-link handle 13]
        /// </summary>
        public static byte[] Build(SpawnProfile profile, PlayerNetGuidBlock block)
        {
            Ue5BitWriter inner = BuildPossessionInner(profile, block);

            // Build [0][0] payload:
            //   [0][0] SIP(0) bit(0) bit(0) bit(1) SIP(numPayloadBits) inner
            Ue5BitWriter payload = new Ue5BitWriter(512);
            payload.WriteBit(0); // bhr=0
            payload.WriteBit(0); // bica=0
            payload.WriteSip(0); // subGuid=0
            payload.WriteBit(0); // bStablyNamed=0
            payload.WriteBit(0); // bIsDynamic=0
            payload.WriteBit(1); // bHasPayload=1
            payload.WriteSip((uint)inner.BitPosition);
            for (int i = 0; i < inner.BitPosition; i++)
            {
                int bit = (inner.RawBytes[i >> 3] >> (i & 7)) & 1;
                payload.WriteBit(bit);
            }

            uint payloadBits = (uint)payload.BitPosition;

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence + 1,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(256);
            ActorBuilder.WriteBunchHeader(writer, context, payloadBits);
            for (int i = 0; i < payloadBits; i++)
            {
                int bit = (payload.RawBytes[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// Verbatim possession/ClientRestart bunch: V3-wrap the captured inner (which is
        /// the ClientRestart sub-object block stream: OOB + an <c>FF C9</c> sub-object +
        /// handles 45 / 142 / 13 tails) and emit it as a non-open reliable bunch on the PC
        /// channel. NOTE: the verbatim spawn path has been retired — the live sequencer
        /// only uses the generated path (<c>PlayerPawnSplicer.Assemble</c>). This method
        /// is retained for diagnostics/A-B comparison only; it is no longer wired into the
        /// spawn dispatch. The schema-driven <c>Build</c> above is the generated path.
        /// </summary>
        public static byte[] BuildVerbatim(SpawnProfile profile, byte[] capturedInner)
        {
            // The captured inner is ALREADY a complete V3 content-block stream
            // (OOB + sub-object GUID + ClientRestart/ClientInit/PlayerState-link tails) —
            // i.e. the exact bunch payload the real server sent. It must be replayed
            // VERBATIM as the bunch payload. Adding a second outer content-block wrapper
            // (bOutermostEnd + bIsChannelActor + SIP) double-wraps it: the client reads
            // our outer bIsActor=1 block and then mis-parses the real content-block bytes
            // as the PC's own RepLayout/RPC field blocks, tearing the channel down so the
            // Possession bunch (seq 5495) is never acked. This mirrors WriteActorOpen,
            // which sends the captured PC/Pawn payloads raw with no extra wrapper.
            uint payloadBits = (uint)(capturedInner.Length * 8);

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence + 1,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(capturedInner.Length + 32);
            ActorBuilder.WriteBunchHeader(writer, context, payloadBits);
            for (int i = 0; i < payloadBits; i++)
            {
                int bit = (capturedInner[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }

        /// <summary>
        /// Build the possession bunch from captured tail with structural V3 GUID
        /// substitution. Loads the captured tail, substitutes per-session GUIDs
        /// via V3BlockSplicer, and emits as a raw non-open bunch (same wire format
        /// as BuildVerbatim — no outer block header).
        /// </summary>
        public static byte[] BuildFromCaptured(byte[] capturedTail, PlayerNetGuidBlock block, SpawnProfile profile)
        {
            byte[] substituted = V3BlockSplicer.SubstituteCapturedGuids(capturedTail, block, profile.ServerId);
            uint payloadBits = (uint)(substituted.Length * 8);

            EmitContext context = new EmitContext
            {
                Channel = profile.PcChannel,
                ChSequence = profile.PcChSequence + 1,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };

            Ue5BitWriter writer = new Ue5BitWriter(substituted.Length + 32);
            ActorBuilder.WriteBunchHeader(writer, context, payloadBits);
            for (int i = 0; i < payloadBits; i++)
            {
                int bit = (substituted[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
            return writer.ToArray();
        }
    }
}
