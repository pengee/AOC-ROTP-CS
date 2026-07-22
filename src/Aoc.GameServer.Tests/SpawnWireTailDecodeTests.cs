using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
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
                uint bits = reader.ReadSerializeInt(25);
                reader.ReadBits((int)bits);
                reader.ReadBits((int)bits);
                reader.ReadBits((int)bits);
            }
        }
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
        while (reader.Position - start < (int)totalBits - 32 && !reader.Overflowed && propIdx < 30)
        {
            int propStart = reader.Position;
            uint handle = reader.ReadUInt32();
            if (handle == 0 && propIdx == 0)
            {
                // May be end-of-props or misalignment
                sb.AppendLine($"{indent}  prop[{propIdx}] handle=0 (maybe end or padding)");
                break;
            }
            int remaining = (int)totalBits - (reader.Position - start);
            if (remaining <= 0) break;

            // Dump value as raw hex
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

            // Actually consume the value using UInt32 chunks to advance reader
            if (remaining >= 32)
                reader.ReadUInt32();
            else
                reader.ReadBits(remaining);

            propIdx++;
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

            // Now try to decode V3 content blocks WITHIN this payload
            // Save position, decode inner blocks, restore
            var innerReader = new Ue5BitReader(payload, payload.Length * 8);
            innerReader.Position = startPos;
            int innerEnd = startPos + (int)numBits;
            int innerBlocks = 0;
            string innerIndent = new string(' ', (depth + 1) * 2);
            while (innerReader.Position + 16 <= innerEnd && !innerReader.Overflowed && innerBlocks < 10)
            {
                int bhr = innerReader.ReadBit();
                int bica = innerReader.ReadBit();
                if (innerReader.Position > innerEnd) break;

                sb.AppendLine($"{innerIndent}  inner_block[{innerBlocks}] @ bit {innerReader.Position} (bhr={bhr} bica={bica})");

                if (bhr == 0 && bica == 1)
                {
                    ulong nib = innerReader.ReadSip() ?? 0;
                    sb.AppendLine($"{innerIndent}    actor-root: numBits={nib}");
                    if (nib == 0) break;
                    if (innerReader.Position + (int)nib <= innerEnd)
                        innerReader.ReadBits((int)nib);
                    break;
                }
                else if (bhr == 0 && bica == 0)
                {
                    ulong sg = innerReader.ReadSip() ?? 0;
                    int s = innerReader.ReadBit();
                    int d = innerReader.ReadBit();
                    if (d == 1)
                    {
                        ulong cid = innerReader.ReadSip() ?? 0;
                        int bhp = innerReader.ReadBit();
                        sb.AppendLine($"{innerIndent}    dynamic: subGuid={sg} stable={s} dyn={d} classObjId={cid} hasPayload={bhp}");
                        sb.AppendLine($"{innerIndent}      classObjId==export[2]={cid == 485698175673737329}");
                        if (bhp == 1)
                        {
                            ulong nib = innerReader.ReadSip() ?? 0;
                            sb.AppendLine($"{innerIndent}      numPayloadBits={nib}");
                            if (nib > 0 && innerReader.Position + (int)nib <= innerEnd)
                                innerReader.ReadBits((int)nib);
                        }
                    }
                    else
                    {
                        int bhp = innerReader.ReadBit();
                        sb.AppendLine($"{innerIndent}    dynamic: subGuid={sg} stable={s} dyn={d} classObjId=(none) hasPayload={bhp}");
                    }
                }
                else if (bhr == 1 && bica == 0)
                {
                    ulong sg = innerReader.ReadSip() ?? 0;
                    int sn = innerReader.ReadBit();
                    sb.AppendLine($"{innerIndent}    stably-named: subGuid={sg} stable={sn}");
                    // [1][0] blocks have NO payload field — terminates after bStablyNamed
                }
                else
                {
                    sb.AppendLine($"{innerIndent}    unknown (bhr={bhr} bica={bica})");
                    break;
                }
                innerBlocks++;
                if (innerReader.Position >= innerEnd) break;
            }
            sb.AppendLine($"{innerIndent}  inner blocks decoded: {innerBlocks}");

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
    public void TruncateBeforeBlock16_StripsGlobalGMCommands()
    {
        byte[] payload = LoadFixture("captured_pc_spawn_reassembled.bin");
        byte[] v3Blocks = V3BlockSplicer.ExtractV3Blocks(payload);
        int originalBits = v3Blocks.Length * 8;

        // Truncate before block index 16 (GlobalGMCommands dynamic sub-object)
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
                reader.ReadSip();
                int stable = reader.ReadBit();
                int dyn = reader.ReadBit();
                if (dyn == 1)
                {
                    reader.ReadSip();
                    int hp = reader.ReadBit();
                    if (hp == 1)
                    {
                        ulong nb = reader.ReadSip() ?? 0;
                        if (nb > 0) reader.ReadBits((int)nb);
                    }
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
                ulong subGuid = r.ReadSip() ?? 0;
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
                }

                int bHasPayload = r.ReadBit();
                sb.AppendLine($"  bHasPayload={bHasPayload}");
                if (bHasPayload == 1)
                {
                    ulong nbits = r.ReadSip() ?? 0;
                    sb.AppendLine($"  numPayloadBits={nbits}");
                    if (nbits > 0) r.ReadBits((int)nbits);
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
    /// Regression test: the captured PC payload references the GlobalGMCommands class
    /// by its full 128-bit GUID 485698175673737329 in V3 sub-object creation blocks.
    /// After substitution, that stale value MUST be gone from the built output and the
    /// minted PlayerState GUID (block.PlayerState) MUST be present instead. This catches
    /// the silent case where FindBlockBitRanges/allowedRanges skip the window and the
    /// client later fails with "Unable to read sub-object class" (ClassNetGuid 485698175673737329).
    /// </summary>
    [Fact]
    public void PcSpawn_StaleGmCommandsGuidIsSubstituted()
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

        // Scan the full output for any 128-bit window equal to the stale GUID.
        int staleHits = Count128BitWindows(output, 485698175673737329UL, 0);
        // Scan for the minted PlayerState GUID (the intended replacement target).
        int playerStateHits = Count128BitWindows(output, block.PlayerState, profile.ServerId);

        Assert.Equal(0, staleHits);
        Assert.True(playerStateHits > 0,
            "Minted PlayerState GUID should appear in the substituted PC spawn output");
    }

    /// <summary>
    /// BuildPcExportEntries publishes 3 entries: PC archetype, PersistentLevel,
    /// and GlobalGMCommands class (ObjectId=12928). The instance export
    /// (ObjectId=48) was removed with the dynamic sub-object approach.
    /// The captured V3 block path still remaps class GUIDs to 12928.
    /// </summary>
    [Fact]
    public void PcSpawn_ExportsGlobalGmCommandsClassGuid12928()
    {
        var allocator = new NetGuidAllocator();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("test-player");
        ulong pcObj = block.PlayerController;
        uint pcSrv = 60;
        uint pcRnd = SpawnEmitters.RndFor(pcObj);
        FIntrepidNetworkGUID pcGuid = new FIntrepidNetworkGUID { ObjectId = pcObj, ServerId = pcSrv, Randomizer = pcRnd };
        var exports = SpawnEmitters.BuildPcExportEntries(pcGuid);
        Assert.Equal(3, exports.Count);

        ExportEntry leaf2 = Assert.Single(exports, e => e.Guid.ObjectId == 12928);
        Assert.Equal("GlobalGMCommands", leaf2.Path);
        Assert.True(leaf2.HasChecksum);
        Assert.DoesNotContain(exports, e => e.Guid.ObjectId == 48);

        SpawnProfile profile = new SpawnProfile
        {
            PcChannel = 3,
            PcChSequence = 954,
            CharacterName = "StevenSharif",
            ServerId = 60,
        };

        byte[] capturedPayload = LoadFixture("captured_pc_spawn_reassembled.bin");
        byte[] output = SpawnEmitters.BuildPcSpawnFromCaptured(capturedPayload, block, profile);

        // Walk the export section of the built output. Assert GUID 12928 appears as a 128-bit
        // window (the GlobalGMCommands class export, used by the captured V3 path).
        int hits = Count128BitWindows(output, 12928UL, 0);
        _output.WriteLine($"GUID 12928 windows in built PC spawn output: {hits}");
        Assert.True(hits > 0, "GUID 12928 (GlobalGMCommands class) must be present in the PC spawn export section");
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
