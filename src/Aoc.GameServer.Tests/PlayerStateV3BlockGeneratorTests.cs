using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Xunit.Abstractions;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Round-trip check for the PlayerState actor-open emitter. Since live run #4 (the stub's
    /// hypothesized stably-named block crashed the real client with "Stably named sub-object
    /// not found" → engine RequestExit), the P3-minimal emit is exports(arch+level)+SNA ONLY —
    /// no V3 content blocks (the client's block loop exits on reader exhaustion, the
    /// configuration proven on the PC channel). This test pins that contract: the archetype/level
    /// GUIDs decode from the export section + SNA, and zero content blocks follow.
    /// </summary>
    public class PlayerStateV3BlockGeneratorTests
    {
        private readonly ITestOutputHelper _output;
        public PlayerStateV3BlockGeneratorTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Build_EmitsSnaOnly_NoContentBlocks()
        {
            ulong psObj = 0x9A78_1234_5678_9ABCUL;
            uint serverId = 60;
            uint random = SpawnEmitters.RandomHash(psObj);
            SpawnProfile profile = new SpawnProfile();
            PlayerNetGuidBlock block = default(PlayerNetGuidBlock);

            byte[] payload = PlayerStateV3BlockGenerator.Build(psObj, serverId, random, profile, block, out int payloadBits);
            _output.WriteLine($"[PS emitter] payloadBits={payloadBits} bytes={payload.Length}");

            int v3Start = FindV3Boundary(payload);
            (List<Block> blocks, int remaining, bool overflow) = WalkV3(payload, v3Start, payloadBits - v3Start);

            _output.WriteLine($"v3Start={v3Start} blocks={blocks.Count} remaining={remaining} overflow={overflow}");

            Assert.False(overflow, $"PS walk overflowed; remaining={remaining}");
            // SNA-only: no content blocks; only byte padding may remain after the SNA end.
            Assert.Empty(blocks);
            Assert.True(remaining <= 7, $"only byte-padding may remain, got {remaining}");
        }

        private sealed record Block(bool IsActor, bool HasRep, ulong SubObjId, bool Stably, int PayloadBits);

        // ── Synthetic-aware decode helpers (mirror PcV3BlockGeneratorTests, corrected to terminate
        //    only on [0][1] 0-payload, so the genuine PS empty [1][1] Blk3 does NOT terminate) ──

        private static int FindV3Boundary(byte[] payload)
        {
            Ue5BitReader r = new Ue5BitReader(payload, payload.Length * 8);
            r.ReadBit(); // bHasRepLayoutExport
            uint numGuids = r.ReadUInt32();
            for (int i = 0; i < numGuids; i++)
                SkipExport(ref r);

            IntrepidNetGuid.Read(ref r); // actor
            IntrepidNetGuid.Read(ref r); // archetype
            IntrepidNetGuid.Read(ref r); // level

            // Location (MAIN codec): has(1) + (if has) q(1) + prefix SerializeInt(128) + comps.
            // PS SNA has no location, so has=0 and this whole branch is skipped.
            if (r.ReadBit() != 0 && r.ReadBit() != 0)
            {
                uint prefix = r.ReadSerializeInt(128);
                uint numBits = prefix & 0x3F;
                if (numBits > 0) r.ReadBits((int)numBits * 3);
                else r.ReadBits(64 * 3);
            }
            r.ReadBit(); // hasRot
            r.ReadBit(); // hasScale
            r.ReadBit(); // hasVel
            return r.Position;
        }

        private static (List<Block> blocks, int remaining, bool overflow) WalkV3(byte[] payload, int startBit, int v3Bits)
        {
            // Bound the reader at the SNA end (v3Bits): the real client's bunch reader bounds at
            // BunchDataBits, so trailing byte-padding bits are never read as block headers.
            Ue5BitReader r = new Ue5BitReader(payload, startBit + v3Bits)
            {
                Position = startBit
            };
            List<Block> blocks = [];
            while (r.RemainingBits > 1 && !r.Overflowed)
            {
                int bhr = r.ReadBit();   // bHasRepLayout
                int bica = r.ReadBit();  // bIsActor

                if (bica == 1)
                {
                    ulong n = r.ReadSip() ?? 0;
                    // Terminator: actor-root WITHOUT rep layout ([0][1]) with 0 payload.
                    if (bhr == 0 && n == 0) break;
                    if (n > 0) r.ReadBits((int)n);
                    blocks.Add(new Block(true, bhr == 1, 0, false, (int)n));
                }
                else
                {
                    // Sub-object reference — IDA-confirmed raw 128-bit FIntrepidNetworkGUID
                    // (sub_141E960): instance GUID, then bStablyNamed, then (if not stably) bIsDynamic,
                    // then bHasPayload. The PS emitter writes dynamic sub-objects with bIsDynamic=0
                    // (no inline class GUID — STUB, pending P1 class-identity resolution), so the
                    // [1] class branch below is dead here.
                    IntrepidNetGuid.Read(ref r); // instance (128-bit raw GUID)
                    int stably = r.ReadBit();
                    int pb = 0;
                    if (stably == 0)
                    {
                        int dyn = r.ReadBit();
                        if (dyn == 1)
                        {
                            IntrepidNetGuid.Read(ref r); // class GUID (128-bit) — only if bIsDynamic==1
                        }
                        int hp = r.ReadBit(); // bHasPayload
                        if (hp == 1) { pb = (int)(r.ReadSip() ?? 0); if (pb > 0) r.ReadBits(pb); }
                    }
                    else
                    {
                        // stably==1: no payload field follows.
                    }
                    blocks.Add(new Block(false, bhr == 1, 0, stably == 1, pb));
                }
            }
            return (blocks, r.RemainingBits, r.Overflowed);
        }

        private static void SkipExport(ref Ue5BitReader r)
        {
            FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
            if (g.ObjectId == 0) return;
            int flags = r.ReadUInt8();
            
            if ((flags & 1) == 0) { return; }
            
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }
    }
}
