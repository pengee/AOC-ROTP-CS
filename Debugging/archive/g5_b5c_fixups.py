# G5 B5c: remaining compile errors (run once, delete)
import sys
sys.stdout.reconfigure(encoding='utf-8')

def rep(p, pairs):
    d = open(p, encoding='utf-8').read()
    for old, new in pairs:
        if d.count(old) == 0:
            assert d.count(new) >= 1, f'{p}: anchor+new both missing {old[:60]!r}'
            continue
        assert d.count(old) == 1, f'{p}: {old[:60]!r} count={d.count(old)}'
        d = d.replace(old, new)
    open(p, 'w', encoding='utf-8', newline='').write(d)
    print('fixed', p)

# 1) voice content: restore the return
rep('src/Aoc.GameServer/Protocol/Emit/PcPostOpenPropertyEmitter.cs', [
    ("            WriteRpcBlock(w, EnableNetworkVoiceHandle, x => x.WriteBit(0), 1);\n        }",
     "            WriteRpcBlock(w, EnableNetworkVoiceHandle, x => x.WriteBit(0), 1);\n            return (w.ToArray(), w.BitPosition);\n        }"),
])

# 2) sequencer marker lines: gate interpolations -> unconditional GENERATIVE statements
p = 'src/Aoc.GameServer/Net/NativeConnectSequencer.cs'
d = open(p, encoding='utf-8').read().split('\n')
def swap_line(prefix, newline):
    hits = [i for i, l in enumerate(d) if l.startswith(prefix)]
    assert len(hits) == 1, f'{prefix[:60]} hits={len(hits)}'
    d[hits[0]] = newline
swap_line('                Console.Error.WriteLine($"[Sequencer] >> ch19 appearance chain pre-built',
    '                Console.Error.WriteLine($"[Sequencer] >> ch19 appearance chain pre-built (open {ch19Chain.Count} bunches chSeq {acSeq}.., tail {ch19Tail.Count} bunches LATE after the spawn route -> the Phase D-2 race fix; GENERATIVE end-to-end: r105b wrapper + r89-r97b component window + r85 storage windows - G5 made every swap unconditional)");')
swap_line('                    Console.Error.WriteLine($"[Sequencer] >> ch6 GameState window (',
    '                    Console.Error.WriteLine($"[Sequencer] >> ch6 GameState window ({gsBunches.Count} bunches, chSeq {gsSeq}..{(gsSeq + gsBunches.Count - 1) & 0x3FF}, {gsBunches.Sum(b => b.Length)}B total, GENERATIVE engine-head walk chain r99b - G5 unconditional) sent after the spawn route -> {session.ClientKey}");')
swap_line('                    Console.Error.WriteLine($"[Sequencer] >> ch3 post-init storage windows (',
    '                    Console.Error.WriteLine($"[Sequencer] >> ch3 post-init storage windows ({piBunches.Count} bunches, chSeq {piSeq}..{(ushort)((piSeq + piBunches.Count - 1) & 0x3FF)}, {piBunches.Sum(b => b.Length)}B total, registry=SPARSE-OMIT + ACTIONBAR LAW-FORM r100/r102 - G5 unconditional) sent after the appearance tail -> {session.ClientKey}");')
open(p, 'w', encoding='utf-8', newline='').write('\n'.join(d))
print('fixed', p, '(markers)')

# 3) MorphBlockSynthesizer ord-7 arm: blob fields retired -> skip the window (walk validation only)
rep('src/Aoc.GameServer/Protocol/Emit/MorphBlockSynthesizer.cs', [
    ("""                        int ord7Len = bits - r.Position - 8;
                        if (ord7Len < 0) throw new FormatException($"ord-7 struct window negative @{r.Position}");
                        byte[] blob = new byte[(ord7Len + 7) / 8];
                        for (int i = 0; i < ord7Len; i++)
                        {
                            if ((int)r.ReadBits(1) != 0) blob[i >> 3] |= (byte)(1 << (i & 7));
                        }
                        c.GenuineStructBits = blob;
                        c.GenuineStructBitsLen = ord7Len;
                        break;""",
     """                        int ord7Len = bits - r.Position - 8;
                        if (ord7Len < 0) throw new FormatException($"ord-7 struct window negative @{r.Position}");
                        // G5 (2026-11-21): the raw slice (old GenuineStruct* fields, the retired
                        // pre-M1 rung-2 model) is GONE - this reader validates the chain walk;
                        // the M1-law decode is ReadStructValue(data, bits) below.
                        for (int i = 0; i < ord7Len; i++) r.ReadBits(1);
                        break;"""),
])

# 4) ResourceStorageBind: CLI-tunable class guid -> the constant
rep('src/Aoc.GameServer/Protocol/Emit/ResourceStorageBind.cs', [
    ("""    public static FIntrepidNetworkGUID ClassGuid() => new()
    {
        ObjectId = (ulong)GameServerHost.GetCommandLineArg(
            CommandLineArgs.AOC_RESOURCE_CLASS_GUID, unchecked((long)ClientClassObjId)),
        ServerId = 0,
        Randomizer = 0,
    };""",
     """    public static FIntrepidNetworkGUID ClassGuid() => new()
    {
        ObjectId = ClientClassObjId,
        ServerId = 0,
        Randomizer = 0,
    };"""),
    ("""    // safe by construction: the partial flow processes the export section (registering
    // this guid) BEFORE the content fragments carrying the block. CLI-tunable
    // (AOC_RESOURCE_CLASS_GUID) in case a client build ever mints differently.""",
     """    // safe by construction: the partial flow processes the export section (registering
    // this guid) BEFORE the content fragments carrying the block. (A former
    // AOC_RESOURCE_CLASS_GUID CLI override retired at G5 - the value never differed.)"""),
])
print('B5c DONE')
