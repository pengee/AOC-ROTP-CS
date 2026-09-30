using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Capture-derived structure of the pawn ActorOpen bunch (T1, 2026-08-15).
    ///
    /// The real pawn ActorOpen (reassembled, export-stripped frame — bit 0 = SNA actor GUID)
    /// is 4950 bits laid out as:
    ///
    ///   0..128    SNA actor GUID                    (per-player; srv/rnd session constants)
    ///   128..256  archetype GUID 0x6D5B8B6E7A3DDD97 {srv=0, rnd=0}
    ///   256..384  level GUID      0xE42F6AFE6AC5E219 {srv=0, rnd=0}
    ///   384..680  transform: loc MAIN (24-bit, ÷10) + rot (yaw-only 16-bit) +
    ///             scale (3x double 1.5, non-quantized) + vel(has=0)
    ///   680..807  127-bit SNA-caller residual       (per-player; undecoded, same status as PC)
    ///   807..881  S0: [1][0] + per-player 64-bit content hash + 8-bit const tail
    ///   881..4950 nine GUID-bearing blocks: [hdr 2][GUID 128][tail]
    ///             GUID ObjectIds = pawn+{2,0,2,6,8,10,12,14,16} (stride-2 block allocation)
    ///             B5/B7/B9 tails = [bStablyNamed=1][SIP(payloadBits)][payload] and B9's
    ///             payload closes the stream at exactly bit 4950.
    ///
    /// Proven by PawnSpawnTopologyTests: ch78/ch94/ch111 share identical bit positions for
    /// every GUID (session-randomizer pattern search) and every class-constant region is
    /// bit-identical across the three players. Constants below are transcribed from the
    /// ch78 decode (Debugging/output/pawn_topology_dump.md); per-player values live in
    /// <see cref="PawnCaptureProfile"/>.
    ///
    /// SUPERSEDES the synthetic WriteV3Blocks block sequence (deleted-0xEE block, +10..+15
    /// components, 0xABCDEF0123456789 class placeholder, 88-zero-bit actor-root, phantom
    /// post-V3 4x object-ref stream) — none of that structure exists in the capture.
    /// </summary>
    public static class PawnSpawnTemplate
    {
        // ── class constants (ch78-transcribed, bit-identical on ch94/ch111) ──

        public const ulong ArchetypeObj = 0x6D5B8B6E7A3DDD97UL;
        public const ulong LevelObj = 0xE42F6AFE6AC5E219UL;

        /// <summary>SNA transform loc prefix: has=1, q=1, SerializeInt(128)=88 (useScale, 24-bit comps).</summary>
        public const int LocNumBits = 24;
        public const int LocPrefix = 88;                    // (1&lt;&lt;6) | 24

        // rot region [465..485): per-player (20 bits) — profile.RotBits.
        // scale+vel [485..680): scale has=1, q=0, 3x double 1.5; vel has=0.
        public const double ScaleComponent = 1.5;

        internal static readonly byte[] S0Tail = FromHex("78");                                    // 8b
        internal static readonly byte[] B1Tail = FromHex("202401");                                // 17b
        internal static readonly byte[] B2Tail = FromHex("2C");                                    // 6b
        internal static readonly byte[] B3Tail = FromHex("3E0D85C249420A860000");                  // 76b
        internal static readonly byte[] B4Pre = FromHex("47102008000000780008E66D91A7500500000000000000000000000000000000000000000004224C94A7500500000000"); // 378b
        internal static readonly byte[] B5Payload = FromHex("881600A2752ED253A88C020036C467CD53A80000"); // 153b
        internal static readonly byte[] B6Pre = FromHex("C7051800");                               // 26b
        internal static readonly byte[] B6Post = FromHex("AB24003CC87E9CA7500100");                // 82b
        internal static readonly byte[] B7Payload = FromHex("140000");                             // 18b
        internal static readonly byte[] B8Tail = FromHex("2B05300400086412E01EDAA1A75011DCB25475C7DF32661804000000"); // 219b
        internal static readonly byte[] B9Payload = FromHex("6680A202000000000000000000004002000040040000009E9535D7C7180080C67EA4D0040000409E9544D7C7180080C67EA490040000009E551152D31800001A39AC10050000409E551B52D31800001A39AC50050000409E9526F0D51800809999E18F05000000B4959D9FDC1800000000E0CF05000080B8D59D9FDC1800000000E00F0600008063C08B15F0790A150000E04F060000401EC0E61065790A150000E0AF8E0B14000000000000000000000008000000180000000000B00E0F204FA1020000"); // 1563b

        // Stably-named tail payload sizes (SIP-encoded on the wire by the emitter).
        public const int B5PayloadBits = 153;
        public const int B7PayloadBits = 18;
        public const int B9PayloadBits = 1563;

        /// <summary>
        /// A capture family: the class-constant region set shared by all channels of one
        /// spawn batch. Two families exist in the capture (2026-08-16):
        ///  - Standard619 (ch78/94/111, 4950b content, session srv=0x3D rnd=0x394B2249)
        ///  - Variant646  (ch90/100/101/104/108/110, 5167b content, session srv=0x3C
        ///    rnd=0x6EE87EE4 — the same session as the PC ch3). Identical 10-GUID topology
        ///    (pawn+{0,2,0,2,6,8,10,12,14,16}); the +217 bits are: residual 136b (vs 127),
        ///    B3 tail gains an 18b per-player region, B6 post region 289b (vs 82), plus
        ///    family-level constant differences in B5/B6-pre/B9 payloads. B7/B8 payloads and
        ///    B1/B2/B4-pre/S0-tail constants are byte-identical ACROSS families.
        ///
        /// DEAD CODE (zero callers; the comparison gates were deleted 2026-08-18) — KEPT as
        /// the in-code record of the Variant646 topology per the Phase 5 item 6 decision
        /// (2026-09-22). VERDICT (Phase 5 item 6, 2026-09-22 — ConstantSemanticsDiag/Tests):
        /// the family's region differences (residual 136b, B3 +18b, B6 post 289b) are
        /// artifacts of the 2026-08-16 walk, not real per-family regions. The true post-SNA
        /// structure is the same for BOTH families: the walk from the transform end (T=680,
        /// the full 296-bit transform loc+rot+scale) consumes the region exactly as 7 V3
        /// blocks (A1 root + 5 stably-named + 1 dynamic) — ch78: A1 672b + S
        /// 529/153/241/18/202b + D 1563b; ch90: A1 681b + S 529/153/449/18/202b + D 1563b
        /// (endPos = contentBits on both; walks from T+127/T+136 land on garbage). The real
        /// family differences are the A1 payload (672 vs 681 bits) and block[3]'s payload
        /// (241 vs 449 bits).
        /// </summary>
        public sealed record Family(
            string Name,
            int ResidualBits,
            byte[] B3Pre, int B3PreBits, int B3ParamBits, byte[] B3Post, int B3PostBits,
            byte[] B5Payload,
            byte[] B6Pre, int B6PreBits, int B6ParamBits, byte[] B6Post, int B6PostBits,
            byte[] B9Payload)
        {
            public static Family Standard619 { get; } = new(
                "Standard619", 127,
                PawnSpawnTemplate.B3Tail, 76, 0, Array.Empty<byte>(), 0,
                PawnSpawnTemplate.B5Payload,
                PawnSpawnTemplate.B6Pre, 26, 150, PawnSpawnTemplate.B6Post, 82,
                PawnSpawnTemplate.B9Payload);

            public static Family Variant646 { get; } = new(
                "Variant646", 136,
                FromHex("3E"), 8, 18, FromHex("70929082210000"), 50,
                FromHex("88A000C013E2CC53A88C020036C467CD53A80000"),
                FromHex("070D1800"), 27, 150, FromHex("2020000000AEE4CAE8C6D0CAC8408EDEC4D8D2DC0030780000005452005022E4CA53A80000"), 289,
                FromHex("66806206000000000000000000004002000040040000009E9535D7C7180080C67EA4D0040000409E9544D7C7180080C67EA490040000009E551152D31800001A39AC10050000409E551B52D31800001A39AC50050000409E9526F0D51800809999E18F05000000B4959D9FDC1800000000E0CF05000080B8D59D9FDC1800000000E00F0600008063C08B15F0790A150000E04F060000401EC0E61065790A150000E0AF8E0B1C000000000000000000000008000000180000000000B00E0F204FA1020000"));
        }

        /// <summary>
        /// Per-player values of the pawn ActorOpen. Defaults are the ch78 capture decode
        /// (the BitDiff gate fixture). LocRaw components are the raw 24-bit ÷10 wire values;
        /// RotBits is the opaque 20-bit rot region; Residual the 127-bit post-SNA region
        /// (Phase 5 item 6, 2026-09-22: NOT a separate field — under the current grammar
        /// these bytes are the V3 region's first A1 block's header + payload prefix; kept
        /// as template bytes). B4/B6 params are per-player payload regions inside blocks
        /// B4/B6 (both carry the same per-player 32-bit hash prefix — pending semantic
        /// decode).
        /// </summary>
        public sealed record Profile(
            long LocRawX, long LocRawY, long LocRawZ,
            ulong Hash64,
            byte[] RotBits,
            byte[] Residual,
            byte[] B4Param,
            byte[] B6Param,
            byte[]? B3Param = null)
        {
            public static Profile Ch78 { get; } = new(
                -7700060, 6245688, 162115,
                0x8804175C03179407UL,
                FromHex("055807"),
                FromHex("072910E80100007000EE1944DABA1064"),
                FromHex("84E17569644447660E2035B0C55D2AED0000000000"),
                FromHex("84E1756908644447660A0E2035B00CC55D2A2D"));

            public static Profile Ch90 { get; } = new(
                -7842129, 6201656, 158427,
                0x880413BC03059167UL,
                FromHex("053002"),
                FromHex("4F29100000000020E800DC6CB1A9656192"),
                FromHex("30BF408C2B4A2A3DB704278CAEFDA57A0000000000"),
                FromHex("985F2046841525951E855B82134606D7FE523D"),
                FromHex("06B701"));
        }

        // ── writers ──────────────────────────────────────────────────────────────────

        /// <summary>Write exactly <paramref name="bitCount"/> bits of a packed blob, LSB-first.</summary>
        public static void WriteBlob(Ue5BitWriter w, byte[] blob, int bitCount)
        {
            for (int i = 0; i < bitCount; i++)
            {
                w.WriteBit((blob[i >> 3] >> (i & 7)) & 1);
            }
        }

        /// <summary>Transform region [384..680): loc (24-bit MAIN) + rot (opaque 20b) + scale + vel.</summary>
        public static void WriteTransform(Ue5BitWriter w, Profile p)
        {
            // loc: has=1, q=1, prefix=SerializeInt(88,128), 3x 24-bit 2's-complement comps.
            w.WriteBit(1);
            w.WriteBit(1);
            w.WriteSerializeInt(LocPrefix, 128);
            SpawnHeaderWriter.WriteSigned(w, p.LocRawX, LocNumBits);
            SpawnHeaderWriter.WriteSigned(w, p.LocRawY, LocNumBits);
            SpawnHeaderWriter.WriteSigned(w, p.LocRawZ, LocNumBits);

            // rot: opaque per-player region (ch78: has=1, pitch absent, yaw 16b, roll absent).
            WriteBlob(w, p.RotBits, 20);

            // scale: has=1, q=0 (non-quantized), 3x full-precision doubles (1.5).
            SpawnHeaderWriter.WriteVector(w, has: true, quantize: false, ScaleComponent, ScaleComponent, ScaleComponent, 0, useScale: false);

            // vel: absent.
            SpawnHeaderWriter.WriteVector(w, has: false, quantize: false, 0, 0, 0, 0, useScale: false);
        }

        /// <summary>One GUID-bearing block: [hdr][GUID][tail bits].</summary>
        public static void WriteGuidBlock(Ue5BitWriter w, int hasRep, FIntrepidNetworkGUID guid, byte[]? tail, int tailBits)
        {
            w.WriteBit(hasRep);
            w.WriteBit(0); // bIsActor = 0 (sub-object block)
            IntrepidNetGuid.Write(w, guid);
            if (tail is not null && tailBits > 0)
            {
                WriteBlob(w, tail, tailBits);
            }
        }

        /// <summary>Stably-named tail: [bStablyNamed=1][SIP(payloadBits)][payload].</summary>
        public static void WriteStablyTail(Ue5BitWriter w, int payloadBits, byte[] payload)
        {
            w.WriteBit(1);
            w.WriteSip((ulong)payloadBits);
            WriteBlob(w, payload, payloadBits);
        }

        public static byte[] FromHex(string hex) => Convert.FromHexString(hex);
    }
}
