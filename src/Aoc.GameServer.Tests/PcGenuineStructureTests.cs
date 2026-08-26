using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Walks the GENUINE PC actor-open (replay_data.bin pkt#22, 444B) with the IDA-confirmed
    /// content-block grammar and records every GUID (SNA + sub-object + class + trailing) with
    /// its bit position and value. This is the data needed to build a value-based GUID remap
    /// that replays the real spawn structure with emulator GUIDs.
    /// </summary>
    public class PcGenuineStructureTests
    {
        private readonly ITestOutputHelper _output;
        public PcGenuineStructureTests(ITestOutputHelper output) => _output = output;

        private static byte[] ExtractBits(byte[] data, int startBit, int bits)
        {
            int bytes = (bits + 7) / 8;
            var result = new byte[bytes];
            for (int i = 0; i < bits; i++)
            {
                int srcByte = (startBit + i) >> 3;
                int srcBit = (startBit + i) & 7;
                if (srcByte < data.Length && ((data[srcByte] >> srcBit) & 1) != 0)
                    result[i >> 3] |= (byte)(1 << (i & 7));
            }
            return result;
        }

        [Fact]
        public void DecodeGenuineStructure_GuidsAndBlocks()
        {
            string bin = Path.Combine(AppContext.BaseDirectory, "genuine_pc_actoropen_content.bin");
            byte[] d = File.ReadAllBytes(bin);
            int total = d.Length * 8;
            var r = new Ue5BitReader(d, total);
            var sb = new StringBuilder();
            sb.AppendLine($"=== GENUINE PC open structure (444B, {total} bits) ===");

            // NumGUIDs + exports (record GUID values for remap)
            uint num = r.ReadUInt32();
            sb.AppendLine($"NumGUIDs={num}");
            for (int i = 0; i < num; i++)
            {
                FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
                if (g.ObjectId != 0)
                {
                    byte flags = r.ReadUInt8();
                    if ((flags & 1) != 0)
                    {
                        SkipOuterChain(ref r);
                        int len = (int)r.ReadUInt32();
                        r.ReadBits(len * 8);
                        if ((flags & 4) != 0) r.ReadUInt32();
                    }
                }
                sb.AppendLine($"  Export[{i}] obj={g.ObjectId} srv={g.ServerId} rnd={g.Randomizer:X8}");
            }
            sb.AppendLine($"After exports: bit {r.Position}");

            // SNA
            var snaActor = IntrepidNetGuid.Read(ref r);
            var snaArch = IntrepidNetGuid.Read(ref r);
            var snaLvl = IntrepidNetGuid.Read(ref r);
            sb.AppendLine($"SNA actor ={snaActor.ObjectId} srv={snaActor.ServerId} rnd={snaActor.Randomizer:X8}");
            sb.AppendLine($"SNA archetype ={snaArch.ObjectId} srv={snaArch.ServerId} rnd={snaArch.Randomizer:X8}");
            sb.AppendLine($"SNA level ={snaLvl.ObjectId} srv={snaLvl.ServerId} rnd={snaLvl.Randomizer:X8}");
            // location/rot/scale/vel bits
            r.ReadBit(); // hasLoc
            if (r.Position < total) { /* we already consumed hasLoc bit; SNA serialize may read more */ }
            // Re-read location section per SNA grammar (hasLoc, quantized, bits, x,y,z, then hasRot/hasScale/hasVel)
            // We approximate: skip until content blocks. Use the known AfterSna=1228 from prior decode.
            r.Position = 1228;
            sb.AppendLine($"Forced SNA end = 1228 (from prior decode)");

            int idx = 0;
            while (r.Position < total - 2 && !r.Overflowed)
            {
                int blockStart = r.Position;
                int bhr = r.ReadBit();
                int bica = r.ReadBit();
                sb.Append($"  Blk{idx} [{bhr}{bica}] start={blockStart}");
                if (bica == 1)
                {
                    ulong? sip = r.ReadSip();
                    int payload = sip == null ? 0 : (int)sip.Value;
                    sb.AppendLine($" actor-root payload={payload}b  (end={(r.Position + payload)})");
                    r.ReadBits(payload);
                }
                else
                {
                    var sub = IntrepidNetGuid.Read(ref r);
                    bool stably = r.ReadBit() == 1;
                    sb.Append($" sub={sub.ObjectId} srv={sub.ServerId} rnd={sub.Randomizer:X8} stably={stably}");
                    if (stably)
                    {
                        ulong? sip = r.ReadSip();
                        int payload = sip == null ? 0 : (int)sip.Value;
                        sb.AppendLine($" payload={payload}b");
                        r.ReadBits(payload);
                    }
                    else
                    {
                        bool bDel = r.ReadBit() == 1;
                        if (bDel)
                        {
                            byte cr = r.ReadUInt8();
                            sb.AppendLine($" deleted closeReason=0x{cr:X2}");
                        }
                        else
                        {
                            var cls = IntrepidNetGuid.Read(ref r);
                            r.ReadBit(); // bOuterIsActor
                            ulong? sip = r.ReadSip();
                            int payload = sip == null ? 0 : (int)sip.Value;
                            sb.AppendLine($" class={cls.ObjectId} payload={payload}b");
                            r.ReadBits(payload);
                        }
                    }
                }
                idx++;
                if (idx > 12) { sb.AppendLine("  (safety stop)"); break; }
            }
            sb.AppendLine($"After blocks: bit {r.Position} (trailing {total - r.Position} bits)");

            // Scan trailing region for 128-bit GUID-like values (sub-object / RPC refs)
            sb.AppendLine("--- Trailing-region 128-bit window scan (LSB-first 64+32+32) ---");
            int scanStart = r.Position;
            int found = 0;
            for (int pos = scanStart; pos + 128 <= total; pos += 1)
            {
                ulong oid = ReadBitsLsb(d, pos, 64);
                uint srv = (uint)ReadBitsLsb(d, pos + 64, 32);
                uint rnd = (uint)ReadBitsLsb(d, pos + 96, 32);
                // Heuristic: a GUID with nonzero objectId and plausible randomizer
                if (oid != 0 && rnd != 0 && (oid >> 48) != 0)
                {
                    sb.AppendLine($"  pos={pos} obj={oid} srv={srv} rnd={rnd:X8}");
                    found++;
                    if (found > 40) break;
                }
            }
            sb.AppendLine($"trailing GUID-like windows found={found}");
            sb.AppendLine("EOF");

            string dump = Path.Combine(AppContext.BaseDirectory, "genuine_pc_structure.txt");
            File.WriteAllText(dump, sb.ToString());
            _output.WriteLine(sb.ToString());
        }

        private static void SkipOuterChain(ref Ue5BitReader r)
        {
            while (true)
            {
                var g = IntrepidNetGuid.Read(ref r);
                if (g.ObjectId == 0) return;
                byte flags = r.ReadUInt8();
                if ((flags & 1) == 0) return;
            }
        }

        private static ulong ReadBitsLsb(byte[] d, int pos, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++)
                if (((d[(pos + i) >> 3] >> ((pos + i) & 7)) & 1) != 0)
                    v |= 1UL << i;
            return v;
        }
    }
}
