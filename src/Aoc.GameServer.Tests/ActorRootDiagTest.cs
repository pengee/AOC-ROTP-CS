using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Tests;

public class ActorRootDiagTest
{
    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    [Xunit.Fact]
    public void DiagDecodeActorRoot_Block14()
    {
        var sb = new System.Text.StringBuilder();

        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        for (int i = 0; i < 14; i++) WalkOneBlock(ref r, i);
        int bhr = r.ReadBit(); int bica = r.ReadBit();
        ulong payBits = r.ReadSip() ?? 0;
        int payStart = r.Position;
        sb.AppendLine($"Block 14: [{bhr}][{bica}] payload={payBits}b");

        // LSB SIP
        int saved1 = r.Position;
        var cmdsLSB = V3PayloadDecoder.DecodeActorRootStream(ref r, (int)payBits);
        sb.AppendLine($"  LSB (ReadSip): {cmdsLSB.Count} cmds");
        foreach (var c in cmdsLSB)
            sb.AppendLine($"    cmdIdx={c.CmdIndex} [{c.RawValue.Length}B]");

        // MSB — we can't directly test since the API used ReadPackedUInt32 now,
        // but we can replicate the logic manually
        r.Position = payStart;
        // Manually: copy bytes, create sub-reader, read MSB
        byte[] rawBytes = new byte[(payBits + 7) / 8];
        for (int i = 0; i < (int)payBits; i++)
            if (r.ReadBit() != 0) rawBytes[i >> 3] |= (byte)(1 << (i & 7));

        var sub = new Ue5BitReader(rawBytes, (int)payBits);
        sub.ReadBit(); // flag bit
        int count = 0;
        while (sub.RemainingBits > 0 && !sub.Overflowed && count < 10)
        {
            ulong? v = sub.ReadPackedUInt32();
            if (v == null || v == 0) { sb.AppendLine($"  MSB: terminator after {count} cmds"); break; }
            uint idx = (uint)v.Value - 1;
            ulong? valBits = sub.ReadPackedUInt32();
            if (valBits == null) break;
            byte[] val = new byte[((int)valBits.Value + 7) / 8];
            for (int i = 0; i < (int)valBits.Value && !sub.Overflowed; i++)
                if (sub.ReadBit() != 0) val[i >> 3] |= (byte)(1 << (i & 7));
            var prop = V3PayloadDecoder.CmdIndexToProp(idx, PcSchema.Build());
            string name = prop?.Name ?? $"?{idx}";
            sb.AppendLine($"  MSB cmd: idx={idx} {name} valBits={valBits} val=[{val.Length}B]");
            count++;
        }
        sb.AppendLine($"  MSB consumed: {sub.Position}/{payBits}b");

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "actor_root_diag.txt");
        System.IO.File.WriteAllText(path, sb.ToString());
        Xunit.Assert.Fail($"See {path}\n{sb}");
    }

    [Xunit.Fact]
    public void DiagDecodeActorRoot_Block8And14_V2()
    {
        var sb = new System.Text.StringBuilder();
        byte[] payload = LoadFixture();
        var schema = PcSchema.Build();

        // ── Block 8 ──
        var r8 = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r8);
        for (int i = 0; i < 8; i++) WalkOneBlock(ref r8, i);
        int bhr8 = r8.ReadBit(); int bica8 = r8.ReadBit();
        ulong pay8 = r8.ReadSip() ?? 0;
        int payStart8 = r8.Position;
        byte[] rawPayload8 = new byte[(pay8 + 7) / 8];
        for (int i = 0; i < (int)pay8; i++)
            if (r8.ReadBit() != 0) rawPayload8[i >> 3] |= (byte)(1 << (i & 7));
        sb.AppendLine($"Block 8: [{bhr8}][{bica8}] payload={pay8}b raw=[{BitConverter.ToString(rawPayload8)}]");
        r8.Position = payStart8;

        var snap8 = r8.Save();
        var (v2e8, v2c8) = V3PayloadDecoder.DecodeActorRootStreamV2(ref r8, (int)pay8, schema);
        sb.AppendLine($"  V2 (SerializeInt): {v2e8.Count} entries, consumed {v2c8}/{pay8}b, leftover={(int)pay8 - v2c8}b");
        foreach (var e in v2e8)
        {
            var p = schema.FindByHandle(e.handle);
            string n = p?.Name ?? $"?h{e.handle}";
            sb.AppendLine($"    h={e.handle,2} {n,-30} skip={e.skipBits,3}b hex=[{BitConverter.ToString(e.rawValue)}]");
        }

        r8.Restore(snap8);
        var old8 = V3PayloadDecoder.DecodeActorRootStreamMapped(ref r8, (int)pay8, schema);
        sb.AppendLine($"  Old (SIP cmdIndex): {old8.Count} cmds");
        foreach (var c in old8)
        {
            string n = c.prop?.Name ?? $"?idx={c.cmdIndex}";
            sb.AppendLine($"    idx={c.cmdIndex,2} {n,-30} val=[{c.rawValue.Length}B] hex=[{BitConverter.ToString(c.rawValue)}]");
        }

        // ── Block 14 ──
        var r14 = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r14);
        for (int i = 0; i < 14; i++) WalkOneBlock(ref r14, i);
        int bhr14 = r14.ReadBit(); int bica14 = r14.ReadBit();
        ulong pay14 = r14.ReadSip() ?? 0;
        int payStart14 = r14.Position;
        byte[] rawPayload14 = new byte[(pay14 + 7) / 8];
        for (int i = 0; i < (int)pay14; i++)
            if (r14.ReadBit() != 0) rawPayload14[i >> 3] |= (byte)(1 << (i & 7));
        sb.AppendLine($"\nBlock 14: [{bhr14}][{bica14}] payload={pay14}b raw=[{BitConverter.ToString(rawPayload14)}]");
        r14.Position = payStart14;

        var snap14 = r14.Save();
        var (v2e14, v2c14) = V3PayloadDecoder.DecodeActorRootStreamV2(ref r14, (int)pay14, schema);
        sb.AppendLine($"  V2 (SerializeInt): {v2e14.Count} entries, consumed {v2c14}/{pay14}b, leftover={(int)pay14 - v2c14}b");
        foreach (var e in v2e14)
        {
            var p = schema.FindByHandle(e.handle);
            string n = p?.Name ?? $"?h{e.handle}";
            sb.AppendLine($"    h={e.handle,2} {n,-30} skip={e.skipBits,3}b hex=[{BitConverter.ToString(e.rawValue)}]");
        }

        r14.Restore(snap14);
        var old14 = V3PayloadDecoder.DecodeActorRootStreamMapped(ref r14, (int)pay14, schema);
        sb.AppendLine($"  Old (SIP cmdIndex): {old14.Count} cmds");
        foreach (var c in old14)
        {
            string n = c.prop?.Name ?? $"?idx={c.cmdIndex}";
            sb.AppendLine($"    idx={c.cmdIndex,2} {n,-30} val=[{c.rawValue.Length}B] hex=[{BitConverter.ToString(c.rawValue)}]");
        }

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "actor_root_diag_v2.txt");
        System.IO.File.WriteAllText(path, sb.ToString());
        Xunit.Assert.Fail($"See {path}\n{sb}");
    }

    private static void SkipToV3Start(ref Ue5BitReader r)
    {
        r.ReadBit();
        uint n = r.ReadUInt32();
        for (int i = 0; i < n; i++) SkipExport(ref r);
        IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r);
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint bits = r.ReadSerializeInt(25);
            r.ReadBits((int)bits * 3);
        }
        r.ReadBit(); r.ReadBit(); r.ReadBit();
    }

    private static void SkipExport(ref Ue5BitReader r)
    {
        var g = IntrepidNetGuid.Read(ref r);
        if (g.ObjectId == 0) return;
        int flags = r.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }
    }

    private static void WalkOneBlock(ref Ue5BitReader r, int index)
    {
        int bhr = r.ReadBit();
        int bica = r.ReadBit();
        if (bica == 0)
        {
            r.ReadSip();
            r.ReadBit();
            if (bhr == 0)
            {
                int bNew = r.ReadBit();
                if (bNew != 0) r.ReadSip();
                int hasPayload = r.ReadBit();
                if (hasPayload == 1)
                {
                    ulong n = r.ReadSip() ?? 0;
                    if (n > 0) r.ReadBits((int)n);
                }
            }
        }
        else
        {
            ulong n = r.ReadSip() ?? 0;
            if (n > 0) r.ReadBits((int)n);
        }
    }
}
