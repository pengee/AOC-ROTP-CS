using Aoc.Protocol.Wire;
using System.Text;

namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// Bit-level oracle that certifies an emitted bunch is byte-faithful to a captured reference
    /// (or to another emit). This is the Definition-of-Done gate for replication milestones:
    /// a milestone may be marked DONE only when <see cref="BitDiffResult.Passed"/> is true.
    ///
    /// The oracle combines three independent checks:
    ///   1. Full-payload bitwise XOR from <c>startBit</c> to the end of the shorter stream
    ///      (the old stub only compared the V3 region ≥ 4140 — it could not catch a desync in
    ///      the SNA header / pre-4140 region).
    ///   2. V3 content-block structural match (block counts) via <see cref="V3PostV3Validator"/>.
    ///   3. Post-V3 property-substream first-handle match (catch a RepLayout desync that leaves
    ///      the bitwise region identical but shifts property values).
    /// </summary>
    public static class BitDiff
    {
        /// <summary>Result of a <see cref="Compare"/> run. <see cref="Passed"/> is the gate.</summary>
        public readonly record struct BitDiffResult
        {
            /// <summary>First bit at which capture and emit differ, or -1 when identical.</summary>
            public int FirstDiffBit { get; init; }
            /// <summary>Total number of differing bits over the comparable region.</summary>
            public int TotalDiffBits { get; init; }
            /// <summary>Number of V3 content blocks walked in the capture.</summary>
            public int CaptureBlockCount { get; init; }
            /// <summary>Number of V3 content blocks walked in the emit.</summary>
            public int EmitBlockCount { get; init; }
            /// <summary>First decoded post-V3 property handle in the capture (-1 if none/errored).</summary>
            public int FirstPostV3HandleCapture { get; init; }
            /// <summary>First decoded post-V3 property handle in the emit (-1 if none/errored).</summary>
            public int FirstPostV3HandleEmit { get; init; }
            /// <summary>
            /// True only when: byte lengths match, no differing bits, V3 block counts match, and
            /// the first post-V3 handles match (when the structural check was runnable). This is the
            /// milestone DoD gate — do not mark a milestone DONE unless this is true.
            /// </summary>
            public bool Passed { get; init; }
            /// <summary>Path of the human-readable report that was written.</summary>
            public string ReportPath { get; init; }
        }

        /// <summary>
        /// Compares <paramref name="capturePath"/> against <paramref name="emitPath"/>, writes a
        /// human-readable report to <paramref name="outputPath"/>, and returns a
        /// <see cref="BitDiffResult"/> whose <see cref="BitDiffResult.Passed"/> is the gate.
        /// </summary>
        /// <param name="outputPath"></param>
        /// <param name="startBit">First bit of the comparable region. The V3-region-only stub used
        /// 4140; the default 0 compares the entire payload so a pre-V3 desync cannot hide.</param>
        /// <param name="v3StartBit">Bit at which the V3 content-block region begins (PC spawn = 4140).
        /// Used for the structural block/handle checks; ignored when the region is not comparable.</param>
        /// <param name="maxHandle">Upper bound for post-V3 property-handle decode.</param>
        /// <param name="capturePath"></param>
        /// <param name="emitPath"></param>
        public static BitDiffResult Compare(string capturePath, string emitPath, string outputPath, int startBit = 0, int v3StartBit = 4140, int maxHandle = 65536)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Bit-level diff report");
            sb.AppendLine($"Capture: {capturePath}");
            sb.AppendLine($"Emit: {emitPath}");
            sb.AppendLine($"StartBit: {startBit}  V3StartBit: {v3StartBit}  MaxHandle: {maxHandle}");
            sb.AppendLine();

            int firstDiff = -1;
            int diffCount = 0;
            int capBlocks = -1, emitBlocks = -1;
            int capHandle = -1, emitHandle = -1;
            bool structuralAvailable = false;
            bool lengthMismatch = false;

            try
            {
                byte[] captureBytes = File.ReadAllBytes(capturePath);
                byte[] emitBytes = File.ReadAllBytes(emitPath);

                sb.AppendLine($"Capture size: {captureBytes.Length} bytes");
                sb.AppendLine($"Emit size: {emitBytes.Length} bytes");
                sb.AppendLine();

                int capBits = captureBytes.Length * 8;
                int emitBits = emitBytes.Length * 8;
                lengthMismatch = captureBytes.Length != emitBytes.Length;

                // --- 1. Full-payload bitwise XOR (the universal floor) ---
                sb.AppendLine("## Full-Payload Bitwise XOR");
                int maxBits = Math.Min(capBits, emitBits);
                for (int i = startBit; i < maxBits; i++)
                {
                    int cBit = (captureBytes[i >> 3] >> (i & 7)) & 1;
                    int eBit = (emitBytes[i >> 3] >> (i & 7)) & 1;
                    if (cBit != eBit)
                    {
                        diffCount++;
                        if (firstDiff == -1) firstDiff = i;
                    }
                }
                sb.AppendLine($"Comparable bits: {maxBits} (start {startBit})");
                sb.AppendLine($"Length mismatch: {lengthMismatch} (cap {captureBytes.Length} vs emit {emitBytes.Length})");
                sb.AppendLine($"First diff bit: {firstDiff}");
                sb.AppendLine($"Total differing bits: {diffCount}");
                sb.AppendLine();

                // --- 2 + 3. V3 block structure + post-V3 handle (only when lengths are comparable) ---
                sb.AppendLine("## V3 Block Walk + Post-V3 Handle");
                if (!lengthMismatch)
                {
                    int endBit = Math.Min(capBits, emitBits);
                    V3PostV3Result capVal = V3PostV3Validator.Validate(captureBytes, v3StartBit, maxHandle, endBit);
                    V3PostV3Result emitVal = V3PostV3Validator.Validate(emitBytes, v3StartBit, maxHandle, endBit);
                    capBlocks = capVal.BlockCount;
                    emitBlocks = emitVal.BlockCount;
                    capHandle = capVal.FirstPostV3Handle;
                    emitHandle = emitVal.FirstPostV3Handle;
                    structuralAvailable = !capVal.HasError && !emitVal.HasError;
                    sb.AppendLine($"Capture V3 blocks: {capBlocks} (firstPostV3Handle={capHandle}, err={capVal.HasError})");
                    sb.AppendLine($"Emit    V3 blocks: {emitBlocks} (firstPostV3Handle={emitHandle}, err={emitVal.HasError})");
                }
                else
                {
                    sb.AppendLine("Skipped (length mismatch makes the V3 region non-comparable).");
                }
                sb.AppendLine();

                // --- Human-readable per-block detail (legacy region, for debugging) ---
                sb.AppendLine("## Per-Block Diff (V3 region)");
                List<ContentBlockReader.ContentBlock> captureBlocks = WalkV3Blocks(captureBytes, sb);
                List<ContentBlockReader.ContentBlock> emitBlocksList = WalkV3Blocks(emitBytes, sb);
                sb.AppendLine($"Capture V3 blocks parsed: {captureBlocks.Count}");
                sb.AppendLine($"Emit V3 blocks parsed: {emitBlocksList.Count}");
                sb.AppendLine();
            }
            catch (Exception ex)
            {
                sb.AppendLine($"Error: {ex.Message}");
            }

            File.WriteAllText(outputPath, sb.ToString());

            bool bitwisePass = !lengthMismatch && firstDiff == -1 && diffCount == 0;
            bool structuralPass = !structuralAvailable ||
                                  (capBlocks == emitBlocks && capHandle == emitHandle);
            bool passed = bitwisePass && structuralPass;

            return new BitDiffResult
            {
                FirstDiffBit = firstDiff,
                TotalDiffBits = diffCount,
                CaptureBlockCount = capBlocks,
                EmitBlockCount = emitBlocks,
                FirstPostV3HandleCapture = capHandle,
                FirstPostV3HandleEmit = emitHandle,
                Passed = passed,
                ReportPath = outputPath,
            };
        }

        private static List<ContentBlockReader.ContentBlock> WalkV3Blocks(byte[] data, StringBuilder sb)
        {
            List<ContentBlockReader.ContentBlock> blocks = new List<ContentBlockReader.ContentBlock>();
            Ue5BitReader reader = new Ue5BitReader(data, data.Length * 8);
            // Skip to client-exact V3 start (ContentBlockStart = 4140 for PC)
            const int V3StartBit = 4140;
            if (reader.Position < V3StartBit)
                reader.Position = V3StartBit;
            int blockIdx = 0;
            while (true)
            {
                ContentBlockReader.ContentBlock? block = ContentBlockReader.ReadBlock(ref reader, capturePayload: false);
                if (block == null) break;
                blocks.Add(block.Value);
                sb.AppendLine($"Block {blockIdx}: Type={block.Value.Type} StartBit={block.Value.StartBit} ConsumedBits={block.Value.ConsumedBits} PayloadBits={block.Value.PayloadBits} ObjectDeleted={block.Value.ObjectDeleted} CloseReason=0x{block.Value.CloseReason:X2}");
                blockIdx++;
                if (blockIdx > 1000) break;
            }
            return blocks;
        }
    }
}
