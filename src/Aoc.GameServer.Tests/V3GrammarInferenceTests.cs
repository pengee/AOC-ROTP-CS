using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Aoc.GameServer.Protocol.Schema;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class V3GrammarInferenceTests
{
    private readonly ITestOutputHelper _output;

    public V3GrammarInferenceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private ref struct V3Oracle
    {
        public class BlockInfo
        {
            public int Index { get; set; }
            public int StartBit { get; set; }
            public int EndBit { get; set; }
            public int PayloadStartBit { get; set; }
            public int PayloadEndBit { get; set; }
            public int PayloadBits { get; set; }
            public Dictionary<string, object> Header { get; set; } = new();
            public List<BlockInfo> InnerBlocks { get; set; } = new();
        }

        private readonly ReadOnlySpan<byte> _data;
        private readonly int _effectiveBits;

        public V3Oracle(ReadOnlySpan<byte> data, int effectiveBits)
        {
            _data = data;
            _effectiveBits = effectiveBits;
        }

        public List<BlockInfo> WalkBlocks(int startBit, int endBit)
        {
            int pos = startBit;
            var blocks = new List<BlockInfo>();
            int idx = 0;

            while (pos < endBit && (endBit - pos) >= 3)
            {
                var (hdr, payloadStart, payloadBits, nextPos, error) = DecodeContentBlock(pos, endBit);
                if (error != null)
                {
                    blocks.Add(new BlockInfo
                    {
                        Index = idx,
                        StartBit = pos,
                        EndBit = pos,
                        PayloadStartBit = pos,
                        PayloadEndBit = pos,
                        PayloadBits = 0,
                        Header = hdr,
                        InnerBlocks = new List<BlockInfo> { new BlockInfo { Header = new Dictionary<string, object> { { "error", error } } } }
                    });
                    break;
                }

                blocks.Add(new BlockInfo
                {
                    Index = idx,
                    StartBit = pos,
                    PayloadStartBit = payloadStart,
                    PayloadEndBit = nextPos,
                    EndBit = nextPos,
                    Header = hdr,
                    PayloadBits = payloadBits
                });

                if (nextPos <= pos) break;
                pos = nextPos;
                idx++;
            }

            while (blocks.Count > 0 && (blocks[^1].EndBit - blocks[^1].StartBit < 3 && blocks[^1].PayloadBits == 0))
            {
                blocks.RemoveAt(blocks.Count - 1);
            }

            return blocks;
        }

        private (Dictionary<string, object> header, int payloadStart, int payloadBits, int nextPos, string? error) DecodeContentBlock(int startPos, int endPos)
        {
            var reader = new Ue5BitReader(_data, _effectiveBits);
            reader.Position = startPos;

            bool bHasRep = reader.ReadBit() == 1;
            bool bIsActor = reader.ReadBit() == 1;

            var hdr = new Dictionary<string, object>
            {
                { "has_rep", bHasRep },
                { "is_actor", bIsActor }
            };

            if (bIsActor)
            {
                ulong n = reader.ReadSip() ?? 0;
                int payloadBits = (int)n;
                int nextPos = reader.Position + payloadBits;
                return (hdr, reader.Position, payloadBits, nextPos, null);
            }

            ulong subGuid = reader.ReadSip() ?? 0;
            hdr["sub_guid"] = subGuid;
            int payloadStart = reader.Position;

            if (subGuid == 0)
            {
                hdr["sub_guid"] = 0;
            }
            else
            {
                hdr["sub_guid"] = subGuid;
            }

            bool bStably = reader.ReadBit() == 1;
            hdr["stably_named"] = bStably;

            if (bHasRep)
            {
                return (hdr, reader.Position, 0, reader.Position, null);
            }

            bool bDyn = reader.ReadBit() == 1;
            hdr["is_dynamic"] = bDyn;

            if (bDyn)
            {
                ulong classGuid = reader.ReadSip() ?? 0;
                hdr["class_guid"] = classGuid;
                bool bHasPayload = reader.ReadBit() == 1;
                hdr["has_payload"] = bHasPayload;
                if (bHasPayload)
                {
                    ulong n = reader.ReadSip() ?? 0;
                    int payloadBits = (int)n;
                    return (hdr, reader.Position, payloadBits, reader.Position + payloadBits, null);
                }
                else
                {
                    return (hdr, reader.Position, 0, reader.Position, null);
                }
            }
            else
            {
                bool bHasPayload = reader.ReadBit() == 1;
                hdr["has_payload"] = bHasPayload;
                if (bHasPayload)
                {
                    ulong n = reader.ReadSip() ?? 0;
                    int payloadBits = (int)n;
                    return (hdr, reader.Position, payloadBits, reader.Position + payloadBits, null);
                }
                else
                {
                    return (hdr, reader.Position, 0, reader.Position, null);
                }
            }
        }
    }

    [Fact]
    public void DetectDivergenceInCapturedPC()
    {
        string fixturePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin");
        Assert.True(File.Exists(fixturePath), $"Fixture not found: {fixturePath}");

        byte[] data = File.ReadAllBytes(fixturePath);
        int totalBits = data.Length * 8;

        int v3StartBit = 4011; 
        
        var oracle = new V3Oracle(data, totalBits);
        var blocks = oracle.WalkBlocks(v3StartBit, totalBits);

        _output.WriteLine($"Oracle found {blocks.Count} blocks.");

        foreach (var blk in blocks)
        {
            string headerStr = string.Join(", ", blk.Header.Select(kv => $"{kv.Key}={kv.Value}"));
            _output.WriteLine($"Block {blk.Index}: bits [{blk.StartBit}..{blk.EndBit}], payload={blk.PayloadBits}b, header=[{headerStr}]");
            
            if (blk.InnerBlocks.Count > 0)
            {
                foreach (var ib in blk.InnerBlocks)
                {
                    string ibHeaderStr = string.Join(", ", ib.Header.Select(kv => $"{kv.Key}={kv.Value}"));
                    _output.WriteLine($"  Inner Block {ib.Index}: bits [{ib.StartBit}..{ib.EndBit}], header=[{ibHeaderStr}]");
                }
            }
        }

        Assert.Equal(17, blocks.Count);
    }
}
