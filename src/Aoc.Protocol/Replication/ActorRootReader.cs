using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// Schema-agnostic reader for UE5 actor-root property streams.
    ///
    /// Ground truth: decompiled sub_1444E55B0 (ReceiveProperties_r) and
    /// sub_143F2DC60 (ReadPropertyChangeHeader) in AOCClient-Win64-Shipping.exe.
    ///
    /// Two distinct wire formats are exposed:
    ///
    /// 1. ReceiveProperties_r (sub_1444E55B0) — recursive command-tree decoder
    ///    Reached via: sub_3F2F820 (the per-content-block dispatch — whose ONLY caller is
    ///    ProcessBunch sub_3F2A2A0, xrefs 2026-09-20) → the a4 branch → PreInit
    ///    sub_44E4A40 → sub_44E5420 → sub_44E55B0 (also called by the FastArray decoder
    ///    sub_44D5530, by sub_44E4D20, and recursively). CORRECTED 2026-09-20: the
    ///    earlier "sub_44E55B0 (ActorRootProcess) → sub_3F2F820" direction was WRONG —
    ///    sub_44E55B0 never calls sub_3F2F820.
    ///    Dispatch is class-agnostic (Phase 5 item 2): sub_3F2F820 has NO class/
    ///    archetype gate — the range-table lookup (sub_1637400) keys on the connection +
    ///    channel and aborts for any class when it fails; the a4 branch and the
    ///    resolved-entry bit0 tag (cmd-reader sub_44E4620 vs RPC sub_3F33E80) are the
    ///    only data-dependent switches.
    ///
    ///    Wire grammar (IDA-confirmed):
    ///      Loop:
    ///        SIP(cmd)                    ; 1-based command index, 0 = terminator
    ///        if cmd == 0: break          ; line 182-185: clean exit
    ///        idx = cmd - 1               ; line 187: 1-based → 0-based
    ///        if idx >= max_property_count: error  ; line 189-199: bounds check
    ///        entry = properties + 40*idx ; line 201: 40-byte stride
    ///        if entry.typeHash == 0: continue     ; line 203-204: skip empty entries
    ///        SIP(element_count)          ; line 223-225
    ///        if element_count > 0xFFFF: error     ; line 353: element-count guard
    ///        if element_count == 0:
    ///            direct processing (sub_1444E6B90 or nested function)
    ///        else:
    ///            for each element:
    ///                ReceiveProperties_r(...)  ; line 448-461: recursive
    ///            extra 8-bit stray check       ; lines 486-516
    ///
    /// 2. ReadPropertyChangeHeader (sub_143F2DC60) — handle-based property decoder
    ///    Used by: sub_3F2F820 (ProcessContentBlock) for non-actor-root blocks
    ///    with sub-object property changes.
    ///
    ///    Wire grammar (IDA-confirmed):
    ///      LEGACY flag = (connection+0x72)->0xF0 & 1  ; line 59
    ///      if LEGACY:
    ///        SerializeInt(handle, max(2, num_properties))  ; line 80: GamePlugin path
    ///        Hash-chain type lookup                        ; lines 131-161
    ///      else:
    ///        SerializeInt(handle, chunk[0]+1+chunk[10])   ; line 189: standard path
    ///        Chunk walk lookup                             ; lines 226-237
    ///      SIP(payloadBits)                                ; line 257-258
    ///      sub-reader with payloadBits                     ; line 296: sub_14F5CB0
    /// </summary>
    public static class ActorRootReader
    {
        #region UE5 Property Type Enum (sub_44E6B90 type byte switch)

        /// <summary>
        /// UE5 replication property type discriminator (type byte at property entry + 28).
        ///
        /// Ground truth: sub_44E6B90 lines 268-356 in AOCClient-Win64-Shipping.exe.
        /// Maps directly to EPropertyOpcode / ERepLayoutPropertyType in the engine.
        /// </summary>
        public enum Ue5PropertyType : byte
        {
            /// Unknown / unhandled type (falls through to default case, name lookup via FField::GetName).
            Unknown = 0xFF,

            /// Bool (custom comparator at case 2/3/0x16/0x18). 1 byte.
            Bool = 2,

            /// Bool variant. 1 byte.
            BoolVariant = 3,

            /// Float (IEEE 754 single). 4 bytes.
            Float = 4,

            /// Int32 (signed). 4 bytes.
            Int32 = 5,

            /// UInt8 (unsigned byte). 1 byte.
            UInt8 = 6,

            /// Int64 (signed). 8 bytes.
            Int64 = 7,

            /// Object reference. 4 bytes (object handle).
            Object = 8,

            /// Int32 variant (case 9). 4 bytes.
            Int32Variant = 9,

            /// Struct / Vector (3 doubles = 24 bytes). Cases 0xA-0xC, 0xD, 0x10-0x12.
            Struct = 0xA,

            /// Struct variant (Vector2/IntPoint). 24 bytes.
            StructVariant = 0xB,

            /// Name (FName). Custom comparator. Variable length.
            Name = 0xC,

            /// Struct variant (case 0xD). 24 bytes.
            StructVariantD = 0xD,

            /// Delegate (FDelegate). Custom comparator. Variable length.
            Delegate = 0xE,

            /// Multicast delegate (case 0xF). Custom comparator. Variable length.
            MulticastDelegate = 0xF,

            /// Transform / FVector_NetQuantize100 (case 0x10). 24 bytes.
            Transform = 0x10,

            /// Rotator / FRotator (case 0x11). 24 bytes.
            Rotator = 0x11,

            /// Vector / FVector (case 0x12). 24 bytes.
            Vector = 0x12,

            /// String (FString). Custom comparator. Variable length.
            Str = 0x13,

            /// UInt64 (case 0x14). 8 bytes.
            UInt64 = 0x14,

            /// Byte with enum (case 0x15). 1 byte.
            ByteEnum = 0x15,

            /// Bool variant (case 0x16). 1 byte.
            BoolVariant16 = 0x16,

            /// Int64 comparison variant (case 0x17). 8 bytes.
            Int64Variant = 0x17,

            /// Bool variant (case 0x18). 1 byte.
            BoolVariant18 = 0x18,

            /// Nested struct (recursive hash lookup). Variable length.
            NestedStruct = 0x19,
        }

        /// <summary>
        /// Get the fixed wire size in bytes for a given property type byte.
        /// Returns -1 for variable-length types (Name, Delegate, Str, NestedStruct).
        ///
        /// Ground truth: sub_44E6B90 comparison logic at lines 281-337.
        /// </summary>
        public static int GetPropertyTypeSizeBytes(byte typeByte)
        {
            return typeByte switch
            {
                2 or 3 or 0x16 or 0x18 => 1,    // bool variants
                4 => 4,                          // float
                5 or 9 => 4,                     // int32
                6 or 0x15 => 1,                  // uint8
                7 or 0x14 or 0x17 => 8,          // int64/uint64
                8 => 4,                          // object handle
                0xA or 0xB or 0xD or 0x10 or 0x11 or 0x12 => 24, // struct/vector (3 doubles)
                _ => -1,                         // variable-length: Name, Delegate, Str, NestedStruct
            };
        }

        #endregion

        #region ReceiveProperties_r (sub_1444E55B0) — Actor-root command tree

        /// <summary>
        /// Single entry in the actor-root command tree.
        /// </summary>
        /// <param name="CmdIndex">0-based index into the 40-byte property entry table (IDA line 201: properties + 40*idx).</param>
        /// <param name="ElementCount">Number of nested elements (IDA line 329, read from value buffer). 0 = leaf property, &gt;0 = nested structure.</param>
        /// <param name="ValueBits">Number of value bits consumed from wire for this entry (IDA lines 223-248: 2nd SIP).</param>
        /// <param name="RawValue">Raw value bytes extracted from the value buffer (for leaf entries processed by sub_1444E6B90).</param>
        /// <param name="NestedEntries">Child entries for nested structures (elementCount &gt; 0). Null for leaves.</param>
        /// <param name="BitsConsumed">Total bits consumed by this entry (cmd SIP + valueBits SIP + value buffer).</param>
        public readonly record struct ActorRootEntry(
            uint CmdIndex,
            uint ElementCount,
            int ValueBits,
            byte[] RawValue,
            List<ActorRootEntry>? NestedEntries,
            int BitsConsumed)
        {
            /// <summary>True when ElementCount == 0 (leaf property, processed directly).</summary>
            public bool IsLeaf => ElementCount == 0;

            /// <summary>True when this is the terminator entry (CmdIndex from SIP(0)). Not emitted — loop exits instead.</summary>
            public bool IsTerminator => false;
        }

        /// <summary>
        /// Decode an actor-root property stream using the ReceiveProperties_r grammar.
        ///
        /// Port of sub_1444E55B0 wire reads (schema-agnostic — no property entry table lookup).
        ///
        /// Wire format per IDA (corrected valueBits grammar):
        ///   Loop:
        ///     SIP(cmd)              ; line 179: vtable[408] ReadIntPacked from wire
        ///     cmd == 0 → break      ; line 182: clean terminator
        ///     idx = cmd - 1         ; line 187: 1-based → 0-based
        ///     idx &lt; max_props      ; line 189: bounds check against layout property count
        ///     SIP(valueBits)        ; lines 223-225: vtable[408] ReadIntPacked from wire
        ///     sub_1414F3CC0(v107, wire, valueBits, 0)  ; line 248: load valueBits into local buffer
        ///     SIP(elementCount)     ; line 329: sub_1414F5750(v107, &amp;v96) — from VALUE BUFFER
        ///     elementCount ≤ 0xFFFF ; line 353: guard
        ///     if elementCount == 0:
        ///         sub_1444E6B90(v107, ...) ; line 574: leaf value from buffer
        ///     else:
        ///         sub_1444E0900(...) ; line 367: handle resolver (schema-dependent, skipped)
        ///         for each element:
        ///             SIP(subCmd) from v107 buffer  ; line 386
        ///             ReceiveProperties_r(v107, ...) ; line 448: recursive with buffer
        ///         stray-8 check                    ; lines 486-518
        ///
        /// Critical distinction: the 2nd SIP is valueBits (wire → buffer), NOT elementCount.
        /// ElementCount lives INSIDE the value buffer and is read via sub_1414F5750.
        /// </summary>
        /// <param name="reader">Bit reader positioned at the start of the actor-root payload.</param>
        /// <param name="maxPropertyCount">
        /// Maximum valid property index (IDA line 189: *(_DWORD *)(a4 + 32)).
        /// Bounds-checks cmd-1 &lt; maxPropertyCount. Set to int.MaxValue to skip validation.
        /// </param>
        /// <param name="depth">Current recursion depth (for diagnostics). Defaults to 0.</param>
        /// <returns>List of parsed entries. Empty list if the stream is empty or overflowed.</returns>
        public static List<ActorRootEntry> Decode(
            ref Ue5BitReader reader, int maxPropertyCount = int.MaxValue, int depth = 0)
        {
            var entries = new List<ActorRootEntry>();

            while (!reader.Overflowed && reader.RemainingBits > 0)
            {
                // SIP(cmd) — line 179: vtable[408] ReadIntPacked from wire reader
                int cmdStart = reader.Position;
                ulong? cmdPlus1 = reader.ReadSip();
                if (cmdPlus1 == null) break;

                if (cmdPlus1.Value == 0)
                {
                    // Line 182-185: clean terminator — exit loop
                    break;
                }

                // Line 187: 1-based → 0-based index
                uint cmdIndex = (uint)(cmdPlus1.Value - 1);

                // Line 189: bounds check against property layout count
                if (cmdIndex >= (uint)maxPropertyCount)
                {
                    // Out-of-bounds command index — client would log and error
                    break;
                }

                // --- CORRECTED GRAMMAR ---
                // Lines 223-225: 2nd SIP is valueBits (NOT elementCount)
                //   v98 = 0; v13 = v115; SIP(v98) from wire reader
                ulong? valueBitsResult = reader.ReadSip();
                if (valueBitsResult == null) break;
                uint valueBits = (uint)valueBitsResult.Value;

                // Line 248: sub_1414F3CC0(v107, v13, v98, 0)
                // Load valueBits from wire reader into local 41-byte buffer
                byte[] valueBuffer = ReadBitsToBytes(ref reader, (int)valueBits);

                // Create sub-reader from value buffer (elementCount + element data live inside)
                int bufferBitCount = (int)valueBits;
                var valueReader = new Ue5BitReader(valueBuffer, bufferBitCount);

                // Line 329: sub_1414F5750(v107, &amp;v96) — SIP(elementCount) from VALUE BUFFER
                ulong? elementCountVal = valueReader.ReadSip();
                if (elementCountVal == null) break;
                uint elementCount = (uint)elementCountVal.Value;

                // Line 353: element-count guard (0xFFFF → error)
                if (elementCount > 0xFFFF)
                {
                    // Client would jump to error path (LABEL_199)
                    break;
                }

                if (elementCount == 0)
                {
                    // Leaf property — remaining value buffer data is the raw value
                    // (processed by sub_1444E6B90 at line 574)
                    byte[] rawValue = ReadRemainingBits(ref valueReader);

                    int bitsConsumed = reader.Position - cmdStart;
                    entries.Add(new ActorRootEntry(cmdIndex, 0, (int)valueBits, rawValue, null, bitsConsumed));
                }
                else
                {
                    // Nested structure — element loop from value buffer (IDA lines 383-485)
                    // Each element: SIP(subCmd) from value buffer, then recursive Decode
                    var nested = DecodeNestedElements(ref valueReader, elementCount, maxPropertyCount, depth + 1);

                    // Lines 486-518: stray-8 check after element loop
                    // if (v109 - v110 == 8) { SIP(v102) from buffer; }
                    // if (v109 != v110) → error
                    // Protocol layer: if exactly 8 bits remain in value buffer, consume them
                    if (valueReader.RemainingBits == 8)
                    {
                        ReadRemainingBits(ref valueReader); // consume stray 8 bits
                    }

                    int bitsConsumed = reader.Position - cmdStart;
                    entries.Add(new ActorRootEntry(cmdIndex, elementCount, (int)valueBits, Array.Empty<byte>(), nested, bitsConsumed));
                }
            }

            return entries;
        }

        /// <summary>
        /// Decode nested elements from a value buffer sub-reader (IDA lines 383-461).
        /// Each element is a SIP(subCmd) followed by a recursive ReceiveProperties_r call.
        /// </summary>
        private static List<ActorRootEntry> DecodeNestedElements(
            ref Ue5BitReader valueReader, uint elementCount, int maxPropertyCount, int depth)
        {
            var nested = new List<ActorRootEntry>();

            // Element loop: SIP(subCmd) from value buffer, then recursive Decode
            // IDA line 383: while(1) { v97 = 0; sub_1414F5750(v107, &amp;v97); ... }
            for (uint i = 0; i < elementCount; i++)
            {
                if (valueReader.Overflowed || valueReader.RemainingBits <= 0) break;

                int elemStart = valueReader.Position;
                ulong? subCmdPlus1 = valueReader.ReadSip();
                if (subCmdPlus1 == null) break;

                if (subCmdPlus1.Value == 0)
                {
                    // Terminator reached before all elements consumed
                    break;
                }

                // Line 411: v39 = v97 - 1 (1-based → 0-based)
                // Line 413: if v39 >= v96 → error (bounds check against elementCount)
                uint subCmdIndex = (uint)(subCmdPlus1.Value - 1);
                if (subCmdIndex >= elementCount) break;

                // Line 448: recursive sub_1444E55B0 call with v107 buffer as a4
                // Each recursive call reads its own SIP(cmd) + SIP(valueBits) from the buffer
                var childEntries = Decode(ref valueReader, (int)elementCount, depth + 1);

                nested.AddRange(childEntries);
            }

            return nested;
        }

        /// <summary>
        /// Read remaining bits from a sub-reader into a byte array.
        /// Used for leaf property values after elementCount is consumed.
        /// </summary>
        private static byte[] ReadRemainingBits(ref Ue5BitReader reader)
        {
            int remaining = reader.RemainingBits;
            if (remaining <= 0) return Array.Empty<byte>();
            return ReadBitsToBytes(ref reader, remaining);
        }

        #endregion

        #region ReadPropertyChangeHeader (sub_143F2DC60) — Handle-based property

        /// <summary>
        /// Single property decoded via ReadPropertyChangeHeader.
        /// </summary>
        /// <param name="Handle">Property handle (SerializeInt-encoded, schema-agnostic).</param>
        /// <param name="PayloadBits">SIP-encoded payload bit count.</param>
        /// <param name="RawValue">Raw value bytes.</param>
        public readonly record struct PropertyChange(
            uint Handle,
            uint PayloadBits,
            byte[] RawValue);

        /// <summary>
        /// Decode a property change stream using the ReadPropertyChangeHeader grammar.
        ///
        /// Port of sub_143F2DC60 wire reads (schema-agnostic — no property table lookup).
        ///
        /// Wire format per IDA:
        ///   Loop:
        ///     SerializeInt(handle, MAX)   ; line 80 (GamePlugin) or line 189 (Standard)
        ///     handle >= MAX → break       ; termination when handle out of valid range
        ///     SIP(payloadBits)            ; line 257-258: vtable[408] ReadIntPacked
        ///     payloadBits value data      ; line 296: sub_14F5CB0 creates sub-reader
        ///
        /// The LEGACY flag (line 59: (connection+0x72)-&gt;0xF0 &amp; 1) determines the MAX
        /// parameter for SerializeInt but does not affect the wire format of the handle
        /// itself — only the bit width. The protocol layer accepts maxHandle as a parameter.
        /// </summary>
        /// <param name="reader">Bit reader positioned at the start of the property change stream.</param>
        /// <param name="maxHandle">
        /// MAX parameter for SerializeInt (IDA line 80/189).
        /// LEGACY path: max(2, num_properties). Standard path: chunk[0]+1+chunk[10].
        /// Handle values >= maxHandle terminate the stream.
        /// </param>
        /// <param name="bunchEnd">
        /// If set, property reading stops when this bit position is reached
        /// (IDA line 56: a5[20] == a5[21] → pos == size termination).
        /// Use 0 for unlimited.
        /// </param>
        /// <returns>List of parsed property changes.</returns>
        public static List<PropertyChange> DecodeProperties(
            ref Ue5BitReader reader, int maxHandle, int bunchEnd = 0)
        {
            var changes = new List<PropertyChange>();

            if (bunchEnd > 0)
                reader.SetBunchEnd(bunchEnd);

            while (!reader.Overflowed)
            {
                // Check bunch termination (IDA line 56: a5[20] == a5[21] → pos == size)
                if (bunchEnd > 0 && reader.Position >= bunchEnd)
                    break;

                if (reader.RemainingBits < 1)
                    break;

                int entryStart = reader.Position;

                // SerializeInt(handle, MAX) — line 80 (GamePlugin) or line 189 (Standard)
                // fh-verified (2026-09-20): the client's handle read is the VARIABLE-WIDTH
                // early-exit form (sub_14F5520), not full-width — the earlier full-width
                // claim is superseded (fh oracle 904/904; no readable-back terminator exists,
                // streams end at exhaustion/bunchEnd).
                uint handle = reader.ReadSerializeInt((uint)maxHandle);

                // Termination: handle >= MAX means out of valid range
                if (handle >= (uint)maxHandle)
                    break;

                // SIP(payloadBits) — line 257-258: vtable[408] ReadIntPacked
                ulong? payloadBitsPlus1 = reader.ReadSip();
                if (payloadBitsPlus1 == null) break;
                uint payloadBits = (uint)payloadBitsPlus1.Value;

                // Guard against a malformed SIP yielding an absurd payload size (would allocate
                // gigabytes in ReadBitsToBytes and OOM the process). No legitimate replicated
                // property approaches this; treat as a corrupt stream and stop.
                if (payloadBits > (1u << 24))
                    break;

                // Read value data — line 296: sub_14F5CB0 creates sub-reader with payloadBits
                byte[] rawValue = ReadBitsToBytes(ref reader, (int)payloadBits);

                changes.Add(new PropertyChange(handle, payloadBits, rawValue));
            }

            return changes;
        }

        #endregion

        /// <summary>
        /// Read N bits from the reader into a byte buffer (LSB-first byte packing).
        /// Returns empty array if bits &lt;= 0 or overflow occurred.
        /// </summary>
        private static byte[] ReadBitsToBytes(ref Ue5BitReader reader, int bits)
        {
            if (bits <= 0 || reader.Overflowed)
                return Array.Empty<byte>();

            byte[] buf = new byte[(bits + 7) / 8];
            for (int i = 0; i < bits; i++)
            {
                int bit = reader.ReadBit();
                if (bit != 0)
                    buf[i >> 3] |= (byte)(1 << (i & 7));
            }
            return buf;
        }

        #region FastArrayDelta (sub_44D5530) — Array delta replication

        /// <summary>
        /// Single element decoded during a non-LEGACY FastArrayDelta element loop (sub_44E6570).
        /// </summary>
        /// <param name="ContinuationCode">
        /// 2-byte continuation/termination code read per element (sub_44E6570 lines 116-127:
        /// SerializeInt to vtable[384] with 2-bit width, or LEGACY sub_14E7250).
        /// </param>
        /// <param name="ErrorFlag">
        /// 4-byte error indicator read after element processing (sub_44E6570 lines 144-165).
        /// Nonzero value terminates the element loop.
        /// </param>
        /// <param name="BitsConsumed">Total bits consumed by this element.</param>
        public readonly record struct FadElement(
            ushort ContinuationCode,
            int ErrorFlag,
            int BitsConsumed);

        /// <summary>
        /// Single property decoded during a FastArrayDelta main loop iteration (sub_44D5530 lines 1151-1436).
        /// </summary>
        /// <param name="PropertyIndex">
        /// Property index from SerializeInt (main loop, vtable[384] or sub_14E72C0).
        /// Used for hash-table schema lookup (schema-dependent; protocol layer stores raw index).
        /// </param>
        /// <param name="ElementCount">
        /// SIP-encoded element count (non-LEGACY path only). 0 when LEGACY path is used.
        /// </param>
        /// <param name="NestedEntries">
        /// LEGACY path: ReceiveProperties_r (sub_44E55B0) output. Null when non-LEGACY.
        /// </param>
        /// <param name="Elements">
        /// Non-LEGACY path: per-element data from sub_44E6570. Null when LEGACY.
        /// </param>
        /// <param name="BitsConsumed">Total bits consumed by this property iteration.</param>
        public readonly record struct FastArrayEntry(
            uint PropertyIndex,
            uint ElementCount,
            List<ActorRootEntry>? NestedEntries,
            List<FadElement>? Elements,
            int BitsConsumed);

        /// <summary>
        /// Decode a FastArrayDelta property stream using the sub_44D5530 grammar.
        ///
        /// Port of sub_44D5530 wire reads (schema-agnostic — no hash-table schema lookup).
        ///
        /// Wire format per IDA (lines 1151-1436):
        ///   counter = 0
        ///   while counter &lt; max:
        ///     SerializeInt(property_index, max_props)    ; vtable[384] or sub_14E72C0
        ///     bunch_boundary: pos==size → exit           ; v155[2] == v155[13]
        ///     hash_lookup: schema[idx &amp; (size-1)]       ; schema-dependent, skipped
        ///     if LEGACY (v198==1):
        ///       sub_44E55B0(...)  ; ReceiveProperties_r (task 1b)
        ///     else:
        ///       sub_44C9F00(...)           ; state init (schema-dependent)
        ///       SIP(element_count)         ; vtable[408]
        ///       sub_44E6570(...)           ; element-by-element reader
        ///     counter++
        ///     if counter &gt;= max: return 0              ; loop termination
        ///
        /// Schema-dependent operations (hash lookup, state initialization, property-type
        /// dispatch in sub_44E6B90/sub_44E0900) are elided. The protocol layer extracts
        /// wire structure only.
        /// </summary>
        /// <param name="reader">Bit reader positioned at the start of the FAD payload.</param>
        /// <param name="maxPropertyCount">
        /// Maximum valid property index for SerializeInt (IDA: max_props parameter).
        /// Set to int.MaxValue to skip validation.
        /// </param>
        /// <param name="maxEntries">
        /// Maximum number of property iterations (IDA line 1430: v209[60]).
        /// Loop terminates when counter &gt;= maxEntries.
        /// </param>
        /// <param name="legacy">
        /// LEGACY flag (IDA: v198). When true, uses ReceiveProperties_r (sub_44E55B0).
        /// When false, uses SIP(element_count) + sub_44E6570 element loop.
        /// </param>
        /// <param name="bunchEnd">
        /// If set, property reading stops when this bit position is reached
        /// (IDA: v155[2] == v155[13] bunch boundary check).
        /// Use 0 for unlimited.
        /// </param>
        /// <returns>List of parsed FastArrayDelta entries.</returns>
        public static List<FastArrayEntry> DecodeFastArrayDelta(
            ref Ue5BitReader reader,
            int maxPropertyCount,
            int maxEntries,
            bool legacy = false,
            int bunchEnd = 0)
        {
            var entries = new List<FastArrayEntry>();

            if (bunchEnd > 0)
                reader.SetBunchEnd(bunchEnd);

            int counter = 0;

            while (counter < maxEntries && !reader.Overflowed)
            {
                // Bunch boundary check (IDA: v155[2] == v155[13] → exit)
                if (bunchEnd > 0 && reader.Position >= bunchEnd)
                    break;

                if (reader.RemainingBits < 1)
                    break;

                int entryStart = reader.Position;

                // SerializeInt(property_index, max_props) — vtable[384] or sub_14E72C0 for LEGACY
                uint propertyIndex = reader.ReadSerializeInt((uint)maxPropertyCount);

                // Bunch boundary check after read
                if (bunchEnd > 0 && reader.Position >= bunchEnd)
                    break;

                if (legacy)
                {
                    // LEGACY path: sub_44E55B0 (ReceiveProperties_r) — already ported as Decode()
                    var nested = Decode(ref reader, maxPropertyCount);

                    int bitsConsumed = reader.Position - entryStart;
                    entries.Add(new FastArrayEntry(propertyIndex, 0, nested, null, bitsConsumed));
                }
                else
                {
                    // Non-LEGACY path:
                    // sub_44C9F00(...) — state init (schema-dependent, skipped)
                    // SIP(element_count) — vtable[408] ReadIntPacked
                    ulong? elementCountPlus1 = reader.ReadSip();
                    if (elementCountPlus1 == null)
                        break;

                    uint elementCount = (uint)elementCountPlus1.Value;

                    // sub_44E6570 — element-by-element reader
                    var elements = DecodeFadElements(ref reader, elementCount);

                    int bitsConsumed = reader.Position - entryStart;
                    entries.Add(new FastArrayEntry(propertyIndex, elementCount, null, elements, bitsConsumed));
                }

                // counter++ (IDA line 1428: ++v208)
                counter++;

                // if counter >= max: return 0 (IDA line 1430: v208 >= v209[60])
                if (counter >= maxEntries)
                    break;
            }

            return entries;
        }

        /// <summary>
        /// Decode the non-LEGACY FastArrayDelta element loop (sub_44E6570 wire reads).
        ///
        /// Port of sub_44E6570 wire reads (schema-agnostic — no property-type dispatch).
        ///
        /// Wire format per IDA:
        ///   for each element:
        ///     if element mismatch (line 66: ++*(_WORD*)(a2+44) != *(_WORD*)(a1+144)):
        ///       if !compact (line 68: !*(_BYTE*)(v6+28)): jump to end of element
        ///     if compact (line 76-94):
        ///       sub_44E6B90(...) ; direct property processing (schema-dependent)
        ///     else:
        ///       SerializeInt(uint16, 65536)  ; line 116-127: vtable[384] with 2-bit width
        ///       sub_44E0900(...) ; nested struct reader (schema-dependent)
        ///     error_flag = 0; SIP(error_flag)  ; line 143
        ///     if a1[0] != 0: SerializeInt(int32, ...) ; line 144-165: error flag read
        ///     *(_WORD*)(a1+144) = error_flag  ; line 163
        ///     if error_flag != 0: break        ; line 164-165
        ///
        /// Protocol-layer simplification: per element, read 2-byte continuation code
        /// + 4-byte error flag. Schema-dependent branches elided.
        /// </summary>
        /// <param name="reader">Bit reader positioned at the start of the element loop.</param>
        /// <param name="elementCount">Number of elements to process.</param>
        /// <returns>List of parsed element data. Empty list if elementCount is 0.</returns>
        private static List<FadElement> DecodeFadElements(ref Ue5BitReader reader, uint elementCount)
        {
            var elements = new List<FadElement>();

            for (uint i = 0; i < elementCount && !reader.Overflowed; i++)
            {
                int elemStart = reader.Position;

                // sub_44E6570 lines 116-127: SerializeInt to vtable[384] with 2-bit width
                // Reads a 2-byte continuation/termination code per element
                ushort continuationCode = reader.ReadUInt16();

                // sub_44E6570 lines 143-165: error flag read
                // Line 143: v58 = 0; SIP(v58) via vtable[408]
                // Lines 144-165: if a1[0] != 0: SerializeInt(int32) via vtable[384]
                // Protocol layer: read 4-byte error flag directly
                int errorFlag = (int)reader.ReadUInt32();

                int bitsConsumed = reader.Position - elemStart;
                elements.Add(new FadElement(continuationCode, errorFlag, bitsConsumed));

                // Line 164-165: if error_flag != 0 → break element loop
                if (errorFlag != 0)
                    break;
            }

            return elements;
        }

        #endregion
    }
}
