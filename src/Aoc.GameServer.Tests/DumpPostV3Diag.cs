using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using System.Globalization;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Diagnostic: decode the LIVE spawn dump bunch #0 end-to-end (export + SNA + V3 blocks +
    /// POST-V3) to see exactly what the emitter produced and where the client desyncs.
    /// Writes a report to Debugging/output/dump_postv3_diag.txt.
    /// </summary>
    public class DumpPostV3Diag
    {
        [Fact]
        public void DecodeGeneratedPcEmitter()
        {
            // Decode the FIRST-PRINCIPLES emitter output (PcV3BlockGenerator.Build) that the
            // live host SHOULD be using via PlayerPawnSplicer.Assemble. This shows what my fix
            // actually produces (component count + whether POST-V3 tail is present).
            ulong pcObj = 16777216UL;
            byte[] generated = PcV3BlockGenerator.Build(pcObj, 60, SpawnEmitters.RandomHash(pcObj),
                new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 },
                new PlayerNetGuidBlock { PlayerController = pcObj, Pawn = 16777218UL, PlayerState = 16777220UL },
                out int payloadBits);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"generated payload = {generated.Length} bytes ({payloadBits} bits)");

            int totalBits = payloadBits;
            Ue5BitReader r = new Ue5BitReader(generated, totalBits);

            // Walk V3 blocks from bit 0 (no header on the raw payload).
            int idx = 0;
            int v3End = 0;
            while (true)
            {
                if (r.RemainingBits < 2) { break; }
                int blkStart = r.Position;
                ContentBlockReader.ContentBlock? b = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
                if (b is null)
                {
                    v3End = blkStart; sb.AppendLine($"  block[{idx}] = NULL (V3 terminates) at bit {blkStart}");
                    break;
                }
                ContentBlockReader.ContentBlock blk = b.Value;
                sb.AppendLine($"  block[{idx}] type={blk.Type} subObj={blk.SubGuid.ObjectId} class={blk.ClassGuid.ObjectId} stably={blk.StablyNamed} deleted={blk.ObjectDeleted} payloadBits={blk.PayloadBits} start={blkStart} end={r.Position}");
                idx++;
                v3End = r.Position;
            }
            sb.AppendLine($"V3 ends at bit {v3End}; POST-V3 region = bits {v3End}..{totalBits} ({totalBits - v3End} bits)");

            if (totalBits > v3End)
            {
                Ue5BitReader post = new Ue5BitReader(generated, totalBits)
                {
                    Position = v3End
                };
                int pb = Math.Min(48, totalBits - v3End);
                StringBuilder bin = new StringBuilder();
                for (int i = 0; i < pb; i++)
                {
                    bin.Append(post.ReadBit() == 1 ? '1' : '0');
                }
                sb.AppendLine($"POST-V3 raw bits ({pb}): {bin}");
                Ue5BitReader pr = new Ue5BitReader(generated, totalBits)
                {
                    Position = v3End
                };
                List<ActorRootReader.PropertyChange> props = ActorRootReader.DecodeProperties(ref pr, 36);
                sb.AppendLine($"POST-V3 decode (maxHandle=36) firstHandle=[{string.Join(",", props.ConvertAll(p => p.Handle.ToString()))}]");
            }

            string outDir = OutDir();
            Directory.CreateDirectory(outDir);
            File.AppendAllText(Path.Combine(outDir, "dump_postv3_diag.txt"), "\n=== GENERATED EMITTER (PcV3BlockGenerator.Build) ===\n" + sb);
        }

        [Fact]
        public void DecodeLiveDump_PostV3()
        {
            string path = Path.Combine(Path.GetTempPath(), "aoc_spawn_dump.txt");
            Assert.True(File.Exists(path), "dump missing");
            byte[] bunch = ParseDumpBunch(path, 0);
            Assert.NotEmpty(bunch);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"bunch #0 = {bunch.Length} bytes ({bunch.Length * 8} bits)");

            int totalBits = bunch.Length * 8;

            // Scan every bit offset for the clean V3 parse (>=4 blocks, >=4 real dynamic).
            int bestStart = -1;
            List<ContentBlockReader.ContentBlock> bestBlocks = null!;
            for (int start = 0; start <= totalBits - 64; start++)
            {
                Ue5BitReader rr = new Ue5BitReader(bunch, totalBits)
                {
                    Position = start
                };
                List<ContentBlockReader.ContentBlock> blocks = WalkClientGrammar(ref rr, maxBlocks: 64, out int overflowAtBlock);
                int validDynamic = blocks.Count(b => b.Type == ContentBlockReader.BlockType.DynamicSubObject && b.SubGuid.ObjectId != 0);
                
                if (blocks.Count < 4 || validDynamic < 4 || (overflowAtBlock >= 0 && overflowAtBlock < blocks.Count)) { continue; }
                
                bestStart = start;
                bestBlocks = blocks;
                break;
            }
            Assert.True(bestStart >= 0, "no clean V3 parse found");
            sb.AppendLine($"V3 start bit offset = {bestStart}");

            // Re-walk from bestStart, recording blocks, until actor-root terminator.
            Ue5BitReader r = new Ue5BitReader(bunch, totalBits)
            {
                Position = bestStart
            };
            int v3End = bestStart;
            int idx = 0;
            while (true)
            {
                if (r.RemainingBits < 2) { break; }
                int blkStart = r.Position;
                ContentBlockReader.ContentBlock? b = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
                if (b is null) { v3End = blkStart; sb.AppendLine($"  block[{idx}] = NULL (V3 terminates here) at bit {blkStart}"); break; }
                ContentBlockReader.ContentBlock blk = b.Value;
                sb.AppendLine($"  block[{idx}] type={blk.Type} subObj={blk.SubGuid.ObjectId} class={blk.ClassGuid.ObjectId} stably={blk.StablyNamed} deleted={blk.ObjectDeleted} payloadBits={blk.PayloadBits} start={blkStart} end={r.Position}");
                idx++;
                v3End = r.Position;
            }
            sb.AppendLine($"V3 ends at bit {v3End}; POST-V3 region = bits {v3End}..{totalBits}");

            // Dump raw POST-V3 bits (first 64) as binary + hex.
            Ue5BitReader post = new Ue5BitReader(bunch, totalBits)
            {
                Position = v3End
            };
            int postBits = Math.Min(64, totalBits - v3End);
            StringBuilder bin = new StringBuilder();
            for (int i = 0; i < postBits; i++)
            {
                bin.Append(post.ReadBit() == 1 ? '1' : '0');
            }
            sb.AppendLine($"POST-V3 raw bits ({postBits}): {bin}");
            // hex of the POST-V3 byte region
            int pbStart = v3End >> 3;
            int pbEnd = Math.Min(bunch.Length, pbStart + 16);
            StringBuilder hex = new StringBuilder();
            for (int i = pbStart; i < pbEnd; i++)
            {
                hex.Append($"{bunch[i]:X2} ");
            }
            sb.AppendLine($"POST-V3 bytes @byte{pbStart}: {hex}");

            // Decode POST-V3 as handle-based (sub_143F2DC60) with several candidate maxHandles.
            foreach (int mh in new[] { 36, 64, 128, 256, 1024, 2048 })
            {
                Ue5BitReader pr = new Ue5BitReader(bunch, totalBits)
                {
                    Position = v3End
                };
                try
                {
                    List<ActorRootReader.PropertyChange> props = ActorRootReader.DecodeProperties(ref pr, mh);
                    string handles = string.Join(",", props.ConvertAll(p => p.Handle.ToString()));
                    sb.AppendLine($"  DecodeProperties(maxHandle={mh}) -> firstHandle(s)=[{handles}] consumedBits={pr.Position - v3End}");
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"  DecodeProperties(maxHandle={mh}) EXC: {ex.Message}");
                }
            }

            // Decode POST-V3 as command-tree (ReceiveProperties_r, sub_1444E55B0).
            {
                Ue5BitReader cr = new Ue5BitReader(bunch, totalBits)
                {
                    Position = v3End
                };
                try
                {
                    List<ActorRootReader.ActorRootEntry> entries = ActorRootReader.Decode(ref cr, maxPropertyCount: 1024);
                    string commands = string.Join(",", entries.ConvertAll(e => e.CmdIndex.ToString()));
                    sb.AppendLine($"  Decode (cmd-tree, max=1024) -> firstCmd(s)=[{commands}] consumedBits={cr.Position - v3End}");
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"  Decode (cmd-tree) EXC: {ex.Message}");
                }
            }

            string outDir = OutDir();
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "dump_postv3_diag.txt"), sb.ToString());
        }

        private static List<ContentBlockReader.ContentBlock> WalkClientGrammar(ref Ue5BitReader r, int maxBlocks, out int overflowAtBlock)
        {
            List<ContentBlockReader.ContentBlock> blocks = new List<ContentBlockReader.ContentBlock>();
            overflowAtBlock = -1;
            for (int i = 0; i < maxBlocks; i++)
            {
                if (r.Overflowed) { overflowAtBlock = i; break; }
                if (r.RemainingBits < 2) break;
                ContentBlockReader.ContentBlock? b = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
                if (b is null) { break; }
                blocks.Add(b.Value);
            }
            return blocks;
        }

        private static string OutDir()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                        return Path.Combine(d.FullName, "Debugging", "output");
            return Path.GetTempPath();
        }

        private static byte[] ParseDumpBunch(string path, int index)
        {
            string[] lines = File.ReadAllLines(path);
            bool inBunch = false;
            List<byte> bytes = [];
            foreach (string line in lines)
            {
                if (line.StartsWith($"--- bunch #{index} (RAW"))
                {
                    inBunch = true;
                    continue;
                }

                if (inBunch && line.StartsWith("--- bunch #"))
                {
                    break;
                }

                if (!inBunch) { continue; }
                
                int colon = line.IndexOf(':');
                
                if (colon < 0) { continue; }
                
                string hexPart = line[(colon + 1)..];
                foreach (string tok in hexPart.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (tok.Length == 2 && byte.TryParse(tok, NumberStyles.HexNumber, null, out byte b))
                    {
                        bytes.Add(b);
                    }
                }
            }
            return bytes.ToArray();
        }
    }
}
