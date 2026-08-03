using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Replication;

/// <summary>
/// Reads V3 content blocks from a UE5 replication bunch payload.
///
/// Ground truth: decompiled sub_143F2C340 (ReadContentBlockHeader) and
/// sub_143F2DA40 (ReadContentBlockPayload) in AOCClient-Win64-Shipping.exe.
///
/// Verified against captured_pc_spawn_reassembled.bin (608B, V3 @bit 4011, clean end @bit 4372):
///   Blocks 0-8: [0][0] dynamic sub-object stubs (13 bits each)
///   Block 4:    [0][0] SIP(1) stably=1 (11 bits, no bNew/hasPayload)
///   Block 9:    [0][0] + full 128-bit GUID + stably=0 + bNew=1 + classByte 0xEE (140 bits)
///   Block 10:   [0][1] actor-root + SIP(88) + 88-bit payload (106 bits)
///   Clean parse ends at bit 4372.
///
/// Bit order (confirmed by IDA assembly at ReadContentBlockHeader):
///   bit 0 = isChannelActor (*a4 output)
///   bit 1 = hasRep (v13)
///
/// Block types and their grammar:
///   [0][0] Dynamic sub-object:
///       sub-guid (SIP index for known objects, 128-bit full GUID for new objects)
///       bStablyNamed (1 bit)
///       if !bStablyNamed:
///           bNew (1 bit)
///           if bNew: classByte (1 byte) — NO hasPayload, NO payload SIP
///           if !bNew:
///               hasPayload (1 bit)
///               if hasPayload: SIP(payloadBits) + payload bits
///   [0][1] Actor-root (no RepLayout):
///       SIP(payloadBits) + payload bits
///   [1][0] Stably-named sub-object:
///       sub-guid (SIP index or full GUID)
///   [1][1] Actor-root with RepLayout:
///       SIP(payloadBits) + payload bits
/// </summary>
public static class ContentBlockReader
{
    /// <summary>
    /// Block type determined by the two header bits.
    /// </summary>
    public enum BlockType
    {
        DynamicSubObject = 0,    // [0][0]
        ActorRootNoRepLayout = 1, // [0][1]
        StablyNamedSubObject = 2, // [1][0]
        ActorRootRepLayout = 3,   // [1][1]
    }

    /// <summary>
    /// AoC's distributed NetGUID — 128-bit struct: ObjectId(64) + ServerId(32) + Randomizer(32).
    /// Written as 4 × uint32 LSB-first on the wire.
    /// Defined here in Aoc.Protocol to avoid a dependency on Aoc.GameServer.
    /// </summary>
    public struct NetworkGuid
    {
        public ulong ObjectId;
        public uint ServerId;
        public uint Randomizer;
        public bool IsValid => ObjectId != 0;
    }

    /// <summary>
    /// Parsed content block. All fields are populated by ReadBlock.
    /// </summary>
    public struct ContentBlock
    {
        /// <summary>Sequential block index (0-based, assigned by caller or ReadBlock).</summary>
        public int Index;

        /// <summary>Block type from header bits.</summary>
        public BlockType Type;

        /// <summary>Sub-object NetGUID. Populated for [0][0] and [1][0].</summary>
        public NetworkGuid SubGuid;

        /// <summary>Whether the sub-object is stably-named. Only valid for [0][0] and [1][0].</summary>
        public bool StablyNamed;

        /// <summary>
        /// bNew flag from [0][0] blocks. Indicates a newly created dynamic sub-object.
        /// Only valid when Type == DynamicSubObject && !StablyNamed.
        /// </summary>
        public bool BNew;

        /// <summary>
        /// Class object ID for [0][0] blocks with bNew=1.
        /// Only valid when Type == DynamicSubObject && !StablyNamed && BNew.
        /// </summary>
        public ulong ClassObjId;

        /// <summary>Payload size in bits. Populated for [0][1], [1][0], [1][1].</summary>
        public int PayloadBits;

        /// <summary>Number of bits consumed by this block (header + sub-guid + payload).</summary>
        public int ConsumedBits;

        /// <summary>Bit position where this block starts (before header bits).</summary>
        public int StartBit;
    }

    /// <summary>
    /// Read one V3 content block from the bit reader.
    /// Returns the parsed block and advances the reader past it.
    /// Returns null when the reader has fewer than 2 bits remaining (stream end).
    /// </summary>
    public static ContentBlock? ReadBlock(ref Ue5BitReader reader)
    {
        // Use bunch-level boundary if set (SetBunchEnd), otherwise buffer-level.
        int remaining = reader.BunchEndSet ? reader.RemainingBunchBits : reader.RemainingBits;
        if (remaining < 2)
            return null;

        int startBit = reader.Position;

        // Bit 0 = isChannelActor, Bit 1 = hasRep
        int bIsChannelActor = reader.ReadBit();
        int bHasRep = reader.ReadBit();

        var block = new ContentBlock { StartBit = startBit };

        // Dispatch based on IDA control flow in sub_143F2C340:
        //   Second bit (v13) at line 197: if (v13) return actor-replicator;
        //   When second bit = 1: early return with actor replicator, NO sub-guid read.
        //   When second bit = 0: continues to vtable[832] NetGUID read (sub-object path).
        //   First bit (v14/isChannelActor) affects downstream processing only.
        if (bHasRep == 1)
        {
            // Second bit = 1: actor-root (IDA line 197-198: return actor replicator)
            // No sub-guid read — the actor IS the channel actor.
            if (bIsChannelActor == 0)
            {
                block.Type = BlockType.ActorRootNoRepLayout;
            }
            else
            {
                block.Type = BlockType.ActorRootRepLayout;
            }
            ReadActorRootPayload(ref reader, ref block);
        }
        else if (bIsChannelActor == 0)
        {
            // [0][0] Dynamic sub-object: reads NetGUID via vtable[832]
            block.Type = BlockType.DynamicSubObject;
            ReadDynamicSubObject(ref reader, ref block);
        }
        else
        {
            // [1][0] Stably-named sub-object: reads NetGUID via vtable[832],
            // same path as [0][0] but first bit affects downstream class resolution.
            block.Type = BlockType.StablyNamedSubObject;
            ReadDynamicSubObject(ref reader, ref block);
        }

        block.ConsumedBits = reader.Position - startBit;
        return block;
    }

    /// <summary>
    /// Read a [0][0] dynamic sub-object block.
    ///
    /// Wire format (IDA-confirmed, verified against fixture):
    ///   sub-guid (SIP index for known objects, 128-bit full GUID for new objects)
    ///   bStablyNamed (1 bit)
    ///   if !bStablyNamed:
    ///     bNew (1 bit)
    ///     if bNew: classByte (1 byte) — NO hasPayload bit, NO payload SIP
    ///     if !bNew:
    ///       hasPayload (1 bit)
    ///       if hasPayload: SIP(payloadBits) + payload bits
    ///
    /// Key: when bNew=1, ReadContentBlockPayload creates a 0-bit sub-reader
    /// (no SIP read). When bNew=0, the hasPayload bit gates payload reading.
    /// </summary>
    private static void ReadDynamicSubObject(
        ref Ue5BitReader reader, ref ContentBlock block)
    {
        // Sub-object GUID: variable length.
        // Read as SIP first; if value > 65535, it's a 128-bit full GUID.
        block.SubGuid = ReadSubGuid(ref reader);

        // bStablyNamed
        block.StablyNamed = reader.ReadBit() == 1;

        if (!block.StablyNamed)
        {
            // bNew
            block.BNew = reader.ReadBit() == 1;

            if (block.BNew)
            {
                // classByte: 1 byte — no hasPayload bit, no payload SIP
                block.ClassObjId = reader.ReadUInt8();
            }
            else
            {
                // hasPayload: gates payload reading
                bool hasPayload = reader.ReadBit() == 1;
                if (hasPayload)
                {
                    block.PayloadBits = (int)(reader.ReadSip() ?? 0);
                    if (block.PayloadBits > 0)
                        reader.ReadBits(block.PayloadBits);
                }
            }
        }
    }

    /// <summary>
    /// Read a [1][0] stably-named sub-object block.
    ///
    /// Wire format:
    ///   sub-guid (variable length: SIP index or 128-bit GUID)
    ///   bStablyNamed = 1 (implicit)
    /// </summary>
    private static void ReadStablyNamedSubObject(
        ref Ue5BitReader reader, ref ContentBlock block)
    {
        block.SubGuid = ReadSubGuid(ref reader);
        block.StablyNamed = true;
    }

    /// <summary>
    /// Read a [0][1] or [1][1] actor-root block.
    ///
    /// Wire format (decompiled sub_143F2DA40):
    ///   payloadBits (SIP)
    ///   payload bits
    /// </summary>
    private static void ReadActorRootPayload(
        ref Ue5BitReader reader, ref ContentBlock block)
    {
        // payloadBits (SIP)
        block.PayloadBits = (int)(reader.ReadSip() ?? 0);
        if (block.PayloadBits > 0)
            reader.ReadBits(block.PayloadBits);
    }

    /// <summary>
    /// Read sub-object GUID: variable-length SIP for known objects, 128-bit for new objects.
    ///
    /// Heuristic: read variable-length SIP first. If the decoded value &gt; 65535,
    /// it cannot be a valid SIP index (which fits in 16 bits), so rewind and
    /// read a full 128-bit GUID instead. For small SIP values (all known objects
    /// in the capture fixture), the SIP value IS the sub-guid index.
    ///
    /// NOTE (Phase 1, fixture-validated): this &gt;65535 post-read discriminator is a
    /// heuristic that holds for the captured PC spawn fixture (block 9's full GUID
    /// misreads as SIP 311888 &gt; 65535). It is NOT the client's true discriminator,
    /// which is stateful (the connection's export history tells the reader whether a
    /// sub-object GUID has been seen before). Replacing this heuristic with the
    /// stateful export-history lookup is deferred to Phase 2. It is NOT valid to
    /// infer a sub-object exists from a large SIP value alone.
    ///
    /// The caller SHOULD set bunch end via reader.SetBunchEnd() to prevent
    /// reads beyond the V3 content-block region.
    /// </summary>
    private static NetworkGuid ReadSubGuid(ref Ue5BitReader reader)
    {
        var snapshot = reader.Save();
        ulong sub = reader.ReadSip() ?? 0;
        if (sub > 65535)
        {
            // Likely a 128-bit GUID misread as SIP — rewind and read full GUID
            reader.Restore(snapshot);
            return ReadFullGuid(ref reader);
        }
        return new NetworkGuid { ObjectId = sub };
    }

    /// <summary>
    /// Read a full 128-bit NetGUID: 4 × uint32 LSB-first.
    /// Layout: ObjectIdLo(32) + ObjectIdHi(32) + ServerId(32) + Randomizer(32).
    /// </summary>
    private static NetworkGuid ReadFullGuid(ref Ue5BitReader reader)
    {
        uint objLo = (uint)reader.ReadBits(32);
        uint objHi = (uint)reader.ReadBits(32);
        uint serverId = (uint)reader.ReadBits(32);
        uint randomizer = (uint)reader.ReadBits(32);

        return new NetworkGuid
        {
            ObjectId = objLo | ((ulong)objHi << 32),
            ServerId = serverId,
            Randomizer = randomizer,
        };
    }
}
