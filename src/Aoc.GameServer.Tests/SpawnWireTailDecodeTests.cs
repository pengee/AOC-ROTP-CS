using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class SpawnWireTailDecodeTests
{
    private readonly ITestOutputHelper _output;
    public SpawnWireTailDecodeTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    [Fact]
    public void DecodeTailV3ContentBlocks()
    {
        byte[] payload = LoadFixture("captured_pc_spawn_reassembled.bin");
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"full payload: {payload.Length}B = {payload.Length * 8} bits");
        sb.AppendLine();

        var reader = new Ue5BitReader(payload, payload.Length * 8);

        int exportEnd = SkipToSna(payload, ref reader, sb);
        int snaEnd = SkipSna(ref reader, sb);
        sb.AppendLine($"SNA: ends at bit {snaEnd}");
        sb.AppendLine($"  export ends at {exportEnd} ({(exportEnd + 7) / 8}B); SNA = {snaEnd - exportEnd}b");

        int[] flagBits = SkipFlags(ref reader, sb);
        int contentStart = reader.Position;
        sb.AppendLine();
        sb.AppendLine($"=== V3 Content Block Stream (starting at bit {contentStart}) ===");

        DecodeBlocks(ref reader, sb, 0, contentStart, payload);

        sb.AppendLine();
        sb.AppendLine($"=== end at bit {reader.Position} (remaining {reader.RemainingBits} bits) ===");

        string text = sb.ToString();
        _output.WriteLine(text);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "tail_v3_decode.txt"), text);
    }

    private static int SkipToSna(byte[] payload, ref Ue5BitReader reader, System.Text.StringBuilder sb)
    {
        int bHasRepLayoutExport = reader.ReadBit();
        uint numGuids = reader.ReadUInt32();
        sb.AppendLine($"export: bHasRepLayoutExport={bHasRepLayoutExport} numGUIDs={numGuids}");
        for (int i = 0; i < numGuids; i++)
            SkipExport(ref reader);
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
                    reader.ReadBits((int)numBits * 3);
                else
                    reader.ReadBits(64 * 3); // numBits==0: v7 ? 3x doubles : 3x floats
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

    private static void DecodeBlocks(ref Ue5BitReader reader, System.Text.StringBuilder sb,
        int depth, int origin, byte[] payload, int maxBlocks = 20)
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
        var sub = new Ue5BitReader(payBytes, (int)totalBits);
        var props = ActorRootReader.Decode(ref sub);
        foreach (var cmd in props)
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
                var hexParts = new System.Collections.Generic.List<string>();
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
            var hexParts = new System.Collections.Generic.List<string>();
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
            var innerReader = new Ue5BitReader(payload, payload.Length * 8);
            innerReader.Position = startPos;
            string innerIndent = new string(' ', (depth + 1) * 2);
            var props = ActorRootReader.DecodeProperties(
                ref innerReader, 37, bunchEnd: startPos + (int)numBits);
            if (props.Count > 0)
            {
                sb.AppendLine($"{innerIndent}  RepLayout properties decoded ({props.Count}):");
                foreach (var p in props)
                    sb.AppendLine($"{innerIndent}    handle={p.Handle} payload={p.PayloadBits}b hex=[{Convert.ToHexString(p.RawValue)}]");
            }
            else
            {
                sb.AppendLine($"{innerIndent}  No RepLayout properties decoded (falling through to GUID scan)");
            }

            // Also scan for 128-bit GUID windows inside the payload
            int payloadStartBit = startPos;
            int payloadEndBit = Math.Min(startPos + (int)numBits, payload.Length * 8);
            var guids = new System.Collections.Generic.List<(int off, ulong obj, uint srv)>();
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
                foreach (var g in guids)
                    sb.AppendLine($"{indent}    off={g.off} (rel {g.off - payloadStartBit}) obj={g.obj} srv={g.srv}");
            }

            reader.Position = startPos + (int)numBits;
        }
    }

    private static void SkipExport(ref Ue5BitReader reader)
    {
        var g = IntrepidNetGuid.Read(ref reader);
        if (g.ObjectId == 0) return;
        int flags = reader.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipExport(ref reader);
            reader.ReadFString();
            if ((flags & 4) != 0) reader.ReadUInt32();
        }
    }

    [Fact]
    public void TruncateBeforeBlockIndex_ProducesParseableStream()
    {
        byte[] payload = LoadFixture("captured_pc_spawn_reassembled.bin");
        byte[] v3Blocks = V3BlockSplicer.ExtractV3Blocks(payload);
        int originalBits = v3Blocks.Length * 8;

        // Truncate before block index 16 (beyond the verified 11 content blocks 0-10)
        byte[] truncated = V3BlockSplicer.TruncateBeforeBlockIndex(v3Blocks, 16);

        Assert.NotNull(truncated);
        Assert.True(truncated.Length > 0, "Truncated output should not be empty");

        // Verify the truncated stream is parseable and does NOT overflow
        var reader = new Ue5BitReader(truncated, truncated.Length * 8);
        int blockIndex = 0;
        int maxBlocks = 20;
        while (reader.RemainingBits > 16 && !reader.Overflowed && blockIndex < maxBlocks)
        {
            int bhr = reader.ReadBit();
            int bica = reader.ReadBit();

            if (bhr == 0 && bica == 1) // Actor-root / end-marker
            {
                ulong numBits = reader.ReadSip() ?? 0;
                if (numBits == 0) break; // End marker
                reader.ReadBits((int)numBits);
            }
            else if (bhr == 1 && bica == 0) // Stably-named
            {
                reader.ReadSip();
                reader.ReadBit(); // bStablyNamed — no payload field follows
            }
            else if (bhr == 0 && bica == 0) // Dynamic sub-object
            {
                int beforeSub = reader.Position;
                ulong subGuid = reader.ReadSip() ?? 0;
                if (subGuid > 65535)
                {
                    reader.Position = beforeSub;
                    IntrepidNetGuid.Read(ref reader); // full 128-bit GUID sub-path (block 9)
                }
                int stable = reader.ReadBit();
                if (stable == 0)
                {
                    int dyn = reader.ReadBit();
                    if (dyn == 1)
                    {
                        // Verified: bNew=1 path has classObjId but NO hasPayload field (block 9)
                        reader.ReadSip();
                    }
                    else
                    {
                        int hp = reader.ReadBit();
                        if (hp == 1)
                        {
                            ulong nb = reader.ReadSip() ?? 0;
                            if (nb > 0) reader.ReadBits((int)nb);
                        }
                    }
                }
            }
            else // bhr == 1 && bica == 1 -> Actor-root with layout
            {
                ulong numBits = reader.ReadSip() ?? 0;
                if (numBits == 0) break;
                reader.ReadBits((int)numBits);
            }

            blockIndex++;
        }

        // The reader should NOT have overflowed
        Assert.False(reader.Overflowed, "Truncated V3 stream should not overflow reader");
        // Should have ended with end marker, not hit maxBlocks
        Assert.True(blockIndex < maxBlocks, "Should have terminated via end marker before max blocks");
        // Block index should be less than 16 (block 16 was stripped)
        Assert.True(blockIndex <= 16, $"Should have stopped before or at block 16, got block {blockIndex}");

        _output.WriteLine($"Truncated V3: original {originalBits}b → truncated {truncated.Length * 8}b, parsed {blockIndex} blocks");
    }
    [Fact]
    public void VerifyBuiltPcSpawnV3Blocks()
    {
        byte[] capturedPayload = LoadFixture("captured_pc_spawn_reassembled.bin");

        var allocator = new NetGuidAllocator();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("test-player");

        SpawnProfile profile = new SpawnProfile
        {
            PcChannel = 3,
            PcChSequence = 954,
            CharacterName = "StevenSharif",
            ServerId = 60,
        };

        byte[] output = SpawnEmitters.BuildPcSpawnFromCaptured(capturedPayload, block, profile);

        var r = new Ue5BitReader(output, output.Length * 8);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"BuildPcSpawnFromCaptured output: {output.Length}B = {output.Length * 8} bits");
        sb.AppendLine();

        // Skip the 48-bit bunch header
        r.ReadBits(48);
        int payloadStart = r.Position;
        sb.AppendLine($"Skipped 48-bit bunch header, payload at bit {payloadStart}");
        sb.AppendLine();

        // Use existing helpers to skip export + SNA + flags
        SkipToSna(output, ref r, sb);
        SkipSna(ref r, sb);
        SkipFlags(ref r, sb);

        int contentStart = r.Position;
        sb.AppendLine();
        sb.AppendLine($"=== V3 Content Block Stream (starting at bit {contentStart}) ===");

        // Decode V3 blocks with full tracking
        int blockIndex = 0;
        bool foundEndMarker = false;
        bool sawGlobalGmCommands = false;
        const int maxBlocks = 20;

        while (r.RemainingBits > 16 && !r.Overflowed && blockIndex < maxBlocks)
        {
            int blockBit = r.Position;
            int bhr = r.ReadBit();
            int bica = r.ReadBit();
            int relOff = blockBit - contentStart;

            sb.AppendLine();
            sb.AppendLine($"block[{blockIndex}] @ bit {blockBit} (rel {relOff}): bhr={bhr} bica={bica}");

            if (bhr == 0 && bica == 1) // Actor-root / end-marker
            {
                ulong numBits = r.ReadSip() ?? 0;
                sb.AppendLine($"  numPayloadBits={numBits}");
                if (numBits == 0)
                {
                    sb.AppendLine($"  -> END MARKER");
                    foundEndMarker = true;
                    break;
                }
                sb.AppendLine($"  -> actor-root content block with {numBits} payload bits (skipping)");
                r.ReadBits((int)numBits);
            }
            else if (bhr == 0 && bica == 0) // Dynamic sub-object creation
            {
                int beforeSub = r.Position;
                ulong subGuid = r.ReadSip() ?? 0;
                if (subGuid > 65535)
                {
                    r.Position = beforeSub;
                    IntrepidNetGuid.Read(ref r); // full 128-bit GUID sub-path (block 9)
                    sb.AppendLine($"  -> dynamic sub-object: full 128-bit GUID sub-path");
                }
                int stable = r.ReadBit();
                int dyn = r.ReadBit();
                sb.AppendLine($"  -> dynamic sub-object: subGuid={subGuid} (0x{subGuid:X}) stable={stable} dyn={dyn}");

                if (dyn == 1)
                {
                    ulong? classObjId = r.ReadSip();
                    sb.AppendLine($"  classObjId={classObjId} (0x{classObjId:X})");
                    if (classObjId == 12928 || classObjId == 485698175673737329)
                    {
                        sawGlobalGmCommands = true;
                        sb.AppendLine($"  *** BLOCK 16 (GlobalGMCommands) IS PRESENT ***");
                    }
                    // Verified: bNew=1 path has NO hasPayload field (block 9)
                }
                else
                {
                    int bHasPayload = r.ReadBit();
                    sb.AppendLine($"  bHasPayload={bHasPayload}");
                    if (bHasPayload == 1)
                    {
                        ulong nbits = r.ReadSip() ?? 0;
                        sb.AppendLine($"  numPayloadBits={nbits}");
                        if (nbits > 0) r.ReadBits((int)nbits);
                    }
                }
            }
            else if (bhr == 1 && bica == 0) // Stably-named sub-object
            {
                ulong subGuid = r.ReadSip() ?? 0;
                int stableBit = r.ReadBit();
                sb.AppendLine($"  -> stably-named sub-object: subGuid={subGuid} stable={stableBit}");
                // [1][0] blocks have NO payload field — terminates after bStablyNamed
            }
            else // bhr == 1 && bica == 1: Actor-root with RepLayout
            {
                ulong numBits = r.ReadSip() ?? 0;
                sb.AppendLine($"  -> actor-root WITH layout: numBits={numBits}");
                if (numBits == 0)
                {
                    sb.AppendLine($"  -> END MARKER (layout variant)");
                    foundEndMarker = true;
                    break;
                }
                r.ReadBits((int)numBits);
            }

            blockIndex++;
        }

        sb.AppendLine();
        sb.AppendLine($"=== Summary ===");
        sb.AppendLine($"Content blocks decoded: {blockIndex}");
        sb.AppendLine($"End marker found: {foundEndMarker}");
        sb.AppendLine($"GlobalGMCommands (block 16) present: {sawGlobalGmCommands}");
        sb.AppendLine($"Reader: pos={r.Position} overflow={r.Overflowed} remaining={r.RemainingBits}");
        sb.AppendLine($"Remaining bytes: {r.RemainingBits / 8}");
        if (r.RemainingBits >= 8)
        {
            int savePos = r.Position;
            var tail = new System.Collections.Generic.List<string>();
            for (int i = 0; i < System.Math.Min(r.RemainingBits / 8, 32); i++)
            {
                tail.Add($"{r.ReadUInt8():X2}");
            }
            sb.AppendLine($"Tail bytes: {string.Join(" ", tail)}");
            r.Position = savePos;
        }

        string text = sb.ToString();
        _output.WriteLine(text);
        System.IO.File.WriteAllText(
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "verify_built_pc_spawn_v3.txt"), text);

        // === ASSERTIONS ===
        // With the corrected V3 extraction (no spurious leading-bit read), the
        // captured PC payload has 13 valid blocks matching the ground-truth decoder.
        Assert.True(blockIndex >= 13,
            $"Block count {blockIndex} should be at least 13 (ground-truth valid blocks)");
    }

    /// <summary>
    /// VERIFIED topology: the capture's V3 content-block stream (blocks 0-10) contains
    /// no GlobalGMCommands class GUID (485698175673737329) inside any block range — the
    /// earlier "block 16 GlobalGMCommands" reading was an artifact of the misaligned
    /// walker. With aligned FindBlockBitRanges the substitution has no window to remap,
    /// so the stale GUID must not appear within any V3 content block range.
    /// </summary>
    [Fact]
    public void PcSpawn_NoStaleGmCommandsGuidInsideV3Blocks()
    {
        byte[] capturedPayload = LoadFixture("captured_pc_spawn_reassembled.bin");
        byte[] v3Blocks = V3BlockSplicer.ExtractV3Blocks(capturedPayload);
        var ranges = V3BlockSplicer.FindBlockBitRanges(v3Blocks);

        // Aligned walker must find the 11 verified content blocks (0-10).
        Assert.True(ranges.Count >= 11, $"Aligned walker must find >= 11 V3 blocks, got {ranges.Count}");

        int staleInBlocks = 0;
        foreach (var (start, end) in ranges)
        {
            for (int off = start; off + 128 <= end; off++)
            {
                if (ReadU64Le(v3Blocks, off) == 485698175673737329UL && ReadU32Le(v3Blocks, off + 64) == 0)
                    staleInBlocks++;
            }
        }
        Assert.Equal(0, staleInBlocks);
    }

    /// <summary>
    /// BuildPcExportEntries publishes 3 entries: PC archetype, PersistentLevel,
    /// and GlobalGMCommands class (ObjectId=485698175673737329, capture-verified).
    /// The old ObjectId=12928 was never exported by the real server; the client
    /// resolves the post-V3 tail's sub-object class from the 485... export.
    /// </summary>
    [Fact]
    public void PcSpawn_ExportsGlobalGmCommandsClassGuid()
    {
        var allocator = new NetGuidAllocator();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("test-player");
        ulong pcObj = block.PlayerController;
        uint pcSrv = 60;
        uint pcRnd = SpawnEmitters.RndFor(pcObj);
        FIntrepidNetworkGUID pcGuid = new FIntrepidNetworkGUID { ObjectId = pcObj, ServerId = pcSrv, Randomizer = pcRnd };
        var exports = SpawnEmitters.BuildPcExportEntries(pcGuid);
        Assert.Equal(3, exports.Count);

        ExportEntry leaf2 = Assert.Single(exports, e => e.Guid.ObjectId == 485698175673737329UL);
        Assert.Equal("GlobalGMCommands", leaf2.Path);
        Assert.True(leaf2.HasChecksum);
        Assert.DoesNotContain(exports, e => e.Guid.ObjectId == 48);
        Assert.DoesNotContain(exports, e => e.Guid.ObjectId == 12928);

        SpawnProfile profile = new SpawnProfile
        {
            PcChannel = 3,
            PcChSequence = 954,
            CharacterName = "StevenSharif",
            ServerId = 60,
        };

        byte[] capturedPayload = LoadFixture("captured_pc_spawn_reassembled.bin");
        byte[] output = SpawnEmitters.BuildPcSpawnFromCaptured(capturedPayload, block, profile);

        // Walk the export section of the built output. Assert the capture-verified
        // GlobalGMCommands class GUID appears as a 128-bit window.
        int hits = Count128BitWindows(output, 485698175673737329UL, 0);
        _output.WriteLine($"GUID 485698175673737329 windows in built PC spawn output: {hits}");
        Assert.True(hits > 0, "GUID 485698175673737329 (GlobalGMCommands class) must be present in the PC spawn export section");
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
                v |= 1UL << i;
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
                v |= 1U << i;
        }
        return v;
    }

}
