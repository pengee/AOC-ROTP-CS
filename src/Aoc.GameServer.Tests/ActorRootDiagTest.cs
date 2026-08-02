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
    public void DiagDecodeActorRoot_Block10()
    {
        // VERIFIED: the only actor-root block in the capture's clean V3 stream is
        // block 10 ([0][1], 2-byte SIP(88) size 0xB1 0x00, 88-bit payload). Diagnostic:
        // try the different actor-root decoders against that payload for Phase 2 work.
        var sb = new System.Text.StringBuilder();

        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref r, i);
        int bhr = r.ReadBit(); int bica = r.ReadBit();
        sb.AppendLine($"Block 10: [{bhr}][{bica}]");
        // Size field is the explicit 2-byte SIP(88): 0xB1 0x00
        byte sizeLo = r.ReadUInt8(); byte sizeHi = r.ReadUInt8();
        int payBits = (sizeHi << 7) | (sizeLo >> 1);
        sb.AppendLine($"  size bytes: 0x{sizeLo:X2} 0x{sizeHi:X2} -> payload={payBits}b");

        byte[] rawBytes = new byte[(payBits + 7) / 8];
        for (int i = 0; i < payBits; i++)
            if (r.ReadBit() != 0) rawBytes[i >> 3] |= (byte)(1 << (i & 7));
        sb.AppendLine($"  raw payload: {BitConverter.ToString(rawBytes)}");

        // LSB SIP command tree
        var sub = new Ue5BitReader(rawBytes, payBits);
        var cmdsLSB = V3PayloadDecoder.DecodeActorRootStream(ref sub, payBits);
        sb.AppendLine($"  LSB (ReadSip): {cmdsLSB.Count} cmds, consumed {sub.Position}/{payBits}b");
        foreach (var c in cmdsLSB)
            sb.AppendLine($"    cmdIdx={c.CmdIndex} [{c.RawValue.Length}B]");

        // MSB manual replication (ReadPackedUInt32) over the same payload bytes
        var sub2 = new Ue5BitReader(rawBytes, payBits);
        sub2.ReadBit(); // flag bit
        int count = 0;
        while (sub2.RemainingBits > 0 && !sub2.Overflowed && count < 10)
        {
            ulong? v = sub2.ReadPackedUInt32();
            if (v == null || v == 0) { sb.AppendLine($"  MSB: terminator after {count} cmds"); break; }
            uint idx = (uint)v.Value - 1;
            ulong? valBits = sub2.ReadPackedUInt32();
            if (valBits == null) break;
            byte[] val = new byte[((int)valBits.Value + 7) / 8];
            for (int i = 0; i < (int)valBits.Value && !sub2.Overflowed; i++)
                if (sub2.ReadBit() != 0) val[i >> 3] |= (byte)(1 << (i & 7));
            var prop = V3PayloadDecoder.CmdIndexToProp(idx, PcSchema.Build());
            string name = prop?.Name ?? $"?{idx}";
            sb.AppendLine($"  MSB cmd: idx={idx} {name} valBits={valBits} val=[{val.Length}B]");
            count++;
        }
        sb.AppendLine($"  MSB consumed: {sub2.Position}/{payBits}b");

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "actor_root_diag.txt");
        System.IO.File.WriteAllText(path, sb.ToString());
        Console.Error.WriteLine($"[ActorRootDiag] wrote {path}\n{sb}");
    }

    [Xunit.Fact]
    public void DiagDecodeActorRoot_Block10_V2()
    {
        // Diagnostic over the verified block-10 actor-root payload: compare the
        // SerializeInt (V2) and SIP-cmdIndex (Mapped) decoders for Phase 2 work.
        var sb = new System.Text.StringBuilder();
        byte[] payload = LoadFixture();
        var schema = PcSchema.Build();

        var r = new Ue5BitReader(payload, payload.Length * 8);
        SkipToV3Start(ref r);
        for (int i = 0; i < 10; i++) WalkOneBlock(ref r, i);
        int bhr = r.ReadBit(); int bica = r.ReadBit();
        sb.AppendLine($"Block 10: [{bhr}][{bica}]");
        // Size field is the explicit 2-byte SIP(88): 0xB1 0x00
        byte sizeLo = r.ReadUInt8(); byte sizeHi = r.ReadUInt8();
        int payBits = (sizeHi << 7) | (sizeLo >> 1);
        sb.AppendLine($"  size bytes: 0x{sizeLo:X2} 0x{sizeHi:X2} -> payload={payBits}b");
        int payStart = r.Position;

        byte[] rawPayload = new byte[(payBits + 7) / 8];
        for (int i = 0; i < payBits; i++)
            if (r.ReadBit() != 0) rawPayload[i >> 3] |= (byte)(1 << (i & 7));
        sb.AppendLine($"  raw payload: {BitConverter.ToString(rawPayload)}");
        r.Position = payStart;

        var snap = r.Save();
        var (v2e, v2c) = V3PayloadDecoder.DecodeActorRootStreamV2(ref r, payBits, schema);
        sb.AppendLine($"  V2 (SerializeInt): {v2e.Count} entries, consumed {v2c}/{payBits}b, leftover={payBits - v2c}b");
        foreach (var e in v2e)
        {
            var p = schema.FindByHandle(e.handle);
            string n = p?.Name ?? $"?h{e.handle}";
            sb.AppendLine($"    h={e.handle,2} {n,-30} skip={e.skipBits,3}b hex=[{BitConverter.ToString(e.rawValue)}]");
        }

        r.Restore(snap);
        var old = V3PayloadDecoder.DecodeActorRootStreamMapped(ref r, payBits, schema);
        sb.AppendLine($"  Old (SIP cmdIndex): {old.Count} cmds");
        foreach (var c in old)
        {
            string n = c.prop?.Name ?? $"?idx={c.cmdIndex}";
            sb.AppendLine($"    idx={c.cmdIndex,2} {n,-30} val=[{c.rawValue.Length}B] hex=[{BitConverter.ToString(c.rawValue)}]");
        }

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "actor_root_diag_v2.txt");
        System.IO.File.WriteAllText(path, sb.ToString());
        Console.Error.WriteLine($"[ActorRootDiag] wrote {path}\n{sb}");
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
            int beforeSub = r.Position;
            ulong sub = r.ReadSip() ?? 0;
            if (sub > 65535)
            {
                r.Position = beforeSub;
                IntrepidNetGuid.Read(ref r); // full 128-bit GUID sub-path (block 9)
            }
            int stablyBit = r.ReadBit();
            if (bhr == 0 && stablyBit == 0)
            {
                int bNew = r.ReadBit();
                if (bNew != 0)
                {
                    // Verified: bNew=1 path has classObjId but NO hasPayload field (block 9)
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
}


