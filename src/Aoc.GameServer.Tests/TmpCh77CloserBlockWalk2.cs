using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r111g (2026-11-30) ONE-SHOT probe: sequential walk of the GENUINE ch77 closer content
// (6905 bits): SNA -> A1 root -> the component blocks. Goal: does the genuine 600
// AbilityComponent block carry a property-stream payload (handle numbers for KnownAbilities/
// Cooldowns/ReplicatedActiveAbilities)? Walk model = GameplayActorEmitterTests
// (forceUnconditionalGuid: raw-128 client SerializeObject). Scratch diagnostic - one-shot.
public class TmpCh77CloserBlockWalk2(ITestOutputHelper output)
{
    [Fact]
    public void Walk()
    {
        // the fixture is CONTENT BITS ONLY (bunch headers stripped - oracle law): SNA @ bit 0
        byte[] closer = Ch77ReplyProbe.Final.Bytes;
        int contentStart = 0;
        int contentEnd = Ch77ReplyProbe.Final.Bits;

        StringBuilder sb = new();
        sb.AppendLine($"closer bits={closer.Length * 8} content {contentStart}..{contentEnd}");

        Ue5BitReader r = new(closer, closer.Length * 8);
        r.SetBunchEnd(contentEnd);
        r.Position = contentStart;

        SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
        sb.AppendLine($"SNA actor={sna.Actor.ObjectId}|{sna.Actor.ServerId}|0x{sna.Actor.Randomizer:X8} " +
                      $"archetype={sna.Archetype.ObjectId} after-sna pos={r.Position}");

        int idx = 0;
        while (r.Position < contentEnd && idx < 16)
        {
            int start = r.Position;
            ContentBlockReader.ContentBlock? b = ContentBlockReader.ReadBlock(ref r, capturePayload: false,
                forceUnconditionalGuid: true);
            if (!b.HasValue)
            {
                sb.AppendLine($"[{idx}] STOP at {start} overflow={r.Overflowed}");
                break;
            }
            ContentBlockReader.ContentBlock blk = b.Value;
            int blockEnd = r.Position;
            int payloadStart = blockEnd - blk.PayloadBits;
            sb.AppendLine($"[{idx}] type={blk.Type} start={start} end={blockEnd} " +
                          $"sub={blk.SubGuid.ObjectId}|{blk.SubGuid.ServerId}|0x{blk.SubGuid.Randomizer:X8} " +
                          $"payloadBits={blk.PayloadBits} payloadStart={payloadStart} overflow={blk.HardOverflow}");

            if (blk.PayloadBits > 0 && blk.Type != ContentBlockReader.BlockType.ActorRootRepLayout)
            {
                DumpPropertyStreams(sb, closer, payloadStart, blk.PayloadBits, blockEnd);
            }
            idx++;
        }
        sb.AppendLine($"end pos={r.Position} (contentEnd={contentEnd})");
        output.WriteLine(sb.ToString());
        Assert.True(idx > 0);
    }

    /// <summary>Try the r90 Stats dialect [SerializeInt(handle,bound)][SIP(windowBits)] window-skip
    /// xN until the payload region is exactly consumed. Reports per bound: entry list + exactness.</summary>
    private static void DumpPropertyStreams(StringBuilder sb, byte[] buf, int payloadStart,
        int payloadBits, int payloadEnd)
    {
        foreach (uint bound in new uint[] { 16, 24, 32, 48 })
        {
            try
            {
                Ue5BitReader pr = new(buf, buf.Length * 8);
                pr.SetBunchEnd(payloadEnd);
                pr.Position = payloadStart;
                StringBuilder line = new($"      bound={bound}:");
                int guard = 0;
                bool ended = false;
                while (pr.Position < payloadEnd && guard++ < 48)
                {
                    uint h = pr.ReadSerializeInt(bound);
                    if (h == 0)
                    {
                        line.Append($" [END h=0 @{pr.Position}]");
                        ended = true;
                        break;
                    }
                    ulong? sip = pr.ReadSip();
                    if (sip is null) { line.Append(" [noSIP]"); break; }
                    line.Append($" [h={h} sip={sip} @{pr.Position}]");
                    pr.Position += (int)sip.Value;
                }
                line.Append($" -> pos={pr.Position} exactEnd={pr.Position == payloadEnd} terminator={ended}");
                sb.AppendLine(line.ToString());
            }
            catch (Exception e)
            {
                sb.AppendLine($"      bound={bound}: EX {e.GetType().Name}");
            }
        }
    }
}
