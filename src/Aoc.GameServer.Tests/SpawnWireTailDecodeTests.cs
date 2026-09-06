using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using static System.IO.File;
using Aoc.GameServer.Wire;
using Xunit.Abstractions;
using Aoc.Protocol.Wire;
using Xunit;


namespace Aoc.GameServer.Tests
{
    public class SpawnWireTailDecodeTests
    {
        private readonly ITestOutputHelper _output;
        public SpawnWireTailDecodeTests(ITestOutputHelper output) => _output = output;

        private static byte[] LoadFixture(string name) => ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

        private static int SkipToSna(byte[] payload, ref Ue5BitReader reader, System.Text.StringBuilder sb)
        {
            int bHasRepLayoutExport = reader.ReadBit();
            uint numGuids = reader.ReadUInt32();
            sb.AppendLine($"export: bHasRepLayoutExport={bHasRepLayoutExport} numGUIDs={numGuids}");
            for (int i = 0; i < numGuids; i++)
            {
                SkipExport(ref reader);
            }
            return reader.Position;
        }

        private static int SkipSna(ref Ue5BitReader reader, System.Text.StringBuilder sb)
        {
            IntrepidNetGuid.Read(ref reader);
            IntrepidNetGuid.Read(ref reader);
            IntrepidNetGuid.Read(ref reader);
            int snaGuidsEnd = reader.Position;
            int hasLoc = reader.ReadBit();
            int quant = 0;
            if (hasLoc == 1)
            {
                quant = reader.ReadBit();
                if (quant == 1)
                {
                    // IDA sub_1D30010 MAIN codec: prefix SerializeInt(128) (v7<<6 | numBits)
                    // + 3x numBits-bit 2's-complement comps. The old SerializeInt(25) prefix
                    // misread the 7-bit prefix as 5 bits and landed 2 bits early.
                    uint prefix = reader.ReadSerializeInt(128);
                    uint numBits = prefix & 0x3F;
                    if (numBits > 0)
                    {
                        reader.ReadBits((int)numBits * 3);
                    }
                    else
                    {
                        reader.ReadBits(64 * 3); // numBits==0: v7 ? 3x doubles : 3x floats
}
                }
            }
            // The writer now emits the 113-bit SNA-caller residual after the flags
            // (fixture 4013..4126, undecoded) — skip it to reach the content blocks.
            reader.Position += Aoc.GameServer.Replay.SpawnHeaderReader.SpawnTailResidualBits;
            return reader.Position;
        }

        private static int[] SkipFlags(ref Ue5BitReader reader, System.Text.StringBuilder sb)
        {
            int hasRot = reader.ReadBit();
            int hasScale = reader.ReadBit();
            int hasVel = reader.ReadBit();
            sb.AppendLine($"hasRot={hasRot} hasScale={hasScale} hasVel={hasVel}");
            return [hasRot, hasScale, hasVel];
        }

        /// <summary>Skip the SYNTHETIC PC SerializeNewActor: 3 GUIDs (actor/archetype/level) + the
        /// MAIN location codec (has + quant + SerializeInt(128) prefix + 3 × numBits comps) +
        /// hasRot/hasScale/hasVel. Unlike the captured fixture path, the synthetic emitter has NO
        /// 113-bit SNA residual after the transform has-bits.</summary>
        private static void SkipPcSnaSynthetic(ref Ue5BitReader reader)
        {
            IntrepidNetGuid.Read(ref reader); // actor
            IntrepidNetGuid.Read(ref reader); // archetype
            IntrepidNetGuid.Read(ref reader); // level
            int hasLoc = reader.ReadBit();
            if (hasLoc == 1)
            {
                int q = reader.ReadBit();
                if (q == 1)
                {
                    uint prefix = reader.ReadSerializeInt(128);
                    uint numBits = prefix & 0x3F;
                    if (numBits > 0) reader.ReadBits((int)numBits * 3);
                    else reader.ReadBits(64 * 3);
                }
            }
            reader.ReadBit(); // hasRot
            reader.ReadBit(); // hasScale
            reader.ReadBit(); // hasVel
            // The PC emitter writes the PC-specific 40-zero-bit post-transform tail
            // (PcV3BlockGenerator.PostTransformTailBits — genuine-capture proven 2026-08-24);
            // skip it to reach the first content block. (The old "SpawnTailResidualBits" model —
            // 0 bits, phantom-113-bit before that — is superseded for the PC path.)
            reader.Position += PcV3BlockGenerator.PostTransformTailBits;
        }

        private static void DecodeBlocks(ref Ue5BitReader reader, System.Text.StringBuilder sb, int depth, int origin, byte[] payload, int maxBlocks = 20)
        {
            int blockIndex = 0;
            while (reader.RemainingBits > 16 && !reader.Overflowed && blockIndex < maxBlocks)
            {
                int blockBit = reader.Position;
                int bhr = reader.ReadBit();
                int bica = reader.ReadBit();
                int relativeOffset = blockBit - origin;
                string indent = new string(' ', depth * 2);
                sb.AppendLine();
                sb.AppendLine($"{indent}block[{blockIndex}] @ bit {blockBit} (rel {relativeOffset}) depth={depth}");
                sb.AppendLine($"{indent}  bHasRepLayout={bhr} bIsChannelActor={bica}");

                if (bhr == 0 && bica == 1) // Actor-root / end marker
                {
                    ulong numBits = reader.ReadSip() ?? 0;
                    sb.AppendLine($"{indent}  -> actor-root / end-marker: numPayloadBits={numBits}");
                    if (numBits == 0)
                    {
                        sb.AppendLine($"{indent}  -> END MARKER");
                        break;
                    }
                    int beforePayload = reader.Position;
                    // Actor-root content without layout: raw property handles (UInt32) + values
                    DecodeActorRootProperties(ref reader, sb, depth + 1, numBits, payload);
                    sb.AppendLine($"{indent}  -> consumed {reader.Position - beforePayload} of {numBits} actor-root bits");
                    if (reader.Position - beforePayload != (int)numBits)
                    {
                        sb.AppendLine($"{indent}  -> !! mismatch: consumed {reader.Position - beforePayload} but expected {numBits}");
                        reader.Position = beforePayload + (int)numBits;
                    }
                }
                else if (bhr == 1 && bica == 0) // Stably-named sub-object
                {
                    sb.AppendLine($"{indent}  -> WriteV3SubObjectStablyNamed");
                    ulong subGuid = reader.ReadSip() ?? 0;
                    int stableBit = reader.ReadBit();
                    sb.AppendLine($"{indent}  subGuid (SIP) = {subGuid} (0x{subGuid:X})");
                    sb.AppendLine($"{indent}  bStablyNamed={stableBit}");
                    if (stableBit == 1)
                    {
                        ulong numBits = reader.ReadSip() ?? 0;
                        sb.AppendLine($"{indent}  numPayloadBits={numBits}");
                        if (numBits > 0)
                        {
                            int beforeSub = reader.Position;
                            DecodeBlocks(ref reader, sb, depth + 1, origin, payload, maxBlocks);
                            sb.AppendLine($"{indent}  -> sub-object block consumed {reader.Position - beforeSub} of {numBits} payload bits");
                            int remaining = (int)numBits - (reader.Position - beforeSub);
                            if (remaining > 0)
                                reader.ReadBits(remaining);
                        }
                    }
                }
                else if (bhr == 0 && bica == 0) // Dynamically-created sub-object
                {
                    sb.AppendLine($"{indent}  -> WriteV3SubObjectCreationDynamic");
                    ulong subGuid = reader.ReadSip() ?? 0;
                    sb.AppendLine($"{indent}  subGuid (SIP) = {subGuid} (0x{subGuid:X})");
                    int stable = reader.ReadBit();
                    sb.AppendLine($"{indent}  bStablyNamed={stable}");
                    if (stable == 0)
                    {
                        int dyn = reader.ReadBit();
                        sb.AppendLine($"{indent}  bIsDynamic={dyn}");
                        int bHasPayload;
                        if (dyn == 1)
                        {
                            ulong classObjId = reader.ReadSip() ?? 0;
                            sb.AppendLine($"{indent}  classObjId (SIP) = {classObjId} (0x{classObjId:X})");
                            sb.AppendLine($"{indent}  -> classObjId matches export[2] (GlobalGMCommands) = {classObjId == 485698175673737329}");
                            sb.AppendLine($"{indent}  -> classObjId matches export[0] (PC_CDO) = {classObjId == 3503756484819958835}");

                            bHasPayload = reader.ReadBit();
                        }
                        else
                        {
                            // bIsDynamic=0: no classObjId field, bHasPayload follows immediately
                            sb.AppendLine($"{indent}  classObjId (SIP) = (none — bIsDynamic=0)");
                            bHasPayload = reader.ReadBit();
                        }
                        sb.AppendLine($"{indent}  bHasPayload={bHasPayload}");
                        if (bHasPayload == 1)
                        {
                            ulong numBits = reader.ReadSip() ?? 0;
                            sb.AppendLine($"{indent}  numPayloadBits={numBits}");
                            if (numBits > 0)
                                reader.ReadBits((int)numBits);
                            sb.AppendLine($"{indent}  -> skipped {numBits} payload bits");
                        }
                        else
                            sb.AppendLine($"{indent}  -> no payload (header only)");
                    }
                    else
                    {
                        sb.AppendLine($"{indent}  bStablyNamed=1: no dynamic fields, no payload");
                    }
                }
                else if (bhr == 1 && bica == 1) // Actor-root WITH layout
                {
                    ulong numBits = reader.ReadSip() ?? 0;
                    sb.AppendLine($"{indent}  -> actor-root WITH layout: numPayloadBits={numBits}");
                    if (numBits == 0)
                    {
                        sb.AppendLine($"{indent}  -> END MARKER (layout variant)");
                        break;
                    }
                    int beforePayload = reader.Position;
                    // The layout-based payload: properties are serialized using the known RepLayout.
                    // Dump the raw payload bits for analysis.
                    DumpPayload(ref reader, sb, depth + 1, numBits, payload);
                    // After dump, reader is past the payload
                    sb.AppendLine($"{indent}  -> consumed {reader.Position - beforePayload} of {numBits} layout bits");
                }
                else
                {
                    sb.AppendLine($"{indent}  -> UNKNOWN FORMAT (bhr={bhr} bica={bica})");
                    break;
                }

                blockIndex++;
            }
        }

        private static void DecodeActorRootProperties(ref Ue5BitReader reader, System.Text.StringBuilder sb,
            int depth, ulong totalBits, byte[] payload)
        {
            string indent = new string(' ', depth * 2);
            int start = reader.Position;
            int propIdx = 0;
            // Actor-root SIP command-tree decoder (IDA sub_1444E55B0 / ReceiveProperties_r),
            // bounded to the payload via sub-reader, like FullReplayReader.
            byte[] payBytes = new byte[((int)totalBits + 7) / 8];
            for (int i = 0; i < (int)totalBits; i++)
                if (reader.ReadBit() != 0) payBytes[i >> 3] |= (byte)(1 << (i & 7));
            Ue5BitReader sub = new Ue5BitReader(payBytes, (int)totalBits);
            List<ActorRootReader.ActorRootEntry> props = ActorRootReader.Decode(ref sub);
            foreach (ActorRootReader.ActorRootEntry cmd in props)
            {
                int propStart = reader.Position;
                int remaining = (int)totalBits - (reader.Position - start);
                sb.AppendLine($"{indent}  cmd[{propIdx}] idx={cmd.CmdIndex} val=[{cmd.RawValue.Length}B] remaining={remaining}b");
                propIdx++;
            }
            // If ActorRootReader read nothing (unknown format), fall through to raw dump
            if (props.Count == 0)
            {
                while (reader.Position - start < (int)totalBits - 32 && !reader.Overflowed && propIdx < 30)
                {
                    int propStart = reader.Position;
                    // FIX: use ReadBits(32) not ReadUInt32() for bit-level alignment
                    uint handle = (uint)reader.ReadBits(32);
                    if (handle == 0 && propIdx == 0)
                    {
                        sb.AppendLine($"{indent}  prop[{propIdx}] handle=0 (maybe end or padding)");
                        break;
                    }
                    int remaining = (int)totalBits - (reader.Position - start);
                    if (remaining <= 0) break;

                    int chunk = Math.Min(remaining, 64);
                    List<string> hexParts = new System.Collections.Generic.List<string>();
                    for (int i = 0; i < chunk; i += 8)
                    {
                        if (reader.Position + i >= payload.Length * 8) break;
                        int saved = reader.Position;
                        reader.Position += i;
                        uint b = reader.ReadUInt8();
                        reader.Position = saved;
                        hexParts.Add($"{b:X2}");
                    }
                    sb.AppendLine($"{indent}  prop[{propIdx}] handle={handle} remaining={remaining}b raw=[{string.Join(" ", hexParts.Take(8))}...]");
                    if (remaining >= 32)
                        reader.ReadBits(32);
                    else
                        reader.ReadBits(remaining);
                    propIdx++;
                }
            }
        }

        private static void DumpPayload(ref Ue5BitReader reader, System.Text.StringBuilder sb,
            int depth, ulong numBits, byte[] payload)
        {
            string indent = new string(' ', depth * 2);
            int startPos = reader.Position;
            sb.AppendLine($"{indent}  payload dump ({numBits} bits at bit {startPos}):");

            if (numBits > 0)
            {
                // Dump first 16 bytes of payload
                int bytes = (int)Math.Min((numBits + 7) / 8, 24);
                List<string> hexParts = new System.Collections.Generic.List<string>();
                for (int i = 0; i < bytes; i++)
                {
                    int saved = reader.Position;
                    reader.Position = startPos + i * 8;
                    byte b = reader.ReadUInt8();
                    reader.Position = saved;
                    hexParts.Add($"{b:X2}");
                }
                sb.AppendLine($"{indent}  hex ({bytes}B): {string.Join(" ", hexParts)}");

                // Decode as RepLayout property-change stream (ReadPropertyChangeHeader handles)
                Ue5BitReader innerReader = new Ue5BitReader(payload, payload.Length * 8);
                innerReader.Position = startPos;
                string innerIndent = new string(' ', (depth + 1) * 2);
                List<ActorRootReader.PropertyChange> props = ActorRootReader.DecodeProperties(
                    ref innerReader, 37, bunchEnd: startPos + (int)numBits);
                if (props.Count > 0)
                {
                    sb.AppendLine($"{innerIndent}  RepLayout properties decoded ({props.Count}):");
                    foreach (ActorRootReader.PropertyChange p in props)
                        sb.AppendLine($"{innerIndent}    handle={p.Handle} payload={p.PayloadBits}b hex=[{Convert.ToHexString(p.RawValue)}]");
                }
                else
                {
                    sb.AppendLine($"{innerIndent}  No RepLayout properties decoded (falling through to GUID scan)");
                }

                // Also scan for 128-bit GUID windows inside the payload
                int payloadStartBit = startPos;
                int payloadEndBit = Math.Min(startPos + (int)numBits, payload.Length * 8);
                List<(int off, ulong obj, uint srv)> guids = new System.Collections.Generic.List<(int off, ulong obj, uint srv)>();
                for (int off = payloadStartBit; off + 128 <= payloadEndBit; off += 8)
                {
                    ulong obj = 0;
                    for (int i = 0; i < 64; i++)
                    {
                        int bp = off + i;
                        if (((payload[bp >> 3] >> (bp & 7)) & 1) != 0)
                            obj |= 1UL << i;
                    }
                    if (obj == 0 || obj >= 16777000UL) continue;
                    uint srv = 0;
                    for (int i = 64; i < 96; i++)
                    {
                        int bp = off + i;
                        if (((payload[bp >> 3] >> (bp & 7)) & 1) != 0)
                            srv |= 1U << (i - 64);
                    }
                    if (srv != 60) continue;
                    uint rnd = 0;
                    for (int i = 96; i < 128; i++)
                    {
                        int bp = off + i;
                        if (((payload[bp >> 3] >> (bp & 7)) & 1) != 0)
                            rnd |= 1U << (i - 96);
                    }
                    if (rnd == 0) continue;
                    guids.Add((off, obj, srv));
                }
                if (guids.Count > 0)
                {
                    sb.AppendLine($"{indent}  128-bit GUIDs in payload ({guids.Count}):");
                    foreach ((int off, ulong obj, uint srv) g in guids)
                        sb.AppendLine($"{indent}    off={g.off} (rel {g.off - payloadStartBit}) obj={g.obj} srv={g.srv}");
                }

                reader.Position = startPos + (int)numBits;
            }
        }

        private static void SkipExport(ref Ue5BitReader reader)
        {
            FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref reader);
            if (g.ObjectId == 0) return;
            int flags = reader.ReadUInt8();
            if ((flags & 1) != 0)
            {
                SkipExport(ref reader);
                reader.ReadFString();
                if ((flags & 4) != 0) reader.ReadUInt32();
            }
        }

        /// <summary>
        /// VERIFIED topology: the capture's V3 content-block stream (blocks 0-10) contains
        /// no GlobalGMCommands class GUID (485698175673737329) inside any block range — the
        /// earlier "block 16 GlobalGMCommands" reading was an artifact of the misaligned
        /// walker. With aligned FindBlockBitRanges the substitution has no window to remap,
        /// so the stale GUID must not appear within any V3 content block range.
        /// </summary>
        /// <summary>
        /// REGRESSION: the SYNTHETIC PC ActorOpen (PcV3BlockGenerator.Build) must walk without
        /// reader overflow and terminate via the [0][1] SIP(0) end marker. The client reads every
        /// object reference as a RAW 128-bit FIntrepidNetworkGUID (IDA sub_141E960); this walker
        /// mirrors that exact decode, so any emitter regression that desyncs the 128-bit read would
        /// surface here as an overflow / lost end marker. Pure first-principles: no captured bytes.
        /// </summary>
        [Fact]
        public void PcV3BlockGenerator_BuiltSpawnsParseWithoutOverflow()
        {
            NetGuidAllocator allocator = new NetGuidAllocator();
            PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("test-player");
            ulong pcObj = block.PlayerController;
            uint pcSrv = 60;
            uint pcRnd = SpawnEmitters.RandomHash(pcObj);

            SpawnProfile profile = new SpawnProfile
            {
                PcChannel = 3,
                PcChSequence = 954,
                CharacterName = "StevenSharif",
                ServerId = pcSrv,
            };

            int payloadBits;
            byte[] payload = PcV3BlockGenerator.Build(pcObj, pcSrv, pcRnd, profile, block, out payloadBits);
            byte[] bunch = PcV3BlockGenerator.BuildBunch(payload, payloadBits, profile);

            Ue5BitReader r = new Ue5BitReader(bunch, 48 + payloadBits);
            StringBuilder sb = new System.Text.StringBuilder();

            // Skip the 48-bit bunch header, then export section + SNA. The SYNTHETIC PC emitter
            // writes a clean SNA (3 GUIDs + MAIN location + hasRot/hasScale/hasVel) with NO captured
            // residual, so we skip SNA directly rather than via SkipSna (which adds the 113-bit
            // captured tail that does not exist here).
            r.ReadBits(48);
            SkipToSna(bunch, ref r, sb);
            SkipPcSnaSynthetic(ref r);

            int contentStart = r.Position;
            int blockIndex = 0;
            bool foundEndMarker = false;
            const int maxBlocks = 20;

            while (r.RemainingBits > 1 && !r.Overflowed && blockIndex < maxBlocks)
            {
                int bhr = r.ReadBit();    // bHasRepLayout
                int bica = r.ReadBit();   // bIsActor

                if (bica == 1) // Actor-root ([1][1]) or end-marker ([0][1] SIP(0))
                {
                    ulong numBits = r.ReadSip() ?? 0;
                    if (numBits == 0) { foundEndMarker = true; break; }
                    r.ReadBits((int)numBits);
                }
                else // bIsActor == 0 -> sub-object (component)
                {
                    // Correct IDA grammar (sub_141E960 / ReadContentBlockHeader):
                    // SubObj (128-bit) + bStablyNamed + (!stably -> [bDeleted + (if !deleted)
                    //   ClassObj(128) + (if !deleted) [bOuterIsActor + (if !outerIsActor) OuterGuid(128)]])
                    //   + SIP(payload).
                    IntrepidNetGuid.Read(ref r); // SubObj (128-bit raw FIntrepidNetworkGUID, IDA sub_141E960)
                    int stably = r.ReadBit();
                    if (stably == 0)
                    {
                        int deleted = r.ReadBit(); // bDeleted (EngineNetVer>=30)
                        if (deleted == 0)
                        {
                            IntrepidNetGuid.Read(ref r); // ClassObj (128-bit)
                            int outerIsActor = r.ReadBit();
                            if (outerIsActor == 0)
                                IntrepidNetGuid.Read(ref r); // OuterGuid (128-bit)
                        }
                        else
                        {
                            r.ReadUInt8(); // CloseReason byte
                        }
                    }
                    ulong npb = r.ReadSip() ?? 0;
                    if (npb > 0) r.ReadBits((int)npb);
                }

                blockIndex++;
            }

            sb.AppendLine($"Built PC spawn: blocks={blockIndex} endMarker={foundEndMarker} overflow={r.Overflowed} remaining={r.RemainingBits}");
            _output.WriteLine(sb.ToString());

            Assert.False(r.Overflowed, "Synthetic PC V3 block walk must not overflow the reader (ContentBlockFail guard)");
            // The genuine PC ActorOpen ends its content-block stream with no explicit terminator;
            // the synthetic emitter matches that — the walk stops when the payload is exhausted.
            // An end-marker ([0][1] SIP(0)) is also acceptable if present.
            Assert.True(foundEndMarker || r.RemainingBits < 8,
                "Synthetic PC V3 block walk must terminate via end marker or clean payload exhaustion");
            // Block count = ROOT [1][1] (possession round: carries the PC property stream
            // incl. the Pawn reference) + one per PcComponentScriptPaths entry.
            Assert.Equal(SpawnEmitters.PcComponentScriptPaths.Length + 1, blockIndex);
        }

        /// <summary>
        /// The GlobalGMCommands export (ObjectId=485698175673737329, capture-verified) is kept
        /// in the builder but UNHOOKED from the default spawn: it is only included when
        /// <c>includeGmCommands</c> is true (GM-flagged account). Normal players get a 2-entry
        /// export section (archetype + level) and must NOT carry the unresolvable GMCommands entry
        /// (which would poison the bunch → ContentBlockFail). GM accounts get the 3rd entry.
        /// </summary>
        [Fact]
        public void PcSpawn_ExportsGlobalGmCommandsClassGuid()
        {
            NetGuidAllocator allocator = new NetGuidAllocator();
            PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("test-player");
            ulong pcObj = block.PlayerController;
            uint pcSrv = 60;
            uint pcRnd = SpawnEmitters.RandomHash(pcObj);
            FIntrepidNetworkGUID pcGuid = new FIntrepidNetworkGUID { ObjectId = pcObj, ServerId = pcSrv, Randomizer = pcRnd };

            // Default (normal player): GMCommands export is NOT included.
            List<ExportEntry> normalExports = SpawnEmitters.BuildPcExportEntries(pcGuid);
            Assert.Equal(2, normalExports.Count);
            Assert.DoesNotContain(normalExports, e => e.Guid.ObjectId == 485698175673737329UL);

            // GM-flagged account: GMCommands export IS included, with the verified shape.
            List<ExportEntry> gmExports = SpawnEmitters.BuildPcExportEntries(pcGuid, includeGmCommands: true);
            Assert.Equal(3, gmExports.Count);

            ExportEntry leaf2 = Assert.Single(gmExports, e => e.Guid.ObjectId == 485698175673737329UL);
            Assert.Equal("GlobalGMCommands", leaf2.Path);
            Assert.True(leaf2.HasChecksum);
            Assert.DoesNotContain(gmExports, e => e.Guid.ObjectId == 48);
            Assert.DoesNotContain(gmExports, e => e.Guid.ObjectId == 12928);
        }

        private static int Count128BitWindows(byte[] data, ulong obj, uint serverId)
        {
            int totalBits = data.Length * 8;
            int hits = 0;
            for (int off = 0; off + 128 <= totalBits; off++)
            {
                ulong wObj = ReadU64Le(data, off);
                uint wSrv = ReadU32Le(data, off + 64);
                if (wObj == obj && wSrv == serverId) hits++;
            }
            return hits;
        }

        private static ulong ReadU64Le(byte[] b, int bitOff)
        {
            ulong v = 0;
            for (int i = 0; i < 64; i++)
            {
                int bp = bitOff + i;
                if (((b[bp >> 3] >> (bp & 7)) & 1) != 0)
                {
                    v |= 1UL << i;
                }
            }
            return v;
        }

        private static uint ReadU32Le(byte[] b, int bitOff)
        {
            uint v = 0;
            for (int i = 0; i < 32; i++)
            {
                int bp = bitOff + i;
                if (((b[bp >> 3] >> (bp & 7)) & 1) != 0)
                {
                    v |= 1U << i;
                }
            }
            return v;
        }

    }
}
