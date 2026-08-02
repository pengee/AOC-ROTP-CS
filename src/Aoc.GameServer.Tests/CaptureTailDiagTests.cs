using System.Text;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// DIAGNOSTIC — decodes the capture's export section (with paths) using the VERIFIED
/// header format, then walks the post-V3 tail (bits 4372..4864) to locate the content
/// block the client rejected:
///   ReadContentBlockHeader: Unable to read sub-object class.
///     ClassNetGuid: Obj=485698175673737329 Srv=0 Rnd=0
///     NetGuid (sub-object): Obj=10341532 Srv=60 Rnd=1860730596
/// Answers: (a) is class 485698175673737329 exported in the capture's export section?
/// (b) what is the exact bit layout of the failing tail block? (c) which exports does
/// the capture carry that our synthetic export section lacks?
/// </summary>
public class CaptureTailDiagTests
{
    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    [Fact]
    public void DiagExportsAndTail()
    {
        var sb = new StringBuilder();
        byte[] cap = LoadFixture();
        var r = new Ue5BitReader(cap, cap.Length * 8);

        // ---- Export section (VERIFIED header: bit + uint32 count, per ActorRootDiagTest) ----
        int bHasRepLayout = r.ReadBit();
        uint numGuids = r.ReadUInt32();
        sb.AppendLine($"header: bHasRepLayoutExport={bHasRepLayout} numGuids={numGuids}");
        for (int i = 0; i < numGuids; i++)
            DecodeExportWithPath(ref r, sb, i, 0);
        sb.AppendLine($"after exports: pos={r.Position}");

        // ---- SNA ----
        FIntrepidNetworkGUID actor = IntrepidNetGuid.Read(ref r);
        FIntrepidNetworkGUID archetype = IntrepidNetGuid.Read(ref r);
        FIntrepidNetworkGUID level = IntrepidNetGuid.Read(ref r);
        sb.AppendLine($"SNA actor={GuidStr(actor)} archetype={GuidStr(archetype)} level={GuidStr(level)}");
        // SNA location/rotation/scale/velocity (per verified SkipToV3Start; lands V3 at 4011)
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint bits = r.ReadSerializeInt(25);
            sb.AppendLine($"  loc quantized bits={bits}");
            r.ReadBits((int)bits * 3);
        }
        int hasRot = r.ReadBit(); int hasScale = r.ReadBit(); int hasVel = r.ReadBit();
        sb.AppendLine($"  SNA post: hasRot={hasRot} hasScale={hasScale} hasVel={hasVel}");
        sb.AppendLine($"after SNA: pos={r.Position} (verified V3 start=4011)");

        // ---- Walk V3 blocks 0-10 (grammar A) to the verified 4372 boundary ----
        for (int i = 0; i < 11; i++)
            WalkOneBlockA(ref r, i);
        sb.AppendLine($"after blocks 0-10: pos={r.Position} (verified tail start=4372)");

        // ---- Tail walk: find the block containing sub-obj 10341532 / class 485698175673737329 ----
        const ulong targetClass = 485698175673737329UL;
        const ulong targetObj = 10341532UL;
        int blockIdx = 11;
        while (r.RemainingBits > 0 && !r.Overflowed && blockIdx < 40)
        {
            int start = r.Position;
            int isChannelActor = r.ReadBit();
            int hasRep = r.ReadBit();
            sb.AppendLine($"tail block[{blockIdx}] @{start}: [{isChannelActor}][{hasRep}]");

            if (hasRep == 0)
            {
                int beforeSub = r.Position;
                ulong sub = r.ReadSip() ?? 0;
                if (sub > 65535)
                {
                    r.Position = beforeSub;
                    FIntrepidNetworkGUID sg = IntrepidNetGuid.Read(ref r);
                    sb.AppendLine($"  sub-object full GUID: {GuidStr(sg)}");
                    if (sg.ObjectId == targetObj) sb.AppendLine($"  <<< MATCHES client-rejected sub-object {targetObj}");
                }
                else
                {
                    sb.AppendLine($"  subIdx SIP: {sub}");
                }

                int stably = r.ReadBit();
                sb.AppendLine($"  stably={stably}");
                if (isChannelActor == 0 && stably == 0)
                {
                    int bNew = r.ReadBit();
                    sb.AppendLine($"  bNew={bNew}");
                    if (bNew != 0)
                    {
                        ulong classSip = r.ReadSip() ?? 0;
                        sb.AppendLine($"  class SIP: {classSip}");
                        if (classSip == targetClass) sb.AppendLine($"  <<< MATCHES client-rejected class {targetClass}");
                    }
                    else
                    {
                        int hasPayload = r.ReadBit();
                        sb.AppendLine($"  hasPayload={hasPayload}");
                        if (hasPayload == 1)
                        {
                            ulong n = r.ReadSip() ?? 0;
                            sb.AppendLine($"  payloadBits={n}");
                            if (n > 0 && n <= (ulong)r.RemainingBits) r.ReadBits((int)n);
                        }
                    }
                }
                else if (stably == 1)
                {
                    int hasPayload = r.ReadBit();
                    sb.AppendLine($"  (stably named) hasPayload={hasPayload}");
                    if (hasPayload == 1)
                    {
                        ulong n = r.ReadSip() ?? 0;
                        if (n > 0 && n <= (ulong)r.RemainingBits) r.ReadBits((int)n);
                    }
                }
            }
            else
            {
                // [0][1] / [1][1]: SIP size + payload
                ulong n = r.ReadSip() ?? 0;
                sb.AppendLine($"  actor-root/rep size={n}");
                if (n > 0 && n <= (ulong)r.RemainingBits) r.ReadBits((int)n);
            }

            sb.AppendLine($"  end @{r.Position}");
            blockIdx++;
        }
        sb.AppendLine($"tail walk: {blockIdx - 11} blocks, end @{r.Position}, overflow={r.Overflowed}, remaining={r.RemainingBits}");

        string path = Path.Combine(Path.GetTempPath(), "capture_tail_diag.txt");
        File.WriteAllText(path, sb.ToString());
        Console.Error.WriteLine($"[CaptureTailDiag] wrote {path}\n{sb}");
    }

    private static void DecodeExportWithPath(ref Ue5BitReader r, StringBuilder sb, int index, int depth)
    {
        if (depth > 8) { sb.AppendLine("  !! recursion depth exceeded"); return; }
        FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
        if (guid.ObjectId == 0 && guid.ServerId == 0 && guid.Randomizer == 0)
        {
            sb.AppendLine($"  export[{index}] <null terminator>");
            return;
        }
        byte flags = r.ReadUInt8();
        bool hasPath = (flags & 1) != 0;
        bool noLoad = (flags & 2) != 0;
        bool hasChecksum = (flags & 4) != 0;
        sb.AppendLine($"  export[{index}] {GuidStr(guid)} flags=0x{flags:X2} (path={hasPath} noLoad={noLoad} checksum={hasChecksum})");
        if (hasPath)
        {
            DecodeExportWithPath(ref r, sb, index, depth + 1);
            string? path = r.ReadFString();
            sb.AppendLine($"    path='{path}'");
            if (hasChecksum)
            {
                uint cs = r.ReadUInt32();
                sb.AppendLine($"    checksum=0x{cs:X8}");
            }
        }
    }

    private static void WalkOneBlockA(ref Ue5BitReader r, int index)
    {
        int isChannelActor = r.ReadBit();
        int hasRep = r.ReadBit();
        if (hasRep == 0)
        {
            int beforeSub = r.Position;
            ulong sub = r.ReadSip() ?? 0;
            if (sub > 65535)
            {
                r.Position = beforeSub;
                IntrepidNetGuid.Read(ref r);
            }
            int stablyBit = r.ReadBit();
            if (isChannelActor == 0 && stablyBit == 0)
            {
                int bNew = r.ReadBit();
                if (bNew != 0)
                {
                    r.ReadSip();
                }
                else
                {
                    int hasPayload = r.ReadBit();
                    if (hasPayload == 1)
                    {
                        ulong n = r.ReadSip() ?? 0;
                        if (n > 0) r.ReadBits((int)n);
                    }
                }
            }
        }
        else
        {
            ulong n = r.ReadSip() ?? 0;
            if (n > 0) r.ReadBits((int)n);
        }
    }

    private static string GuidStr(FIntrepidNetworkGUID g) =>
        $"Obj={g.ObjectId} Srv={g.ServerId} Rnd=0x{g.Randomizer:X8}";
}
