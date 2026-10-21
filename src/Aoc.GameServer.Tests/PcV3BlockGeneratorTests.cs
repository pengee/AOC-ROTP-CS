using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Verifies the synthetic AoCPlayerControllerBP_C actor-open emitter
    /// (<see cref="PcV3BlockGenerator"/>): a SerializeNewActor emitted via the shared
    /// ActorBuilder.WriteSerializeNewActor (actor/archetype/level GUIDs + MAIN location +
    /// rot/scale/vel has=0), followed by the PC-specific 40-zero-bit post-transform tail
    /// (<c>PostTransformTailBits</c>, genuine-capture proven), then the component sub-object
    /// blocks ([0][0] DynamicSubObject, raw 128-bit instance + class GUID, bOuterIsActor=1,
    /// empty payload). No terminal marker is emitted — the genuine stream ends at EOF and the
    /// client's block loop exits on reader exhaustion. No captured fixtures are replayed —
    /// the emitter is first-principles.
    /// </summary>
    public class PcV3BlockGeneratorTests
    {
        [Fact]
        public void GeneratePc_HasCorrectV3BlockStructure()
        {
            SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
            const ulong pcObj = 16777216UL;
            uint rnd = SpawnEmitters.RandomHash(pcObj);
            PlayerNetGuidBlock block = new PlayerNetGuidBlock
            {
                PlayerController = pcObj,
                Pawn = 16777218UL,
                PlayerState = 16777220UL,
            };

            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int payloadBits);
            int v3StartBit = FindV3Boundary(generated);
            int v3Bits = payloadBits - v3StartBit;
            byte[] v3 = ExtractV3Blocks(generated, v3StartBit);
            (List<(bool IsActor, bool HasRep, ulong SubIdx, int Stably, bool ObjectDeleted, int PayloadBits)> blocks, int remaining, bool overflow) = WalkV3(v3, v3Bits);

            // Genuine PC topology (2026-08-25 possession round): SNA + 40-bit zero tail +
            // ROOT block [1][1] carrying the PC RepLayout property stream (incl. the Pawn
            // reference — the possession trigger) + three component [0][0] blocks, EOF.
            Assert.Equal(4, blocks.Count);
            Assert.False(overflow);

            // First block is the channel-actor ROOT ([1][1]) with a non-empty property payload;
            // every following block is a component sub-object [0][0].
            Assert.True(blocks[0].IsActor, "first PC V3 block must be the channel-actor root [x][1]");
            Assert.True(blocks[0].HasRep, "root block carries the RepLayout property payload");
            Assert.True(blocks[0].PayloadBits > 0, "root payload must contain the property stream");
            Assert.All(blocks.Skip(1), b =>
            {
                Assert.False(b.IsActor, "component blocks must be sub-objects [0][0]");
                Assert.False(b.HasRep, "component blocks must be [0][0] (no rep layout)");
            });

            // The stream ends exactly after the last component block: no terminal marker, no
            // trailing bits (the genuine bunch is exhausted by its blocks; the client's loop exits
            // on reader exhaustion and ReceiveProperties terminates on payload exhaustion).
            Assert.Equal(0, remaining);
        }

        [Fact]
        public void GeneratePc_ComponentSubObjectsWellFormed()
        {
            SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
            const ulong pcObj = 16777216UL;
            uint rnd = SpawnEmitters.RandomHash(pcObj);
            PlayerNetGuidBlock block = new PlayerNetGuidBlock
            {
                PlayerController = pcObj,
                Pawn = 16777218UL,
                PlayerState = 16777220UL,
            };

            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int payloadBits);
            int v3Start = FindV3Boundary(generated);

            // Walk the full V3 content-block stream and verify each of the four component
            // sub-objects is wire-well-formed (IDA sub_141E960 / ReadContentBlockHeader):
            //   [bHasRepLayout=0][bIsActor=0]
            //   SubObj   = 128-bit FIntrepidNetworkGUID (instance)
            //   bStablyNamed = 0
            //   bDeleted = 0  -> ClassObj = 128-bit FIntrepidNetworkGUID (class)
            //   bOuterIsActor = 1 (no OuterGuid follows)
            //   SIP(0) empty payload
            Ue5BitReader r = new Ue5BitReader(generated, payloadBits)
            {
                Position = v3Start
            };

            int subs = 0;
            while (r.RemainingBits > 1 && !r.Overflowed)
            {
                int bhr = r.ReadBit();    // bHasRepLayout
                int bica = r.ReadBit();   // bIsActor

                if (bica == 1)
                {
                    // ROOT block [1][1]: SIP(N) + N bits of RepLayout property stream
                    // (possession round 2026-08-25). Skip its payload; component blocks follow.
                    ulong n = r.ReadSip() ?? 0;
                    Assert.True(n > 0, "root payload must be non-empty");
                    r.ReadBits((int)n);
                    continue;
                }

                Assert.Equal(0, bhr);
                Assert.Equal(0, bica);    // every PC V3 block is a [0][0] DynamicSubObject

                FIntrepidNetworkGUID sub = IntrepidNetGuid.Read(ref r);
                Assert.NotEqual(0UL, sub.ObjectId); // component instance GUID is minted (non-zero)
                int stably = r.ReadBit();
                Assert.Equal(0, stably);            // not stably named
                int deleted = r.ReadBit();
                Assert.Equal(0, deleted);          // not deleted -> ClassObj follows
                FIntrepidNetworkGUID cls = IntrepidNetGuid.Read(ref r);
                Assert.NotEqual(0UL, cls.ObjectId); // component class GUID is minted (non-zero)
                int outerIsActor = r.ReadBit();
                Assert.Equal(1, outerIsActor);      // outer is the channel actor (no OuterGuid)
                ulong npb = r.ReadSip() ?? 0;
                Assert.Equal(0UL, npb);             // empty component payload (CDO defaults)
                subs++;
            }

            Assert.Equal(3, subs);
            Assert.False(r.Overflowed);
        }

        /// <summary>
        /// PHASE A (2026-10-12): the root block must carry the GENUINE WALK CHAIN —
        /// [1][1] SIP(345) + [magic=0][SIP(19)][128-bit PlayerState guid][SIP(22)]
        /// [SpawnLocation = 3 raw doubles][SIP(0)] — the client's ONLY legal
        /// property-value path (the r46 law: the [0][1] delta blocks are RPC-only).
        /// Both ordinals and every segment width are bit-anchored against the genuine
        /// 519-bit blob (TmpPcRootChainDecode; status 19 names PlayerState, 22 names
        /// APlayerController.SpawnLocation whose decoded 192-bit value = the fixture's
        /// spawn coordinates). The PS guid must be the SAME construction the ch5 PS open
        /// + AssignOne mint (ObjectId/ServerId/RandomHash) so the client resolves it.
        /// Supersedes the empty-changelist form (still emitted when
        /// AOC_SEND_PC_ROOT_STATE=false — see GeneratePc_RootBlock_GatedOffIsEmptyChangelist).
        /// </summary>
        [Fact]
        public void GeneratePc_RootBlock_CarriesWalkChain()
        {
            SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
            const ulong pcObj = 16777216UL;
            uint rnd = SpawnEmitters.RandomHash(pcObj);
            PlayerNetGuidBlock block = new PlayerNetGuidBlock
            {
                PlayerController = pcObj,
                Pawn = 16777218UL,
                PlayerState = 16777220UL,
            };

            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _);

            // Bit-exact scan for the full chain, regardless of byte alignment.
            int hits = 0;
            for (int p = 0; p + 25 <= generated.Length * 8; p++)
            {
                Ue5BitReader r = new Ue5BitReader(generated, generated.Length * 8)
                {
                    Position = p
                };
                if (r.ReadBit() != 1 || r.ReadBit() != 1) continue;   // [1][1] actor-root block
                if (r.ReadSip() is not (ulong and 345UL)) continue;    // SIP(345) payload length

                if (r.ReadBit() != 0) continue;                        // PreInit magic = 0
                if (r.ReadSip() is not (ulong and 19UL)) continue;     // -> visit 19 = PlayerState
                FIntrepidNetworkGUID psGuid = IntrepidNetGuid.Read(ref r);
                if (psGuid.ObjectId != block.PlayerState) continue;
                if (psGuid.ServerId != profile.ServerId) continue;
                if (psGuid.Randomizer != SpawnEmitters.RandomHash(block.PlayerState)) continue;
                if (r.ReadSip() is not (ulong and 22UL)) continue;     // -> visit 22 = SpawnLocation
                if (BitConverter.Int64BitsToDouble((long)r.ReadUInt64()) != profile.SpawnX) continue;
                if (BitConverter.Int64BitsToDouble((long)r.ReadUInt64()) != profile.SpawnY) continue;
                if (BitConverter.Int64BitsToDouble((long)r.ReadUInt64()) != profile.SpawnZ) continue;
                if (r.ReadSip() is not (ulong and 0UL)) continue;      // terminator
                hits++;
            }
            Assert.Equal(1, hits);
        }

        /// <summary>
        /// The ROLLBACK FORM (AOC_SEND_PC_ROOT_STATE=false): the root block reverts to the
        /// empty changelist [1][1] SIP(9) + payload [magic=0][SIP(0)] — the r40 baseline.
        /// </summary>
        [Fact]
        public void GeneratePc_RootBlock_GatedOffIsEmptyChangelist()
        {
            SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
            const ulong pcObj = 16777216UL;
            uint rnd = SpawnEmitters.RandomHash(pcObj);
            PlayerNetGuidBlock block = new PlayerNetGuidBlock
            {
                PlayerController = pcObj,
                Pawn = 16777218UL,
                PlayerState = 16777220UL,
            };

            byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out _, sendRootState: false);

            int hits = 0;
            for (int p = 0; p + 19 <= generated.Length * 8; p++)
            {
                Ue5BitReader r = new Ue5BitReader(generated, generated.Length * 8)
                {
                    Position = p
                };
                if (r.ReadBit() != 1 || r.ReadBit() != 1) continue;
                if (r.ReadSip() is not (ulong and 9UL)) continue;
                if (r.Position - (p + 2) != 8) continue; // SIP(9) must be the single-byte form

                if (r.ReadBit() != 0) continue;          // PreInit magic = 0 (no 0xABADF00D dword)
                if (r.ReadSip() is not (ulong and 0UL)) continue; // firstDataNodeIdx = 0: terminator
                hits++;
            }
            Assert.Equal(1, hits);
        }

        // ── Helpers ──────────────────────────────────────────────

        private static int FindV3Boundary(byte[] payload)
        {
            Ue5BitReader r = new Ue5BitReader(payload, payload.Length * 8);

            // Skip export section
            r.ReadBit(); // bHasRepLayoutExport
            uint numGuids = r.ReadUInt32();
            for (int i = 0; i < numGuids; i++)
            {
                SkipExport(ref r);
            }

            // Skip SNA: 3 x 128-bit GUIDs
            IntrepidNetGuid.Read(ref r);
            IntrepidNetGuid.Read(ref r);
            IntrepidNetGuid.Read(ref r);

            // Skip location (IDA sub_1D30010 MAIN codec): has(1) + q(1) + prefix SerializeInt(128)
            // + comps (numBits * 3 bits, or 3 doubles when numBits==0).
            if (r.ReadBit() != 0 && r.ReadBit() != 0)
            {
                uint prefix = r.ReadSerializeInt(128); // v7=(prefix>>6) | numBits=(prefix&0x3F)
                uint numBits = prefix & 0x3F;
                if (numBits > 0)
                {
                    r.ReadBits((int)numBits * 3);
                }
                else
                {
                    r.ReadBits(64 * 3);
                }
            }

            // Skip rot/scale/vel has-flags (3 bits), then the PC-specific post-transform tail
            // (PostTransformTailBits = 40 zero bits — genuine-capture proven; the live client
            // consumes exactly these bits before its first content-block read).
            r.ReadBit(); // hasRot
            r.ReadBit(); // hasScale
            r.ReadBit(); // hasVel
            r.Position += PcV3BlockGenerator.PostTransformTailBits;

            return r.Position;
        }

        private static byte[] ExtractV3Blocks(byte[] payload, int startBit)
        {
            int totalBits = payload.Length * 8 - startBit;
            byte[] result = new byte[(totalBits + 7) / 8];
            for (int i = 0; i < totalBits; i++)
            {
                int srcByte = (startBit + i) >> 3;
                int srcBit = (startBit + i) & 7;
                if (((payload[srcByte] >> srcBit) & 1) != 0)
                    result[i >> 3] |= (byte)(1 << (i & 7));
            }
            return result;
        }

        private static void SkipExport(ref Ue5BitReader r)
        {
            FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
            
            if (g.ObjectId == 0) { return; }
            
            int flags = r.ReadUInt8();
            
            if ((flags & 1) == 0) { return; }
            
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }

        private static (List<(bool IsActor, bool HasRep, ulong SubIdx, int Stably, bool ObjectDeleted, int PayloadBits)> blocks, int remainingBits, bool overflow)
            WalkV3(byte[] v3, int v3Bits)
        {
            Ue5BitReader r = new Ue5BitReader(v3, v3Bits);
            List<(bool, bool, ulong, int, bool, int)> blocks = new List<(bool, bool, ulong, int, bool, int)>();
            while (r.RemainingBits > 1 && !r.Overflowed)
            {
                int bhr = r.ReadBit();
                int bica = r.ReadBit();

                if (bica == 1)
                {
                    ulong n = r.ReadSip() ?? 0;
                    if (n == 0) break; // V3 end marker (zero-payload actor-root terminator)
                    r.ReadBits((int)n);
                    blocks.Add((true, bhr == 1, 0, 0, false, (int)n));
                    // Continue the walk so the trailing zero-payload terminator is consumed
                    // and RemainingBits lands at zero.
                }
                else
                {
                    // Sub-object reference — IDA-confirmed raw 128-bit FIntrepidNetworkGUID
                    // (sub_141E960): SubObj GUID, then bStablyNamed, then (NetVer>=30) bDeleted,
                    // then ClassObj 128-bit (if not deleted), then bOuterIsActor, then SIP(payload).
                    IntrepidNetGuid.Read(ref r); // SubObj (128-bit)
                    int stably = r.ReadBit();
                    bool deleted = false;
                    int pb = 0;
                    if (stably == 0)
                    {
                        deleted = r.ReadBit() == 1; // bDeleted (EngineNetVer>=30)
                        if (!deleted)
                        {
                            IntrepidNetGuid.Read(ref r); // ClassObj (128-bit)
                        }
                        else
                        {
                            r.ReadUInt8(); // CloseReason byte
                        }
                        int outerIsActor = r.ReadBit();
                        if (outerIsActor == 0)
                        {
                            IntrepidNetGuid.Read(ref r); // OuterGuid (128-bit)
                        }
                        ulong npb = r.ReadSip() ?? 0;
                        pb = (int)npb;
                        if (pb > 0)
                        {
                            r.ReadBits(pb);
                        }
                    }
                    blocks.Add((false, bhr == 1, 0, stably, deleted, pb));
                }
            }
            return (blocks, r.RemainingBits, r.Overflowed);
        }
    }
}
