# G5 B5b: structural fixups from the build errors (run once, delete)
import sys
sys.stdout.reconfigure(encoding='utf-8')

def fix(p, pairs):
    d = open(p, encoding='utf-8').read()
    for old, new in pairs:
        if d.count(old) == 0:
            assert d.count(new) >= 1, f'{p}: anchor missing AND new missing: {old[:60]!r}'
            continue
        assert d.count(old) == 1, f'{p}: anchor {old[:60]!r} count={d.count(old)}'
        d = d.replace(old, new)
    open(p, 'w', encoding='utf-8', newline='').write(d)
    print('fixed', p)

fix('src/Aoc.GameServer/Protocol/Emit/PcPostOpenPropertyEmitter.cs', [
    ("            writeValue?.Invoke(w);\n        }\n\n       }\n\n        /// <summary>Bunch 1",
     "            writeValue?.Invoke(w);\n        }\n\n        /// <summary>Bunch 1"),
])

# missing class-closing brace at EOF
p = 'src/Aoc.GameServer/Protocol/Emit/PcPostInitWindowEmitter.cs'
d = open(p, encoding='utf-8').read()
if not d.rstrip().endswith('}\n}'.rstrip()) and not d.rstrip().endswith('}\n}'):
    assert d.rstrip().endswith('return writer.ToArray();\n    }'), repr(d[-80:])
    d = d.rstrip('\n') + '\n}\n'
    open(p, 'w', encoding='utf-8', newline='').write(d)
print('fixed', p, '(class brace)')

fix('src/Aoc.GameServer/Protocol/Emit/AppearanceChainEmitter.cs', [
    ("public static (List<byte[]> Open, List<byte[]> Tail) BuildChain(PlayerNetGuidBlock block, SpawnProfile profile, ushort chSeqBase,\n\n    {",
     "public static (List<byte[]> Open, List<byte[]> Tail) BuildChain(PlayerNetGuidBlock block, SpawnProfile profile, ushort chSeqBase)\n    {"),
    ("        const bool genStorage = true;   // G5: the storage windows are generative (r77); the replay rollback is DELETED\n(registration + remaps must stay consistent)\n",
     "        const bool genStorage = true;   // G5: the storage windows are generative (r77); the replay rollback is DELETED (registration + remaps must stay consistent)\n"),
])

fix('src/Aoc.GameServer/Protocol/Emit/PlayerConfigEmitter.cs', [
    ("        var segB = new List<(byte[] Bits, int Count)>\n        [",
     "        List<(byte[] Bits, int Count)> segB =\n        ["),
    ("        var segA = new List<(byte[] Bits, int Count)>\n        [",
     "        List<(byte[] Bits, int Count)> segA =\n        ["),
])

# ConversionLedgerTests: ratchet pin -> ZERO (closed form)
p = 'src/Aoc.GameServer.Tests/ConversionLedgerTests.cs'
old = """    [Fact]
    public void Baseline_IsPinned_AtTheR63Measurement()
    {
        // Guards against silent re-pinning: the measured debt must equal the declared
        // baseline until a conversion lowers BOTH deliberately (they move together, in
        // the same commit as the probe deletion).
        long current = ConversionLedger.DefaultPathDebtBits();
        Assert.True(
            current == ConversionLedger.BaselineDefaultPathDebtBits
                || current < ConversionLedger.BaselineDefaultPathDebtBits,
            $"debt ({current}) vs baseline ({ConversionLedger.BaselineDefaultPathDebtBits}): only a conversion commit may lower this, and it lowers both.");
        // And the r63 baseline value itself is locked to the measured sum:
        // 536,875 at the audit - 130 (ClientSetTime converted at r63 G1b) = 536,745
        // - 18 (camera h50 law-form at r103 - the SetCameraModeHex field DELETED).
        Assert.Equal(536_727, ConversionLedger.DefaultPathDebtBits());
    }"""
new = """    [Fact]
    public void Baseline_IsPinned_AtZero_TheG5ClosedForm()
    {
        // G5 (round 106, 2026-11-21): the conversion program CLOSED - the r63 audit measured
        // 536,875 default-path captured bits; the r63-r105b arc converted every region
        // live-proven and the G5 deletions moved the probes to reader-side test oracles, so
        // BOTH lists are EMPTY and the pair is pinned at ZERO. Restoring any nonzero value is
        // an explicit user decision (the ratchet is one-way; PLAN governance).
        long current = ConversionLedger.DefaultPathDebtBits();
        Assert.True(
            current <= ConversionLedger.BaselineDefaultPathDebtBits,
            $"debt ({current}) vs baseline ({ConversionLedger.BaselineDefaultPathDebtBits}): the closed ledger must read ZERO.");
        Assert.Equal(0, ConversionLedger.DefaultPathDebtBits());
        Assert.Equal(0, ConversionLedger.BaselineDefaultPathDebtBits);
    }"""
d = open(p, encoding='utf-8').read()
if d.count(old) == 1:
    d = d.replace(old, new)
    open(p, 'w', encoding='utf-8', newline='').write(d)
else:
    assert d.count(new) == 1, 'ledger-tests anchor/new both missing'
print('fixed', p)
print('B5b DONE')
