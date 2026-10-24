// Tmp diagnostic (round 26): extract + decode the fixture's ch19 post-init deltas -
// the pawn channel's ONLY traffic past our chSeq-983 replay: 3 distinct reliable
// bunches (the inventory's 8 rows = retransmissions of the same seqs on the genuine
// session's packet loss): seq984 (67b @pkt#620), seq985 (5150b @pkt#773), seq986
// (1508b @pkt#7866). These are the last unreplayed pawn-channel bytes and the action-
// bar suspects. Dump each to Debugging/output + print the head bits under the two
// candidate grammars (the delta property loop vs a content-block stream).
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpCh19PostInitExtract(ITestOutputHelper output)
    {
        [Fact]
        public void Extract_And_Decode_The_Three_PostInit_Deltas()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx));
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // The first occurrence of each chSeq = the original send (the later ones are retransmissions).
            var wanted = new Dictionary<int, (int Pkt, int ChSeq)> { { 984, (-1, 984) }, { 985, (-1, 985) }, { 986, (-1, 986) } };
            var chunks = new List<(int Pkt, int ChSeq, int ContentStart, int Bits, byte[] Bytes)>();
            for (int i = 0; i < replay!.Packets.Count && chunks.Count < 3; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel == 19 && wanted.ContainsKey(c.ChSeq) && wanted[c.ChSeq].Pkt < 0)
                    {
                        wanted[c.ChSeq] = (i, c.ChSeq);
                        byte[] bytes = new byte[(c.ContentBitCount + 7) / 8];
                        for (int b = 0; b < c.ContentBitCount; b++)
                        {
                            if ((pkt.Raw[(c.ContentStartBit + b) >> 3] >> ((c.ContentStartBit + b) & 7) & 1) != 0)
                            {
                                bytes[b >> 3] |= (byte)(1 << (b & 7));
                            }
                        }
                        chunks.Add((i, c.ChSeq, c.ContentStartBit, c.ContentBitCount, bytes));
                    }
                }
            }
            Assert.Equal(3, chunks.Count);

            foreach ((int pkt, int chSeq, int start, int bits, byte[] bytes) in chunks)
            {
                output.WriteLine(string.Empty);
                output.WriteLine($"== ch19 seq={chSeq} @pkt#{pkt} start={start} bits={bits} ==");
                string file = $"ch19_postinit_{chSeq}.bin";
                string path = Path.Combine(DebugOut(), file);
                File.WriteAllBytes(path, bytes);
                output.WriteLine($"   dumped: {path}");

                string BitsAt(int at, int count)
                {
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < count && at + i < bits; i++)
                    {
                        sb.Append((bytes[(at + i) >> 3] >> ((at + i) & 7)) & 1);
                    }
                    return sb.ToString();
                }
                output.WriteLine($"   head[0..96]:   {BitsAt(0, 96)}");
                output.WriteLine($"   bits[96..192]: {BitsAt(96, 96)}");

                // The content-block-stream attempt (the delta bunches of the outer stream
                // were block streams; an actor-channel delta may be too).
                Ue5BitReader r = new(bytes, bits);
                r.SetBunchEnd(bits);
                int index = 0;
                while (r.RemainingBunchBits > 1 && index < 12)
                {
                    int s = r.Position;
                    ContentBlockReader.ContentBlock? blk;
                    try { blk = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true); }
                    catch (Exception ex) { output.WriteLine($"   block[{index}] @bit{s}: THREW {ex.Message}"); break; }
                    if (blk is null) { output.WriteLine($"   block[{index}] @bit{s}: null"); break; }
                    output.WriteLine($"   block[{index}] @bit{s}: type={blk.Value.Type} sub=({blk.Value.SubGuid.ObjectId}) " +
                                     $"payload={blk.Value.PayloadBits}b consumed={blk.Value.ConsumedBits}b deleted={blk.Value.ObjectDeleted}");
                    if (blk.Value.HardOverflow) { output.WriteLine("   HARD OVERFLOW"); break; }
                    index++;
                }
                output.WriteLine($"   block walk ended at bit {r.Position} of {bits}");

                // The property-change decode: carve each block's payload and walk the
                // [SerializeInt handle][SIP subLen][value] stream against the SDK-derived
                // 31-handle player-pawn map (PlayerPawnSchema).
                var schema = Aoc.GameServer.Protocol.Schema.PlayerPawnSchema.Build();
                Ue5BitReader r2 = new(bytes, bits);
                r2.SetBunchEnd(bits);
                int bi = 0;
                while (r2.RemainingBunchBits > 1 && bi < 12)
                {
                    int s2 = r2.Position;
                    ContentBlockReader.ContentBlock? b2;
                    try { b2 = ContentBlockReader.ReadBlock(ref r2, capturePayload: true, forceUnconditionalGuid: true); }
                    catch { break; }
                    if (b2 is null || b2.Value.HardOverflow) break;
                    if (b2.Value.PayloadBits > 0 && b2.Value.PayloadBytes is not null)
                    {
                        output.WriteLine($"   -- block[{bi}] payload property walk ({b2.Value.PayloadBits}b):");
                        List<ActorPropertyReader.BunchProperty> props = ActorPropertyReader.Decode(
                            19, bi, (ushort)chSeq, b2.Value.PayloadBytes, schema);
                        if (props.Count == 0)
                        {
                            output.WriteLine("      (no schema-routed properties decoded - the dual-grammar diagnostic:");
                            // Grammar A: [SerializeInt handle (Max)][SIP subLen] - try a few Max values.
                            for (int max = 31; max <= 34; max += 1)
                            {
                                var ra = new Ue5BitReader(b2.Value.PayloadBytes!, b2.Value.PayloadBits);
                                ra.SetBunchEnd(b2.Value.PayloadBits);
                                var sbA = new System.Text.StringBuilder();
                                for (int q = 0; q < 6 && ra.RemainingBunchBits > 16; q++)
                                {
                                    uint h = ra.ReadSerializeInt((uint)max);
                                    ulong len = ra.ReadSip() ?? 0;
                                    sbA.Append($"[{h}:{len}]@{ra.Position} ");
                                    if (h >= max) break;
                                }
                                output.WriteLine($"         A Max={max}: {sbA}");
                            }
                            // Grammar B: the FA-changelist form [SIP handle][SIP subLen].
                            var rb = new Ue5BitReader(b2.Value.PayloadBytes!, b2.Value.PayloadBits);
                            rb.SetBunchEnd(b2.Value.PayloadBits);
                            var sbB = new System.Text.StringBuilder();
                            for (int q = 0; q < 8 && rb.RemainingBunchBits > 16; q++)
                            {
                                ulong h = rb.ReadSip() ?? 0;
                                if (h == 0) { sbB.Append($"END@{rb.Position} "); break; }
                                ulong len = rb.ReadSip() ?? 0;
                                sbB.Append($"[{h}:{len}]@{rb.Position} ");
                                if (len > 0 && len <= (ulong)rb.RemainingBunchBits) { rb.Position += (int)len; }
                                else break;
                            }
                            output.WriteLine($"         B (SIP/SIP): {sbB}");
                        }
                        foreach (ActorPropertyReader.BunchProperty p in props)
                        {
                            output.WriteLine($"      h{p.Handle} {p.Name} ({p.TypeName}) payload={p.PayloadBits}b consumed={p.ValueBitsConsumed}b value={p.Value}");
                        }
                    }
                    bi++;
                }
            }
        }

        private static string DebugOut()
        {
            string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Debugging", "output"));
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}
