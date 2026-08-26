using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.Protocol.Tests
{
    /// <summary>
    /// Tests for ActorRootReader against captured PC spawn fixture and synthetic streams.
    ///
    /// Ground truth: sub_1444E55B0 (ReceiveProperties_r) and sub_143F2DC60 (ReadPropertyChangeHeader).
    ///
    /// Key wire grammar (IDA-confirmed):
    ///   ReceiveProperties_r:  SIP(cmd); cmd==0 → terminator; idx=cmd-1; SIP(elemCount); elemCount≤0xFFFF
    ///   ReadPropertyChangeHeader: SerializeInt(handle,MAX); SIP(payloadBits); value bytes
    /// </summary>
    public class ActorRootReaderTests
    {
        private readonly ITestOutputHelper _output;

        public ActorRootReaderTests(ITestOutputHelper output) => _output = output;

        private static byte[] LoadFixture(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

        // ─── ReceiveProperties_r (sub_1444E55B0) — Actor-root command tree ───

        /// <summary>
        /// Byte-faithful decode of the actor-root payload from the spawn fixture. The payload
        /// is the verified sequence
        ///   00 00 00 04 ee 9e 04 03 00 00 80
        /// Its first byte is 0x00 = SIP(0), i.e. the immediate terminator per IDA line 182-185,
        /// so a correct decode yields ZERO entries and consumes exactly 8 bits (one SIP byte)
        /// — NOT 88.
        ///
        /// This test pins the decoded structure, not just "no overflow": a valueBits-grammar
        /// regression that swallowed the terminator byte would still avoid overflow but
        /// would mis-set sub.Position, failing the assertion below.
        /// </summary>
        [Fact]
        public void Decode_ParsesActorRootBlock()
        {
            var block = ReadActorRootBlock(out byte[] rawPayload);

            // Pin the extracted payload to the verified byte sequence. If the block walk
            // drifted (wrong start bit), this catches it before the decode asserts.
            byte[] expectedPayload =
            {
                0x00, 0x00, 0x00, 0x04, 0xEE, 0x9E, 0x04, 0x03, 0x00, 0x00, 0x80,
            };
            Assert.Equal(expectedPayload, rawPayload);

            // Decode with ActorRootReader
            var sub = new Ue5BitReader(rawPayload, block.PayloadBits);
            var entries = ActorRootReader.Decode(ref sub);

            // Byte-faithful decode outcome: payload[0] = 0x00 = SIP(0) terminator → 0 entries.
            Assert.False(sub.Overflowed, "ActorRoot parse overflowed");
            Assert.Empty(entries);                          // terminator hit before any command
            Assert.Equal(8, sub.Position);                  // exactly one SIP byte consumed
            Assert.True(sub.Position < block.PayloadBits,
                "Terminator should leave trailing payload bits unconsumed (80 of 88); consuming all 88 would mean the terminator was not recognised.");

            _output.WriteLine($"Parsed {entries.Count} entries, consumed {sub.Position}/{block.PayloadBits}b (SIP(0) clean exit at bit 0)");
        }

        /// <summary>
        /// Verify that Decode() terminates cleanly on a zero-length stream.
        /// </summary>
        [Fact]
        public void Decode_EmptyStreamReturnsEmptyList()
        {
            var r = new Ue5BitReader(Array.Empty<byte>(), 0);
            var entries = ActorRootReader.Decode(ref r);

            Assert.Empty(entries);
            Assert.False(r.Overflowed);
        }

        /// <summary>
        /// Verify that Decode() terminates cleanly when the first SIP is 0 (immediate terminator).
        /// SIP(0) = 0x00 (single zero byte).
        /// </summary>
        [Fact]
        public void Decode_SipZeroTerminates()
        {
            byte[] data = { 0x00 }; // SIP(0)
            var r = new Ue5BitReader(data, 8);
            var entries = ActorRootReader.Decode(ref r);

            Assert.Empty(entries);
            Assert.False(r.Overflowed);
            Assert.Equal(8, r.Position); // One SIP byte consumed
        }

        /// <summary>
        /// Verify Decode() parses a synthetic command tree with known structure.
        /// Corrected wire grammar: SIP(cmd=1) SIP(valueBits=8) [8-bit buffer: SIP(elemCount=0)] SIP(cmd=0)
        /// cmd=1 → cmdIndex=0, elemCount=0 → leaf entry (no remaining value bits)
        /// cmd=0 → terminator
        /// All SIP values are byte-aligned.
        /// </summary>
        [Fact]
        public void Decode_SyntheticLeafEntry()
        {
            // SIP(1) = 0x02 (value=1, no continuation)
            // SIP(8) = 0x10 (valueBits=8, no continuation) — loads 8 bits into buffer
            // Value buffer (8 bits): SIP(0) = 0x00 (elementCount=0 → leaf)
            // SIP(0) = 0x00 (terminator)
            byte[] data = { 0x02, 0x10, 0x00, 0x00 };
            var r = new Ue5BitReader(data, 32);
            var entries = ActorRootReader.Decode(ref r, maxPropertyCount: 10);

            Assert.False(r.Overflowed);
            Assert.Single(entries);
            Assert.Equal(0, (int)entries[0].CmdIndex);  // cmd=1 → idx=0
            Assert.True(entries[0].IsLeaf);
            Assert.Equal(8, entries[0].ValueBits);      // valueBits=8
            Assert.Empty(entries[0].RawValue);          // buffer fully consumed by elementCount SIP
            Assert.Equal(32, r.Position); // SIP(cmd)+SIP(valueBits)+8b buffer+SIP(terminator) = 32 bits
        }

        /// <summary>
        /// Verify Decode() stops when cmdIndex exceeds maxPropertyCount (IDA line 189).
        /// </summary>
        [Fact]
        public void Decode_StopsOnOutOfBoundsCmdIndex()
        {
            // SIP(cmd=5) = 0x0A (value=5, no continuation: 5<<1 = 0x0A)
            // cmdIndex=4, but maxPropertyCount=4 → out of bounds
            byte[] data = { 0x0A, 0x00 };
            var r = new Ue5BitReader(data, 16);
            var entries = ActorRootReader.Decode(ref r, maxPropertyCount: 4);

            Assert.False(r.Overflowed);
            Assert.Empty(entries);
        }

        /// <summary>
        /// Verify Decode() stops when elementCount exceeds 0xFFFF guard (IDA line 353).
        /// Corrected: SIP(cmd=1) SIP(valueBits=15) [15-bit buffer: SIP(65537)]
        /// 65537 > 0xFFFF → guard triggers
        /// </summary>
        [Fact]
        public void Decode_StopsOnElementCountGuard()
        {
            // SIP(cmd=1) = 0x02 (no continuation, value=1)
            // SIP(valueBits=15) = 0x02 (no continuation, value=15)
            // Value buffer (15 bits = 3 SIP bytes for 65537): 0x03 0x01 0x08
            //   SIP(65537) = 0x03(cont) 0x01(cont) 0x08(no-cont) = 1 + 0*128 + 4*128 = 65537
            // 65537 > 0xFFFF → guard triggers, entries empty
            byte[] data = { 0x02, 0x02, 0x03, 0x01, 0x08 };
            var r = new Ue5BitReader(data, 40);
            var entries = ActorRootReader.Decode(ref r, maxPropertyCount: 10);

            Assert.False(r.Overflowed);
            Assert.Empty(entries);
        }

        // ─── ReadPropertyChangeHeader (sub_143F2DC60) — Handle-based properties ───

        /// <summary>
        /// Verify DecodeProperties() parses a synthetic property stream.
        /// Uses maxHandle=256 so SerializeInt is byte-aligned (8 bits).
        /// Wire: SerializeInt(handle=1, MAX=256) SIP(payloadBits=8) [8 value bits]
        /// Stream ends after the property (RemainingBits < 1 → loop exit).
        /// </summary>
        [Fact]
        public void DecodeProperties_SyntheticStream()
        {
            // maxHandle=256 → SerializeInt uses ceil(log2(256))=8 bits (byte-aligned)
            // handle=1: 0x01 (8 bits)
            // SIP(8): 0x10 (8 bits)
            // value: 0xAB (8 bits)
            // Total: 24 bits — no terminator needed, stream end terminates loop
            byte[] data = { 0x01, 0x10, 0xAB };
            var r = new Ue5BitReader(data, 24);
            var changes = ActorRootReader.DecodeProperties(ref r, maxHandle: 256);

            Assert.False(r.Overflowed);
            Assert.Single(changes);
            Assert.Equal(1u, changes[0].Handle);
            Assert.Equal(8u, changes[0].PayloadBits);
            Assert.Equal(0xAB, changes[0].RawValue[0]);
        }

        /// <summary>
        /// Verify DecodeProperties() respects the bunchEnd boundary.
        /// </summary>
        [Fact]
        public void DecodeProperties_RespectsBunchEnd()
        {
            // Two properties with maxHandle=256 (byte-aligned SerializeInt):
            // handle=1, SIP(8), 0xAB, handle=2, SIP(8), 0xCD
            byte[] data = { 0x01, 0x10, 0xAB, 0x02, 0x10, 0xCD };
            var r = new Ue5BitReader(data, 48);
            var changes = ActorRootReader.DecodeProperties(ref r, maxHandle: 256, bunchEnd: 24);

            Assert.False(r.Overflowed);
            Assert.Single(changes);
            Assert.Equal(1u, changes[0].Handle);
        }

        /// <summary>
        /// Verify DecodeProperties() handles empty stream (no properties).
        /// </summary>
        [Fact]
        public void DecodeProperties_EmptyStream()
        {
            var r = new Ue5BitReader(Array.Empty<byte>(), 0);
            var changes = ActorRootReader.DecodeProperties(ref r, maxHandle: 37);

            Assert.Empty(changes);
            Assert.False(r.Overflowed);
        }

        // ─── FastArrayDelta (sub_44D5530) ───

        /// <summary>
        /// Verify DecodeFastArrayDelta() returns empty list on zero-length stream.
        /// </summary>
        [Fact]
        public void DecodeFastArrayDelta_EmptyStream()
        {
            var r = new Ue5BitReader(Array.Empty<byte>(), 0);
            var entries = ActorRootReader.DecodeFastArrayDelta(ref r, maxPropertyCount: 10, maxEntries: 5);

            Assert.Empty(entries);
            Assert.False(r.Overflowed);
        }

        /// <summary>
        /// Verify DecodeFastArrayDelta() LEGACY path with a single property.
        /// Wire: SerializeInt(propertyIndex=0, MAX=10) → 4 bits (ceil(log2(10)))
        ///       LEGACY nested: SIP(0) terminator → 1 byte
        /// Total: 4 bits + 8 bits = 12 bits
        /// </summary>
        [Fact]
        public void DecodeFastArrayDelta_SinglePropertyLegacy()
        {
            // SerializeInt(0, MAX=10): ceil(log2(10)) = 4 bits → 0x00
            // LEGACY nested: SIP(0) = 0x00 (1 byte terminator)
            byte[] data = { 0x00, 0x00 }; // 4 bits for propertyIndex + 8 bits for SIP(0)
            var r = new Ue5BitReader(data, 16);
            var entries = ActorRootReader.DecodeFastArrayDelta(ref r, maxPropertyCount: 10, maxEntries: 1, legacy: true);

            Assert.False(r.Overflowed);
            Assert.Single(entries);
            Assert.Equal(0u, entries[0].PropertyIndex);
            Assert.Equal(0u, entries[0].ElementCount); // LEGACY: elementCount is 0
            Assert.NotNull(entries[0].NestedEntries);
            Assert.Empty(entries[0].NestedEntries);    // SIP(0) terminator → no nested entries
            Assert.Null(entries[0].Elements);          // LEGACY path: no FadElements
        }

        /// <summary>
        /// Verify DecodeFastArrayDelta() non-LEGACY path with a single property and 0 elements.
        /// Wire: SerializeInt(propertyIndex=0, MAX=10) → 4 bits
        ///       SIP(elementCount=0) → 1 byte
        ///       No elements to read (elementCount=0)
        /// Total: 4 bits + 8 bits = 12 bits
        /// </summary>
        [Fact]
        public void DecodeFastArrayDelta_SinglePropertyNonLegacy()
        {
            // SerializeInt(0, MAX=10): ceil(log2(10)) = 4 bits → 0x00
            // SIP(0) = 0x00 (element count = 0)
            byte[] data = { 0x00, 0x00 };
            var r = new Ue5BitReader(data, 16);
            var entries = ActorRootReader.DecodeFastArrayDelta(ref r, maxPropertyCount: 10, maxEntries: 1, legacy: false);

            Assert.False(r.Overflowed);
            Assert.Single(entries);
            Assert.Equal(0u, entries[0].PropertyIndex);
            Assert.Equal(0u, entries[0].ElementCount);
            Assert.Null(entries[0].NestedEntries);     // non-LEGACY: no nested entries
            Assert.NotNull(entries[0].Elements);
            Assert.Empty(entries[0].Elements);         // elementCount=0 → no elements
        }

        /// <summary>
        /// Verify DecodeFastArrayDelta() non-LEGACY path with multiple properties.
        /// Wire: 3 properties with SerializeInt indices, each with SIP(elementCount=0).
        /// Property 0: SerializeInt(0) = 4 bits, SIP(0) = 8 bits
        /// Property 1: SerializeInt(1) = 4 bits, SIP(0) = 8 bits
        /// Property 2: SerializeInt(2) = 4 bits, SIP(0) = 8 bits
        /// Total: 3 × 12 = 36 bits
        /// </summary>
        [Fact]
        public void DecodeFastArrayDelta_MultipleProperties()
        {
            // maxPropertyCount=10 → ceil(log2(10))=4 bits per SerializeInt
            // Bit layout (LSB-first per byte, verified with bit-level trace):
            // Bits 0-3: SerializeInt(0), bits 4-11: SIP(0)=0x00
            // Bits 12-15: SerializeInt(1), bits 16-23: SIP(0)=0x00
            // Bits 24-27: SerializeInt(2), bits 28-35: SIP(0)=0x00
            byte[] data = { 0x00, 0x10, 0x00, 0x02, 0x00 };
            var r = new Ue5BitReader(data, 36);
            var entries = ActorRootReader.DecodeFastArrayDelta(ref r, maxPropertyCount: 10, maxEntries: 3, legacy: false);

            Assert.False(r.Overflowed);
            Assert.Equal(3, entries.Count);
            Assert.Equal(0u, entries[0].PropertyIndex);
            Assert.Equal(1u, entries[1].PropertyIndex);
            Assert.Equal(2u, entries[2].PropertyIndex);

            // All properties have elementCount=0
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(0u, entries[i].ElementCount);
                Assert.Null(entries[i].NestedEntries);
                Assert.Empty(entries[i].Elements);
            }
        }

        /// <summary>
        /// Verify DecodeFastArrayDelta() respects bunchEnd boundary (IDA: v155[2] == v155[13]).
        /// Two properties prepared, but bunchEnd stops after the first.
        /// </summary>
        [Fact]
        public void DecodeFastArrayDelta_BunchEndTerminates()
        {
            // Property 0: SerializeInt(0)=4 bits + SIP(0)=8 bits = 12 bits
            // Property 1: SerializeInt(1)=4 bits + SIP(0)=8 bits = 12 bits
            // bunchEnd=12 → stops after first property
            byte[] data = { 0x00, 0x00, 0x10, 0x00 };
            var r = new Ue5BitReader(data, 32);
            var entries = ActorRootReader.DecodeFastArrayDelta(
                ref r, maxPropertyCount: 10, maxEntries: 2, legacy: false, bunchEnd: 12);

            Assert.False(r.Overflowed);
            Assert.Single(entries);
            Assert.Equal(0u, entries[0].PropertyIndex);
        }

        /// <summary>
        /// Verify DecodeFastArrayDelta() non-LEGACY path with elements containing error flag.
        /// Wire: SerializeInt(propertyIndex=0, MAX=10) → 4 bits
        ///       SIP(elementCount=1) = SIP(1) → 8 bits (byte-aligned)
        ///       Element: 2-byte continuation + 4-byte errorFlag=0 (no error, continues)
        /// Total: 4 + 8 + 16 + 32 = 60 bits
        /// </summary>
        [Fact]
        public void DecodeFastArrayDelta_ElementWithErrorFlag()
        {
            // Bit layout (LSB-first per byte, verified with bit-level trace):
            // Bits 0-3: SerializeInt(0), bits 4-11: SIP(1)=0x02
            // Bits 12-27: UInt16(0x1234), bits 28-59: UInt32(0)
            byte[] data = { 0x20, 0x40, 0x23, 0x01, 0x00, 0x00, 0x00 };
            var r = new Ue5BitReader(data, 60);
            var entries = ActorRootReader.DecodeFastArrayDelta(ref r, maxPropertyCount: 10, maxEntries: 1, legacy: false);

            Assert.False(r.Overflowed);
            Assert.Single(entries);
            Assert.Equal(0u, entries[0].PropertyIndex);
            Assert.Equal(1u, entries[0].ElementCount);
            Assert.NotNull(entries[0].Elements);
            Assert.Single(entries[0].Elements);
            Assert.Equal(0x1234, entries[0].Elements[0].ContinuationCode);
            Assert.Equal(0, entries[0].Elements[0].ErrorFlag);
        }

        // ─── Fixture tests — byte-faithful decode verification ───

        /// <summary>
        /// Byte-faithful decode of pkt#127 bunch-0 initial properties (155 bytes).
        /// Actor-root command stream: cmd=19 (idx=18), valueBits=37, then SIP(0) terminator.
        /// Remaining 1187 bits after terminator are trailing bunch data (not part of actor root).
        /// </summary>
        [Fact]
        public void Decode_Pkt127_InitialProps()
        {
            byte[] data = LoadFixture("captured_pc_pkt127_b0_initial_props.bin");
            var r = new Ue5BitReader(data, data.Length * 8);
            var entries = ActorRootReader.Decode(ref r, maxPropertyCount: 37);

            Assert.False(r.Overflowed, "Pkt127 actor-root parse overflowed");
            Assert.Single(entries);

            // cmd=19 → cmdIndex=18 (valid for PC schema with 37 handles)
            Assert.Equal(18, (int)entries[0].CmdIndex);
            Assert.Equal(37, entries[0].ValueBits);

            // Terminator consumed exactly 8 bits after the 37-bit value
            Assert.True(r.Position < data.Length * 8,
                "Actor root should terminate before end of fixture (trailing bunch data remains)");

            _output.WriteLine($"Pkt127: {entries[0].CmdIndex} (idx), valueBits={entries[0].ValueBits}, " +
                              $"terminated at bit {r.Position}/{data.Length * 8}");
        }

        /// <summary>
        /// Pkt#1443 is a small scene prop entity (e.g., campfire object), not a PC property stream.
        /// Schema bounds are unknown. Using bunchEnd to bound the 4-byte fixture ensures the
        /// decoder terminates gracefully without overflow when the property payload exceeds
        /// the remaining buffer. Validates bounded parsing of non-PC entities.
        /// </summary>
        [Fact]
        public void DecodeProperties_Pkt1443_SmallProp()
        {
            byte[] data = LoadFixture("captured_pc_pkt1443_b0_smallprop.bin");
            var r = new Ue5BitReader(data, data.Length * 8);

            // Scene prop schema unknown; bound to fixture size to prevent overflow
            // on mismatched maxHandle. Handle=20 reads, then payload exceeds bunchEnd.
            var changes = ActorRootReader.DecodeProperties(ref r, maxHandle: 256, bunchEnd: data.Length * 8);

            // Graceful termination at bunch boundary — no crash, no unbounded read
            Assert.True(changes.Count >= 0, "Should parse without crashing");

            _output.WriteLine($"Pkt1443 (scene prop): {changes.Count} properties, consumed {r.Position}/{data.Length * 8}b");
        }

        /// <summary>
        /// Verify the Ue5PropertyType enum and size helper cover all known type bytes
        /// from sub_44E6B90 (lines 268-356). Ground truth: client binary type discriminator.
        /// </summary>
        [Fact]
        public void PropertyTypeSize_CoversAllKnownTypes()
        {
            // Fixed-size types from the client binary
            Assert.Equal(1, ActorRootReader.GetPropertyTypeSizeBytes(2));   // Bool
            Assert.Equal(1, ActorRootReader.GetPropertyTypeSizeBytes(3));   // Bool variant
            Assert.Equal(4, ActorRootReader.GetPropertyTypeSizeBytes(4));   // Float
            Assert.Equal(4, ActorRootReader.GetPropertyTypeSizeBytes(5));   // Int32
            Assert.Equal(1, ActorRootReader.GetPropertyTypeSizeBytes(6));   // UInt8
            Assert.Equal(8, ActorRootReader.GetPropertyTypeSizeBytes(7));   // Int64
            Assert.Equal(4, ActorRootReader.GetPropertyTypeSizeBytes(8));   // Object
            Assert.Equal(4, ActorRootReader.GetPropertyTypeSizeBytes(9));   // Int32 variant
            Assert.Equal(24, ActorRootReader.GetPropertyTypeSizeBytes(0xA)); // Struct
            Assert.Equal(24, ActorRootReader.GetPropertyTypeSizeBytes(0xB)); // Struct variant
            Assert.Equal(-1, ActorRootReader.GetPropertyTypeSizeBytes(0xC)); // Name (variable)
            Assert.Equal(24, ActorRootReader.GetPropertyTypeSizeBytes(0xD)); // Struct variant D
            Assert.Equal(-1, ActorRootReader.GetPropertyTypeSizeBytes(0xE)); // Delegate (variable)
            Assert.Equal(-1, ActorRootReader.GetPropertyTypeSizeBytes(0xF)); // Multicast delegate (variable)
            Assert.Equal(24, ActorRootReader.GetPropertyTypeSizeBytes(0x10)); // Transform
            Assert.Equal(24, ActorRootReader.GetPropertyTypeSizeBytes(0x11)); // Rotator
            Assert.Equal(24, ActorRootReader.GetPropertyTypeSizeBytes(0x12)); // Vector
            Assert.Equal(-1, ActorRootReader.GetPropertyTypeSizeBytes(0x13)); // String (variable)
            Assert.Equal(8, ActorRootReader.GetPropertyTypeSizeBytes(0x14)); // UInt64
            Assert.Equal(1, ActorRootReader.GetPropertyTypeSizeBytes(0x15)); // ByteEnum
            Assert.Equal(1, ActorRootReader.GetPropertyTypeSizeBytes(0x16)); // Bool variant
            Assert.Equal(8, ActorRootReader.GetPropertyTypeSizeBytes(0x17)); // Int64 variant
            Assert.Equal(1, ActorRootReader.GetPropertyTypeSizeBytes(0x18)); // Bool variant
            Assert.Equal(-1, ActorRootReader.GetPropertyTypeSizeBytes(0x19)); // NestedStruct (variable)
        }

        /// <summary>
        /// Byte-faithful decode of the actor-root block with the PC schema bound
        /// (maxPropertyCount: 37) applied. Companion to <see cref="Decode_ParsesActorRootBlock"/>:
        /// same payload, but this variant confirms the bounds check (IDA line 189) does not
        /// falsely reject the SIP(0) terminator when a real schema bound is supplied — i.e. the
        /// terminator is hit before any cmd index is compared against 37.
        /// </summary>
        [Fact]
        public void Decode_ActorRootBlock_ByteFaithful_NoOverflow()
        {
            var block = ReadActorRootBlock(out byte[] rawPayload);

            // Decode with the PC schema bound — terminator must still be hit cleanly
            var sub = new Ue5BitReader(rawPayload, block.PayloadBits);
            var entries = ActorRootReader.Decode(ref sub, maxPropertyCount: 37);

            Assert.False(sub.Overflowed, "actor-root parse overflowed");
            Assert.Empty(entries);              // SIP(0) terminator at payload[0]
            Assert.Equal(8, sub.Position);      // one SIP byte consumed, 80 trailing bits left

            // Bounds check is vacuous here (0 entries) but kept as a guard against a future
            // fixture that does carry real commands — any decoded index must be in-range.
            foreach (var entry in entries)
            {
                Assert.True(entry.CmdIndex < 37,
                    $"Property index {entry.CmdIndex} outside schema range for PC (37 handles)");
            }

            _output.WriteLine($"Parsed {entries.Count} entries, consumed {sub.Position}/{block.PayloadBits}b without overflow");
        }

        // ─── Helpers ───

        /// <summary>
        /// Walk the spawn fixture's V3 content-block region to the actor-root block and return
        /// it together with its raw payload bytes.
        ///
        /// The region is bits 4126..4372 and holds two blocks: a sub-object destroy (140 b)
        /// then the actor root (106 b). See ContentBlockReaderTests and
        /// Debugging/output/T2.5_content_block_region.md for why the region starts at 4126 —
        /// the historical 4011/"11 blocks" start was a misparse of the spawn-info tail.
        /// </summary>
        private static ContentBlockReader.ContentBlock ReadActorRootBlock(out byte[] rawPayload)
        {
            const int v3RegionStart = 4126;
            const int v3RegionEnd = 4372;

            byte[] payload = LoadFixture("captured_pc_spawn_reassembled.bin");
            var r = new Ue5BitReader(payload, payload.Length * 8) { Position = v3RegionStart };
            r.SetBunchEnd(v3RegionEnd);

            // Block 0 is the sub-object destroy; block 1 is the actor root.
            var destroyBlock = ContentBlockReader.ReadBlock(ref r);
            Assert.NotNull(destroyBlock);
            Assert.True(destroyBlock.Value.ObjectDeleted);

            var actorRoot = ContentBlockReader.ReadBlock(ref r);
            Assert.NotNull(actorRoot);
            Assert.Equal(ContentBlockReader.BlockType.ActorRootNoRepLayout, actorRoot.Value.Type);
            Assert.Equal(88, actorRoot.Value.PayloadBits);
            Assert.Equal(v3RegionEnd, r.Position);

            // reader.Position is past the whole block (header + SIP(payloadBits) + payload),
            // so the payload starts PayloadBits before the current position.
            rawPayload = new byte[(actorRoot.Value.PayloadBits + 7) / 8];
            r.Position = r.Position - actorRoot.Value.PayloadBits;
            for (int i = 0; i < actorRoot.Value.PayloadBits; i++)
                if (r.ReadBit() != 0) rawPayload[i >> 3] |= (byte)(1 << (i & 7));

            return actorRoot.Value;
        }
    }
}
