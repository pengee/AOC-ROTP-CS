using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Step-3 empirical probe: decode the captured fixture and the generated PC-spawn
/// bunch with the AUTHORITATIVE readers (ContentBlockReader + ActorRootReader) to
/// establish the true V3 block topology and, crucially, the grammar of the
/// post-block root property substream. No guessing — the C# decoders are ground truth.
/// </summary>
public class V3Step3ProbeTest
{
    private readonly ITestOutputHelper _output;
    public V3Step3ProbeTest(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    private static (byte[] gen, int payloadBits) BuildGenerated()
    {
        SpawnProfile profile = new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        const ulong pcObj = 16777216UL;
        uint rnd = SpawnEmitters.RndFor(pcObj);
        var block = new PlayerNetGuidBlock
        {
            PlayerController = pcObj,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };
        byte[] generated = PcV3BlockGenerator.Build(pcObj, profile.ServerId, rnd, profile, block, out int payloadBits);
        return (generated, payloadBits);
    }

    [Fact]
    public void Probe_Fixture_And_Generated_BlockTopology_And_PostV3Grammar()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== STEP 3 PROBE: V3 block topology + post-V3 property-substream grammar ===");
        sb.AppendLine();

        // ---------- FIXTURE ----------
        byte[] fixture = LoadFixture();
        int fixtureBits = fixture.Length * 8;
        sb.AppendLine($"FIXTURE: {fixture.Length} bytes ({fixtureBits} bits). Capture content start = 4126 (FixtureResidualBits=113).");

        // Walk fixture from 4126 with the authoritative ContentBlockReader (forceUnconditionalGuid).
        var fr = new Ue5BitReader(fixture, fixtureBits);
        fr.Position = 4126;
        fr.SetBunchEnd(fixtureBits);
        sb.AppendLine();
        sb.AppendLine("--- FIXTURE: ContentBlockReader walk from 4126 (forceUnconditionalGuid) ---");
        int bi = 0;
        while (true)
        {
            int before = fr.Position;
            var b = ContentBlockReader.ReadBlock(ref fr, capturePayload: true, forceUnconditionalGuid: true);
            if (b == null)
            {
                sb.AppendLine($"  [reader returned ... at bit {before}; remaining {fr.RemainingBits}b]");
                break;
            }
            var blk = b.Value;
            sb.AppendLine($"  block[{bi}] @{blk.StartBit} consumed={blk.ConsumedBits}b type={blk.Type} " +
                          $"subGuid={(blk.SubGuid.ObjectId == 0 ? "-" : $"{blk.SubGuid.ObjectId}|{blk.SubGuid.ServerId}|{blk.SubGuid.Randomizer}")} " +
                          $"stably={blk.StablyNamed} deleted={blk.ObjectDeleted} close={blk.CloseReason} payBits={blk.PayloadBits}");
            if (blk.PayloadBytes != null && blk.PayloadBytes.Length > 0)
                sb.AppendLine($"      payload: {BitConverter.ToString(blk.PayloadBytes)}");
            bi++;
            if (bi > 12) { sb.AppendLine("  (safety stop)"); break; }
        }
        int fixturePostBlocks = fr.Position;
        sb.AppendLine($"  -> fixture block walk ends at bit {fixturePostBlocks}; post-block region = {fixtureBits - fixturePostBlocks} bits (4372+ = {(fixtureBits - 4372)} bits if walk ended at 4372).");

        // Decode the post-block region (4372+) with BOTH grammars.
        DecodePostV3(sb, fixture, 4372, fixtureBits, "FIXTURE", "4372+ (post-block, after actor-root block)");

        // ---------- GENERATED ----------
        var (gen, genPayloadBits) = BuildGenerated();
        int genBits = gen.Length * 8;
        sb.AppendLine();
        sb.AppendLine($"GENERATED: {gen.Length} bytes ({genBits} bits, declared payload={genPayloadBits}b). Generated V3 start = {SpawnHeaderReader.ContentBlockStart} (4140).");

        var gr = new Ue5BitReader(gen, genBits);
        gr.Position = SpawnHeaderReader.ContentBlockStart;
        gr.SetBunchEnd(genBits);
        sb.AppendLine();
        sb.AppendLine("--- GENERATED: ContentBlockReader walk from 4140 (forceUnconditionalGuid) ---");
        bi = 0;
        int genPostBlocks = -1;
        while (true)
        {
            int before = gr.Position;
            var b = ContentBlockReader.ReadBlock(ref gr, capturePayload: true, forceUnconditionalGuid: true);
            if (b == null)
            {
                sb.AppendLine($"  [reader returned ... at bit {before}; remaining {gr.RemainingBits}b]");
                break;
            }
            var blk = b.Value;
            sb.AppendLine($"  block[{bi}] @{blk.StartBit} consumed={blk.ConsumedBits}b type={blk.Type} " +
                          $"subGuid={(blk.SubGuid.ObjectId == 0 ? "-" : $"{blk.SubGuid.ObjectId}|{blk.SubGuid.ServerId}|{blk.SubGuid.Randomizer}")} " +
                          $"stably={blk.StablyNamed} deleted={blk.ObjectDeleted} close={blk.CloseReason} payBits={blk.PayloadBits}");
            if (blk.PayloadBytes != null && blk.PayloadBytes.Length > 0)
                sb.AppendLine($"      payload: {BitConverter.ToString(blk.PayloadBytes)}");
            bi++;
            if (bi > 12) { sb.AppendLine("  (safety stop)"); break; }
        }
        genPostBlocks = gr.Position;
        sb.AppendLine($"  -> generated block walk ends at bit {genPostBlocks}; post-block region = {genBits - genPostBlocks} bits.");

        DecodePostV3(sb, gen, genPostBlocks, genBits, "GENERATED", "post-terminator (root property substream)");

        string outPath = Path.Combine(AppContext.BaseDirectory, "Resources", "step3_probe_output.txt");
        File.WriteAllText(outPath, sb.ToString());
        _output.WriteLine(sb.ToString());
        sb.AppendLine();
        sb.AppendLine("Wrote " + outPath);
    }

    private static void DecodePostV3(StringBuilder sb, byte[] bytes, int startBit, int endBit, string tag, string label)
    {
        int regionBits = endBit - startBit;
        sb.AppendLine();
        sb.AppendLine($"--- {tag}: {label} ({startBit}..{endBit} = {regionBits} bits) decoded with BOTH grammars ---");

        // Grammar A: SIP command tree (ReceiveProperties_r, sub_1444E55B0) — what ActorRootReader.Decode does.
        {
            var r = new Ue5BitReader(bytes, endBit);
            r.Position = startBit;
            r.SetBunchEnd(endBit);
            try
            {
                var entries = ActorRootReader.Decode(ref r, maxPropertyCount: int.MaxValue);
                sb.AppendLine($"  [SIP command tree / ReceiveProperties_r] entries={entries.Count}, consumed {r.Position - startBit}b, overflowed={r.Overflowed}, remaining={r.RemainingBits}b");
                foreach (var e in entries)
                    sb.AppendLine($"      cmdIdx={e.CmdIndex} elemCount={e.ElementCount} valueBits={e.ValueBits} leaf={e.IsLeaf}");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [SIP command tree] THREW: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // Grammar B: handle-based (ReadPropertyChangeHeader, sub_143F2DC60) — what our generated post-V3 currently emits.
        {
            var r = new Ue5BitReader(bytes, endBit);
            r.Position = startBit;
            r.SetBunchEnd(endBit);
            try
            {
                var changes = ActorRootReader.DecodeProperties(ref r, maxHandle: 37, bunchEnd: endBit);
                sb.AppendLine($"  [handle-based / ReadPropertyChangeHeader] changes={changes.Count}, consumed {r.Position - startBit}b, overflowed={r.Overflowed}, remaining={r.RemainingBits}b");
                foreach (var c in changes)
                    sb.AppendLine($"      handle={c.Handle} payloadBits={c.PayloadBits}");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [handle-based] THREW: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }
}
