using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class Block9BitTrace
{
    private readonly ITestOutputHelper _output;

    public Block9BitTrace(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TraceBlock9BitsAfterStably()
    {
        string resDir = Path.Combine(AppContext.BaseDirectory, "Resources");
        byte[] capture = File.ReadAllBytes(Path.Combine(resDir, "captured_pc_spawn_reassembled.bin"));
        var sb = new StringBuilder();

        int v3Start = V3BlockSplicer.FindV3Boundary(capture);
        sb.AppendLine($"Capture: {capture.Length}B, V3 @ bit {v3Start}");

        // Walk using grammar WITHOUT block-level SIP (matches capture structure)
        var r = new Ue5BitReader(capture, capture.Length * 8);
        r.Position = v3Start;

        sb.AppendLine("\n=== Walk: no block-level SIP (grammar inference) ===");
        int blockIdx = 0;
        int firstOneZeroIdx = -1;
        int firstOneZeroPos = -1;
        int firstOneZeroAfterStably = -1;

        while (r.RemainingBits >= 4 && blockIdx < 20)
        {
            int start = r.Position;
            int bh0 = r.ReadBit();
            int bh1 = r.ReadBit();

            if (bh0 == 1 && bh1 == 0 && firstOneZeroIdx < 0)
            {
                // First [1][0] block — save position for detailed trace
                int beforeSip = r.Position;
                ulong subGuid = r.ReadSip() ?? 0;
                int sipBits = r.Position - beforeSip;
                int stably = r.ReadBit();
                firstOneZeroIdx = blockIdx;
                firstOneZeroPos = start;
                firstOneZeroAfterStably = r.Position;
                sb.AppendLine($"  Block {blockIdx,2}: [{bh0}][{bh1}] @{start}-{r.Position} ({r.Position - start}b) subGuid={subGuid} sipBits={sipBits} stably={stably} *** TARGET ***");
            }
            else if (bh0 == 0 && bh1 == 0)
            {
                ulong subIdx = r.ReadSip() ?? 0;
                int s = r.ReadBit();
                if (s == 0)
                {
                    int bNew = r.ReadBit();
                    if (bNew != 0) r.ReadSip();
                    int hasPayload = r.ReadBit();
                    if (hasPayload != 0)
                    {
                        ulong payBits = r.ReadSip() ?? 0;
                        r.ReadBits((int)payBits);
                    }
                }
                sb.AppendLine($"  Block {blockIdx,2}: [{bh0}][{bh1}] @{start}-{r.Position} ({r.Position - start}b) subIdx={subIdx} stably={s}");
            }
            else
            {
                ulong payBits = r.ReadSip() ?? 0;
                r.ReadBits((int)payBits);
                sb.AppendLine($"  Block {blockIdx,2}: [{bh0}][{bh1}] @{start}-{r.Position} ({r.Position - start}b) payloadSIP={payBits}b");
            }
            blockIdx++;
        }

        if (firstOneZeroAfterStably < 0)
        {
            sb.AppendLine("\nNo [1][0] block found.");
            _output.WriteLine(sb.ToString());
            return;
        }

        // === DETAILED TRACE OF FIRST [1][0] BLOCK ===
        sb.AppendLine($"\n=== Detailed trace: [1][0] block {firstOneZeroIdx} @ {firstOneZeroPos} ===");
        sb.AppendLine($"  After stably @ bit {firstOneZeroAfterStably}");

        // Raw hex dump around the boundary
        int byteAtStably = firstOneZeroAfterStably / 8;
        sb.AppendLine($"\n  --- Raw hex dump (bytes {byteAtStably - 2} to {byteAtStably + 4}) ---");
        for (int b = -2; b <= 4 && byteAtStably + b >= 0 && byteAtStably + b < capture.Length; b++)
        {
            int byteIdx = byteAtStably + b;
            byte val = capture[byteIdx];
            string bin = Convert.ToString(val, 2).PadLeft(8, '0');
            int bitOff = byteIdx * 8;
            string marker = (bitOff <= firstOneZeroAfterStably && bitOff + 8 > firstOneZeroAfterStably) ? " <-- after stably" : "";
            sb.AppendLine($"    byte[{byteIdx}] (bit {bitOff}) = 0x{val:X2} {bin}{marker}");
        }

        // === DUMP NEXT 16 BITS INDIVIDUALLY ===
        r.Position = firstOneZeroAfterStably;
        sb.AppendLine($"\n  --- Next 16 bits after stably (raw) ---");
        int[] rawBits = new int[16];
        for (int i = 0; i < 16; i++)
        {
            rawBits[i] = r.ReadBit();
        }
        string bitsStr = string.Join("", rawBits);
        sb.AppendLine($"  Bits 0-15: {bitsStr}");
        for (int i = 0; i < 16; i++)
        {
            sb.AppendLine($"    bit[{i}] = {rawBits[i]}");
        }

        // Restore for interpretations
        r.Position = firstOneZeroAfterStably;

        // === INTERPRETATION A: bNew(1) + SIP(classObjId) + hasPayload(1) + SIP(payloadSize) ===
        sb.AppendLine("\n  --- Interpretation A: bNew/hasPayload grammar (like [0][0]) ---");
        {
            int bNew = r.ReadBit();
            sb.AppendLine($"    bNew = {bNew}");
            if (bNew != 0)
            {
                int beforeCls = r.Position;
                ulong classObjId = r.ReadSip() ?? 0;
                int clsSipBits = r.Position - beforeCls;
                sb.AppendLine($"    classObjId = SIP({classObjId}) [{clsSipBits}b]");
            }
            int hasPayload = r.ReadBit();
            sb.AppendLine($"    hasPayload = {hasPayload}");
            if (hasPayload != 0)
            {
                int beforePay = r.Position;
                ulong payloadSize = r.ReadSip() ?? 0;
                int paySipBits = r.Position - beforePay;
                sb.AppendLine($"    payloadSize = SIP({payloadSize}) [{paySipBits}b]");
                if (payloadSize > 0 && payloadSize < 10000)
                    r.ReadBits((int)payloadSize);
            }
            sb.AppendLine($"    Position after A: {r.Position}");
        }

        // Restore for interpretation B
        r.Position = firstOneZeroAfterStably;

        // === INTERPRETATION B: block-level SIP(payloadBits) directly ===
        sb.AppendLine("\n  --- Interpretation B: block-level SIP(payloadBits) directly ---");
        {
            ulong blockPayloadSip = r.ReadSip() ?? 0;
            int blockSipBits = r.Position - firstOneZeroAfterStably;
            sb.AppendLine($"    blockPayloadSIP = SIP({blockPayloadSip}) [{blockSipBits}b]");
            sb.AppendLine($"    Position after B: {r.Position}");
        }

        // Restore for interpretation C
        r.Position = firstOneZeroAfterStably;

        // === SIP parse byte-by-byte ===
        sb.AppendLine("\n  --- SIP parse byte-by-byte ---");
        for (int sipByte = 0; sipByte < 3; sipByte++)
        {
            if (r.RemainingBits < 8) break;
            byte sipByteVal = (byte)r.ReadBits(8);
            int cont = sipByteVal & 1;
            ulong data = (ulong)(sipByteVal >> 1) & 0x7F;
            sb.AppendLine($"    SIP byte[{sipByte}] = 0x{sipByteVal:X2} cont={cont} data={data}");
            if (cont == 0) break;
        }

        // === Alignment test ===
        sb.AppendLine("\n  === Alignment test: which interpretation aligns next block? ===");

        // Try A: bNew/hasPayload, then peek next header
        r.Position = firstOneZeroAfterStably;
        int bNewA = r.ReadBit();
        if (bNewA != 0) r.ReadSip();
        int hasPayA = r.ReadBit();
        if (hasPayA != 0)
        {
            ulong payBitsA = r.ReadSip() ?? 0;
            r.ReadBits((int)payBitsA);
        }
        int afterA = r.Position;
        int nxt0a = r.ReadBit();
        int nxt1a = r.ReadBit();
        r.Position = afterA;
        sb.AppendLine($"  A (bNew/hasPay): pos={afterA}, next header [{nxt0a}][{nxt1a}]");

        // Try B: block-level SIP, then peek next header
        r.Position = firstOneZeroAfterStably;
        ulong blockSipB = r.ReadSip() ?? 0;
        int afterB = r.Position;
        int nxt0b = r.ReadBit();
        int nxt1b = r.ReadBit();
        r.Position = afterB;
        sb.AppendLine($"  B (block SIP):  pos={afterB}, blockSIP={blockSipB}, next header [{nxt0b}][{nxt1b}]");

        // Try C: A then B (bNew/hasPayload THEN block-level SIP), then peek
        r.Position = firstOneZeroAfterStably;
        int bNewC = r.ReadBit();
        if (bNewC != 0) r.ReadSip();
        int hasPayC = r.ReadBit();
        if (hasPayC != 0)
        {
            ulong payBitsC = r.ReadSip() ?? 0;
            r.ReadBits((int)payBitsC);
        }
        ulong blockSipC = r.ReadSip() ?? 0;
        int afterC = r.Position;
        int nxt0c = r.ReadBit();
        int nxt1c = r.ReadBit();
        sb.AppendLine($"  C (A+B):        pos={afterC}, bNew={bNewC} hasPay={hasPayC} blockSIP={blockSipC}, next header [{nxt0c}][{nxt1c}]");

        // Try D: nothing after stably (grammar inference), peek next header
        r.Position = firstOneZeroAfterStably;
        int nxt0d = r.ReadBit();
        int nxt1d = r.ReadBit();
        sb.AppendLine($"  D (nothing):    pos={firstOneZeroAfterStably}, next header [{nxt0d}][{nxt1d}]");

        // The next block in Walk 1 was [0][1] (block 11)
        sb.AppendLine($"\n  Expected next block (from Walk 1): [0][1] actor-root");
        sb.AppendLine($"  A aligns: {(nxt0a == 0 && nxt1a == 1 ? "YES" : "NO")}");
        sb.AppendLine($"  B aligns: {(nxt0b == 0 && nxt1b == 1 ? "YES" : "NO")}");
        sb.AppendLine($"  C aligns: {(nxt0c == 0 && nxt1c == 1 ? "YES" : "NO")}");
        sb.AppendLine($"  D aligns: {(nxt0d == 0 && nxt1d == 1 ? "YES" : "NO")}");

        string output = sb.ToString();
        _output.WriteLine(output);
    }
}
