# G5 test-adaptation pass 2 (run once, delete): retarget the last replay-shape asserts.
import sys, re
sys.stdout.reconfigure(encoding='utf-8')

def rd(p): return open(p, encoding='utf-8').read()
def wr(p, d): open(p, 'w', encoding='utf-8', newline='').write(d)

def cut_method(lines, name):
    sig = next((i for i, l in enumerate(lines) if re.search(rf'(public|private|internal).*\b{re.escape(name)}\(', l)), None)
    if sig is None:
        return lines
    a = sig
    while a > 0 and (lines[a - 1].strip().startswith('///') or lines[a - 1].strip().startswith('[Fact]')):
        a -= 1
    depth, closed, seen = 0, None, False
    for i in range(sig, len(lines)):
        depth += lines[i].count('{') - lines[i].count('}')
        if '{' in lines[i]:
            seen = True
        if seen and depth == 0:
            closed = i
            break
    del lines[a:closed + 1]
    return lines

def rep_idem(p, pairs):
    d = rd(p)
    for old, new in pairs:
        if d.count(old) == 0:
            assert d.count(new) >= 1, f'{p}: anchor+new both missing {old[:70]!r}'
            continue
        d = d.replace(old, new)
    wr(p, d)

# ---- 1) ConversionLedgerTests: comment-blind probe-usage scan ----
rep_idem('src/Aoc.GameServer.Tests/ConversionLedgerTests.cs', [(
    """            if (name.EndsWith("Probe.cs", StringComparison.Ordinal)) { continue; }   // the stores, not the copiers
            string src = File.ReadAllText(file);
            if (!probeUsage.IsMatch(src)) { continue; }""",
    """            if (name.EndsWith("Probe.cs", StringComparison.Ordinal)) { continue; }   // the stores, not the copiers
            string src = File.ReadAllText(file);
            // G5: comment mentions of oracle probes (the moved-capture provenance notes) are
            // not byte-copies - scan CODE only for the probe-reference shape.
            string codeOnly = string.Join("\\n", src.Split('\\n')
                .Select(l => { int c = l.IndexOf("//", StringComparison.Ordinal); return c >= 0 ? l[..c] : l; }));
            if (!probeUsage.IsMatch(codeOnly)) { continue; }""")])
print('ConversionLedgerTests scanner made comment-blind')

# ---- 2) ChainWindowWalkTests: sparse-default morph = 127b window ----
p = 'src/Aoc.GameServer.Tests/ChainWindowWalkTests.cs'
d = rd(p)
old = """        // The morph block = the LAST block: stably-named, the full 26950-bit payload -
        // the r40 truncation cut exactly its tail, so this assert is the regression gate.
        // (The sub-guid = block.Appearance: the r10d remap rewrites the captured
        // 10341554 onto the session appearance guid in place.)
        var morph = blocks[^1];
        Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, morph.Type);
        Assert.Equal(26950, morph.PayloadBits);"""
new = """        // The morph block = the LAST block: stably-named. G5 (r106): the json-less default
        // profile rides the SPARSE generative M1 diff (all presence bits 0 = the client's own
        // template face) - a 127-bit payload, not the captured fixture's 26,950b (that window
        // lives only in the oracle; MorphStructLawTests pins the law's bit-exactness on it).
        // The regression gate stands: the walk consumes the window exactly, no hard overflow.
        var morph = blocks[^1];
        Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, morph.Type);
        Assert.Equal(127, morph.PayloadBits);"""
wr(p, d)
print('ChainWindowWalkTests retargeted to the sparse-default morph')

# ---- 3) PcPostInitWindowEmitterTests: trio + law-form rewrite ----
p = 'src/Aoc.GameServer.Tests/PcPostInitWindowEmitterTests.cs'
lines = rd(p).split('\n')
lines = cut_method(lines, 'Build_Produces_The_12_Bunches_With_The_Genuine_Split_And_The_Pawn_Remapping')
d = '\n'.join(lines)
anchor = "    [Fact]"
# insert the replacement test before the LAST occurrence of a trailing helper or class close:
new_test = '''    [Fact]
    public void Build_Ships_The_Generative_Trio_Plus_The_Actionbar_LawForm()
    {
        // G5 (r106): the replay continuation (17 plains + 2 wrapped windows) and the captured
        // storage windows are DELETED. The stream = the r77 generative storage trio + the r102
        // ClientReceiveActionbarSlotPayload law-form trailer (the one load-bearing push).
        (_, PlayerNetGuidBlock block) = MakeBlock();
        const ushort baseSeq = 999;
        List<byte[]> bunches = PcPostInitWindowEmitter.Build(block, baseSeq);

        ushort probeSeq = baseSeq;
        List<byte[]> trio = StoragePayloadEmitter.BuildWindows(block, ref probeSeq);
        Assert.Equal(trio.Count + 1, bunches.Count);
        for (int i = 0; i < trio.Count; i++)
        {
            Assert.Equal(trio[i], bunches[i]);
        }

        Ue5BitReader r = new(bunches[^1], bunches[^1].Length * 8);
        ParsedBunch? last = PacketParser.ParseBunchHeader(ref r, bunches[^1].Length * 8, enforceChannelCap: false);
        Assert.NotNull(last);
        Assert.Equal(3u, last!.Channel);
        Assert.True(last.IsReliable);
        Assert.False(last.IsPartial);
        Assert.Equal((uint)ActionbarRpcEmitter.BlockBitsFor(ActionbarRpcEmitter.ValueBits), last.BunchDataBits);
        Assert.Equal((ushort)((baseSeq + bunches.Count - 1) & 0x3FF), last.CheckSequence);
    }

'''
if 'Build_Ships_The_Generative_Trio_Plus_The_Actionbar_LawForm' not in d:
    idx = d.rfind('\n    }\n}\n')
    assert idx > 0
    d = d[:idx + 1] + new_test + d[idx + 1:]
wr(p, d)
print('PcPostInitWindowEmitterTests rewritten')

# ---- 4) PlayerConfigEmitterTests: generative law rewrite ----
p = 'src/Aoc.GameServer.Tests/PlayerConfigEmitterTests.cs'
lines = rd(p).split('\n')
lines = cut_method(lines, 'Build_RoundTrips_And_Remaps_WindowB_Only')
lines = cut_method(lines, 'rewriteName')
lines = cut_method(lines, 'remap')
d = '\n'.join(lines)
new_test = '''    [Fact]
    public void BuildCh3_Ships_The_Generative_Law_Fragments()
    {
        // G5 (r106): the nine-fragment replay, the captured-guid remaps and the r51 design-name
        // rewrite are DELETED. The stream = the r72b generative law: wA [1009][306] completing
        // 1,315b + wB [1449][3189] completing 4,638b - four partial fragments on ch3 with
        // contiguous sequences (PlayerConfigWindowWalkTests re-reads the content law exactly).
        const ulong sessionPawn = 0x000000ABCDEF1234UL;
        const ulong sessionPc = 0x000000ABCDEF5678UL;
        const ushort baseSeq = 900;
        List<byte[]> bunches = PlayerConfigEmitter.BuildCh3(baseSeq, sessionPawn, sessionPc, "boonthug");
        Assert.Equal(4, bunches.Count);
        uint[] sizes = [1009, 306, 1449, 3189];
        for (int i = 0; i < 4; i++)
        {
            Ue5BitReader r = new(bunches[i], bunches[i].Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunches[i].Length * 8, enforceChannelCap: false);
            Assert.NotNull(b);
            Assert.Equal(3u, b!.Channel);
            Assert.True(b.IsReliable);
            Assert.True(b.IsPartial);
            Assert.False(b.IsOpen);
            Assert.Equal(i is 0 or 2, b.PartialInitial);
            Assert.Equal(i is 1 or 3, b.PartialFinal);
            Assert.Equal((uint)((baseSeq + i) & 0x3FF), b.CheckSequence);
            Assert.Equal(sizes[i], b.BunchDataBits);
        }
        output.WriteLine("4 generative law fragments (1009/306 + 1449/3189), flags + sequences exact");
    }

'''
if 'BuildCh3_Ships_The_Generative_Law_Fragments' not in d:
    idx = d.rfind('\n    }\n}\n')
    assert idx > 0
    d = d[:idx + 1] + new_test + d[idx + 1:]
# header comment: the old "nine fragments ... remapped" framing
d = d.replace('''// ROUND 34 (2026-10-23b): the player-config WINDOW tests. The probe's nine fragments
// must match the fixture's ch3 seq 960-964 + 993-996 extraction byte-exact (content +
// header flags), and BuildCh3 must emit nine partial fragments whose headers parse back
// with the true flags and whose content round-trips - with window B's genuine-pawn-guid
// references remapped to the session guid (window A must be untouched).''',
'''// ROUND 34 (2026-10-23b) -> G5 (r106, 2026-11-21): the player-config WINDOW tests. The
// probe's nine fragments must match the fixture's ch3 seq 960-964 + 993-996 extraction
// byte-exact (the capture ORACLE's integrity), and BuildCh3 must emit the FOUR generative
// law fragments (the replay + remap round-trip retired with the captured bytes).''')
wr(p, d)
print('PlayerConfigEmitterTests rewritten')

# ---- 5) PawnAppearanceEmitterTests: 972 reindex + open/tail law counts ----
p = 'src/Aoc.GameServer.Tests/PawnAppearanceEmitterTests.cs'
d = rd(p)

old = """        /// 2026-10-10g: the tail-972 fragment (bunch[18]) carries the genuine 8-export
        /// bundle verbatim with the guid remaps applied. After A1/A2 the bundle must land
        /// ENTIRELY in the pawn guid space: the seven component entries resolve to the
        /// ch4-registered block.* guids (OwnerInfo stays ch19-local raw) with every outer
        /// = block.Pawn, and the genuine per-class checksums survive. Plus the chain-wide
        /// guarantee: NO raw captured guid from a remapped family may survive anywhere in
        /// the emitted chain (the first-match-only RemapGuid bug left 7 of 8 outers raw).
        /// </summary>"""
new = """        /// 2026-10-10g -> G5 (r106): the 972 fragment is the GENERATIVE pInit export head
        /// (ComponentChainEmitter.WritePInitExportHead, r95 - a bit-exact re-encode of the
        /// captured 8-export bundle with the MINTED component ids). In the generative stream
        /// the tail = 24 bunches (W1 3 + W2 4 + W3 4 + 971 + component 12), so the 972 head
        /// is tail index 12 = bunch 2 + 12 = 14. The eight-entry table + checksums below are
        /// the same law; the remap machinery it replaced is gone.
        /// </summary>"""
if d.count(old) == 1:
    d = d.replace(old, new)
old = """            // The 972 fragment = tail index 13 = bunch 5 + 13 = 18.
            Ue5BitReader r = new Ue5BitReader(bunches[18], bunches[18].Length * 8);
            ParsedBunch? frag = PacketParser.ParseBunchHeader(ref r, bunches[18].Length * 8, enforceChannelCap: false);"""
new = """            // The 972 pInit head = tail index 12 = bunch 2 + 12 = 14 (G5 layout).
            Ue5BitReader r = new Ue5BitReader(bunches[14], bunches[14].Length * 8);
            ParsedBunch? frag = PacketParser.ParseBunchHeader(ref r, bunches[14].Length * 8, enforceChannelCap: false);"""
if d.count(old) == 1:
    d = d.replace(old, new)
wr(p, d)
print('972 test reindexed')

# the open/exports test: cut the stale count/anchor/typeId sections, rewrite law-form head
lines = d.split('\n')
lines = cut_method(lines, 'Chain_OpenExports_RegisterStorageSubObjects_AndRemapOwner')
d = '\n'.join(lines)
new_open = '''    [Fact]
    public void Chain_OpenExports_RegisterStorageSubObjects_AndRideTheLawTail()
    {
        // G5 (r106): the wrapper chain = fragA (14-entry export head) + the region bunches +
        // the 24-bunch law tail (W1 3 + W2 4 + W3 4 + the 971 push + component 12). The
        // captured-layout remap-anchor and TypeId-survival asserts retired with the replay;
        // the session-form geometry is pinned bit-exact by Ch19WrapperEmitterTests W2.
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openBunches, List<byte[]> tailBunches) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        List<byte[]> bunches = [.. openBunches, .. tailBunches];
        Assert.Equal(24, tailBunches.Count);
        Assert.Equal(openBunches.Count + 24, bunches.Count);

        // The open head: pme=1 declared (the 2026-10-08d law) and partial-initial.
        Ue5BitReader r = new Ue5BitReader(bunches[0], bunches[0].Length * 8);
        ParsedBunch? open = PacketParser.ParseBunchHeader(ref r, bunches[0].Length * 8, enforceChannelCap: false);
        Assert.NotNull(open);
        Assert.True(open!.HasPackageMapExports);
        Assert.True(open.PartialInitial);
        Assert.Equal(853u, open.CheckSequence);

        // fragA's export section: 14 = the 5 ch19-local storage sub-objects (r40: the
        // 10341556 NoLoad entry REMOVED - ResourceStorageBind's creation block is the sole
        // binder) + "Character Appearance" + the 6 block-component registrations + the r40
        // ResourceStorage CLASS CHAIN (module outer + class leaf). r47/v7: the archetype pair
        // is gone from fragA (the warm-up registers the CDO for the SNA).
        Assert.Equal(0, r.ReadBit());
        uint count = r.ReadUInt32();
        Assert.Equal(14u, count);
        for (int e = 0; e < 14; e++)
        {
            Exported eOut = ReadExported(ref r);
            Assert.NotEqual(0ul, eOut.ObjectId);
        }

        // The law tail: partial-initial heads at 0/3/7 (the storage windows) and 12 (the
        // component chunk, the only pme bunch in the tail); partial-finals at 2/6/10/23;
        // the 971 push (index 11) is the one full non-partial reliable bunch.
        for (int i = 0; i < 24; i++)
        {
            Ue5BitReader rt = new Ue5BitReader(tailBunches[i], tailBunches[i].Length * 8);
            ParsedBunch? tb = PacketParser.ParseBunchHeader(ref rt, tailBunches[i].Length * 8, enforceChannelCap: false);
            Assert.NotNull(tb);
            Assert.True(tb!.IsReliable);
            if (i == 11)
            {
                Assert.False(tb.IsPartial);
                continue;
            }
            Assert.True(tb.IsPartial);
            Assert.Equal(i is 0 or 3 or 7 or 12, tb.PartialInitial);
            Assert.Equal(i is 2 or 6 or 10 or 23, tb.PartialFinal);
            Assert.Equal(i == 12, tb.HasPackageMapExports);
        }
        output.WriteLine($"chain = {openBunches.Count} open + 24 law-tail bunches; fragA registers the 14 exports");
    }

'''
if 'Chain_OpenExports_RegisterStorageSubObjects_AndRideTheLawTail' not in d:
    m = re.search(r'\n[ \t]*/// <summary>\n[ \t]*/// 2026-10-10g', d)
    assert m is not None, '972-doc anchor not found'
    idx = m.start()
    d = d[:idx + 1] + new_open + d[idx + 1:]
wr(p, d)
print('open-exports test rewritten as the law form')
print('G5 TEST FIX 2 DONE')
