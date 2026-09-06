using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.Protocol.Replication;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Xunit.Abstractions;
using Aoc.Protocol.Wire;
using Xunit;


namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Ground-truth verification of the captured PC spawn fixture against the V3
    /// content-block stream. VERIFIED topology (T2.5, IDA sub_3F2C340/sub_3F2DA40):
    /// the content-block region is 4126..4372 with exactly TWO blocks — block 0 =
    /// [0][0] dynamic sub-object DESTROY (full 128-bit GUID + CloseReason 0xEE,
    /// 140 bits @4126) and block 1 = [0][1] actor-root (2-byte SIP(88) + 88-bit
    /// payload, 106 bits @4266). The historical "11 blocks from bit 4011" profile
    /// was a misparse of the 197-bit spawn-info tail (3929..4126) as nine 13-bit
    /// pseudo-blocks; SkipToV3Start now models that tail with the IDA-grounded
    /// SpawnHeaderReader grammar (transform + 113-bit residual) and lands at 4126.
    /// The authoritative reader-side profile is Aoc.Protocol.Tests.ContentBlockReaderTests.
    /// </summary>
    public class PcSpawnGroundTruthTest
    {
        private struct BlockPayloadInfo
        {
            public int BlockStartBit;
            public int PayloadStartBit;
            public int PayloadBits;
            public int HasRep;
            public int IsActor;
        }
    
        private readonly ITestOutputHelper _output;
        public PcSpawnGroundTruthTest(ITestOutputHelper output) => _output = output;

        /// <summary>
        /// Navigate the captured payload to V3 content-block start (4126), then walk
        /// block 0 (the [0][0] sub-object DESTROY, 140 bits) to block 1. VERIFIED: block 1
        /// is [0][1] actor-root with an explicit 2-byte SIP(88) size (0xB1 0x00) and an
        /// 88-bit payload, closing on 4372 — the content-region end. The old
        /// "[1][1] RepLayout handle 9" reading was a misaligned-walker artifact.
        /// </summary>
        /// <summary>
        /// VERIFIED (T2.5): the capture's clean V3 block stream is exactly TWO content
        /// blocks (0-1) and ends at bit 4372. Everything after 4372 is post-V3 data
        /// (RepLayout tail / trailing bits), not content blocks. The old "11 blocks
        /// (0-10)" / "block 14" readings were artifacts of the spawn-info-tail misparse.
        /// </summary>
        /// <summary>
        /// Try decoding the actor-root block with ActorRoot format (UInt32 handles) to see if it
        /// produces a better match than RepLayout format (SerializeInt handles).
        /// </summary>
        private static List<(uint handle, PropType type, SchemaValue sv)> DecodePropStreamSip(
            Ue5BitReader r, int maxBits)
        {
            ActorSchema schema = PcSchema.Build();
            List<(uint, PropType, SchemaValue)> result = new List<(uint, PropType, SchemaValue)>();
            int start = r.Position;
            int end = start + maxBits;

            while (r.Position + 6 <= end && !r.Overflowed)
            {
                uint handle = r.ReadSerializeInt(37);
                if (handle == 0) break;
                if (handle > 36) { result.Add((handle, PropType.UInt32, new SchemaValue())); break; }
                PropertySchema? prop = schema.RootProperties.FirstOrDefault(p => p.Handle == handle);
                if (prop == null) { result.Add((handle, PropType.UInt32, new SchemaValue())); break; }

                SchemaValue sv = new SchemaValue { Type = prop.Type };
                switch (prop.Type)
                {
                    case PropType.Bool: sv.Bool = r.ReadBit() == 1; break;
                    case PropType.UInt8: sv.ULong = r.ReadUInt8(); break;
                    case PropType.UInt16: sv.ULong = r.ReadUInt16(); break;
                    case PropType.UInt32: sv.ULong = r.ReadUInt32(); break;
                    case PropType.Float: sv.Float = BitConverter.UInt32BitsToSingle(r.ReadUInt32()); break;
                    case PropType.NetGUID:
                        sv.NetGuid = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
                        sv.NetGuidServerId = r.ReadUInt32();
                        sv.NetGuidRandomizer = r.ReadUInt32();
                        break;
                    case PropType.ByteArray:
                        ulong len = r.ReadSip() ?? 0;
                        byte[] buf = new byte[len];
                        for (int i = 0; i < (int)len && r.Position < end; i++)
                            buf[i] = r.ReadUInt8();
                        sv.Bytes = buf;
                        break;
                    case PropType.FVector:
                        sv = SchemaValue.GetVector(
                            BitConverter.UInt32BitsToSingle(r.ReadUInt32()),
                            BitConverter.UInt32BitsToSingle(r.ReadUInt32()),
                            BitConverter.UInt32BitsToSingle(r.ReadUInt32()));
                        break;
                    case PropType.FRotator:
                        r.ReadBit();
                        sv = SchemaValue.GetRotation((short)r.ReadUInt16(), (short)r.ReadUInt16(), (short)r.ReadUInt16());
                        break;
                    case PropType.UInt64:
                    case PropType.Int8:
                    case PropType.Int16:
                    case PropType.Int32:
                    case PropType.Int64:
                    case PropType.Double:
                    case PropType.FString:
                    case PropType.FName:
                    case PropType.FQuat:
                    case PropType.CustomDelta:
                    case PropType.FGuid:
                    case PropType.Enum:
                    case PropType.ObjectRef:
                    default:
                        r.ReadBits(32);
                        throw new Exception("Unhandled Prop Type!");
                        break;
                }
                result.Add((handle, prop.Type, sv));
            }
            return result;
        }

        /// <summary>
        /// The generator's block 1 is now emitted as the fixture-verified SIP command tree
        /// for actor-root [0][1] blocks (ReceiveProperties_r), not the handle-based
        /// ReadPropertyChangeHeader grammar. The payload is the captured 88-bit actor-root
        /// filler (00 00 00 04 EE 9E 04 03 00 00 80) to avoid the Handle=5 terminator error.
        /// </summary>
        [Fact(Skip = "Retired: asserts the old 2-block/4126/88-bit fixture topology. The PC spawn emitter is now fully synthetic (clean SNA + [1][1] no-SIP root props + [0][1] terminator). See PcV3BlockGeneratorTests.GeneratePc_* for the current oracle.")]
        public void GeneratedActorRootBlock_IsFixturePayload()
        {
            (SpawnProfile profile, PlayerNetGuidBlock block, ulong pcObj, uint rnd) = GetDefaultSpawnParams();
            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _);

            Ue5BitReader gr = new Ue5BitReader(generated, generated.Length * 8);
            SkipToV3Start(ref gr, generated: true);
            Assert.Equal(4126, gr.Position);

            WalkOneBlock(ref gr, 0); // block 0 = deleted sub-object → actor-root (block 1)

            int gBhr = gr.ReadBit(); int gBica = gr.ReadBit();
            _output.WriteLine($"Actor-root block: [{gBhr}][{gBica}]");
            Assert.Equal(0, gBhr);
            Assert.Equal(1, gBica);

            // SIP(88) — fixture payload size
            Assert.Equal(0xB1, gr.ReadUInt8());
            Assert.Equal(0x00, gr.ReadUInt8());

            const int expectedBits = 88;
            int payloadStart = gr.Position;

            byte[] payloadBytes = new byte[11];
            for (int i = 0; i < payloadBytes.Length; i++)
            {
                payloadBytes[i] = gr.ReadUInt8();
            }
            Assert.Equal("00-00-00-04-EE-9E-04-03-00-00-80", BitConverter.ToString(payloadBytes));

            Assert.Equal(payloadStart + expectedBits, gr.Position);
            Assert.False(gr.Overflowed);
        }

        /// <summary>
        /// Encode the expected SpawnLocation doubles (-777664.5, 616578.7, 15952.0 cm — the SNA
        /// transform location Build() emits) as 3x 64-bit LSB-first wire bits, byte-packed the
        /// same way Ue5BitWriter.WriteBits / ActorRootReader.ReadBitsToBytes see the wire.
        /// </summary>
        private static byte[] EncodeVectorDoubles()
        {
            double[] comps = { -777664.5, 616578.7, 15952.0 };
            byte[] buf = new byte[24];
            for (int c = 0; c < 3; c++)
            {
                ulong raw = (ulong)BitConverter.DoubleToInt64Bits(comps[c]);
                for (int i = 0; i < 64; i++)
                {
                    if (((raw >> i) & 1) != 0)
                        buf[c * 8 + (i >> 3)] |= (byte)(1 << (i & 7));
                }
            }
            return buf;
        }

        /// <summary>
        /// VERIFIED: both the capture and the generated stream carry block 1 as an [0][1]
        /// actor-root. Both now use the fixture-verified 88-bit SIP command tree payload
        /// (SIP 0xB1 0x00) to avoid the Handle=5 terminator error. Payload content is now
        /// identical for structure verification.
        /// </summary>
        [Fact(Skip = "Retired: asserts the old 2-block/4126/492-bit post-V3 topology. The PC spawn emitter is now fully synthetic. See PcV3BlockGeneratorTests.GeneratePc_* for the current oracle.")]
        public void GeneratedPayload_V3StructureIsValid()
        {
            (SpawnProfile profile, PlayerNetGuidBlock block, ulong pcObj, uint rnd) = GetDefaultSpawnParams();
            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int payloadBits);
            Ue5BitReader r = new Ue5BitReader(generated, generated.Length * 8);
            SkipToV3Start(ref r, generated: true);

            int v3Start = r.Position;
            _output.WriteLine($"V3 start @ bit {v3Start}, total payload={payloadBits}b");

            // Verified topology: exactly TWO content blocks (block 0 = [0][0] destroy, block 1 =
            // [0][1] actor-root), then the post-V3 RepLayout substream (4372..4864, 492 bits).
            // The actor-root block is the channel actor's content block and is always the LAST
            // V3 content block — its open handler consumes the trailing RepLayout stream, so the
            // walk must stop there (matching V3PostV3Validator and the client's content-block loop).
            int blockIdx = 0;
            while (r.Position < payloadBits)
            {
                int blockStart = r.Position;
                int savePos = r.Position;
                int bhr = r.ReadBit();
                int bica = r.ReadBit();
                r.Position = savePos;

                // Actor-root block ([x][1]) — validate it and stop; remaining bits are post-V3.
                if (bica == 1)
                {
                    AssertBlockIsValid(ref r, blockIdx);
                    _output.WriteLine($"  Block {blockIdx,2} (actor-root): consumed {r.Position - blockStart} bits");
                    break;
                }

                AssertBlockIsValid(ref r, blockIdx);
                _output.WriteLine($"  Block {blockIdx,2}: consumed {r.Position - blockStart} bits");
                blockIdx++;
                if (blockIdx > 20) break; // safety
            }

            // After the actor-root block, the rest is the post-V3 RepLayout substream.
            int postV3Start = r.Position;
            Assert.Equal(4372, postV3Start);
            int postV3Bits = payloadBits - postV3Start;
            Assert.Equal(492, postV3Bits);
            Assert.False(r.Overflowed);
        }

        // Helpers

        private static (SpawnProfile profile, PlayerNetGuidBlock block, ulong pcObj, uint rnd) GetDefaultSpawnParams()
        {
            SpawnProfile profile = new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
            const ulong pcObj = 16777216UL;
            uint rnd = SpawnEmitters.RandomHash(pcObj);
            PlayerNetGuidBlock block = new PlayerNetGuidBlock
            {
                PlayerController = pcObj,
                Pawn = 16777218UL,
                PlayerState = 16777220UL,
            };
            return (profile, block, pcObj, rnd);
        }

        private static void AssertBlockIsValid(ref Ue5BitReader r, int blockIndex)
        {
            int bhr = r.ReadBit();
            int bica = r.ReadBit();

            if (bica == 0)
            {
                // [x][0] sub-object. Client truth (sub_42740F0 / ContentBlockReader
                // forceUnconditionalGuid): the sub-object GUID is ALWAYS the full 128-bit
                // IntrepidNetGuid (no SIP prefix, no >65535/rewind heuristic).
                IntrepidNetGuid.Read(ref r);
                int stably = r.ReadBit();
                if (stably == 0) // [0][0] or [1][0], not stably-named
                {
                    if (r.ReadBit() != 0) // bDeleted
                    {
                        r.ReadUInt8(); // CloseReason (8 bits, committed IDA grammar); deleted short-circuits
                    }
                    else
                    {
                        // ClassNetGUID — also full 128-bit IntrepidNetGuid (client truth)
                        IntrepidNetGuid.Read(ref r);
                        // bOuterIsActor (EngineNetVer >= 18); emitter always writes outer = channel actor
                        Assert.Equal(1, r.ReadBit());
                        ulong? pb = r.ReadSip();
                        Assert.NotNull(pb);
                        if (pb > 0) r.ReadBits((int)pb);
                    }
                }
                else
                {
                    // Stably-named: still reads SIP(payloadBits) + payload
                    ulong? pb = r.ReadSip();
                    Assert.NotNull(pb);
                    if (pb > 0) r.ReadBits((int)pb);
                }
            }
            else // [0][1] or [1][1]
            {
                ulong? n = r.ReadSip();
                Assert.NotNull(n);
                if (n > 0) r.ReadBits((int)n);
            }
        }

        private static string ReadBlockShortDesc(ref Ue5BitReader r)
        {
            int bhr = r.ReadBit();
            int bica = r.ReadBit();
            string pfx = $"[{bhr}][{bica}]";

            if (bica == 0)
            {
                ulong? sub = r.ReadSip();
                int stably = r.ReadBit();
                if (bhr == 0)
                {
                    if (stably == 0)
                    {
                        int bNew = r.ReadBit();
                        ulong? cg = null;
                        if (bNew != 0) cg = r.ReadSip();
                        int hp = r.ReadBit();
                        ulong? pb = null;
                        if (hp == 1) pb = r.ReadSip();
                        return $"{pfx} sidx={sub},stb={stably},new={bNew}{(cg != null ? $",cg={cg}" : "")},hp={hp}{(pb != null ? $",pb={pb}" : "")}";
                    }
                    return $"{pfx} sidx={sub},stb={stably}";
                }
                else
                {
                    return $"{pfx} sguid={sub},stb={stably}";
                }
            }
            else
            {
                ulong? pay = r.ReadSip();
                return $"{pfx} pay={pay}";
            }
        }

        private static byte[] ExtractBits(byte[] src, int startBit, int bitCount)
        {
            byte[] result = new byte[(bitCount + 7) / 8];
            for (int i = 0; i < bitCount; i++)
            {
                int srcByte = (startBit + i) >> 3;
                int srcBit = (startBit + i) & 7;
                if (((src[srcByte] >> srcBit) & 1) != 0)
                    result[i >> 3] |= (byte)(1 << (i & 7));
            }
            return result;
        }

        private static PropertySchema? CmdIndexToProp(uint cmdIndex, ActorSchema schema)
        {
            if (cmdIndex < (uint)schema.RootProperties.Count)
                return schema.RootProperties[(int)cmdIndex];
            return null;
        }

        /// <summary>
        /// Navigate the captured/generated payload to the V3 content-block start: export
        /// section + 3 spawn GUIDs + transform (IDA sub_1D30010 MAIN codec: has(1) q(1)
        /// prefix SerializeInt(128) 3x numBits comps) + rot/scale/vel has-bits + the
        /// undecoded SNA-caller residual. The residual width differs between the capture
        /// (113 bits, 4013..4126 — use <paramref name="generated"/>=false) and the generated
        /// stream (127 bits, 4013..4140 — the writer's +14 aligns content blocks to the
        /// client's block-loop start; pass <paramref name="generated"/>=true).
        /// </summary>
        private static void SkipToV3Start(ref Ue5BitReader r, bool generated = false)
        {
            r.ReadBit(); // bHasRepLayoutExport
            uint numGuids = r.ReadUInt32();
            for (int i = 0; i < numGuids; i++) SkipExport(ref r);
            IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r);
            if (r.ReadBit() != 0 && r.ReadBit() != 0) // hasLoc && quantized
            {
                uint prefix = r.ReadSerializeInt(128); // v7=(prefix>>6) | numBits=(prefix&0x3F)
                uint numBits = prefix & 0x3F;
                if (numBits > 0)
                    r.ReadBits((int)numBits * 3);
                else
                    r.ReadBits(64 * 3); // numBits==0: v7 ? 3x doubles : 3x floats (fixture is always 24)
            }
            r.ReadBit(); r.ReadBit(); r.ReadBit(); // rot-has, scale-has, vel-has
            // generated now matches capture 113-bit residual / capture:    113 (4013..4126)
            r.Position += SpawnHeaderReader.FixtureResidualBits;
        }

        private static void SkipExport(ref Ue5BitReader r)
        {
            FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
            if (g.ObjectId == 0) return;
            int flags = r.ReadUInt8();
            
            if ((flags & 1) == 0) { return; }
            
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0)
            {
                r.ReadUInt32();
            }
        }

        private static void WalkOneBlock(ref Ue5BitReader r, int index)
        {
            int bhr = r.ReadBit();
            int bica = r.ReadBit();

            if (bica == 0)
            {
                // [x][0] sub-object. Client truth (sub_42740F0 / forceUnconditionalGuid): the
                // sub-object GUID is ALWAYS the full 128-bit IntrepidNetGuid (no SIP prefix).
                IntrepidNetGuid.Read(ref r);
                int stablyBit = r.ReadBit();
                if (stablyBit == 0) // [0][0] or [1][0], not stably-named
                {
                    if (r.ReadBit() != 0) // bDeleted
                    {
                        r.ReadUInt8(); // CloseReason (8 bits); deleted short-circuits (no payload)
                    }
                    else
                    {
                        IntrepidNetGuid.Read(ref r); // ClassNetGUID (full 128-bit, client truth)
                        r.ReadBit(); // bOuterIsActor (always 1 for emitter)
                        ulong n = r.ReadSip() ?? 0;
                        if (n > 0) r.ReadBits((int)n);
                    }
                }
                else
                {
                    // Stably-named: still reads payload SIP
                    ulong n = r.ReadSip() ?? 0;
                    if (n > 0) r.ReadBits((int)n);
                }
            }
            else // [0][1] or [1][1]
            {
                ulong n = r.ReadSip() ?? 0;
                if (n > 0) r.ReadBits((int)n);
            }
        }

        private static BlockPayloadInfo WalkBlockAndRecord(ref Ue5BitReader r, bool hasBlockSip = false)
        {
            BlockPayloadInfo bi = new BlockPayloadInfo
            {
                BlockStartBit = r.Position,
                HasRep = r.ReadBit(),
                IsActor = r.ReadBit(),
                PayloadBits = 0,
                PayloadStartBit = r.Position
            };

            if (bi.IsActor == 0)
            {
                r.ReadSip();
                int stablyBit = r.ReadBit();
                if (bi.HasRep == 1)
                {
                    bi.PayloadBits = 0;
                    bi.PayloadStartBit = r.Position;
                }
                else if (stablyBit == 0)
                {
                    int bNew = r.ReadBit();
                    if (bNew != 0) r.ReadSip();
                    int hasPayload = r.ReadBit();
                    if (hasPayload == 1)
                    {
                        ulong n = r.ReadSip() ?? 0;
                        bi.PayloadBits = (int)n;
                        bi.PayloadStartBit = r.Position;
                        if (n > 0) r.ReadBits((int)n);
                    }
                    else
                    {
                        bi.PayloadBits = 0;
                        bi.PayloadStartBit = r.Position;
                    }
                }
                else
                {
                    bi.PayloadBits = 0;
                    bi.PayloadStartBit = r.Position;
                }
                // Block-level SIP (ReadContentBlockPayload always reads it after sub-path)
                if (hasBlockSip) r.ReadSip();
            }
            else
            {
                ulong n = r.ReadSip() ?? 0;
                bi.PayloadBits = (int)n;
                bi.PayloadStartBit = r.Position;
                if (n > 0) r.ReadBits((int)n);
            }

            return bi;
        }

        private static int FindV3StartRef(ref Ue5BitReader r, bool generated = false)
        {
            SkipToV3Start(ref r, generated);
            return r.Position;
        }

        /// <summary>
        /// Diagnostic test that compares the structure of capture and generated V3 blocks.
        /// This provides visibility into how the generator's output compares to the capture.
        /// </summary>
        /// <summary>
        /// Capture-verified (T2.5 / IDA sub_3F2DA40) V3→post-V3 boundary for the PC spawn:
        /// the content-block stream is exactly TWO blocks; the channel-actor root block
        /// ([0][1]) is the LAST content block and ends at bit 4372; the trailing 492-bit
        /// region is the post-V3 RepLayout substream (GUID-free, byte-identical to the capture).
        /// The content-block walk must stop at the actor-root block — it must NOT re-walk the
        /// 492-bit post-V3 region as phantom content blocks (that was the pre-fix overrun).
        /// NOTE: full post-V3 property-handle decoding requires the verified PC RepLayout
        /// SerializeInt width (a remaining IDA step) and is intentionally NOT asserted here.
        /// </summary>
        [Fact(Skip = "Retired: asserts the old 2-block/4372/492-bit topology. The PC spawn emitter is now fully synthetic (clean SNA + [1][1] no-SIP root props + [0][1] terminator). See PcV3BlockGeneratorTests.GeneratePc_* for the current oracle.")]
        public void V3PostV3Boundary_SyntheticBlockWalkStopsAtActorRoot()
        {
            (SpawnProfile profile, PlayerNetGuidBlock block, ulong pcObj, uint rnd) = GetDefaultSpawnParams();
            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _);

            Ue5BitReader r = new Ue5BitReader(generated, generated.Length * 8);
            SkipToV3Start(ref r, generated: true);
            int v3Start = r.Position;
            int maxHandle = Aoc.GameServer.Protocol.Schemas.AoCPlayerControllerSchema.Properties.Count;
            V3PostV3Result result = V3PostV3Validator.Validate(generated, v3Start, maxHandle);

            _output.WriteLine($"V3PostV3 result: BlockCount={result.BlockCount}, V3EndBit={result.V3EndBit}, V3Start={v3Start}, FirstPostV3Handle={result.FirstPostV3Handle}, HasError={result.HasError}, Overflowed={result.Overflowed}, PostV3BitsConsumed={result.PostV3BitsConsumed}");

            // Exactly two content blocks (destroy + actor-root); walk stops at the actor-root.
            Assert.Equal(2, result.BlockCount);
            Assert.True(result.V3EndBit > v3Start);
            // Actor-root block end == capture-verified post-V3 start.
            Assert.Equal(4372, result.V3EndBit);
            // Trailing RepLayout substream is exactly 492 bits (4372..4864).
            Assert.Equal(492, result.PostV3BitsConsumed);
        }

        /// <summary>
        /// Replaces the stale <c>FirstPostV3Handle == 14</c> assertion (a leftover of the old
        /// 16-block synthetic topology). The grounded, capture-verified post-V3 boundary is
        /// bit 4372 with a 492-bit RepLayout substream; the post-V3 *property handles* are not
        /// asserted because decoding them needs the verified PC RepLayout SerializeInt width
        /// (remaining IDA step). We guard the boundary, not the unverified handle value.
        /// </summary>
        [Fact(Skip = "Retired: asserts the old 4372/492-bit capture-verified topology. The PC spawn emitter is now fully synthetic. See PcV3BlockGeneratorTests.GeneratePc_* for the current oracle.")]
        public void V3PostV3Boundary_SyntheticPostV3BoundaryIsCaptureVerified()
        {
            (SpawnProfile profile, PlayerNetGuidBlock block, ulong pcObj, uint rnd) = GetDefaultSpawnParams();
            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _);

            Ue5BitReader r = new Ue5BitReader(generated, generated.Length * 8);
            SkipToV3Start(ref r, generated: true);
            int v3Start = r.Position;
            int maxHandle = Aoc.GameServer.Protocol.Schemas.AoCPlayerControllerSchema.Properties.Count;
            V3PostV3Result result = V3PostV3Validator.Validate(generated, v3Start, maxHandle);

            // Capture-verified post-V3 boundary (pc_capture_decode_tmp.txt: postV3 start=4372, 492b).
            Assert.Equal(4372, result.V3EndBit);
            Assert.Equal(492, result.PostV3BitsConsumed);
            // Two content blocks total 140 + 106 = 246 bits (4126..4372).
            Assert.Equal(246, result.V3EndBit - v3Start);
        }
    }
}