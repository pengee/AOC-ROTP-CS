using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    public static class V3BlockSplicer
    {
        /// <summary>
        /// Fixed bit-offset markers for the two 128-bit FIntrepidNetGUIDs inside
        /// the captured PC tail (848 bits / 106 bytes). Discovered by running
        /// <c>substitute_pc_tail_guids.py</c> (PM128) which scans all 720 possible
        /// 128-bit windows for the captured session's GUID range
        /// (ObjId in [10341500..10341600], ServerId=60).
        ///
        /// Result: exactly 2 non-overlapping high-confidence GUIDs:
        ///   bit 131: captured ObjId=10341528 (was PC sub-object)
        ///   bit 581: captured ObjId=10341532 (was PC sub-object)
        ///
        /// In the possession tail these correspond to PlayerState (first) and Pawn
        /// (second) sub-object references inside the V3 field-command stream.
        /// </summary>
        public enum TailGuidRole { PlayerState, Pawn, SubObject }

        public static readonly (int bitOffset, TailGuidRole role)[] TailGuidMarkers =
        [
            (126, TailGuidRole.PlayerState),
            (576, TailGuidRole.Pawn)
        ];

        /// <summary>
        /// Splice a 128-bit FIntrepidNetGUID into a byte array at a given bit offset.
        /// Layout: ObjectIdLo(32) + ObjectIdHi(32) + ServerId(32) + Randomizer(32),
        /// all uint32 LSB-first.
        /// </summary>
        public static void SpliceGuidAt(byte[] data, int bitOffset, ulong objectId, uint serverId, uint randomizer)
        {
            WriteU32Le(data, bitOffset, (uint)(objectId & 0xFFFFFFFFUL));
            WriteU32Le(data, bitOffset + 32, (uint)(objectId >> 32));
            WriteU32Le(data, bitOffset + 64, serverId);
            WriteU32Le(data, bitOffset + 96, randomizer);
        }

        /// <summary>
        /// Read a 128-bit FIntrepidNetGUID from a byte array at a given bit offset.
        /// </summary>
        public static (ulong objectId, uint serverId, uint randomizer) ReadGuidAt(byte[] data, int bitOffset)
        {
            ulong objLo = ReadU32Le(data, bitOffset);
            ulong objHi = ReadU32Le(data, bitOffset + 32);
            uint srv = ReadU32Le(data, bitOffset + 64);
            uint rnd = ReadU32Le(data, bitOffset + 96);
            return (objLo | (objHi << 32), srv, rnd);
        }

        private const ulong CapturedObjMin = 10341500;
        private const ulong CapturedObjMax = 10341600;
        private const uint CapturedServerId = 60;

        private const ulong GmCommandLeaf = 485698175673737329UL;
        private const ulong GmCommandExportObj = 12928UL;

        /// <summary>
        /// Find the bit offset where V3 content blocks begin in a captured actor-open
        /// payload (after export section + SNA + rot/scale/vel flags).
        /// </summary>
        public static int FindV3Boundary(byte[] capturedPayload)
        {
            Ue5BitReader r = new Ue5BitReader(capturedPayload, capturedPayload.Length * 8);

            // Skip export section — the captured reassembled file includes the
            // bHasRepLayoutExport bit (0 = no RepLayout exports) before numGuids.
            int bHasRepLayout = r.ReadBit();
            uint numGuids = r.ReadUInt32();
            for (int i = 0; i < numGuids; i++)
            {
                SkipExport(ref r);
            }

            // Skip SNA: 3 × 128-bit GUIDs
            IntrepidNetGuid.Read(ref r);
            IntrepidNetGuid.Read(ref r);
            IntrepidNetGuid.Read(ref r);

            // Skip location
            bool hasLoc = r.ReadBit() == 1;
            if (hasLoc)
            {
                bool quant = r.ReadBit() == 1;
                if (quant)
                {
                    uint bits = r.ReadSerializeInt(25);
                    r.ReadBits((int)bits * 3);
                }
            }

            // Skip rot/scale/vel flags (3 bits)
            r.ReadBit(); // hasRot
            r.ReadBit(); // hasScale
            r.ReadBit(); // hasVel

            return r.Position;
        }

        /// <summary>
        /// Extract V3 content block bytes from a captured actor-open payload, starting
        /// from the V3 boundary (after SNA + flags) to end of payload.
        /// </summary>
        public static byte[] ExtractV3Blocks(byte[] capturedPayload)
        {
            int startBit = FindV3Boundary(capturedPayload);
            int totalBits = capturedPayload.Length * 8 - startBit;

            byte[] result = new byte[(totalBits + 7) / 8];
            for (int i = 0; i < totalBits; i++)
            {
                int srcByte = (startBit + i) >> 3;
                int srcBit = (startBit + i) & 7;
                if (((capturedPayload[srcByte] >> srcBit) & 1) != 0)
                {
                    result[i >> 3] |= (byte)(1 << (i & 7));
                }
            }

            return result;
        }

        /// <summary>
        /// Parse V3 content blocks from the extracted V3 byte array and return only the
        /// blocks before <paramref name="stopBeforeBlockIndex"/>, with a proper end
        /// marker appended. Blocks at or after the given index are stripped.
        /// Used to remove problematic sub-object blocks (e.g., GlobalGMCommands)
        /// from the captured V3 stream.
        /// </summary>
        /// <param name="v3Blocks">Raw V3 block bytes (from ExtractV3Blocks or after SubstituteCapturedGuids).</param>
        /// <param name="stopBeforeBlockIndex">Block index to stop before (e.g., 16 to strip the 17th block).</param>
        /// <returns>Truncated V3 byte array with end marker appended.</returns>
        public static byte[] TruncateBeforeBlockIndex(byte[] v3Blocks, int stopBeforeBlockIndex)
        {
            Ue5BitReader r = new Ue5BitReader(v3Blocks, v3Blocks.Length * 8);
            int blockIndex = 0;

            while (r.RemainingBits > 16 && !r.Overflowed)
            {
                if (blockIndex >= stopBeforeBlockIndex)
                {
                    break;
                }

                int bhr = r.ReadBit();
                int bica = r.ReadBit();

                if (bhr == 0 && bica == 1) // Actor-root / end-marker
                {
                    ulong numBits = r.ReadSip() ?? 0;
                    if (numBits == 0) break;
                    r.ReadBits((int)numBits);
                }
                else if (bhr == 1 && bica == 0) // Stably-named sub-object
                {
                    ulong subGuid = r.ReadSip() ?? 0;
                    int stableBit = r.ReadBit();
                    // [1][0] blocks have NO payload field — terminates after bStablyNamed
                }
                else if (bhr == 0 && bica == 0) // Dynamic sub-object
                {
                    int beforeSub = r.Position;
                    ulong subGuid = r.ReadSip() ?? 0;
                    if (subGuid > 65535)
                    {
                        r.Position = beforeSub;
                        IntrepidNetGuid.Read(ref r); // full 128-bit GUID sub-path (block 9)
                    }
                    int stable = r.ReadBit();
                    if (stable == 0)
                    {
                        int dyn = r.ReadBit();
                        if (dyn == 1)
                        {
                            // Verified: bNew=1 path has classObjId but NO hasPayload field (block 9)
                            r.ReadSip();
                        }
                        else
                        {
                            int bHasPayload = r.ReadBit();
                            if (bHasPayload == 1)
                            {
                                ulong numBits = r.ReadSip() ?? 0;
                                if (numBits > 0) r.ReadBits((int)numBits);
                            }
                        }
                    }
                }
                else // bhr == 1 && bica == 1 -> Actor-root with layout
                {
                    ulong numBits = r.ReadSip() ?? 0;
                    if (numBits == 0) break;
                    r.ReadBits((int)numBits);
                }

                blockIndex++;
            }

            // Copy bits before the target block and append end marker.
            // End marker format (matching captured data): [bhr=0, bica=1, SIP(0)] = 1+1+8 = 10 bits.
            // The V3 content block stream is terminated by actor-root header with zero payload.
            int bitsToKeep = r.Position;
            int endMarkerBits = 1 + 1 + 8; // bhr=0, bica=1, SIP(0)
            int totalBits = bitsToKeep + endMarkerBits;
            byte[] result = new byte[(totalBits + 7) / 8];

            // Copy existing V3 block bits
            for (int i = 0; i < bitsToKeep; i++)
            {
                int byteIdx = i >> 3;
                int bitIdx = i & 7;
                if (((v3Blocks[byteIdx] >> bitIdx) & 1) != 0)
                    result[byteIdx] |= (byte)(1 << bitIdx);
            }

            // Append end marker at offset bitsToKeep:
            // bOutermostEnd=0 (bit 0) → already 0 in fresh buffer
            // bIsChannelActor=1 (bit 1)
            int eo = bitsToKeep + 1;
            result[eo >> 3] |= (byte)(1 << (eo & 7));
            // SIP(0) = 8 bits, all zeros (0 << 1 | 0 = 0, no continuation bit set)
            // → already 0 in fresh buffer, no bits to set

            return result;
        }

        /// <summary>
        /// Scan a byte array for 128-bit FIntrepidNetworkGUID windows matching the
        /// captured session's GUID range (ObjectId in [10341500..10341600],
        /// ServerId == 60) and replace with minted per-player GUIDs.
        /// Substitutes captured GUIDs in order of encounter:
        /// first match → PlayerState, second → Pawn, remaining → sub-object safe range.
        /// </summary>
        /// <param name="data">Byte array to scan.</param>
        /// <param name="block">Per-player GUID block (PlayerState, Pawn, etc.).</param>
        /// <param name="serverId">Server ID for substituted GUIDs.</param>
        /// <param name="allowedRanges">
        /// Optional list of bit-offset ranges [(start, end)] within which substitution
        /// is permitted. A match at offset <c>off</c> is accepted only if the entire
        /// 128-bit window <c>[off, off+128)</c> falls within one of these ranges.
        /// When null, all offsets are allowed (default). Use this to prevent
        /// false-positive matches that span V3 block boundaries.
        /// </param>
        public static byte[] SubstituteCapturedGuids(byte[] data, PlayerNetGuidBlock block, uint serverId,
            List<(int startBit, int endBit)>? allowedRanges = null)
        {
            byte[] result = (byte[])data.Clone();
            int totalBits = data.Length * 8;

            ulong[] replacements =
            [
                block.PlayerState,
                block.Pawn,
                16777300, 16777302, 16777304, 16777306, 16777308
            ];

            int ri = 0;
            for (int off = 0; off + 128 <= totalBits; off++)
            {
                // If allowedRanges are specified, skip matches whose 128-bit window
                // is not entirely within a single block boundary.
                if (allowedRanges != null)
                {
                    bool inRange = false;
                    foreach ((int start, int end) in allowedRanges)
                    {
                        if (off >= start && off + 128 <= end)
                        {
                            inRange = true;
                            break;
                        }
                    }
                    if (!inRange) continue;
                }

                ulong obj = ReadU64Le(result, off);
                uint srv = ReadU32Le(result, off + 64);
                if (srv != CapturedServerId) continue;
                if (obj < CapturedObjMin || obj > CapturedObjMax) continue;

                ulong newId = ri < replacements.Length ? replacements[ri] : 16777300 + (ulong)(ri * 2);
                uint newRnd = SpawnEmitters.RandomHash(newId);
                WriteU64Le(result, off, newId);
                WriteU32Le(result, off + 64, serverId);
                WriteU32Le(result, off + 96, newRnd);
                ri++;
            }

            // Class-GUID remap: the captured V3 sub-object blocks reference the
            // GlobalGMCommands class by its asset leaf GUID (serverId 0). The client
            // resolves that class via the PackageMap export we publish under ObjectId
            // 12928, so rewrite every such window to 12928 (serverId 0, no randomizer)
            // to keep the V3 reference consistent with the export.
            for (int off = 0; off + 128 <= totalBits; off++)
            {
                if (allowedRanges != null)
                {
                    bool inRange = false;
                    foreach ((int start, int end) in allowedRanges)
                    {
                        if (off < start || off + 128 > end) { continue; }
                        
                        inRange = true;
                        break;
                    }
                    if (!inRange) continue;
                }

                ulong obj = ReadU64Le(result, off);
                uint srv = ReadU32Le(result, off + 64);
                if (obj == GmCommandLeaf && srv == 0)
                {
                    WriteU64Le(result, off, GmCommandExportObj);
                    // serverId already 0; randomizer already 0 — leave as-is.
                }
            }

            return result;
        }

        /// <summary>
        /// Parse a V3 content block stream and return the bit-offset range for each
        /// block: <c>(startBit, endBit)</c>. Used to constrain GUID substitution to
        /// within-block offsets, preventing false-positive matches that span block
        /// boundaries.
        /// </summary>
        public static List<(int startBit, int endBit)> FindBlockBitRanges(byte[] v3Blocks)
        {
            List<(int startBit, int endBit)> ranges = new List<(int startBit, int endBit)>();
            Ue5BitReader r = new Ue5BitReader(v3Blocks, v3Blocks.Length * 8);

            while (r.RemainingBits > 16 && !r.Overflowed)
            {
                int start = r.Position;
                int bhr = r.ReadBit();
                int bica = r.ReadBit();

                if (bica == 1) // Actor-root (with or without rep layout) / end-marker
                {
                    ulong numBits = r.ReadSip() ?? 0;
                    if (numBits == 0)
                    {
                        ranges.Add((start, r.Position));
                        break;
                    }
                    r.ReadBits((int)numBits);
                }
                else if (bhr == 1) // Stably-named sub-object (has_rep=1): no payload field
                {
                    r.ReadSip(); // subGuid
                    r.ReadBit(); // bStablyNamed
                    // has_rep=1 -> early return, no payload
                }
                else // bhr == 0 && bica == 0 -> dynamic / null sub-object
                {
                    int beforeSub = r.Position;
                    ulong subIdx = r.ReadSip() ?? 0;
                    if (subIdx > 65535)
                    {
                        r.Position = beforeSub;
                        IntrepidNetGuid.Read(ref r); // full 128-bit GUID sub-path (block 9)
                    }
                    int stablyBit = r.ReadBit();
                    if (stablyBit == 0)
                    {
                        int dyn = r.ReadBit();
                        if (dyn == 1)
                        {
                            // Verified: bNew=1 path has classObjId but NO hasPayload field (block 9)
                            r.ReadSip();
                        }
                        else
                        {
                            int bHasPayload = r.ReadBit();
                            if (bHasPayload == 1)
                            {
                                ulong numBits = r.ReadSip() ?? 0;
                                if (numBits > 0) r.ReadBits((int)numBits);
                            }
                        }
                    }
                }

                ranges.Add((start, r.Position));
            }

            return ranges;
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

        private static void WriteU64Le(byte[] b, int bitOff, ulong val)
        {
            for (int i = 0; i < 64; i++)
            {
                int bp = bitOff + i;
                if (((val >> i) & 1) != 0)
                {
                    b[bp >> 3] |= (byte)(1 << (bp & 7));
                }
                else
                {
                    b[bp >> 3] &= (byte)~(1 << (bp & 7));
                }
            }
        }

        private static void WriteU32Le(byte[] b, int bitOff, uint val)
        {
            for (int i = 0; i < 32; i++)
            {
                int bp = bitOff + i;
                if (((val >> i) & 1) != 0)
                {
                    b[bp >> 3] |= (byte)(1 << (bp & 7));
                }
                else
                {
                    b[bp >> 3] &= (byte)~(1 << (bp & 7));
                }
            }
        }
    }
}
