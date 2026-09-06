using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// Reads V3 content blocks from a UE5 replication bunch payload.
    ///
    /// Ground truth: decompiled sub_143F2C340 (ReadContentBlockHeader) and
    /// sub_143F2DA40 (ReadContentBlockPayload) in AOCClient-Win64-Shipping.exe,
    /// cross-checked with the vtable-slot-832 callee sub_142740F0
    /// (UPackageMapClient::SerializeObject / InternalLoadObject, which opens with the
    /// 128-bit IntrepidNetGuid read sub_141E960).
    ///
    /// Wire order (IDA, T2.5):
    ///   ReadContentBlockHeader:
    ///     bit0 = bOutHasRepLayout      (a4 output)
    ///     bit1 = bIsActor              (1 -> returns ChannelActor; no sub-guid/stably/class/outer)
    ///     if !bIsActor:
    ///       SubObjNetGUID = SerializeObject  (SIP index, or 128-bit IntrepidNetGuid when > 0xFFFF)
    ///       bStablyNamed  = ReadBit
    ///       if !bStablyNamed:
    ///         if EngineNetVer >= 30:            // 0x1E
    ///           bDeleted = ReadBit
    ///           if bDeleted: CloseReason = ReadUInt8; bObjectDeleted = true; return
    ///           else:        ClassNetGUID = SerializeObject
    ///         else:
    ///           ClassNetGUID = SerializeObject; bObjectDeleted = (ClassNetGUID == 0)
    ///         if !bObjectDeleted && EngineNetVer >= 18:   // 0x12
    ///           bOuterIsActor = ReadBit
    ///           if !bOuterIsActor: OuterNetGUID = SerializeObject
    ///   ReadContentBlockPayload (sub_143F2DA40):
    ///     if bObjectDeleted -> SetData(0); return     (NO size read)
    ///     NumPayloadBits  = ReadIntPacked()           (SIP, on EVERY surviving block)
    ///     SetData(NumPayloadBits)
    ///
    /// The legacy reader diverged four ways: it skipped the payload SIP on
    /// stably-named / bNew / !hasPayload blocks; it read a `hasPayload` bit that does
    /// not exist; its `bNew`+1 raw byte was really `bDeleted`+CloseReason (and the
    /// not-deleted branch is a full ClassNetGUID, not a byte); and it had no
    /// `bOuterIsActor` bit. Each under-consumed block desynced the walker into garbage,
    /// which is the source of the 23k+ MALFORMED blocks in the full-replay metric.
    /// </summary>
    public static class ContentBlockReader
    {
        /// <summary>Minimum EngineNetVer that gates the bDeleted / CloseReason byte.</summary>
        public const int EngineNetVerDeleteBit = 0x1E; // 30
        /// <summary>Minimum EngineNetVer that gates the bOuterIsActor read.</summary>
        public const int EngineNetVerOuter = 0x12; // 18

        /// <summary>
        /// Block type determined by the two header bits. NOTE: the bit0/bHasRepLayout vs
        /// bit1/bIsActor naming differs from the legacy reader; the wire meaning is as
        /// documented above. <see cref="StablyNamedSubObject"/> really means the
        /// [hasRep=1][isActor=0] sub-object header, whose stably-named-ness is decided by
        /// the post-sub-guid bit, not by these header bits.
        /// </summary>
        public enum BlockType
        {
            DynamicSubObject = 0,    // [hasRep=0][isActor=0]
            ActorRootNoRepLayout = 1, // [hasRep=0][isActor=1]
            StablyNamedSubObject = 2, // [hasRep=1][isActor=0]
            ActorRootRepLayout = 3,   // [hasRep=1][isActor=1]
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
            /// <summary>
            /// Best-effort actor path captured from a hasPath export entry's trailing FString
            /// (B4, Phase 3). Null for exports without a path. Threaded through
            /// <see cref="PartialReassembler"/>'s <c>onExport</c> callback so a channel's
            /// <c>ChannelRecord.ActorPath</c> can be populated.
            /// </summary>
            public string? Path;
            public bool IsValid => ObjectId != 0;
        }

        /// <summary>
        /// Parsed content block. All fields are populated by ReadBlock.
        /// </summary>
        public struct ContentBlock
        {
            /// <summary>Sequential block index (0-based, assigned by caller or ReadBlock).</summary>
            public int Index;

            /// <summary>Block type from the two header bits.</summary>
            public BlockType Type;

            /// <summary>Sub-object NetGUID. Populated for sub-object blocks (Dynamic / StablyNamed).</summary>
            public NetworkGuid SubGuid;

            /// <summary>Whether the sub-object is stably-named. Only valid for sub-object blocks.</summary>
            public bool StablyNamed;

            /// <summary>
            /// True when the header's bDeleted path fired — the object is being removed.
            /// Such a block carries NO payload (ReadContentBlockPayload short-circuits to
            /// SetData(0)) and NO ClassNetGUID / OuterNetGUID.
            /// </summary>
            public bool ObjectDeleted;

            /// <summary>Close-reason byte, populated only when <see cref="ObjectDeleted"/> is true.</summary>
            public int CloseReason;

            /// <summary>Class NetGUID for a non-deleted dynamic sub-object. Read via SerializeObject.</summary>
            public NetworkGuid ClassGuid;

            /// <summary>
            /// Outer NetGUID, populated only when the header read a bOuterIsActor bit that was
            /// 0 (the outer is not the channel actor). Absent on EngineNetVer &lt; 18.
            /// </summary>
            public NetworkGuid OuterGuid;

            /// <summary>Payload size in bits. 0 for stably-named-with-no-data and deleted blocks.</summary>
            public int PayloadBits;

            /// <summary>
            /// Raw payload bits (MSB-first, padded to a whole byte, same bit order as the
            /// writer's source bytes), captured only when ReadBlock was called with
            /// capturePayload: true. Null when not captured or the block has no payload.
            /// </summary>
            public byte[]? PayloadBytes;

            /// <summary>Number of bits consumed by this block (header + sub-guid + payload).</summary>
            public int ConsumedBits;

            /// <summary>
            /// True when the block read hit a hard overflow — the read ran out of bits mid-block
            /// (e.g. SIP read past the bunch's BDB end, or sub-GUID read underflowed). On a hard
            /// overflow, <see cref="ReadBlock"/> snaps the reader's cursor to the bunch's BDB end
            /// (or <see cref="Ue5BitReader.EffectiveBits"/> when no bunch boundary is set) and
            /// returns the block with this flag set, so the caller can advance cleanly to the next
            /// bunch's expected start instead of looping over the same under-counted region.
            /// </summary>
            public bool HardOverflow;

            /// <summary>Bit position where this block starts (before header bits).</summary>
            public int StartBit;
        }

        /// <summary>
        /// Read one V3 content block from the bit reader.
        /// Returns the parsed block and advances the reader past it.
        /// Returns null when the reader has fewer than 2 bits remaining (stream end).
        /// </summary>
        /// <param name="reader">The bit reader positioned at the block header.</param>
        /// <param name="capturePayload">When true, captures the raw payload bytes into
        /// <see cref="ContentBlock.PayloadBytes"/>. Default false keeps callers fast.</param>
        /// <param name="tracker">Optional per-channel NetGUID export history (Phase 2b).
        /// When present, small SIP sub-object references are resolved as export indexes and
        /// new-object full GUIDs are registered into it. Null keeps the legacy flat
        /// small-ObjectId interpretation.</param>
        /// <param name="channel">The channel this block's bunch belongs to; required for
        /// tracker lookups (per-channel export history). Ignored when <paramref name="tracker"/>
        /// is null.</param>
        /// <param name="engineNetVersion">Negotiated engine network version. Controls the
        /// bDeleted/CloseReason gate (&gt;= 30) and the bOuterIsActor read (&gt;= 18). The
        /// shipping AOC client/server run far above both, so the default (int.MaxValue)
        /// enables both — matching the binary being reversed.</param>
        /// <param name="forceUnconditionalGuid">Diagnostic hook (2026-08-10 p.m.): emulate the
        /// client's REAL SerializeObject (sub_42740F0) which reads the full 128-bit IntrepidNetGuid
        /// unconditionally (4x uint32 LE via sub_141E960, NO SIP-index prefix). This models what the
        /// client actually consumes on the wire; the default (false) keeps the SIP-peek/rewind model
        /// for oracle comparison.</param>
        public static ContentBlock? ReadBlock(ref Ue5BitReader reader, bool capturePayload = false,
            NetGuidExportTracker? tracker = null, int channel = 0, int engineNetVersion = int.MaxValue,
            bool forceUnconditionalGuid = false)
        {
            // Use bunch-level boundary if set (SetBunchEnd), otherwise buffer-level.
            int remaining = reader.BunchEndSet ? reader.RemainingBunchBits : reader.RemainingBits;
            if (remaining < 2)
                return null;

            int startBit = reader.Position;

            // Client order (sub_143F2C340): bit0 = bOutHasRepLayout, bit1 = bIsActor.
            int bHasRepLayout = reader.ReadBit();
            int bIsActor = reader.ReadBit();

            var block = new ContentBlock { StartBit = startBit };

            bool objectDeleted = false;

            if (bIsActor == 1)
            {
                // ChannelActor returned from the header — no sub-guid / stably / class / outer.
                block.Type = bHasRepLayout == 1 ? BlockType.ActorRootRepLayout : BlockType.ActorRootNoRepLayout;
            }
            else
            {
                block.Type = bHasRepLayout == 1 ? BlockType.StablyNamedSubObject : BlockType.DynamicSubObject;

                // SubObjNetGUID via vtable[832] SerializeObject (sub_42740F0). Client reads the
                // full 128-bit IntrepidNetGuid unconditionally (4x uint32 LE via sub_141E960);
                // the SIP-peek/rewind form below is Phase-2b's index-vs-new heuristic retained for
                // oracle comparison (forceUnconditionalGuid=false).
                block.SubGuid = ReadSubGuid(ref reader, tracker, channel, forceUnconditionalGuid);

                block.StablyNamed = reader.ReadBit() == 1;

                if (!block.StablyNamed)
                {
                    if (engineNetVersion >= EngineNetVerDeleteBit)
                    {
                        // EngineNetVer >= 30: explicit bDeleted bit.
                        bool bDeleted = reader.ReadBit() == 1;
                        if (bDeleted)
                        {
                            block.CloseReason = reader.ReadUInt8();
                            objectDeleted = true;
                        }
                        else
                        {
                            block.ClassGuid = ReadSubGuid(ref reader, tracker, channel, forceUnconditionalGuid);
                        }
                    }
                    else
                    {
                        // Pre-30: no delete bit; the class GUID's default (0) marks deletion.
                        block.ClassGuid = ReadSubGuid(ref reader, tracker, channel, forceUnconditionalGuid);
                        objectDeleted = block.ClassGuid.ObjectId == 0;
                    }

                    if (!objectDeleted && engineNetVersion >= EngineNetVerOuter)
                    {
                        bool bOuterIsActor = reader.ReadBit() == 1;
                        if (!bOuterIsActor)
                        {
                            block.OuterGuid = ReadSubGuid(ref reader, tracker, channel, forceUnconditionalGuid);
                        }
                    }
                }
            }

            block.ObjectDeleted = objectDeleted;

            // ReadContentBlockPayload (sub_143F2DA40): every surviving block carries
            // SIP(NumPayloadBits) + payload. A deleted object short-circuits to SetData(0)
            // and reads nothing further.
            if (!objectDeleted)
            {
                ulong? numPayloadBits = reader.ReadSip();
                block.PayloadBits = numPayloadBits is null ? 0 : (int)numPayloadBits;
                if (block.PayloadBits < 0) block.PayloadBits = 0;

                // V3 termination: actor-root block with NumPayloadBits == 0 signals end of V3 content-block stream.
                // Client stops parsing V3 after this block; return null to indicate stream end.
                if (bIsActor == 1 && block.PayloadBits == 0)
                {
                    return null;
                }

                if (block.PayloadBits > 0)
                {
                    if (capturePayload)
                    {
                        block.PayloadBytes = ReadBitsToBytes(ref reader, block.PayloadBits);
                    }
                    else
                    {
                        reader.ReadBits(block.PayloadBits);
                    }
                }
            }

            block.ConsumedBits = reader.Position - startBit;

            // Hard-overflow cursor snap (Stage 2.5 fix, 2026-09-03). When the read ran out
            // of bits mid-block (e.g. SIP or sub-GUID underflowed), the cursor lags the
            // declared BDB end. Without the snap, the walker loops and reports 2+ blocks
            // from one real block's bits, inflating the BdbOverflow count. The snap moves
            // the cursor to the bunch's BDB end (or the byte-rounded end of the buffer
            // when no bunch boundary is set), so the next iteration's `remaining < 2`
            // check fires and the walk ends cleanly on the right bit.
            if (reader.Overflowed)
            {
                block.HardOverflow = true;
                int snapTarget = reader.BunchEndSet
                    ? reader.BunchEnd
                    : reader.EffectiveBits;
                if (snapTarget > reader.Position)
                {
                    reader.Position = snapTarget;
                }
                // Clear the overflow flag so the next block starts clean; the walker's
                // loop condition will read the snap as exhausted bits and exit.
                reader.ClearOverflow();
            }

            return block;
        }

        /// <summary>
        /// Read <paramref name="bitCount"/> payload bits and pack them MSB-first into a
        /// byte array (bit 0 of the payload -> bit 0 of byte 0), padded to a whole byte.
        /// This mirrors the bit order the payload was written with, so the resulting
        /// hex is directly comparable to the emulator's generated bytes.
        ///
        /// Guard: a payload can never be larger than the region's remaining bits. If the
        /// SIP decoded a garbage size (the known trailing-SIP grammar divergence
        /// misaligns the walker), allocating (bitCount+7)/8 bytes upfront would balloon
        /// to ~256 MB per block. Instead, refuse and return empty; the walker stops at
        /// the malformed block.
        /// </summary>
        private static byte[] ReadBitsToBytes(ref Ue5BitReader reader, int bitCount)
        {
            int remaining = reader.BunchEndSet ? reader.RemainingBunchBits : reader.RemainingBits;
            if (bitCount <= 0 || bitCount > remaining)
            {
                return Array.Empty<byte>();
            }

            byte[] bytes = new byte[(bitCount + 7) / 8];

            for (int i = 0; i < bitCount; i++)
            {
                if ((reader.ReadBit() & 1) != 0)
                {
                    bytes[i >> 3] |= (byte)(1 << (i & 7));
                }
            }

            return bytes;
        }

        /// <summary>
        /// Read sub-object GUID: variable-length SIP for known objects, 128-bit for new objects.
        ///
        /// Decision rule (Phase 2b, replaces the bare &gt;65535 heuristic — the client's true
        /// discriminator is stateful export history, not the raw SIP size):
        ///   v = peeked SIP value
        ///   v &lt;= 65535 &amp;&amp; tracker != null &amp;&amp; tracker.TryGetByIndex(channel, v, out known)
        ///       → known                                    // exported GUID resolved by index
        ///   v &gt; 65535
        ///       → rewind, read full 128-bit GUID, register it in the tracker, return it
        ///   else
        ///       → new NetworkGuid { ObjectId = v }          // flat small ObjectId (unchanged)
        ///
        /// Without a tracker (null) the legacy Phase 1 behavior is preserved: small SIP values
        /// stay flat ObjectIds, only values &gt; 65535 take the full-GUID path. The index base
        /// (0 vs 1) and the 65535 bound are tunables here for oracle tuning against the
        /// malformed-count and region-count metrics (noted in PLAN Phase 2b).
        ///
        /// NOTE (Phase 1, fixture-validated): the &gt;65535 discriminator holds for the captured
        /// PC spawn fixture (block 9's full GUID misreads as SIP 311888 &gt; 65535). It is NOT
        /// valid to infer a sub-object exists from a large SIP value alone.
        ///
        /// The caller SHOULD set bunch end via reader.SetBunchEnd() to prevent
        /// reads beyond the V3 content-block region.
        /// </summary>
        private static NetworkGuid ReadSubGuid(ref Ue5BitReader reader, NetGuidExportTracker? tracker = null, int channel = 0,
            bool forceUnconditionalGuid = false)
        {
            if (forceUnconditionalGuid)
            {
                // Client truth (sub_42740F0 -> sub_141E960): always 128-bit, 4x uint32 LE.
                return ReadFullGuid(ref reader);
            }

            Ue5BitReader.Snapshot snapshot = reader.Save();
            ulong sub = reader.ReadSip() ?? 0;

            switch (sub)
            {
                // Exported GUID by index: a small SIP value matching an entry in this channel's
                // export history resolves to the full GUID the client registered for it.
                case <= 65535 when tracker is not null && tracker.TryGetByIndex(channel, (uint)sub, out NetworkGuid known):
                    return known;
                case > 65535:
                {
                    // Likely a 128-bit GUID misread as SIP — rewind and read full GUID. A new
                    // object's full GUID is registered into the export history, as the client
                    // does when it first receives the object.
                    reader.Restore(snapshot);
                    NetworkGuid g = ReadFullGuid(ref reader);
                    tracker?.RegisterGuid(channel, g);
                    return g;
                }
                default:
                    // Flat small ObjectId: a known object referenced by its bare index without an
                    // export entry for it on this channel (or no tracker in play at all).
                    return new NetworkGuid { ObjectId = sub };
            }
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
}
