# G5 test-adaptation pass (run once, delete): port the deleted region-surgery to the test
# oracle, retarget every replay/gate-corner test onto the unconditional-generative law.
import sys
sys.stdout.reconfigure(encoding='utf-8')

def rd(p): return open(p, encoding='utf-8').read()
def wr(p, d): open(p, 'w', encoding='utf-8', newline='').write(d)

def cut_method(p, name):
    d = rd(p)
    lines = d.split('\n')
    import re as _re
    sig = next((i for i, l in enumerate(lines) if _re.search(rf'(public|private|internal).*\b{re.escape(name)}\(', l)), None)
    if sig is None:
        print('SKIP (already gone):', name, 'in', p)
        return
    a = sig
    while a > 0 and (lines[a - 1].strip().startswith('///') or lines[a - 1].strip().startswith('[Fact]')
                     or lines[a - 1].strip().startswith('[Theory]')):
        a -= 1
    depth, closed = 0, None
    for i in range(sig, len(lines)):
        depth += lines[i].count('{') - lines[i].count('}')
        if depth == 0 and '{' in '\n'.join(lines[sig:i + 1]):
            closed = i
            break
    assert closed is not None, f'{p}: {name} brace close not found'
    del lines[a:closed + 1]
    wr(p, '\n'.join(lines))
    print('cut', name, 'from', p)

def rep(p, pairs):
    d = rd(p)
    for old, new in pairs:
        if d.count(old) == 0:
            assert d.count(new) >= 1, f'{p}: anchor+new both missing {old[:70]!r}'
            continue
        d = d.replace(old, new)
    wr(p, d)

# ============ OracleMorph.cs: the ported region-surgery helpers ============
wr('src/Aoc.GameServer.Tests/Oracle/OracleMorph.cs', '''// G5 (2026-11-21): the morph-block region surgery, ported verbatim from the production
// MorphBlockSynthesizer when the rung-2 model retired (PLAN G5). TEST-ONLY: these helpers read
// the CAPTURE ORACLE (AppearanceChainRegionProbe) and do bit-level fixture surgery for the
// decode/walk tests. Production never carries capture bytes (CaptureCertificationTests pins it).
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

internal static class OracleMorph
{
    /// <summary>The genuine fixture's ord-7 struct window [81..26942) of the 26,950-bit morph
    /// payload inside the captured region-955 content (the r104 M1-law oracle input).</summary>
    public static byte[] ExtractGenuineStructBits(out int len)
        => StructWindowOfRegion(AppearanceChainRegionProbe.Content, AppearanceChainRegionProbe.ContentBits, out len);

    public static byte[] StructWindowOfRegion(byte[] region, int regionBits, out int len)
    {
        Ue5BitReader r = new(region, regionBits);
        r.SetBunchEnd(regionBits);
        r.Position = 487;
        while (r.Position < regionBits)
        {
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj)
            {
                int payloadBits = nb.Value.PayloadBits;
                if (nb.Value.PayloadBytes is not { } payload) break;
                int BitAt(int p) => (payload[p >> 3] >> (p & 7)) & 1;
                int SipLen(int p)
                {
                    int n = 0;
                    while (n < 64 && p + n + 8 <= payloadBits)
                    {
                        if ((BitAt(p + n) & 1) == 0) return n + 8;
                        n += 8;
                    }
                    return 8;
                }
                // [flag 1][SIP ord4][guid 64][SIP ord7] - then the struct value.
                int structStart = 1 + SipLen(1) + 64 + SipLen(1 + SipLen(1) + 64);
                int structEnd = payloadBits - 8;      // the trailing ord-0 chunk
                len = structEnd - structStart;
                byte[] window = new byte[(len + 7) / 8];
                for (int i = 0; i < len; i++)
                {
                    if (BitAt(structStart + i) != 0) window[i >> 3] |= (byte)(1 << (i & 7));
                }
                return window;
            }
        }
        throw new InvalidOperationException("the morph block was not found in the region content");
    }

    /// <summary>The ord-7 struct window of a BUILT CHAIN (not a region): the chain shape
    /// [flag 0][SIP ord4][guid 64][SIP ord7][window][SIP 0] (the only form Build emits).</summary>
    public static (byte[] Window, int Bits) StructWindowOfChain(byte[] chain, int bits)
    {
        int BitAt(int p) => (chain[p >> 3] >> (p & 7)) & 1;
        int SipLen(int p)
        {
            int n = 0;
            while (n < 64 && p + n + 8 <= bits)
            {
                if ((BitAt(p + n) & 1) == 0) return n + 8;
                n += 8;
            }
            return 8;
        }
        int structStart = 1 + SipLen(1) + 64 + SipLen(1 + SipLen(1) + 64);
        int len = bits - 8 - structStart;
        if (len < 0) throw new InvalidOperationException("chain carries no ord-7 struct window");
        byte[] window = new byte[(len + 7) / 8];
        for (int i = 0; i < len; i++)
        {
            if (BitAt(structStart + i) != 0) window[i >> 3] |= (byte)(1 << (i & 7));
        }
        return (window, len);
    }

    /// <summary>Replace the morph block's payload inside a captured region-955 content stream
    /// (test fixture surgery; the production splice was deleted at G5). The block stream starts
    /// after the 487-bit SNA; the header's NumPayloadBits SIP is located by decode-back.</summary>
    public static byte[] ReplaceMorphBlockPayload(byte[] content, int contentBits,
        byte[] newPayload, int newBits, out int newContentBits)
    {
        Ue5BitReader r = new(content, contentBits);
        r.SetBunchEnd(contentBits);
        r.Position = 487;                       // the SNA precedes the block stream
        int start = -1, consumed = 0, payloadBits = 0;
        while (r.Position < contentBits)
        {
            int s = r.Position;
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj)
            {
                start = s;
                consumed = nb.Value.ConsumedBits;
                payloadBits = nb.Value.PayloadBits;
                break;
            }
        }
        if (start < 0) throw new InvalidOperationException("the morph block was not found in the region content");
        int payloadStart = start + consumed - payloadBits;

        int BitAt(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;
        int ByteAt(byte[] d, int pos)
        {
            int v = 0;
            for (int i = 0; i < 8; i++) v |= BitAt(d, pos + i) << i;
            return v;
        }
        int sipLen = 0;
        for (int len = 8; len <= 64; len += 8)
        {
            if (payloadStart - len < start) break;
            ulong v = 0;
            int shift = 0;
            for (int q = 0; q < len / 8; q++)
            {
                v |= (ulong)(ByteAt(content, payloadStart - len + 8 * q) >> 1) << shift;
                shift += 7;
            }
            if (v == (ulong)payloadBits) { sipLen = len; break; }
        }
        if (sipLen == 0) throw new InvalidOperationException("the morph block's NumPayloadBits SIP did not decode");

        Ue5BitWriter w = new(content.Length + 1024);
        for (int i = 0; i < payloadStart - sipLen; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        w.WriteSip((ulong)newBits);
        for (int i = 0; i < newBits; i++) w.WriteBit((newPayload[i >> 3] >> (i & 7)) & 1);
        for (int i = start + consumed; i < contentBits; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        newContentBits = w.BitPosition;
        return w.ToArray();
    }
}
''')
print('OracleMorph.cs written')

# ============ generic: strip BuildChain gate args (swap files) ============
import re
SWAP_FILES = ['AbilityBaseCharSwapTests.cs', 'AlignmentBlockSwapTests.cs', 'CombatBlockSwapTests.cs',
    'OwnerAppearanceSwapTests.cs', 'PInitHeadSwapTests.cs', 'ResourceBlockSwapTests.cs',
    'RootBlockSwapTests.cs', 'StatsStreamEmitterTests.cs', 'Ch19StorageWindowsTests.cs']
def strip_buildchain(text):
    out = []
    i = 0
    n = 0
    while True:
        j = text.find('AppearanceChainEmitter.BuildChain(', i)
        if j < 0:
            out.append(text[i:]); break
        out.append(text[i:j])
        k = j + len('AppearanceChainEmitter.BuildChain(')
        depth, args_start, commas = 1, k, 0
        cut_at = None
        while depth > 0:
            c = text[k]
            if c == '(': depth += 1
            elif c == ')':
                depth -= 1
                if depth == 0: break
            elif c == ',' and depth == 1:
                commas += 1
                if commas == 3 and cut_at is None:
                    cut_at = k
            k += 1
        call = text[j:k + 1]
        head = 'AppearanceChainEmitter.BuildChain(block, profile, 853)'
        if 'generative' in call or 'dropCh19' in call or commas >= 3:
            out.append(head); n += 1
        else:
            out.append(call)
        i = k + 1
    return ''.join(out), n
for f in SWAP_FILES:
    p = f'src/Aoc.GameServer.Tests/{f}'
    d = rd(p)
    d2, cnt = strip_buildchain(d)
    if cnt:
        d2 = d2.replace('_WindowBitIdenticalToReplay', '_WindowBitIdentical')
        wr(p, d2)
    print(f'{f}: stripped {cnt} BuildChain arg-lists')

# ============ targeted test deletions ============
cut_method('src/Aoc.GameServer.Tests/AlignmentBlockSwapTests.cs', 'BuildChain_AlignmentGateOff_IsByteIdenticalToDefault')
cut_method('src/Aoc.GameServer.Tests/CombatBlockSwapTests.cs', 'BuildChain_CombatGateOff_IsByteIdenticalToDefault')
cut_method('src/Aoc.GameServer.Tests/OwnerAppearanceSwapTests.cs', 'BuildChain_OwnerAppearanceGatesOff_IsByteIdenticalToDefault')
cut_method('src/Aoc.GameServer.Tests/PInitHeadSwapTests.cs', 'BuildChain_PInitGateOff_IsByteIdenticalToDefault')
cut_method('src/Aoc.GameServer.Tests/ResourceBlockSwapTests.cs', 'BuildChain_ResourceGateOff_IsByteIdenticalToDefault')
cut_method('src/Aoc.GameServer.Tests/RootBlockSwapTests.cs', 'BuildChain_RootGateOff_IsByteIdenticalToDefault')
cut_method('src/Aoc.GameServer.Tests/AbilityBaseCharSwapTests.cs', 'BuildChain_AbilityBaseCharGatesOff_IsByteIdenticalToDefault')
cut_method('src/Aoc.GameServer.Tests/StatsStreamEmitterTests.cs', 'BuildChain_GateOff_IsByteIdentical')
cut_method('src/Aoc.GameServer.Tests/GameStateChainEmitterTests.cs', 'Build_Produces_The_18Bunch_Window_With_Genuine_Flags')
cut_method('src/Aoc.GameServer.Tests/GameStateCh6GenerativeTests.cs', 'VerbatimBuild_PathRemainsThe18BunchReplay_WhenGateOff')
cut_method('src/Aoc.GameServer.Tests/MorphBlockSynthesizerTests.cs', 'Rung2ReconstructsTheGenuinePayloadBitExact')
cut_method('src/Aoc.GameServer.Tests/PlayerConfigWindowWalkTests.cs', 'Windows_GenerativeSwap_r71_BothWindows_WalkExact_NoCapturedComponentIds')
cut_method('src/Aoc.GameServer.Tests/PlayerConfigWindowWalkTests.cs', 'AssertCylRemapped')
cut_method('src/Aoc.GameServer.Tests/PlayerConfigWindowWalkTests.cs', 'MergeMany')
cut_method('src/Aoc.GameServer.Tests/PcPostInitRegistryTwinTests.cs', 'GateOff_ByteIdentical_To_Today_Default_Path')
cut_method('src/Aoc.GameServer.Tests/PcPostInitRegistryTwinTests.cs', 'GateOff_With_Generative_Windows_Keeps_All_23_Registry_Bunches')
cut_method('src/Aoc.GameServer.Tests/PcPostOpenPropertyEmitterTests.cs', 'LoginResponse_H69RetireGate_Off_ShipsVoicePairOnly')
cut_method('src/Aoc.GameServer.Tests/PawnPostInitDeltaTests.cs', 'GateOff_ByteIdentical_To_Replay_Path')
cut_method('src/Aoc.GameServer.Tests/Ch19StorageWindowsTests.cs', 'BuildChain_DropComponentsTriage_RemovesThe972Chunk')

# ============ Ch19StorageWindowsTests: rewritten law test ============
rep('src/Aoc.GameServer.Tests/Ch19StorageWindowsTests.cs', [
    ("""    public void BuildChain_GenerativeTail_SwapsExactlyTheWindows()
    {
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> openOff, List<byte[]> tailOff) = AppearanceChainEmitter.BuildChain(block, profile, 853);
        (List<byte[]> openOn, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853);

        // Same open; the gate-ON tail is ONE bunch shorter (r85: the Equipment law window is 4
        // bunches vs the captured 5; W1/W3/971 keep their sizes).
        Assert.Equal(openOff.Count, openOn.Count);
        Assert.Equal(25, tailOff.Count);
        Assert.Equal(24, tailOn.Count);

        // Emitted ON layout: W1 0..2, W2 3..6, W3 7..10, 971 11, then the 972-983 chunk 12..23 -
        // CONTENT + flags identical to the replay's 13..24 (the untouched verbatim tail; the header
        // chSeqs shift by one with the shorter tail BY DESIGN - the range stays contiguous).
        for (int i = 0; i < 12; i++)
        {
            (ParsedBunch ho, byte[] co, int bo) = Extract(tailOff[13 + i]);
            (ParsedBunch hn, byte[] cn, int bn) = Extract(tailOn[12 + i]);
            Assert.Equal(Convert.ToBase64String(co, 0, (bo + 7) / 8), Convert.ToBase64String(cn, 0, (bn + 7) / 8));
            Assert.Equal(bo, bn);
            Assert.Equal(ho.IsPartial, hn.IsPartial);
            Assert.Equal(ho.PartialInitial, hn.PartialInitial);
            Assert.Equal(ho.PartialFinal, hn.PartialFinal);
            Assert.Equal(ho.HasPackageMapExports, hn.HasPackageMapExports);
            Assert.Equal((uint)((ushort)((ushort)ho.CheckSequence - 1)), hn.CheckSequence);   // exactly one slot lower
        }

        // The generative windows concatenate back to the emitter's buffers bit-exactly.""",
     """    public void BuildChain_GenerativeTail_WindowLaws()
    {
        // G5 (r106): the replay corner is DELETED - the tail IS the generative law stream.
        (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
        (List<byte[]> open, List<byte[]> tailOn) = AppearanceChainEmitter.BuildChain(block, profile, 853);

        // Emitted layout: W1 0..2, W2 3..6, W3 7..10, 971 11, the 972-983 component chunk
        // 12..23 (pInit 4,209 head + 7,616b units + 2,075 remainder).
        Assert.Equal(24, tailOn.Count);

        // The generative windows concatenate back to the emitter's buffers bit-exactly."""),
    ("""        // The gate-OFF heads DO carry exports (unchanged replay) - the discriminator; the 972
        // bundle keeps its export section in BOTH modes.
        (ParsedBunch h0, _, _) = Extract(tailOff[0]);
        Assert.True(h0.HasPackageMapExports);
        (ParsedBunch h972On, _, _) = Extract(tailOn[12]);""",
     """        // The component chunk rides its export section (the pInit head) after the 971 push.
        (ParsedBunch h972On, _, _) = Extract(tailOn[12]);"""),
])

# ============ morph tests: retarget to ReadStructValue + OracleMorph ============
for f in ['MorphBlockSynthesizerTests.cs', 'MorphStructLawTests.cs', 'Ch19WrapperEmitterTests.cs',
          'TmpStructMaskWalk.cs', 'TmpStructChainWalk.cs', 'Tmp985InteriorWalk.cs', 'TmpNativeStructWalk.cs']:
    p = f'src/Aoc.GameServer.Tests/{f}'
    d = rd(p)
    if 'MorphBlockSynthesizer.ExtractGenuineStructBits' in d:
        d = d.replace('MorphBlockSynthesizer.ExtractGenuineStructBits', 'OracleMorph.ExtractGenuineStructBits')
    if 'MorphBlockSynthesizer.ReplaceMorphBlockPayload' in d:
        d = d.replace('MorphBlockSynthesizer.ReplaceMorphBlockPayload', 'OracleMorph.ReplaceMorphBlockPayload')
    wr(p, d)
print('extractor call sites ported')

rep('src/Aoc.GameServer.Tests/MorphBlockSynthesizerTests.cs', [
    ("""        byte[] structBits = OracleMorph.ExtractGenuineStructBits(out int structLen);
        output.WriteLine($"genuine struct window: {structLen} bits");
        AppearanceCustomization src = new()
        {
            SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
            GenuineStructBits = structBits,
            GenuineStructBitsLen = structLen,
        };""",
     """        byte[] structBits = OracleMorph.ExtractGenuineStructBits(out int structLen);
        output.WriteLine($"genuine struct window: {structLen} bits");
        // G5 (r106): the raw-passthrough rung-2 fields are retired - the round-trip runs the
        // M1 pipeline (law reader -> model -> law writer).
        AppearanceCustomization src = MorphBlockSynthesizer.ReadStructValue(structBits, structLen);
        src.SharedAppearanceInfoGuid = 0x5429E4D51CE60000;
        src.GenerativeStruct = true;"""),
    ("""        Assert.Equal(src.SharedAppearanceInfoGuid, dst.SharedAppearanceInfoGuid);
        Assert.Equal(structLen, dst.GenuineStructBitsLen);
        Assert.Equal(structBits, dst.GenuineStructBits);
        // The semantic member fields are never emitted in rung-2.
        Assert.Null(dst.PresetGuid);
        Assert.Empty(dst.Decals);
        Assert.Null(dst.Gender);""",
     """        Assert.Equal(src.SharedAppearanceInfoGuid, dst.SharedAppearanceInfoGuid);
        // The window survives the model round-trip: re-extract it from the built chain and
        // demand bit-identity with the genuine fixture window (the M1 law's crux).
        (byte[] win2, int win2Bits) = OracleMorph.StructWindowOfChain(payload, bits);
        Assert.Equal(structLen, win2Bits);
        Assert.Equal(structBits, win2);"""),
    ("""        Assert.Equal(0x5429E4D51CE60000UL, back.SharedAppearanceInfoGuid);
        Assert.Null(back.GenuineStructBits);
        Assert.Empty(back.Decals);""",
     """        Assert.Equal(0x5429E4D51CE60000UL, back.SharedAppearanceInfoGuid);
        Assert.Empty(back.Decals);"""),
])

rep('src/Aoc.GameServer.Tests/MorphStructLawTests.cs', [
    ("""        Assert.NotNull(back.GenuineStructBits);  // Parse keeps the raw window (rung-2 twin)

        // The struct window itself round-trips through the law reader.
        AppearanceCustomization s = MorphBlockSynthesizer.ReadStructValue(
            back.GenuineStructBits!, back.GenuineStructBitsLen);""",
     """        // G5: Parse no longer retains a raw window (the rung-2 twin retired) - extract the
        // struct window from the built chain itself.
        (byte[] win, int winBits) = OracleMorph.StructWindowOfChain(payload, bits);

        // The struct window itself round-trips through the law reader.
        AppearanceCustomization s = MorphBlockSynthesizer.ReadStructValue(win, winBits);"""),
    ("        Assert.Equal(70, back.GenuineStructBitsLen);", "        Assert.Equal(70, winBits);"),
])

# ============ Ch19WrapperEmitterTests: Rung2MorphPayload via M1 ============
rep('src/Aoc.GameServer.Tests/Ch19WrapperEmitterTests.cs', [
    ("""        AppearanceCustomization rung2 = new()
        {
            SharedAppearanceInfoGuid = 0x5429E4D51CE60000,
            GenuineStructBits = OracleMorph.ExtractGenuineStructBits(out int structLen),
            GenuineStructBitsLen = structLen,
        };
        return MorphBlockSynthesizer.Build(rung2, out bits);""",
     """        // G5 (r106): the genuine payload = the M1 law pipeline over the oracle window (the
        // raw-passthrough rung-2 model retired; law reader+writer bit-exactness is the crux
        // MorphStructLawTests pins).
        byte[] window = OracleMorph.ExtractGenuineStructBits(out int structLen);
        AppearanceCustomization rung2 = MorphBlockSynthesizer.ReadStructValue(window, structLen);
        rung2.SharedAppearanceInfoGuid = 0x5429E4D51CE60000;
        rung2.GenerativeStruct = true;
        return MorphBlockSynthesizer.Build(rung2, out bits);"""),
])

# ============ PawnPostInitDeltaTests: empty-stream law ============
rep('src/Aoc.GameServer.Tests/PawnPostInitDeltaTests.cs', [
    ("""            // Build: four plain reliable bunches on ch19; headers parse back; the
            // fragments re-concatenate bit-exact to the probe.
            const ushort baseSeq = 984;
            List<byte[]> bunches = PawnPostInitDeltaEmitter.Build(baseSeq);
            Assert.Equal(3, bunches.Count);

            byte[] merged = new byte[(PawnPostInitDeltaProbe.TotalBits + 7) / 8];
            int mpos = 0;
            for (int i = 0; i < PawnPostInitDeltaProbe.Bits.Length; i++)
            {
                Ue5BitReader r = new(bunches[i], bunches[i].Length * 8);
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunches[i].Length * 8, enforceChannelCap: false);
                Assert.NotNull(b);
                Assert.Equal(19u, b!.Channel);
                Assert.True(b.IsReliable);
                Assert.False(b.IsPartial);
                Assert.False(b.IsOpen);
                Assert.Equal((uint)((baseSeq + i) & 0x3FF), b.CheckSequence);
                Assert.Equal((uint)PawnPostInitDeltaProbe.Bits[i], b.BunchDataBits);
                int dataStart = (int)b.DataStartBit;
                for (int q = 0; q < PawnPostInitDeltaProbe.Bits[i]; q++)
                {
                    if ((bunches[i][(dataStart + q) >> 3] >> ((dataStart + q) & 7) & 1) != 0)
                    {
                        merged[(mpos + q) >> 3] |= (byte)(1 << ((mpos + q) & 7));
                    }
                }
                mpos += PawnPostInitDeltaProbe.Bits[i];
            }
            Assert.Equal(PawnPostInitDeltaProbe.TotalBits, mpos);
            Assert.Equal(PawnPostInitDeltaProbe.Content, merged);
            output.WriteLine($"{bunches.Count} bunches OK, {mpos} bits round-trip bit-exact");
        }""",
     """            // G5 (r106): the emitter ships the r101 SPARSE-OMIT law - the deltas are ZERO
            // bunches (985 is a byte-exact duplicate of the generative ch19 971 push, proven
            // below; 984/986 were client-side derivations). The probe remains as the fixture.
            Assert.Empty(PawnPostInitDeltaEmitter.Build((ushort)984));
            output.WriteLine("probe == fixture; emitter stream EMPTY (sparse-omit law)");
        }"""),
    ("""        // ---- r101 (P3): the sparse-omit twin (flipped default-ON at r101b; the emitter's
        // optional parameter stays false = explicit rollback path, the SEQUENCER supplies true) ----""",
     """        // ---- r101 (P3) -> G5 (r106): the sparse-omit law is the ONLY path - the replay
        // rollback and the optional parameter are deleted; the emitter returns zero bunches ----"""),
    ("            Assert.Empty(PawnPostInitDeltaEmitter.Build(984, generative: true));",
     "            Assert.Empty(PawnPostInitDeltaEmitter.Build(984));"),
])

# ============ PcPostOpenPropertyEmitterTests: voice-pair law ============
rep('src/Aoc.GameServer.Tests/PcPostOpenPropertyEmitterTests.cs', [
    ("""        byte[] genuine = LoadGenuineCh3Region(958);
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildVoiceAndStatusContent();
        Assert.Equal(3550, bits);   // 28 + 29 + 3493 = the genuine region's content bits
        AssertBitsEqual(genuine, 0, content, 0, 3550);""",
     """        byte[] genuine = LoadGenuineCh3Region(958);
        (byte[] content, int bits) = PcPostOpenPropertyEmitter.BuildVoiceAndStatusContent();
        // G5 (r106): the h69 blob is DELETED (retired live-proven r73/r74) - the bunch is the
        // value-less voice pair, bit-exact with the genuine region's 57-bit prefix.
        Assert.Equal(57, bits);   // 28 (h70) + 29 (h27)
        AssertBitsEqual(genuine, 0, content, 0, 57);"""),
])

# ============ PcPostInitRegistryTwinTests: header + named-arg strip + replayOnly block ============
rep('src/Aoc.GameServer.Tests/PcPostInitRegistryTwinTests.cs', [
    ("PcPostInitWindowEmitter.Build(block, baseSeq, generativeWindows: true, registryGenerative: true)",
     "PcPostInitWindowEmitter.Build(block, baseSeq)"),
    ("PcPostInitWindowEmitter.Build(block, 900, generativeWindows: true, registryGenerative: true)",
     "PcPostInitWindowEmitter.Build(block, 900)"),
    ("""            // Captured-replay windows + registry omitted (the orthogonal corner): the 12
            // replayed window fragments + the law-form trailer, no continuation replay.
            List<byte[]> replayOnly = PcPostInitWindowEmitter.Build(block, 900, generativeWindows: false, registryGenerative: true);
            Assert.Equal(13, replayOnly.Count);

            // Content equality (the raw bytes differ: the generative trio's BuildWindows
            // consumption of the chSeq range is its own r76 business - compare POST-HEADER).
            Ue5BitReader hg = new(gateOn[^1], gateOn[^1].Length * 8);
            ParsedBunch? bg = PacketParser.ParseBunchHeader(ref hg, gateOn[^1].Length * 8, enforceChannelCap: false);
            Ue5BitReader hr = new(replayOnly[^1], replayOnly[^1].Length * 8);
            ParsedBunch? br = PacketParser.ParseBunchHeader(ref hr, replayOnly[^1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(bg);
            Assert.NotNull(br);
            Assert.Equal(bg!.BunchDataBits, br!.BunchDataBits);
            Assert.Equal((int)bg.BunchDataBits, (int)ActionbarRpcEmitter.BlockBitsFor(ActionbarRpcEmitter.ValueBits));
            byte[] cg = gateOn[^1], cr = replayOnly[^1];
            for (int i = 0; i < bg.BunchDataBits; i++)
            {
                int g = (cg[((int)bg.DataStartBit + i) >> 3] >> (((int)bg.DataStartBit + i) & 7)) & 1;
                int r = (cr[((int)br.DataStartBit + i) >> 3] >> (((int)br.DataStartBit + i) & 7)) & 1;
                Assert.True(g == r, $"trailer content bit {i} differs between the gate corners");
            }
        }""",
     """        }"""),
])

# ============ PlayerConfigWindowWalkTests: r72/r71 -> new API ============
rep('src/Aoc.GameServer.Tests/PlayerConfigWindowWalkTests.cs', [
    ("""        var (frags, genBits) = PlayerConfigEmitter.ReplaceWindowsWithGenerativeBlock(
            PlayerConfigWindowProbe.Fragments, SessionPawn, SessionPc, "TestChar", rootsGenerative: true);
        Assert.Equal(4, frags.Length);
        Assert.Equal(frags.Select(f => f.ContentBits).ToArray(), genBits);   // 100% generative

        byte[] wa = MergeMany(frags.Take(2), out int waBits);
        byte[] wb = MergeMany(frags.Skip(2), out int wbBits);""",
     """        var frags = PlayerConfigEmitter.ReplaceWindowsWithGenerativeBlock(SessionPawn, SessionPc, "TestChar");
        Assert.Equal(4, frags.Count);   // every fragment 100% generative (G5: the probe-input swap is gone)

        byte[] wa = MergeManyGen(frags.Take(2), out int waBits);
        byte[] wb = MergeManyGen(frags.Skip(2), out int wbBits);"""),
    ("""        List<byte[]> bunches = PlayerConfigEmitter.BuildCh3(100, SessionPawn, SessionPc, "TestChar",
            generativeWindowB: true);""",
     """        List<byte[]> bunches = PlayerConfigEmitter.BuildCh3(100, SessionPawn, SessionPc, "TestChar");"""),
    ("""        // the rewrite landed on the single root-carrying fragment (space-padded, r51)
        Assert.True(ContainsBits(all, allBits,
            [(byte)'T', (byte)'e', (byte)'s', (byte)'t', (byte)'C', (byte)'h', (byte)'a', (byte)'r', 0x20, 0x20]),
            "design-name rewrite missing");""",
     """        // G5: the profile name rides the generative wB root chain as the exact FString
        // "TestChar"+NUL (the r51 space-padded design-data rewrite is history)
        Assert.True(ContainsBits(all, allBits,
            [(byte)'T', (byte)'e', (byte)'s', (byte)'t', (byte)'C', (byte)'h', (byte)'a', (byte)'r', 0]),
            "profile-name FString missing");"""),
    ("""    /// <summary>Merge the probe fragments whose ChSeq is in [lo,hi], bit-contiguous over each""",
     """    /// <summary>Merge generative fragments (emitter ConfigFragment + its content) bit-contiguous
    /// over ContentBits (the probe-extraction byte-pad law).</summary>
    private static byte[] MergeManyGen(IEnumerable<(PlayerConfigEmitter.ConfigFragment Frag, byte[] Content)> fragsIn, out int totalBits)
    {
        var frags = [.. fragsIn];
        totalBits = frags.Sum(f => f.Frag.ContentBits);
        byte[] buf = new byte[(totalBits + 7) / 8];
        int dst = 0;
        foreach ((PlayerConfigEmitter.ConfigFragment f, byte[] content) in frags)
        {
            for (int i = 0; i < f.ContentBits; i++)
            {
                if (((content[i >> 3] >> (i & 7)) & 1) != 0) { buf[(dst + i) >> 3] |= (byte)(1 << ((dst + i) & 7)); }
            }
            dst += f.ContentBits;
        }
        return buf;
    }

    /// <summary>Merge the probe fragments whose ChSeq is in [lo,hi], bit-contiguous over each"""),
])
print('targeted rewrites done')
print('G5 TEST ADAPTATION DONE')
