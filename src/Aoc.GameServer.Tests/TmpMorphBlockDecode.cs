using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// E-B (2026-10-12): the SCHEMA-DRIVEN decode of the ch19 component state blocks — iteration 2.
    ///
    /// LAWS (pinned this session):
    ///  - walk-chain command = flat Net-prop index + 1 (components) / + 6 (actor channels).
    ///  - a component state payload = a SEQUENCE of chains: [flag 1b][ord SIP] then
    ///    [value][status SIP] pairs terminating at status 0 (proven: 972 BaseCharInfo
    ///    chain1 = [ord 12][bHideNameplate][s15][bGmNoClip][s0] = 27b of 2868b).
    ///  - bool=1b; i32/u32/f32=32b raw; enums packed to ceil(log2(CCount)); TArray=[i32 count][...].
    ///  - OPEN QUESTION (this iteration): the exact widths of FGuid / FDesignDataObjectId
    ///    values (the 955 CharacterGuid + SharedAppearanceInfoId reads land on garbage
    ///    statuses with raw 128b) — verbose raw windows at every value decide.
    ///
    /// Targets: 955 blk[0] pawn root (332b), blk[1] BaseCharacterInfo (337b),
    /// blk[2] CombatInfo (90b), blk[8] the morph block (26,950b); 972 CharAppearance (649b)
    /// + BaseCharacterInfo (2868b) + OwnerInfo (466b) + Alignment (977b) + CombatInfo (18b).
    /// Deliverable: Debugging/output/morph_block_decode.txt.
    /// </summary>
    public class TmpMorphBlockDecode(ITestOutputHelper output)
    {
        private readonly List<string> _l = new();

        private sealed class Ctx
        {
            public byte[] D = null!;
            public int P;
        }

        private delegate bool VisitFn(Ctx c, int visit);

        [Fact]
        public void Decode()
        {
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fixturePath);
            Assert.NotNull(replay);

            var regions = new List<(int ChSeq, byte[] Content, int Bits)>();
            int pktIndex = 0;
            var reasm = new PartialReassembler(
                region =>
                {
                    if (region.Channel == 19 && region.ContentBits > 0
                        && (pktIndex <= 200 || region.ChSeq is 985 or 986))
                    {
                        regions.Add((region.ChSeq, region.Content, region.ContentBits));
                    }
                },
                filterNonActorChannels: true);
            foreach (ReplayPacket pkt in replay!.Packets)
            {
                if (pkt.BunchBits == 0) { pktIndex++; continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reasm.Feed(chunk, pkt.Raw);
                }
                pktIndex++;
            }
            reasm.AbandonAll();

            _l.Add("=== E-B: schema-driven component-state decode, iteration 2 (2026-10-12) ===");
            _l.Add("payload = SEQUENCE of chains [flag][ord] [value][status]... [status 0]");

            (int _, byte[] c955, int b955) = regions.First(r => r.ChSeq == 955);
            var blocks955 = ReadBlocks(c955, b955, 487);

            Safe(() => Payload(blocks955[0], "955 blk[0] pawn root (332b)", PawnRootValue), "pawn root");
            Safe(() => Payload(Block(blocks955, 0x9DCCA4), "955 BaseCharacterInfo open (337b)", InfoValue), "955 info");
            Safe(() => Payload(Block(blocks955, 0x9DCCA6), "955 CombatInfo open (90b)", CombatValue), "955 combat");
            Safe(() => Payload(Block(blocks955, 0x9DCCB2), "955 Character Appearance THE MORPH BLOCK (26950b)", AppearanceValue), "955 morph");

            // ---- the decisive probes: ASCII string scans + status sweeps ----
            {
                var morph = Block(blocks955, 0x9DCCB2);
                ScanStrings(morph.PayloadBytes!, morph.PayloadBits, "THE MORPH BLOCK (find the 83 FaceMorphWeightMaps names)");
                StatusSweep(morph.PayloadBytes!, 9, 8200, [3, 5, 6], "morph block: offsets where a status SIP could read 3/5/6");
                StatusSweep(morph.PayloadBytes!, 6400, 600, [3, 5, 6], "morph block [6400..7000]: the struct-start neighborhood (chain head hunt)");
                MorphTMapWalk(morph.PayloadBytes!, morph.PayloadBits);
                MorphPairReconstruct(morph.PayloadBytes!, morph.PayloadBits);
                SchemaWalks(morph.PayloadBytes!, morph.PayloadBits);
                Chain1Hunt(morph.PayloadBytes!, morph.PayloadBits);
                SchemaDfs(morph.PayloadBytes!, morph.PayloadBits, 145, 26, "chain1 continuation (re-validate)");
                SchemaDfs(morph.PayloadBytes!, morph.PayloadBits, 388, 18, "chain4 from the ord-18 value");
                WalkerSim(morph.PayloadBytes!, morph.PayloadBits);
                {
                    // Round 11b: the changelist-from-bit-0 sweep. If the chain driver never
                    // runs for this block (a4=0), the WHOLE payload = changelist records
                    // [slot-50 bounded handle (Max=rangeStart+1+count)][slot-51 len][len bits].
                    // The old round-4 sweeps only ever started at chainEnd=217 — never at 0.
                    // A Max that closes the genuine's 26950 bits EXACTLY from bit 0 = the
                    // ground truth for the emitter's record form.
                    byte[] md = morph.PayloadBytes!;
                    int mb = morph.PayloadBits;
                    _l.Add("");
                    _l.Add("--- changelist-from-bit-0 sweep (the Max hunt over the full genuine payload) ---");
                    var closing = new List<(int Max, int Recs)>();
                    for (int max = 2; max <= 1200; max++)
                    {
                        int q = 0; int recs = 0; bool ok = true;
                        while (q < mb)
                        {
                            if (q + 72 > mb) { ok = false; break; }
                            int h = ReadBoundedInt(md, ref q, max);
                            if (q >= mb) { ok = false; break; }
                            int len = SipAt(md, q);
                            if (len < 0) { ok = false; break; }
                            q += SipLen(md, q);
                            if (q + len > mb) { ok = false; break; }
                            recs++;
                            q += len;
                        }
                        if (ok && q == mb) closing.Add((max, recs));
                        if (closing.Count >= 6) break;
                    }
                    foreach ((int max, int recs) in closing)
                    {
                        _l.Add($"  Max={max} CLOSES with {recs} records. First 24 records:");
                        int q = 0, n = 0;
                        while (q < mb && n < 24)
                        {
                            int h = ReadBoundedInt(md, ref q, max);
                            int len = SipAt(md, q);
                            int lp = q + SipLen(md, q);
                            _l.Add($"    rec[{n,2}] handle={h,4} len={len,5} payload@{lp}..{lp + len}");
                            q = lp + len;
                            n++;
                        }
                    }
                    if (closing.Count == 0) _l.Add("  (no Max closes the full payload from bit 0)");
                }
                {
                    // ── the guid-family scan: find every bit position where the 56-bit LE pattern
                    // 00 00 C0 64 4E DE 3F (the 0x003FDE4E64C0xx guid family) occurs; report the
                    // positions + the gaps — the stride reveals the per-instance wire layout.
                    byte[] md = morph.PayloadBytes!;
                    _l.Add("");
                    _l.Add("--- guid-family scan (56-bit pattern 00 00 C0 64 4E DE 3F, all bit offsets) ---");
                    var hits = new List<int>();
                    for (int p = 0; p + 56 <= morph.PayloadBits; p++)
                    {
                        bool ok = true;
                        // LE bytes 0..6 of the u64 0x003FDE4E64C00000 = 00 00 C0 64 4E DE 3F
                        int[] want = { 0x00, 0x00, 0xC0, 0x64, 0x4E, 0xDE, 0x3F };
                        for (int b = 0; b < 7; b++)
                            if ((int)ReadU(md, p + 8 * b, 8) != want[b]) { ok = false; break; }
                        if (ok) hits.Add(p);
                    }
                    _l.Add($"  {hits.Count} hits: {string.Join(", ", hits.Select(h => h.ToString()))}");
                    for (int i = 1; i < hits.Count; i++)
                        _l.Add($"    hit[{i}] @{hits[i]} (prev {hits[i - 1]}, gap {hits[i] - hits[i - 1]}b; tail u8 = 0x{ReadU(md, hits[i] + 56, 8):X2})");
                    _l.Add($"  --- u64 grid from 2380 (step 64b, [2380..3580)) ---");
                    for (int p = 2380; p + 64 <= Math.Min(3580, morph.PayloadBits); p += 64)
                        _l.Add($"    u64@{p} = 0x{ReadU(md, p, 64):X16}   (next-ord-after-64b: sip@{p + 64} = {SipAt(md, p + 64)})");
                }
                {
                    // ── round 9: the mid-block structure probes ──
                    byte[] md = morph.PayloadBytes!;
                    int bits = morph.PayloadBits;
                    _l.Add("");
                    _l.Add("=== ROUND 9: mid-block structure probes ===");
                    // (a) the DesignData guid families: the 9E-42 bigram (0x..5429E.. / 0x..9E42..) at all offsets
                    _l.Add("--- (a) the 9E 42 bigram map (the 0x??5429E / 0x??9E42 guid families) ---");
                    var g2 = new List<(int P, int B4, int B5, int B6, int B7)>();
                    for (int p = 0; p + 64 <= bits; p++)
                    {
                        if ((int)ReadU(md, p, 8) == 0x9E && (int)ReadU(md, p + 8, 8) == 0x42)
                            g2.Add((p, (int)ReadU(md, p + 16, 8), (int)ReadU(md, p + 24, 8), (int)ReadU(md, p + 32, 8), (int)ReadU(md, p + 40, 8)));
                    }
                    foreach ((int p, int b4, int b5, int b6, int b7) in g2.Take(80))
                        _l.Add($"  9E42@{p}: following bytes {b4:X2} {b5:X2} {b6:X2} {b7:X2} (u64 LE from p-40: 0x{ReadU(md, p - 40 >= 0 ? p - 40 : 0, 64):X16})");
                    _l.Add($"  ({g2.Count} total)");
                    // (b) the [u32 count] = 15 scan + the u16 = 15 scan
                    _l.Add("--- (b) count-field scans in [400..8300) ---");
                    for (int p = 400; p + 48 <= Math.Min(8300, bits); p++)
                    {
                        int u32 = unchecked((int)ReadU(md, p, 32));
                        if (u32 == 15) _l.Add($"  u32@{p} = 15   (next: sip@{p + 32} = {SipAt(md, p + 32)}, bytes {HexBytes(md, p + 32, 8)})");
                        int u16 = (int)ReadU(md, p, 16);
                        if (u16 == 15) _l.Add($"  u16@{p} = 15   (next: sip@{p + 16} = {SipAt(md, p + 16)}, bytes {HexBytes(md, p + 16, 8)})");
                        if (u16 == 1 && p > 7000) _l.Add($"  u16@{p} = 1    (next: sip@{p + 16} = {SipAt(md, p + 16)})");
                    }
                    // (c) the chain-header plausibility map: for each position, [flag][ord] (+32 if flag)
                    _l.Add("--- (c) plausible chain headers [flag][ord+32?] in [440..3000) ---");
                    var hdr = new List<(int P, int F, int O, int N)>();
                    for (int p = 440; p + 48 <= Math.Min(3000, bits); p++)
                    {
                        int f = Bit(md, p);
                        int o = SipAt(md, p + 1);
                        int len = SipLen(md, p + 1);
                        int n = 1 + len + (f == 1 ? 32 : 0);
                        if (o is >= 0 and <= 211 && p + n <= bits) hdr.Add((p, f, o, n));
                    }
                    _l.Add($"  {hdr.Count} plausible headers in [440..3000)");
                    _l.Add("  " + string.Join(" ", hdr.Select(h => $"{h.P}(f{h.F}o{h.O})").Take(120)));
                    // (d) the greedy forward chain walk from 460 with ALL ords treated per the v1 table (no-op >43)
                    _l.Add("--- (d) greedy [flag][ord] walk from 460 (all ords, discards applied) ---");
                    int gp = 460, gc = 0;
                    var greedy = new List<string>();
                    while (gp + 48 <= bits && gp < 8300 && gc < 400)
                    {
                        int f = Bit(md, gp);
                        int o = SipAt(md, gp + 1);
                        int len = SipLen(md, gp + 1);
                        greedy.Add($"@{gp}:f{f}o{o}");
                        gp += 1 + len + (f == 1 ? 32 : 0);
                        gc++;
                    }
                    _l.Add($"  greedy walk reached @{gp} after {gc} headers");
                    _l.Add("  " + string.Join(" ", greedy.Take(200)));
                    // (f) the flat-decal grid fit: for S in [900..1200], count how many of the
                    // 15×3 guid offsets (k*424 + {0,168,328}) hold a 5429E/003F-family u64.
                    _l.Add("--- (f) the flat-decal grid fit (S sweep, i64 fields at k*424+{0,168,328}) ---");
                    bool IsFam(byte[] dd, int p) => p >= 0 && p + 64 <= bits
                        && ((int)ReadU(dd, p + 40, 8) == 0x9E || (int)ReadU(dd, p + 40, 8) == 0xE4 || (int)ReadU(dd, p + 40, 8) == 0x3F || (int)ReadU(dd, p + 40, 8) == 0x64 || (int)ReadU(dd, p + 40, 8) == 0xDE || (int)ReadU(dd, p + 40, 8) == 0x4E);
                    // precise family test: the u64's top 3 bytes look like 0x..5429E / the 003FDE pattern
                    bool IsGuid(byte[] dd, int p)
                    {
                        if (p < 0 || p + 64 > bits) return false;
                        ulong v = ReadU(dd, p, 64);
                        return (v >> 40) == 0x00005429E4 || (v >> 40) == 0x00005429E5 || (v >> 40) == 0x00005429E6
                            || (v >> 40) == 0x00005429E7 || (v >> 40) == 0x0000003FDE || (v >> 32) == 0x00003FDE4E;
                    }
                    int bestS = -1, bestC = 0;
                    var fitRows = new List<string>();
                    for (int s = 300; s <= 1300; s += 1)
                    {
                        int c = 0;
                        for (int k = 0; k < 15; k++)
                            foreach (int off in new[] { 0, 168, 328 })
                                if (IsGuid(md, s + k * 424 + off)) c++;
                        if (c >= 4) fitRows.Add($"  S={s}: {c}/45 guid fields");
                        if (c > bestC) { bestC = c; bestS = s; }
                    }
                    _l.AddRange(fitRows.Take(40));
                    _l.Add($"  BEST S={bestS} with {bestC}/45");
                    if (bestS > 0)
                    {
                        for (int k = 0; k < 15; k++)
                        {
                            int g = bestS + k * 424;
                            _l.Add($"  decal[{k,2}] @{g}: Guid=0x{ReadU(md, g, 64):X16} Str(f32le)= {F32(md, g + 64):G6} SU={F32(md, g + 96):G6} SV={F32(md, g + 128):G6} Slot={ReadU(md, g + 160, 8)} Merge=0x{ReadU(md, g + 168, 64):X16} OffU={F32(md, g + 232):G6} OffV={F32(md, g + 264):G6} Ang={F32(md, g + 296):G6} Color=0x{ReadU(md, g + 328, 64):X16} Discol={F32(md, g + 392):G6}");
                        }
                    }
                }
                {
                    byte[] md = morph.PayloadBytes!;
                    _l.Add("");
                    _l.Add("--- count-field hunt (window [8040..8210): all encodings) ---");
                    for (int off = 8040; off < 8210; off++)
                    {
                        int u32 = unchecked((int)ReadU(md, off, 32));
                        if (u32 is 83 or 42 or 41 or 84 or 13) _l.Add($"  u32@{off} = {u32}");
                        int sip = SipAt(md, off);
                        if (sip is 83 or 42 or 84 or 13) _l.Add($"  varint@{off} = {sip} ({SipLen(md, off)}b)");
                    }
                    _l.Add("--- ord-4 value decomposition (the 128-bit region [9..137)) ---");
                    for (int off = 9; off < 137; off += 8)
                    {
                        _l.Add($"  u32@{off} = 0x{ReadU(md, off, 32):X8} ({unchecked((int)ReadU(md, off, 32))})  f32@{off} = {F32(md, off)}");
                    }
                    _l.Add("--- pre-map region probe (the array-chain model) ---");
                    _l.Add($"  SipAt(137) = {SipAt(md, 137)} (the status after the ord-4 128b value; expect 26)");
                    _l.Add($"  u16@145 = {ReadU(md, 145, 16)}  u16@161 = {ReadU(md, 161, 16)}");
                    _l.Add($"  bits[145..425]: {Bits(md, 145, 280)}");
                    _l.Add("--- count-field probes + the struct tail ---");
                    // probe the pre-map layout: GRC candidates + count hunts near the map
                    _l.Add("  --- pre-map probes ---");
                    _l.Add($"  bits[8150..8210]: {Bits(md, 8150, 60)}");
                    for (int off = 8150; off <= 8192; off++)
                    {
                        int g = (int)ReadU(md, off, 1), r = (int)ReadU(md, off + 1, 4), cl2 = (int)ReadU(md, off + 5, 5);
                        if (r <= 8 && cl2 <= 20) _l.Add($"  GRC@{off}: Gender={g} Race={r} Class={cl2}");
                    }
                    for (int off = 7600; off < 8186; off++)
                    {
                        int u32 = unchecked((int)ReadU(md, off, 32));
                        if (u32 is 15 or 1 or 0 or 13 or 14 or 16) _l.Add($"  u32@{off} = {u32}");
                        int sip = SipAt(md, off);
                        if (sip is 15 or 14 or 16 or 13) _l.Add($"  varint@{off} = {sip}");
                    }
                    _l.Add("--- count-field probes (dup) ---");
                    // THE CANDIDATE DECODE: S=168, decals=15, blends=1 (arithmetic-exact).
                    try
                    {
                        int s = 168, q = s;
                        _l.Add($"  === THE STRUCT DECODE (S=168) ===");
                        _l.Add($"    PresetGuid        = 0x{unchecked((long)ReadU(md, q, 64)):X16}"); q += 64;
                        _l.Add($"    RandomSeed        = {unchecked((int)ReadU(md, q, 32))}"); q += 32;
                        _l.Add($"    SkinColorHue      = {F32(md, q)}"); q += 32;
                        _l.Add($"    SkinPigmentation  = {F32(md, q)}"); q += 32;
                        _l.Add($"    NormalDetail01    = {F32(md, q)}"); q += 32;
                        _l.Add($"    NormalDetail02    = {F32(md, q)}"); q += 32;
                        _l.Add($"    SkinSet           = {unchecked((int)ReadU(md, q, 32))}"); q += 32;
                        string[] idNames = { "EyeColor", "EyeShape", "ScleraShape", "Eyebrows", "HeadHair", "HairRootColor", "HairTipColor" };
                        for (int i = 0; i < 7; i++) { _l.Add($"    {idNames[i],-14} = 0x{unchecked((long)ReadU(md, q, 64)):X16}"); q += 64; }
                        _l.Add($"    HairLength/Contrast/Gradient = {F32(md, q)} / {F32(md, q + 32)} / {F32(md, q + 64)}"); q += 96;
                        string[] fh = { "FacialHairLip", "FacialHairChin", "FacialHairCheek" };
                        for (int i = 0; i < 3; i++) { _l.Add($"    {fh[i],-14} = 0x{unchecked((long)ReadU(md, q, 64)):X16}"); q += 64; }
                        _l.Add($"    FhLip/Chin/CheekLen = {F32(md, q)} / {F32(md, q + 32)} / {F32(md, q + 64)}"); q += 96;
                        _l.Add($"    EyelashLength     = {F32(md, q)}"); q += 32;
                        _l.Add($"    FhRootColor       = 0x{unchecked((long)ReadU(md, q, 64)):X16}"); q += 64;
                        _l.Add($"    FhTipColor        = 0x{unchecked((long)ReadU(md, q, 64)):X16}"); q += 64;
                        _l.Add($"    FhContrast/Gradient = {F32(md, q)} / {F32(md, q + 32)}"); q += 64;
                        _l.Add($"    NailColor         = 0x{unchecked((long)ReadU(md, q, 64)):X16}"); q += 64;
                        _l.Add($"    NailOpacity       = {F32(md, q)}"); q += 32;
                        _l.Add($"    (scalars end @{q}, expect 1576)");
                        int dd2 = unchecked((int)ReadU(md, q, 32)); q += 32;
                        _l.Add($"    DecalData count   = {dd2} (expect 15)");
                        for (int i = 0; i < dd2; i++)
                        {
                            _l.Add($"      decal[{i}]: Guid=0x{unchecked((long)ReadU(md, q, 64)):X16} Str={F32(md, q + 64)} SU={F32(md, q + 96)} SV={F32(md, q + 128)} Slot={ReadU(md, q + 160, 8)} MergeBase=0x{unchecked((long)ReadU(md, q + 168, 64)):X16} OffU={F32(md, q + 232)} OffV={F32(md, q + 264)} Angle={F32(md, q + 296)} Color=0x{unchecked((long)ReadU(md, q + 328, 64)):X16} Discol={F32(md, q + 392)}");
                            q += 424;
                        }
                        int dbg2 = unchecked((int)ReadU(md, q, 32)); q += 32;
                        _l.Add($"    DecalBlendGroups count = {dbg2} (expect 1)");
                        for (int i = 0; i < dbg2; i++)
                        {
                            _l.Add($"      blend[{i}]: Decal=0x{unchecked((long)ReadU(md, q, 64)):X16} Color=0x{unchecked((long)ReadU(md, q + 64, 64)):X16} Intensity={F32(md, q + 128)}");
                            q += 160;
                        }
                        _l.Add($"    (pre-GRC @{q}, expect 8160)");
                        _l.Add($"    Gender = {ReadU(md, q, 1)}  Race = {ReadU(md, q + 1, 4)}  Class = {ReadU(md, q + 5, 5)}"); q += 10;
                        int cnt = SipAt(md, q); int cl = SipLen(md, q); q += cl;
                        _l.Add($"    FaceMorphWeightMaps count = {cnt} ({cl}b varint, expect 83) -> pairs @{q}");
                        _l.Add($"    gap-to-8204 = {8204 - q} bits: {Bits(md, q, 8204 - q)}");
                        // walk all 83 pairs with the pinned grammar
                        int pq = 8204;
                        for (int i = 0; i < cnt; i++)
                        {
                            int len = unchecked((int)ReadU(md, pq, 32)); pq += 32;
                            var nm = new System.Text.StringBuilder();
                            for (int c2 = 0; c2 < len - 1; c2++) nm.Append((char)ReadU(md, pq + 8 * c2, 8));
                            int ve = pq + 8 * (len - 1);
                            int u8 = (int)ReadU(md, ve, 8);
                            int number = unchecked((int)ReadU(md, ve + 8, 32));
                            float w = F32(md, ve + 40);
                            int pad = Bit(md, ve + 72);
                            if (i < 12 || i >= cnt - 4)
                                _l.Add($"      morph[{i,2}] '{nm}' num={number} weight={w} pad={pad}");
                            pq = ve + 73;
                        }
                        _l.Add($"    (pairs end @{pq}; payload {morph.PayloadBits}; residual {morph.PayloadBits - pq}: {Bits(md, pq, Math.Max(0, morph.PayloadBits - pq))})");
                    }
                    catch (Exception ex) { _l.Add($"    S=168 decode failed: {ex.GetType().Name}: {ex.Message}"); }
                    foreach (int off in new[] { 8108, 8140, 8164, 8172 })
                    {
                        _l.Add($"  u32@{off} = {unchecked((int)ReadU(md, off, 32))} (0x{ReadU(md, off, 32):X8})");
                    }
                    _l.Add($"  bits[8100..8230]: {Bits(md, 8100, 130)}");
                    _l.Add($"  bits[26718..26950] (the last pair): {Bits(md, 26718, 232)}");
                    // the head-40 of every pair as [u8@0][u32@8]:
                    _l.Add("  pair heads (u8@[0..8) | u32@[8..40)):");
                    int p2 = 8204;
                    for (int i = 0; i < 83; i++)
                    {
                        int len = unchecked((int)ReadU(md, p2, 32));
                        int nameEnd = p2 + 32 + 8 * (len - 1);
                        _l.Add($"    pair[{i,2}] '{new string(Enumerable.Range(0, len - 1).Select(k => (char)ReadU(md, p2 + 32 + 8 * k, 8)).ToArray())}' head: u8={ReadU(md, nameEnd, 8)} u32@+8=0x{ReadU(md, nameEnd + 8, 32):X8} f32@+40={F32(md, nameEnd + 40)} tail1={Bit(md, nameEnd + 72)}");
                        p2 = nameEnd + 73;
                    }
                    _l.Add($"  after 83 pairs @{p2} (payload {morph.PayloadBits}, residual {morph.PayloadBits - p2})");
                    _l.Add($"  residual bits: {Bits(md, p2, morph.PayloadBits - p2)}");
                }
            }
            {
                var info = Block(blocks955, 0x9DCCA4);
                ScanStrings(info.PayloadBytes!, info.PayloadBits, "955 BaseCharacterInfo (the player name should appear)");
                // the name 'RandomChar' len-field sits @169: pin the [s 5] boundary before it.
                NameBoundarySweep(info.PayloadBytes!, 120, 60, "955 info: [s5] candidates before the name@169");
                _l.Add("");
                _l.Add($"  955 info tail raw [120..337): {Bits(info.PayloadBytes!, 120, 217)}");
            }
            if (regions.FirstOrDefault(r => r.ChSeq == 972) is { } r972b)
            {
                var blocks972b = ReadBlocks(r972b.Content, r972b.Bits,
                    PartialReassembler.StripExportSection(r972b.Content, 0, r972b.Bits, (_, _) => { }, 19));
                var info2 = Block(blocks972b, 0x9DCCA4);
                ScanStrings(info2.PayloadBytes!, info2.PayloadBits, "972 BaseCharacterInfo delta residual (strings = changelist content?)");
                StatusSweep(info2.PayloadBytes!, 36, 400, [5, 12, 15, 17], "972 info residual: status candidates");
            }

            if (regions.FirstOrDefault(r => r.ChSeq == 972) is { } r972)
            {
                var blocks972 = ReadBlocks(r972.Content, r972.Bits,
                    PartialReassembler.StripExportSection(r972.Content, 0, r972.Bits, (_, _) => { }, 19));
                Safe(() => Payload(Block(blocks972, 0x9DCCB2), "972 Character Appearance delta (649b)", AppearanceValue), "972 appearance");
                Safe(() => Payload(Block(blocks972, 0x9DCCA4), "972 BaseCharacterInfo delta (2868b)", InfoValue), "972 info");
                Safe(() => Payload(Block(blocks972, 0x9DCCA8), "972 OwnerInfo (466b)", OwnerInfoValue), "972 ownerinfo");
                Safe(() => Payload(Block(blocks972, 0x9DCCB8), "972 AlignmentComponent (977b)", AlignmentValue), "972 alignment");
                Safe(() => Payload(Block(blocks972, 0x9DCCA6), "972 CombatInfo delta (18b)", CombatValue), "972 combat");
                Safe(() => Payload(Block(blocks972, 0x9DCCB4), "972 ResourceStorage (22b)", ResourceValue), "972 resource");
            }

            string outPath = RepoPath("Debugging/output/morph_block_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllText(outPath, string.Join(Environment.NewLine, _l) + Environment.NewLine);
            output.WriteLine($"wrote {outPath} ({_l.Count} lines)");
        }

        // =================== the IDA-grammar engine (2026-10-12 IDA dig) ===================
        // sub_44E4A40 (driver): [1b flag][slot-51 ord][if flag: skip 32b] then the walker.
        // sub_44E6570 (walker): per visited cmd [value via FProperty vtable+200] then
        //   [slot-51 status][if flag: skip 32b]; statuses = VISIT-COUNTS along the cmd
        //   linked-list; status 0 = the terminator (walk skips the rest and succeeds).
        // sub_3F2F820: ONE driver chain per block payload, then the changelist:
        // sub_3F2DC60 (ReadPropertyChangeHeader): [slot-50 handle (bounded, W bits)]
        //   [slot-51 NumPayloadBits (chunked varint)][NumPayloadBits payload] until AtEnd.

        /// <summary>E-B round 6 (2026-10-12): the FULL schema walk of the morph block —
        /// the int64-width A/B verdict. The block = [chain][changelist]; the chain visits
        /// only CHANGED members (every status = the NEXT visit target, forward jumps legal).
        /// Member table = FCharacterCustomizationSaveData (SDK, offset order) at visits 6..42;
        /// ord 4 = SharedAppearanceInfoId = the FDesignDataObjectId leaf {i64 Guid, i64 TypeId}
        /// (Name not net-serialized); ord 43 = bForceHideHeldItems. Enum widths = ceil(log2(CCount)):
        /// Gender 2→1b, Race 9→4b, Class 29→5b, BodySections 21→5b. The variant whose chain
        /// walks sane members, reaches the FaceMorphWeightMaps count == 83, and whose changelist
        /// then closes at the payload end is the wire truth.</summary>
        private void SchemaWalks(byte[] md, int bits)
        {
            // (name, type, width): i64 width 0 = the A/B variant; -1 = special (arr/map).
            (string Name, string Ty, int W)[] members =
            {
                ("PresetGuid", "i64", 0), ("RandomSeed", "i32", 32), ("SkinColorHue", "f32", 32),
                ("SkinColorPigmentation", "f32", 32), ("NormalDetailStrength01", "f32", 32),
                ("NormalDetailStrength02", "f32", 32), ("SkinSet", "i32", 32),
                ("EyeColor", "i64", 0), ("EyeShape", "i64", 0), ("ScleraShape", "i64", 0),
                ("Eyebrows", "i64", 0), ("HeadHair", "i64", 0), ("HeadHairRootColor", "i64", 0),
                ("HeadHairTipColor", "i64", 0), ("HeadHairLength", "f32", 32),
                ("HeadHairContrast", "f32", 32), ("HeadHairGradient", "f32", 32),
                ("FacialHairLip", "i64", 0), ("FacialHairChin", "i64", 0), ("FacialHairCheek", "i64", 0),
                ("FacialHairLipLength", "f32", 32), ("FacialHairChinLength", "f32", 32),
                ("FacialHairCheekLength", "f32", 32), ("EyelashLength", "f32", 32),
                ("FacialHairRootColor", "i64", 0), ("FacialHairTipColor", "i64", 0),
                ("FacialHairContrast", "f32", 32), ("FacialHairGradient", "f32", 32),
                ("NailColor", "i64", 0), ("NailOpacity", "f32", 32),
                ("DecalData", "arr", -1), ("DecalBlendGroups", "arr", -1),
                ("Gender", "enum", 1), ("Race", "enum", 4), ("Class", "enum", 5),
                ("FaceMorphWeightMaps", "mapFNameF32", -1), ("SectionsValues", "mapEnumFVector", -1),
            };

            foreach (int i64w in new[] { 64, 32 })
            {
                _l.Add("");
                _l.Add($"=== SCHEMA WALK of the morph block (int64 = {i64w}b) ===");
                int p = 0, chain = 0;
                bool bad = false;
                while (p < bits && !bad && chain < 500)
                {
                    chain++;
                    int st = p;
                    int flag = (int)ReadU(md, p, 1); p++;
                    int ord = ReadSip(md, ref p);
                    if (flag == 1) p += 32;
                    _l.Add($"chain[{chain}] @{st}: flag={flag} ord={ord}{(flag == 1 ? " (+32b discarded)" : "")}");
                    int target = ord, guard = 0;
                    int chainEnd = -1;
                    while (!bad)
                    {
                        if (target == 0)
                        {
                            chainEnd = p;
                            _l.Add($"  chain[{chain}] ends @{p} (status 0; residual {bits - p}b)");
                            break;
                        }
                        if (++guard > 4000) { _l.Add($"  guard hit @{p}"); bad = true; break; }
                        int q = p;
                        bool skipStatus = false;
                        if (target == 4)
                        {
                            var sb = new StringBuilder();
                            for (int i = 0; i < 2 * i64w / 8; i++) sb.Append($"{ReadU(md, q + 8 * i, 8):X2} ");
                            ulong g = ReadU(md, p, i64w); p += i64w;
                            ulong t = ReadU(md, p, i64w); p += i64w;
                            _l.Add($"  v4 @{q}: SharedAppearanceInfoId bytes=[{sb}] Guid=0x{g:X16} TypeId=0x{t:X16}");
                        }
                        else if (target is 1 or 2)
                        {
                            _l.Add($"  v{target} @{q}: {(target == 1 ? "bReplicates" : "bIsActive")} = {ReadU(md, p, 1)}");
                            p += 1;
                        }
                        else if (target is 3 or 36 or 37)
                        {
                            // Array PARENT (walker sub_44E6570 parent path): [raw u16 count]
                            // [sub_44E0900][slot-51 status]; status != 0 -> the element recursion
                            // (the element bits follow as [value][status] steps with 64..187 visits).
                            int cnt = (int)ReadU(md, p, 16); p += 16;
                            int sp2 = p;
                            int st2 = ReadSip(md, ref p);
                            _l.Add($"  v{target} @{q}: {(target == 3 ? "AppearanceIDs" : target == 36 ? "DecalData" : "DecalBlendGroups")} PARENT [u16 count={cnt}][status {st2} [{sp2}..{p})]");
                            if (st2 == 0) { _l.Add($"    (parent done; chain ends @{p})"); chainEnd = p; break; }
                            target = st2;
                            continue;
                        }
                        else if (target == 5)
                        {
                            _l.Add($"  v5 @{q}: CharacterCustomization PARENT (no wire read)");
                        }
                        else if (target >= 6 && target <= 42)
                        {
                            var (name, ty, w) = members[target - 6];
                            if (ty == "i64")
                            {
                                var sb = new StringBuilder();
                                for (int i = 0; i < i64w / 8; i++) sb.Append($"{ReadU(md, q + 8 * i, 8):X2} ");
                                ulong v = ReadU(md, p, i64w); p += i64w;
                                _l.Add($"  v{target} @{q}: {name} (i64) bytes=[{sb}] LE=0x{v:X16}");
                            }
                            else if (ty == "f32")
                            {
                                // IDA (2026-10-12): FFloatProperty thunk (0x16100C0) -> adapter slot 42
                                // = sub_14F4730 = the EIGHT-BYTE reader -> floats are 64 raw bits on the wire.
                                var sb = new StringBuilder();
                                for (int i = 0; i < 8; i++) sb.Append($"{ReadU(md, q + 8 * i, 8):X2} ");
                                _l.Add($"  v{target} @{q}: {name} (f32 as 8B) bytes=[{sb}] f64={F64(md, q)} lo-f32={F32(md, q)} hi-f32={F32(md, q + 32)}");
                                p += 64;
                            }
                            else if (ty == "i32") { _l.Add($"  v{target} @{q}: {name} (i32) = {(int)ReadU(md, p, 32)}"); p += 32; }
                            else if (ty == "enum") { _l.Add($"  v{target} @{q}: {name} ({w}b enum) = {ReadU(md, p, w)}"); p += w; }
                            else if (ty == "arr")
                            {
                                // Array PARENT form (see the target 3/36/37 handler).
                                int cnt = (int)ReadU(md, p, 16); p += 16;
                                int sp2 = p;
                                int st2 = ReadSip(md, ref p);
                                _l.Add($"  v{target} @{q}: {name} (arr) PARENT [u16 count={cnt}][status {st2} [{sp2}..{p})]");
                                if (st2 == 0) { _l.Add($"    (parent done; chain ends @{p})"); chainEnd = p; break; }
                                target = st2;
                                skipStatus = true;
                            }
                            else if (ty == "mapFNameF32")
                            {
                                int cs = p;
                                int mc = ReadSip(md, ref p);
                                _l.Add($"  v{target} @{q}: {name} MAP count={mc} (count SIP [{cs}..{p}))" + (mc == 83 ? "  <<< THE 83 ANCHOR" : ""));
                                int pq = p, walked = 0;
                                while (walked < mc && pq + 96 <= bits)
                                {
                                    int cs2 = pq;
                                    int cnt = (int)ReadU(md, pq, 32); pq += 32;
                                    if (cnt <= 0 || cnt > 64) { _l.Add($"    pair[{walked}] bogus FString count {cnt} @{cs2} — stopping"); break; }
                                    var nm = new StringBuilder();
                                    for (int i = 0; i < cnt - 1; i++) { nm.Append((char)ReadU(md, pq, 8)); pq += 8; }
                                    pq += 8;                                        // the NUL
                                    int num = (int)ReadU(md, pq, 32); pq += 32;     // FName Number
                                    float wgt = F32(md, pq); pq += 32;
                                    pq += 1;                                        // 1-bit zero pad
                                    _l.Add($"    pair[{walked}] = {nm}#{num} = {wgt}");
                                    walked++;
                                }
                                p = pq;
                                _l.Add($"    ({walked}/{mc} pairs walked -> @{p})");
                            }
                            else if (ty == "mapEnumFVector")
                            {
                                int cs = p;
                                int sc = ReadSip(md, ref p);
                                _l.Add($"  v{target} @{q}: {name} MAP count={sc} (count SIP [{cs}..{p}))");
                                for (int i = 0; i < sc && p + 197 <= bits; i++)
                                {
                                    int sec = (int)ReadU(md, p, 5); p += 5;
                                    double x = F64(md, p); p += 64;
                                    double y = F64(md, p); p += 64;
                                    double z = F64(md, p); p += 64;
                                    _l.Add($"    section {sec} = ({x}, {y}, {z})");
                                }
                            }
                        }
                        else if (target == 43)
                        {
                            _l.Add($"  v43 @{q}: bForceHideHeldItems = {ReadU(md, p, 1)}");
                            p += 1;
                        }
                        else if (target is >= 64 and <= 187)
                        {
                            // ELEMENT-range visit (the "high commands"): a leaf read whose width
                            // is unknown a priori. Probe candidate widths and keep the FIRST one
                            // whose following slot-51 SIP is a valid next target.
                            var sb = new StringBuilder();
                            for (int i = 0; i < 12; i++) sb.Append($"{ReadU(md, q + 8 * i, 8):X2} ");
                            _l.Add($"  v{target} @{q}: ELEMENT visit; bytes=[{sb}]");
                            int bestW = -1;
                            foreach (int w in new[] { 64, 128, 32, 48, 96, 16, 24, 40, 56, 72, 80, 112, 144, 160, 192, 224, 256 })
                            {
                                if (q + w + 48 > bits) continue;
                                int st2 = SipAt(md, q + w);
                                bool valid = st2 == 0 || (st2 > target && st2 <= 187) || (st2 >= 1 && st2 <= 43);
                                if (valid)
                                {
                                    _l.Add($"    w={w}: u=0x{ReadU(md, q, Math.Min(w, 64)):X} -> status {st2}");
                                    if (bestW < 0) bestW = w;
                                }
                            }
                            if (bestW < 0) { _l.Add("    (no width yields a valid status — parked)"); bad = true; }
                            else { p = q + bestW; _l.Add($"    -> chose w={bestW}"); }
                        }
                        else
                        {
                            _l.Add($"  v{target} @{q}: UNKNOWN VISIT (outside 1..43/64..187) — parked");
                            bad = true;
                            break;
                        }
                        if (bad) break;
                        if (skipStatus) { skipStatus = false; continue; }
                        int sp = p;
                        int status = ReadSip(md, ref p);
                        _l.Add($"    -> status {status} [{sp}..{p})");
                        target = status;
                    }
                    if (bad || chainEnd < 0) break;

                    // after chain 1: the CHANGE LIST [slot-50 handle][slot-51 len][bits] until AtEnd.
                    // Sweep the Max and require EXACT closure at the payload end.
                    if (chain == 1)
                    {
                        var closing = new List<(int Max, List<(int H, int L, int Ps)> Es)>();
                        for (int max = 2; max <= 2048 && closing.Count < 3; max++)
                        {
                            int cp = chainEnd;
                            var entries = new List<(int H, int L, int Ps)>();
                            bool ok = true;
                            while (cp < bits)
                            {
                                if (cp + 72 > bits + 8) { ok = false; break; }
                                int h = ReadBoundedInt(md, ref cp, max);
                                if (cp + 40 > bits) { ok = false; break; }
                                int len = SipAt(md, cp);
                                cp += SipLen(md, cp);
                                if (len < 0 || cp + len > bits) { ok = false; break; }
                                entries.Add((h, len, cp));
                                cp += len;
                            }
                            if (ok && cp == bits) closing.Add((max, entries));
                        }
                        if (closing.Count > 0)
                        {
                            foreach ((int max, var entries) in closing)
                            {
                                _l.Add($"  CHANGELIST after chain 1 closes at Max={max}: {entries.Count} entries");
                                foreach ((int h, int len, int ps) in entries.Take(12))
                                    _l.Add($"    handle={h} len={len} payload@{ps}..{ps + len}");
                                if (entries.Count > 12) _l.Add($"    ... +{entries.Count - 12} more");
                            }
                        }
                        else _l.Add($"  changelist: NO Max closes the residual [{chainEnd}..{bits}) exactly");
                    }
                }
                if (bad) _l.Add($"  WALK ABORTED (variant int64={i64w}b is WRONG if the 64b variant closes)");
            }
        }

        /// <summary>Chain-1 continuation hunt: the walk after status-26 @137.
        /// The per-member value widths/flag-bits are unknown; the statuses must be
        /// forward member visits (27..43) or 0 (chain end) or 36..41 (container members,
        /// where the chain likely hands over to the changelist). Sweep value-end
        /// positions q and greedily chain the plausible ones (depth <= 14).</summary>
        private void Chain1Hunt(byte[] md, int bits) => Chain1HuntAt(md, bits, 145, 26, "chain1");

        private void Chain1HuntAt(byte[] md, int bits, int start, int last, string tag)
        {
            _l.Add("");
            _l.Add($"--- CONTINUATION HUNT '{tag}' (from @{start}, last={last}) ---");
            _l.Add($"  raw bytes [{start}..{start + 40 * 8}): {HexBytes(md, start, 40)}");

            bool SaneStatus(int st, int cur) => st == 0 || (st > cur && st <= 187);
            string ValDesc(int from, int w)
            {
                if (w == 32) return $"f32={F32(md, from):G6} i32={(int)ReadU(md, from, 32)}";
                if (w == 64) return $"i64LE=0x{ReadU(md, from, 64):X16}";
                if (w == 1) return $"bit={ReadU(md, from, 1)}";
                if (w > 0 && w <= 48) return $"u{w}=0x{ReadU(md, from, w):X}";
                return $"{w}b";
            }

            // greedy DFS: state = (pos, lastStatus); step = read a value of width w then a status SIP.
            var results = new List<string>();
            var seen = new HashSet<(int, int)>();
            int reported = 0;
            void Dfs(int pos, int last, int depth, List<string> path)
            {
                if (depth > 22 || reported > 90) return;
                for (int w = 1; w <= 128 && pos + w + 48 <= bits; w++)
                {
                    int q = pos + w;
                    int st = SipAt(md, q);
                    if (!SaneStatus(st, last)) continue;
                    int sl = SipLen(md, q);
                    var seg = $"[{pos}..{q})={ValDesc(pos, w)} s{st}@{q}";
                    var np = new List<string>(path) { seg };
                    if (st == 0 || st is >= 36 and <= 41)
                    {
                        // terminal: chain end (0) or a container member (the changelist handover).
                        results.Add($"depth={np.Count} end@{q + sl}: {string.Join(" | ", np)}");
                        reported++;
                        continue;
                    }
                    if (seen.Add((q + sl, st)))
                        Dfs(q + sl, st, depth + 1, np);
                }
            }
            Dfs(start, last, 0, new List<string>());
            foreach (var r in results.Take(60)) _l.Add("  " + r);
            if (results.Count > 60) _l.Add($"  ... +{results.Count - 60} more paths");
            if (results.Count == 0) _l.Add("  NO path found with statuses in [27..43]/0 — the widths are not plain raw.");

            // changelist close check from every plausible chain-1 end (the terminals above).
            _l.Add("  --- changelist Max-sweep from plausible chain-1 ends ---");
            var ends = results.Select(r => int.Parse(r.Split("end@")[1].Split(':')[0])).Where(e => e >= start && e < bits).Distinct().OrderBy(x => x).Take(24).ToList();
            _l.Add($"  ends: {string.Join(",", ends)}");
            foreach (int ce in ends)
            {
                try
                {
                var closing = new List<int>();
                for (int max = 2; max <= 2048 && closing.Count < 2; max++)
                {
                    int p = ce;
                    bool ok = true;
                    int n = 0;
                    while (p < bits)
                    {
                        if (p + 72 > bits + 8) { ok = false; break; }
                        int h = ReadBoundedInt(md, ref p, max);
                        if (p + 40 > bits) { ok = false; break; }
                        int len = SipAt(md, p);
                        p += SipLen(md, p);
                        if (len < 0 || p + len > bits) { ok = false; break; }
                        p += len;
                        n++;
                    }
                    if (ok && p == bits) closing.Add(max);
                }
                if (closing.Count > 0)
                    _l.Add($"    chainEnd={ce}: changelist CLOSES at Max={string.Join(",", closing.Take(3))}");
                }
                catch (Exception ex) { _l.Add($"    chainEnd={ce}: sweep threw {ex.GetType().Name}"); }
            }
        }

        private static string HexBytes(byte[] md, int fromBit, int nBytes)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < nBytes; i++) sb.Append($"{ReadU(md, fromBit + 8 * i, 8):X2} ");
            return sb.ToString();
        }

        /// <summary>Schema-aware DFS: walks [value][status] steps using the TYPE-determined
        /// widths (bool 1b, i32 32b, i64/f32 64b, enum ceil(log2(CCount)), ord-4 struct 128b;
        /// element visits probed over candidate widths; array parents [u16 count][status]).
        /// A chain end (status 0) is only STRONG if the NEXT chain header [flag][ord] reads
        /// a valid ord (0..187) — the chain-sequence law as the validator.</summary>
        private void SchemaDfs(byte[] md, int bits, int start, int last, string tag)
        {
            _l.Add("");
            _l.Add($"--- SCHEMA DFS '{tag}' from @{start} (last visit {last}) ---");
            var strong = new List<string>();
            var seen = new HashSet<(int, int)>();
            List<string> bestPath = new();
            int bestPos = -1;

            (int Ord, int Pos) Header(int he)
            {
                int ord = SipAt(md, he + 1);
                return (ord, he + 1 + SipLen(md, he + 1));
            }

            // the FaceMorphWeightMaps extent: [SIP count][count x ([i32 cnt][chars+NUL][i32 num][f32][1 pad])]
            int MapFNameExt(int pos, out int cnt, out string sample)
            {
                cnt = SipAt(md, pos);
                int p = pos + SipLen(md, pos), q = p;
                int shown = 0;
                var sb = new StringBuilder();
                for (int i = 0; i < cnt && q + 96 <= bits; i++)
                {
                    int c = (int)ReadU(md, q, 32); q += 32;
                    if (c <= 0 || c > 64) { cnt = -1; break; }
                    if (shown < 3) { for (int k = 0; k < Math.Min(c - 1, 8); k++) sb.Append((char)ReadU(md, q + 8 * k, 8)); if (shown < 2) sb.Append('|'); }
                    q += 8 * c;                       // chars incl NUL
                    q += 32;                          // FName Number
                    q += 32;                          // f32 weight
                    q += 1;                           // zero pad
                    shown++;
                }
                sample = sb.ToString();
                return cnt > 0 ? q : -1;
            }

            // the SectionsValues extent: [SIP count][count x ([5b enum][3 x 64b f64])]
            int MapVecExt(int pos, out int cnt)
            {
                cnt = SipAt(md, pos);
                int p = pos + SipLen(md, pos);
                for (int i = 0; i < cnt && p + 197 <= bits; i++) p += 5 + 192;
                return cnt >= 0 && p <= bits ? p : -1;
            }

            void Step(int pos, int target, int depth, List<string> path)
            {
                if (depth > 320 || strong.Count > 24) return;
                int[] widths;
                string vdesc;
                bool isParent = false, isMapF = false, isMapV = false;
                if (target == 4) { widths = new[] { 128 }; vdesc = "SharedAppearanceInfoId"; }
                else if (target is 1 or 2 or 43) { widths = new[] { 1 }; vdesc = target == 43 ? "bForceHideHeldItems" : (target == 1 ? "bReplicates" : "bIsActive"); }
                else if (target is 3 or 36 or 37) { widths = new[] { -1 }; vdesc = target == 3 ? "AppearanceIDs" : (target == 36 ? "DecalData" : "DecalBlendGroups"); isParent = true; }
                else if (target >= 6 && target <= 42)
                {
                    var (name, ty, w) = MorphMembers[target - 6];
                    vdesc = name;
                    if (ty == "i64" || ty == "f32") widths = new[] { 64 };
                    else if (ty == "i32") widths = new[] { 32 };
                    else if (ty == "enum") widths = new[] { w };
                    else if (ty == "arr") { widths = new[] { -1 }; isParent = true; }
                    else if (ty == "mapFNameF32") { widths = new[] { -3 }; isMapF = true; }
                    else { widths = new[] { -3 }; isMapV = true; }
                }
                else if (target >= 64 && target <= 187) { widths = new[] { 64, 128, 192, 32, 48, 96, 160, 224, 256 }; vdesc = "ELEMENT"; }
                else return;

                foreach (int w in widths)
                {
                    int q, st, sl;
                    string val;
                    if (isMapF || isMapV)
                    {
                        int cnt; int ext;
                        if (isMapF) { ext = MapFNameExt(pos, out cnt, out string s2); val = $"MAP83 cnt={cnt} [{s2}]"; }
                        else { ext = MapVecExt(pos, out cnt); val = $"MAPVEC cnt={cnt}"; }
                        if (ext < 0) continue;
                        q = ext; st = SipAt(md, q); sl = SipLen(md, q);
                    }
                    else if (isParent)
                    {
                        q = pos + 16;
                        int cnt = (int)ReadU(md, pos, 16);
                        st = SipAt(md, q);
                        sl = SipLen(md, q);
                        val = $"u16cnt={cnt}";
                        vdesc += $" PARENT";
                    }
                    else
                    {
                        q = pos + w;
                        st = SipAt(md, q);
                        sl = SipLen(md, q);
                        val = w switch
                        {
                            1 => $"bit={ReadU(md, pos, 1)}",
                            32 => $"u32=0x{ReadU(md, pos, 32):X8}",
                            64 => $"u64=0x{ReadU(md, pos, 64):X16}",
                            128 => $"b={HexBytes(md, pos, 16)}",
                            _ => $"{w}b:0x{ReadU(md, pos, Math.Min(w, 64)):X}"
                        };
                    }
                    bool fwd = (st > target && st <= 187) || (st > last && st >= 1 && st <= 43);
                    if (st != 0 && !fwd) continue;
                    var seg = $"v{target}[{pos}..{q})={vdesc}:{val} s{st}";
                    var np = new List<string>(path) { seg };
                    if (q > bestPos) { bestPos = q; bestPath = np; }
                    if (st == 0)
                    {
                        // chain end: validate + CONTINUE into the next chain.
                        int he = q + sl;
                        if (he + 80 > bits) { strong.Add($"END-OF-BLOCK @{he}: {string.Join(" | ", np)}"); continue; }
                        var (nord, npos) = Header(he);
                        if (nord == 0)
                        {
                            if (npos + 80 > bits) { strong.Add($"END @{he} (ord0 tail): {string.Join(" | ", np)}"); continue; }
                            var (no2, np2) = Header(npos);
                            if (no2 < 1 || no2 > 187) continue;
                            np.Add($"CHAIN@{he} ord0-> ord {no2}@{npos}");
                            Step(np2, no2, depth + 1, np);
                        }
                        else if (nord >= 1 && nord <= 187)
                        {
                            np.Add($"CHAIN@{he} ord {nord}");
                            Step(npos, nord, depth + 1, np);
                        }
                        continue;
                    }
                    if (!seen.Add((q + sl, st))) continue;
                    Step(q + sl, st, depth + 1, np);
                }
            }
            Step(start, last, 0, new List<string>());
            foreach (var s in strong.OrderByDescending(s => s.Length).Take(12)) _l.Add("  " + s);
            _l.Add($"  BEST validated prefix -> @{bestPos} ({bestPath.Count} steps):");
            foreach (var s in bestPath.Take(80)) _l.Add("    " + s);
            if (bestPath.Count > 80) _l.Add($"    ... +{bestPath.Count - 80} more");
            if (bestPos >= 0 && bestPos < bits)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < 20 && bestPos + 8 * i + 8 <= bits; i++) sb.Append($"{ReadU(md, bestPos + 8 * i, 8):X2} ");
                _l.Add($"  DEATH @{bestPos}: next 20 bytes [{sb}]");
                var cands = new List<(int, int)>();
                for (int w = 1; w <= 256 && bestPos + w + 48 <= bits; w++)
                {
                    int st2 = SipAt(md, bestPos + w);
                    if (st2 == 0 || (st2 >= 1 && st2 <= 187)) cands.Add((w, st2));
                }
                _l.Add("  DEATH width->status candidates: " + string.Join(", ", cands.Take(24).Select(c => $"w{c.Item1}->s{c.Item2}")));
            }
            if (strong.Count == 0) _l.Add("  (no block-end path)");
        }

        // ═══════════ Round 8 (2026-10-12): the EXACT walker simulator, IDA-grounded ═══════════
        // sub_44E4A40 = the chain driver: per chain [1 flag bit → the ctx "+32b discard after
        // EVERY ord read" gate][slot-51 varint firstOrd] (+32 if flag) → sub_44E6570 over
        // [0, count-1) with counter = 0 per chain. The walker: the counter counts ITERATIONS
        // (a skipped PARENT jumps v4 to cmd+8 = ONE counter slot for its whole subtree);
        // a leaf record = [value][ord]; a parent record = [u16 count][ord_A], then (ord_A≠0)
        // per-element walks over [p+1, cmd+8-1) — the element counter RESETS to 0 per element
        // while the expected ord is SHARED — and the pending ord MUST be 0 when the elements
        // end, then the jump + [ord_B]. ord 0, or an ord the counter can never reach, ends the
        // walk immediately (a no-op chain; the ord is still consumed from the wire).
        // The command list: 59 cmds, 43 counter slots (ords 1..43) — every fixture anchor fits:
        // ord4=SharedAppearanceInfoId(128b), ord5=the struct-parent slot, ords 6..42 = the 37
        // members (Eyebrows=16, HeadHairRootColor=18, FacialHairLipLength=26, FacialHairRootColor=30,
        // FacialHairContrast=32), 36=DecalData(parent, template 11), 37=DecalBlendGroups(parent,
        // template 3), 38/39/40 = Gender/Race/Class, 41=FaceMorphWeightMaps, 42=SectionsValues,
        // 43=bForceHideHeldItems. Variants: the float wire width (64b vs the flat-candidate 32b)
        // × the map value form (a = [64b], b = the DFS extent [32b num][32b f32][1b pad]).
        private sealed class WCmd
        {
            public string Name = ""; public string Ty = ""; public int W;
            public bool Parent; public int Next;
        }

        private WCmd[] _wc = null!;
        private byte[] _wd = null!;
        private int _wBits, _wPos, _wExp, _wF, _wMaxOrd, _wRecords, _wChains, _wNoops;
        private bool _wDisc;
        private string _wMap = "a";
        private readonly List<string> _wTr = new();

        private static WCmd[] BuildMorphCmds(int fBits)
        {
            var l = new List<WCmd>
            {
                new WCmd { Name = "bReplicates", Ty = "bool", W = 1 },                     // idx 0  ord 1
                new WCmd { Name = "bIsActive", Ty = "bool", W = 1 },                       // idx 1  ord 2
                new WCmd { Name = "AppearanceIDs", Parent = true, Next = 3 },              // idx 2  ord 3 (empty template)
                new WCmd { Name = "SharedAppearanceInfoId", Ty = "id", W = 128 },          // idx 3  ord 4
                new WCmd { Name = "CharacterCustomization", Parent = true, Next = 5 },     // idx 4  ord 5 (the struct-parent slot)
            };
            string[] mn = { "PresetGuid:i64", "RandomSeed:i32", "SkinColorHue:f", "SkinColorPigmentation:f",
                "NormalDetailStrength01:f", "NormalDetailStrength02:f", "SkinSet:i32", "EyeColor:i64", "EyeShape:i64",
                "ScleraShape:i64", "Eyebrows:i64", "HeadHair:i64", "HeadHairRootColor:i64", "HeadHairTipColor:i64",
                "HeadHairLength:f", "HeadHairContrast:f", "HeadHairGradient:f", "FacialHairLip:i64", "FacialHairChin:i64",
                "FacialHairCheek:i64", "FacialHairLipLength:f", "FacialHairChinLength:f", "FacialHairCheekLength:f",
                "EyelashLength:f", "FacialHairRootColor:i64", "FacialHairTipColor:i64", "FacialHairContrast:f",
                "FacialHairGradient:f", "NailColor:i64", "NailOpacity:f" };
            foreach (string m in mn)
            {
                string[] kv = m.Split(':');
                l.Add(new WCmd { Name = kv[0], Ty = kv[1], W = kv[1] == "i64" ? 64 : kv[1] == "i32" ? 32 : fBits });
            }
            // ── v2: the per-object FLAT layout (fixture-derived): the parents at ords 36/37 are
            // count-only (Next = idx+1 → the skip-jump is a no-op), the tail scalars/maps/bool
            // at ords 38..43, then the ARRAY INSTANCE commands appended (ords 44..208 = the
            // 15 decal instances × 11 members; 209..211 = the single blend instance). The
            // mid-block ords 80/96/112/120/127… all land on 44+11k+m = real decal members.
            l.Add(new WCmd { Name = "DecalData", Parent = true, Next = 36 });            // idx 35 ord 36 (count-only)
            l.Add(new WCmd { Name = "DecalBlendGroups", Parent = true, Next = 37 });     // idx 36 ord 37 (count-only)
            l.Add(new WCmd { Name = "Gender", Ty = "enum", W = 1 });                     // idx 37 ord 38
            l.Add(new WCmd { Name = "Race", Ty = "enum", W = 4 });                      // idx 38 ord 39
            l.Add(new WCmd { Name = "Class", Ty = "enum", W = 5 });                      // idx 39 ord 40
            l.Add(new WCmd { Name = "FaceMorphWeightMaps", Ty = "fmMap", W = 0 });        // idx 40 ord 41
            l.Add(new WCmd { Name = "SectionsValues", Ty = "svMap", W = 0 });             // idx 41 ord 42
            l.Add(new WCmd { Name = "bForceHideHeldItems", Ty = "bool", W = 1 });         // idx 42 ord 43
            string[] dt = { "Guid:i64", "Strength:f", "ScaleU:f", "ScaleV:f", "SlotIndex:u8",
                "MergeSectionMaterialBase:i64", "OffsetU:f", "OffsetV:f", "Angle:f", "Color:i64", "Discoloration:f" };
            for (int k = 0; k < 15; k++)
                foreach (string m in dt)
                {
                    string[] kv = m.Split(':');
                    l.Add(new WCmd { Name = $"d[{k}].{kv[0]}", Ty = kv[1], W = kv[1] == "i64" ? 64 : kv[1] == "u8" ? 8 : fBits });
                }
            l.Add(new WCmd { Name = "b[0].DecalAppearanceGuid", Ty = "i64", W = 64 });    // idx 208 ord 209
            l.Add(new WCmd { Name = "b[0].ColorGuid", Ty = "i64", W = 64 });              // idx 209 ord 210
            l.Add(new WCmd { Name = "b[0].Intensity", Ty = "f", W = fBits });            // idx 210 ord 211
            return l.ToArray();
        }

        private void WalkerSim(byte[] d, int bits)
        {
            foreach (int fBits in new[] { 64, 32 })
                foreach (string mapForm in new[] { "a", "b" })
                    Safe(() => WalkerRun(d, bits, fBits, mapForm), $"walker sim f{fBits}/{mapForm}");
        }

        private void WalkerRun(byte[] d, int bits, int fBits, string mapForm)
        {
            _wd = d; _wBits = bits; _wF = fBits; _wMap = mapForm;
            _wc = BuildMorphCmds(fBits);
            var o2c = new WCmd[256];
            int ord = 0, idx = 0;
            while (idx < _wc.Length) { o2c[++ord] = _wc[idx]; idx = _wc[idx].Parent ? _wc[idx].Next : idx + 1; }
            _wMaxOrd = ord;
            _wTr.Clear();
            _wTr.Add($"=== WALKER SIM float={fBits}b map={mapForm}: {_wc.Length} cmds, maxOrd={ord} ===");
            _wPos = 0; _wRecords = 0; _wChains = 0; _wNoops = 0;
            int noopStart = -1, noopLastOrd = 0, noopFlag = 0;
            while (_wPos < bits)
            {
                int h = _wPos;
                if (h + 48 > bits) { _wTr.Add($"  tail @{h} ({bits - h}b): {Bits(d, h, bits - h)}"); break; }
                int flag = Bit(d, _wPos++);
                _wDisc = flag == 1;
                int o = ReadSip(d, ref _wPos);
                if (_wDisc) _wPos += 32;
                _wChains++;
                if (o == 0 || o > _wMaxOrd)
                {
                    _wNoops++; noopLastOrd = o; noopFlag = flag;
                    if (noopStart < 0) noopStart = h;
                    continue;
                }
                if (noopStart >= 0)
                {
                    _wTr.Add($"  NOOP RUN [{noopStart}..{h}) — {_wNoops} no-op chains (last flag={noopFlag} ord={noopLastOrd})");
                    noopStart = -1; _wNoops = 0;
                }
                _wExp = o;
                _wTr.Add($"  chain c{_wChains} @{h}: flag={flag} ord={o}{(_wDisc ? " (+32/ord)" : "")}");
                bool ok = WsWalk(0, _wc.Length, 0, o2c);
                if (!ok || _wPos > bits)
                {
                    _wTr.Add($"  WALK FAILED @{_wPos} (records so far {_wRecords})");
                    _wTr.Add($"  next 24 bytes @{_wPos}: {HexBytes(d, _wPos, 24)}");
                    break;
                }
            }
            if (noopStart >= 0)
                _wTr.Add($"  NOOP RUN [{noopStart}..{_wPos}) — {_wNoops} no-op chains (last flag={noopFlag} ord={noopLastOrd})");
            _wTr.Add($"  RESULT: pos={_wPos} of {bits} (residual {bits - _wPos}); chains={_wChains}, records={_wRecords}");
            if (bits - _wPos is > 0 and <= 96) _wTr.Add($"  residual: {Bits(d, _wPos, bits - _wPos)}");
            _l.AddRange(_wTr);
        }

        /// <summary>The exact sub_44E6570 walk: [start,end) cmd indices, counter from 0,
        /// the shared expected ord in _wExp; parents jump v4 to Next; ord 0 / unreachable
        /// = skip-to-end. Returns false only on the internal abort (element-loop mismatch
        /// or a read overrun).</summary>
        private bool WsWalk(int start, int end, int depth, WCmd[] o2c)
        {
            int v4 = start, counter = 0;
            string pad = new(' ', 4 + 2 * depth);
            if (v4 >= end) return true;
            while (true)
            {
                WCmd c = _wc[v4];
                counter++;
                if (counter != _wExp)
                {
                    if (c.Parent) v4 = c.Next - 1;
                }
                else if (!c.Parent)
                {
                    int v0 = _wPos;
                    string desc = WsValue(c);
                    if (_wPos > _wBits) { _wTr.Add($"{pad}OVERRUN value {c.Name} [{v0}..{_wPos})"); return false; }
                    int nxt = ReadSip(_wd, ref _wPos);
                    if (_wDisc) _wPos += 32;
                    _wRecords++;
                    _wTr.Add($"{pad}[{v0}..{_wPos}) ord{counter} {c.Name}: {desc} -> ord {nxt}");
                    _wExp = nxt;
                    if (_wPos > _wBits) { _wTr.Add($"{pad}OVERRUN ord after {c.Name}"); return false; }
                }
                else
                {
                    int c0 = _wPos;
                    int count = (int)ReadU(_wd, _wPos, 16); _wPos += 16;
                    _wExp = ReadSip(_wd, ref _wPos);
                    if (_wDisc) _wPos += 32;
                    _wTr.Add($"{pad}[{c0}..{_wPos}) ord{counter} PARENT {c.Name}: u16 count={count}, ordA={_wExp}");
                    if (_wExp != 0)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            _wTr.Add($"{pad}  element[{i}] walk @{_wPos}:");
                            if (!WsWalk(v4 + 1, c.Next - 1, depth + 1, Array.Empty<WCmd>())) return false;
                        }
                        if (_wExp != 0)
                        {
                            _wTr.Add($"{pad}ELEM-MISMATCH: pending ord {_wExp} ≠ 0 after the elements → ABORT @{_wPos}");
                            return false;
                        }
                    }
                    v4 = c.Next - 1;
                    _wExp = ReadSip(_wd, ref _wPos);
                    if (_wDisc) _wPos += 32;
                    _wTr.Add($"{pad}  parent jump -> ordB {_wExp} @{_wPos}");
                    if (_wPos > _wBits) return false;
                }
                v4++;
                if (v4 >= end) return true;
            }
        }

        /// <summary>Reads one leaf value per its wire form; returns a short description.</summary>
        private string WsValue(WCmd c)
        {
            int p0 = _wPos;
            switch (c.Ty)
            {
                case "bool":
                    _wPos += 1;
                    return $"b={Bit(_wd, p0)}";
                case "i64":
                    _wPos += 64;
                    return $"i64=0x{ReadU(_wd, p0, 64):X16}";
                case "i32":
                    _wPos += 32;
                    return $"i32={unchecked((int)ReadU(_wd, p0, 32))} (0x{ReadU(_wd, p0, 32):X8})";
                case "u8":
                    _wPos += 8;
                    return $"u8={ReadU(_wd, p0, 8)}";
                case "id":
                    _wPos += 128;
                    return $"id{{ 0x{ReadU(_wd, p0, 64):X16}, 0x{ReadU(_wd, p0 + 64, 64):X16} }}";
                case "enum":
                    _wPos += c.W;
                    return $"enum={ReadU(_wd, p0, c.W)}";
                case "f":
                    if (_wF == 64)
                    {
                        _wPos += 64;
                        ulong raw = ReadU(_wd, p0, 64);
                        float be = BitConverter.Int32BitsToSingle(unchecked((int)(raw >> 32)));
                        return $"f64b=0x{raw:X16} (beHead-f32={be}, f64={F64(_wd, p0)})";
                    }
                    _wPos += 32;
                    return $"f32={F32(_wd, p0)} (0x{ReadU(_wd, p0, 32):X8})";
                case "fmMap":
                {
                    int cnt = ReadSip(_wd, ref _wPos);
                    var first = new List<string>();
                    int q0 = _wPos;
                    for (int i = 0; i < cnt; i++)
                    {
                        int len = unchecked((int)ReadU(_wd, _wPos, 32)); _wPos += 32;
                        var nm = new StringBuilder();
                        for (int k = 0; k < len - 1; k++) nm.Append((char)ReadU(_wd, _wPos + 8 * k, 8));
                        _wPos += 8 * (len - 1);
                        string val;
                        if (_wMap == "a")
                        {
                            val = $"f64b=0x{ReadU(_wd, _wPos, 64):X16}";
                            _wPos += 64;
                        }
                        else
                        {
                            int num = unchecked((int)ReadU(_wd, _wPos, 32));
                            float w2 = F32(_wd, _wPos + 32);
                            int pd = Bit(_wd, _wPos + 64);
                            val = $"num={num} f32={w2} pad={pd}";
                            _wPos += 65;
                        }
                        if (first.Count < 4) first.Add($"'{nm}'={val}");
                        if (_wPos > _wBits) return $"fmMap count={cnt} OVERRUN at pair {i}";
                    }
                    return $"fmMap count={cnt} [{q0}..{_wPos}) {string.Join(", ", first)}{(cnt > 4 ? " …" : "")}";
                }
                case "svMap":
                {
                    int cnt = ReadSip(_wd, ref _wPos);
                    int q0 = _wPos;
                    for (int i = 0; i < cnt; i++)
                    {
                        _wPos += 5;                       // the BodySections enum key
                        _wPos += 192;                     // FVector = 3 doubles
                        if (_wPos > _wBits) return $"svMap count={cnt} OVERRUN at pair {i}";
                    }
                    return $"svMap count={cnt} [{q0}..{_wPos})";
                }
                default:
                    _wPos += c.W;
                    return $"?w{c.W}";
            }
        }

        private static readonly (string Name, string Ty, int W)[] MorphMembers = new[]
        {
            ("PresetGuid", "i64", 0), ("RandomSeed", "i32", 32), ("SkinColorHue", "f32", 32),
            ("SkinColorPigmentation", "f32", 32), ("NormalDetailStrength01", "f32", 32),
            ("NormalDetailStrength02", "f32", 32), ("SkinSet", "i32", 32),
            ("EyeColor", "i64", 0), ("EyeShape", "i64", 0), ("ScleraShape", "i64", 0),
            ("Eyebrows", "i64", 0), ("HeadHair", "i64", 0), ("HeadHairRootColor", "i64", 0),
            ("HeadHairTipColor", "i64", 0), ("HeadHairLength", "f32", 32),
            ("HeadHairContrast", "f32", 32), ("HeadHairGradient", "f32", 32),
            ("FacialHairLip", "i64", 0), ("FacialHairChin", "i64", 0), ("FacialHairCheek", "i64", 0),
            ("FacialHairLipLength", "f32", 32), ("FacialHairChinLength", "f32", 32),
            ("FacialHairCheekLength", "f32", 32), ("EyelashLength", "f32", 32),
            ("FacialHairRootColor", "i64", 0), ("FacialHairTipColor", "i64", 0),
            ("FacialHairContrast", "f32", 32), ("FacialHairGradient", "f32", 32),
            ("NailColor", "i64", 0), ("NailOpacity", "f32", 32),
            ("DecalData", "arr", -1), ("DecalBlendGroups", "arr", -1),
            ("Gender", "enum", 1), ("Race", "enum", 4), ("Class", "enum", 5),
            ("FaceMorphWeightMaps", "mapFNameF32", -1), ("SectionsValues", "mapEnumFVector", -1),
        };

        private void Payload(ContentBlockReader.ContentBlock b, string title, VisitFn value)
        {
            byte[] d = b.PayloadBytes!;
            int bits = b.PayloadBits;
            var c = new Ctx { D = d, P = 0 };
            _l.Add("");
            _l.Add($"── {title} ({bits}b) ──");
            int flag = Bit(d, 0);
            c.P = 1;
            int visit = ReadSip(d, ref c.P);
            _l.Add($"  chain: flag={flag} ord={visit} (walker starts @{c.P})");
            while (visit > 0 && c.P < bits)
            {
                int v0 = c.P;
                _l.Add($"    v{visit}@{v0}: {Bits(d, v0, 64)}");
                if (!value(c, visit))
                {
                    _l.Add($"    visit {visit} UNKNOWN — chain stops @{c.P} (changelist assumed)");
                    break;
                }
                int s = ReadSip(d, ref c.P);
                if (flag == 1) c.P += 32;
                _l.Add($"      value {v0}..{c.P} -> status {s} @{c.P}");
                visit = s;
            }
            int chainEnd = c.P;
            _l.Add($"  chain ends @{chainEnd} (residual {bits - chainEnd}b = the changelist)");

            // the changelist: [slot-50 handle (sub_14F5520: LSB-accumulating bits, early-stop
            // when mask+value >= Max; Max = the property count + 1)]
            // [slot-51 NumPayloadBits (sub_14F5750 varint)][len payload] until AtEnd.
            // Sweep the Max and require EXACT closure.
            {
                var closing = new List<(int Max, List<(int H, int L, int Ps)> Es)>();
                for (int max = 2; max <= 1024 && closing.Count < 3; max++)
                {
                    int p = chainEnd;
                    var entries = new List<(int H, int L, int Ps)>();
                    bool ok = true;
                    while (p < bits)
                    {
                        if (p + 72 > bits + 8) { ok = false; break; }   // header headroom (handle <=32b + len <=40b)
                        int h = ReadBoundedInt(d, ref p, max);
                        if (p + 40 > bits) { ok = false; break; }
                        int len = SipAt(d, p);
                        p += SipLen(d, p);
                        if (len < 0 || p + len > bits) { ok = false; break; }
                        entries.Add((h, len, p));
                        p += len;
                    }
                    if (ok && p == bits)
                    {
                        closing.Add((max, entries));
                    }
                }
                if (closing.Count > 0)
                {
                    foreach ((int max, var entries) in closing)
                    {
                        _l.Add($"  CHANGELIST closes at Max={max}: {entries.Count} entries:");
                        foreach ((int h, int len, int ps) in entries.Take(30))
                        {
                            _l.Add($"    handle={h} len={len} payload@{ps}..{ps + len}");
                        }
                        if (entries.Count > 30) _l.Add($"    ... +{entries.Count - 30} more");
                        foreach ((int h, int len, int ps) in entries.Where(e => e.L > 5000))
                        {
                            StructScanIn(d, ps, ps + len, $"entry handle={h} (Max={max})");
                        }
                    }
                }
                else
                {
                    _l.Add("  changelist: NO Max closes the residual exactly");
                }
            }

            // The morph-block reframe: the chain runs THROUGH the expansions; the struct value
            // = one giant SerializeItem read ending at bits-8 (the final status-0). Scan for S.
            if (bits > 20000)
            {
                int pe = bits - 8;
                _l.Add($"  --- struct scan v2 (target {pe}, chain-stop @{chainEnd}) ---");
                int found = 0;
                for (int s = chainEnd; s <= 8172 && s < pe; s++)
                {
                    if (TryCustomization(d, s, pe, out string note) == pe)
                    {
                        _l.Add($"    S={s} (with sections): EXACT. {note}");
                        found++;
                    }
                    if (found < 5 && TryCustomizationNoSections(d, s, pe, out string note2) == pe)
                    {
                        _l.Add($"    S={s} (no sections): EXACT. {note2}");
                        found++;
                    }
                    if (found > 4) break;
                }
                if (found == 0) _l.Add("    (no struct start closes exactly)");
            }
        }

        /// <summary>The struct-start scan inside a bounded changelist entry payload:
        /// find S where the FCharacterCustomizationSaveData member walk (scalars +
        /// decals + blends + G/R/C + TMap [i32 len][chars][73b value] + sections)
        /// lands EXACTLY on the entry payload end.</summary>
        private void StructScanIn(byte[] d, int ps, int pe, string what)
        {
            _l.Add($"  --- struct scan in {what}: [{ps}..{pe}) ---");
            int found = 0;
            for (int s = ps; s <= ps + 3000 && s < pe; s++)
            {
                int end = TryCustomization(d, s, pe, out string note);
                if (end == pe)
                {
                    _l.Add($"    S={s}: EXACT. {note}");
                    found++;
                    if (found > 4) return;
                }
            }
            if (found == 0) _l.Add("    (no struct start closes exactly)");
        }

        // =================== per-target visit tables ===================

        /// <summary>PAWN channel (+6). 1 = the actor prelude cmd (unknown value grammar;
        /// probe status@52/54). 18 Instigator, 21 PlayerState, 22 Controller (objrefs),
        /// 24/25 f32 stamps, 26 byte.</summary>
        private bool PawnRootValue(Ctx c, int visit)
        {
            switch (visit)
            {
                case 1:
                {
                    // probe: if the prelude value is 52b (the ch3 law), status@61 should be 18.
                    _l.Add($"      prelude cmd1: probe status@+52={SipAt(c.D, c.P + 52)} @+54={SipAt(c.D, c.P + 54)} @+64={SipAt(c.D, c.P + 64)} (18=Instigator would confirm)");
                    return false; // grammar unpinned: stop after diagnostics
                }
                case 18:
                    _l.Add($"      Instigator objref = {Guid128(c.D, ref c.P)}"); return true;
                case 21:
                    _l.Add($"      PlayerState objref = {Guid128(c.D, ref c.P)}"); return true;
                case 22:
                    _l.Add($"      Controller objref = {Guid128(c.D, ref c.P)}"); return true;
                case 24:
                    _l.Add($"      ReplicatedServerLastTransformUpdateTimeStamp f32 = {F32(c.D, c.P)}"); c.P += 32; return true;
                case 25:
                    _l.Add($"      ReplayLastTransformUpdateTimeStamp f32 = {F32(c.D, c.P)}"); c.P += 32; return true;
                case 26:
                    _l.Add($"      ReplicatedMovementMode byte = {ReadU(c.D, c.P, 8)}"); c.P += 8; return true;
                default:
                    return false;
            }
        }

        /// <summary>CharacterInfo (+1): 3 CharacterGuid FGuid, 4 CharacterType enum2,
        /// 5 CharacterName, 6 CreatureOwnerName, 7 Race enum4, 8 Gender enum1,
        /// 9 ServerId, 10 Level, 11 DynamicLevelAmount, 12..17 bools.</summary>
        private bool InfoValue(Ctx c, int visit)
        {
            switch (visit)
            {
                case 3:
                {
                    // PINNED by the probe: status@+32 = 4 = CharacterType -> the FGuid value = 32 bits.
                    _l.Add($"      CharacterGuid u32 = 0x{ReadU(c.D, c.P, 32):X8} (FGuid net-form = 32b)");
                    c.P += 32;
                    return true;
                }
                case 4:
                    _l.Add($"      CharacterType enum2 = {ReadU(c.D, c.P, 2)} (2=Player)"); c.P += 2; return true;
                case 5:
                    _l.Add($"      CharacterName = '{Ansi(c.D, ref c.P)}'"); return true;
                case 6:
                    _l.Add($"      CreatureOwnerName = '{Ansi(c.D, ref c.P)}'"); return true;
                case 7:
                    _l.Add($"      Race enum4 = {ReadU(c.D, c.P, 4)}"); c.P += 4; return true;
                case 8:
                    _l.Add($"      Gender enum1 = {ReadU(c.D, c.P, 1)}"); c.P += 1; return true;
                case 9:
                    _l.Add($"      ServerId i32 = {(int)ReadU(c.D, c.P, 32)}"); c.P += 32; return true;
                case 10:
                    _l.Add($"      Level i32 = {(int)ReadU(c.D, c.P, 32)}"); c.P += 32; return true;
                case 11:
                    _l.Add($"      DynamicLevelAmount i32 = {(int)ReadU(c.D, c.P, 32)}"); c.P += 32; return true;
                case 12:
                    _l.Add($"      bHideNameplate = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 13:
                    _l.Add($"      bHideNameplateWhenTargeted = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 14:
                    _l.Add($"      bGmHidden = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 15:
                    _l.Add($"      bGmNoClip = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 16:
                    _l.Add($"      bIsPhasedOut = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 17:
                    _l.Add($"      bClientIsReadyToPhaseIn = {Bit(c.D, c.P)}"); c.P += 1; return true;
                default:
                    return false;
            }
        }

        /// <summary>PlayerCombatInfo (+1): 5 bIsDead, 6 CurrentStatusEffects u32,
        /// 8 HoverTargetGuid, 9..15 bools; 23 = the observed post-bIsDead visit (64b completes 955 exactly).</summary>
        private bool CombatValue(Ctx c, int visit)
        {
            switch (visit)
            {
                case 5:
                    _l.Add($"      bIsDead = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 6:
                    _l.Add($"      CurrentStatusEffects u32 = {ReadU(c.D, c.P, 32)}"); c.P += 32; return true;
                case 8:
                    _l.Add($"      HoverTargetGuid FGuid = {FGuid(c.D, ref c.P)}"); return true;
                case 9:
                    _l.Add($"      bInvulnerable = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 10:
                    _l.Add($"      bUnkillable = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 11:
                    _l.Add($"      bPvPForceFlag = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 12:
                    _l.Add($"      InPvpSuppressionArea = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 13:
                    _l.Add($"      bInCombat = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 14:
                    _l.Add($"      bInPVPCombat = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 15:
                    _l.Add($"      bNotTargetable = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 23:
                {
                    // observed on 955: a 64b value completes the payload EXACTLY.
                    _l.Add($"      visit23 i64 = 0x{ReadU(c.D, c.P, 64):X16}"); c.P += 64; return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>OwnerInfoComponent (+1): the ord-63 first visit (unpinned).</summary>
        private bool OwnerInfoValue(Ctx c, int visit)
        {
            switch (visit)
            {
                case 63:
                    _l.Add($"      ord63 (unknown prop) — probe: status@+32={SipAt(c.D, c.P + 32)} @+64={SipAt(c.D, c.P + 64)} @+128={SipAt(c.D, c.P + 128)}");
                    _l.Add($"      ord63 read 64b = 0x{ReadU(c.D, c.P, 64):X16}"); c.P += 64; return true;
                default:
                    return false;
            }
        }

        /// <summary>AlignmentComponent (+1): 1 bReplicates, 2 bIsActive, 3 InheritedAlignments,
        /// 4 Alignments (AlignmentContainer, schema unknown).</summary>
        private bool AlignmentValue(Ctx c, int visit)
        {
            switch (visit)
            {
                case 1:
                    _l.Add($"      bReplicates = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 2:
                    _l.Add($"      bIsActive = {Bit(c.D, c.P)}"); c.P += 1; return true;
                case 4:
                    _l.Add($"      Alignments (AlignmentContainer, width unknown) — STOP for eyeball"); return false;
                default:
                    return false;
            }
        }

        /// <summary>ResourceStorageComponent (+1): 3 ItemLocationType enum5.</summary>
        private bool ResourceValue(Ctx c, int visit)
        {
            switch (visit)
            {
                case 3:
                    _l.Add($"      ItemLocationType enum5 = {ReadU(c.D, c.P, 5)}"); c.P += 5; return true;
                default:
                    return false;
            }
        }

        /// <summary>CharacterAppearanceComponent (+1): 3 AppearanceIDs [i32 count][Nx(i64,i64)],
        /// 4 SharedAppearanceInfoId (FDesignDataObjectId — width unpinned, probe),
        /// 5 CharacterCustomization (the full struct), 6 bForceHideHeldItems.</summary>
        private bool AppearanceValue(Ctx c, int visit)
        {
            switch (visit)
            {
                case 3:
                {
                    int count = unchecked((int)ReadU(c.D, c.P, 32));
                    if (count is < 0 or > 64)
                    {
                        _l.Add($"      AppearanceIDs count = {count} INSANE — ABORT");
                        return false;
                    }
                    c.P += 32;
                    _l.Add($"      AppearanceIDs count={count}");
                    for (int i = 0; i < count; i++)
                    {
                        long rec = unchecked((long)ReadU(c.D, c.P, 64)); c.P += 64;
                        long typ = unchecked((long)ReadU(c.D, c.P, 64)); c.P += 64;
                        _l.Add($"        id[{i}] Record=0x{rec:X16} Type=0x{typ:X16}");
                    }
                    return true;
                }
                case 4:
                {
                    // The 972 delta proved EMPTY values = 0 bits (status lands immediately).
                    // The morph block's ord-4 probe showed status@+0 = 0 -> SharedAppearanceInfoId = EMPTY.
                    if (SipAt(c.D, c.P) == 0)
                    {
                        _l.Add($"      SharedAppearanceInfoId = EMPTY (0 bits, guid null)");
                        return true;
                    }
                    _l.Add($"      (sharedId probe: status@+0={SipAt(c.D, c.P)} @+16={SipAt(c.D, c.P + 16)} @+32={SipAt(c.D, c.P + 32)} @+64={SipAt(c.D, c.P + 64)} @+96={SipAt(c.D, c.P + 96)} @+128={SipAt(c.D, c.P + 128)})");
                    _l.Add($"      SharedAppearanceInfoId 128b = 0x{ReadU(c.D, c.P, 64):X16}/0x{ReadU(c.D, c.P + 64, 64):X16}");
                    c.P += 128;
                    return true;
                }
                case 5:
                    Customization(c);
                    return true;
                case 6:
                    _l.Add($"      bForceHideHeldItems = {Bit(c.D, c.P)}"); c.P += 1; return true;
                default:
                    return false;
            }
        }

        /// <summary>FCharacterCustomizationSaveData member walk (offset order).</summary>
        private void Customization(Ctx c)
        {
            byte[] d = c.D;
            int q = c.P;
            _l.Add($"      CharacterCustomization @{q}:");
            long i64() { long v = unchecked((long)ReadU(d, q, 64)); q += 64; return v; }
            float f32() { float v = F32(d, q); q += 32; return v; }
            int i32() { int v = unchecked((int)ReadU(d, q, 32)); q += 32; return v; }

            _l.Add($"        PresetGuid        = 0x{i64():X16}");
            _l.Add($"        RandomSeed        = {i32()}");
            _l.Add($"        SkinColorHue      = {f32()}");
            _l.Add($"        SkinPigmentation  = {f32()}");
            _l.Add($"        NormalDetail01    = {f32()}");
            _l.Add($"        NormalDetail02    = {f32()}");
            _l.Add($"        SkinSet           = {i32()}");
            _l.Add($"        EyeColor          = 0x{i64():X16}");
            _l.Add($"        EyeShape          = 0x{i64():X16}");
            _l.Add($"        ScleraShape       = 0x{i64():X16}");
            _l.Add($"        Eyebrows          = 0x{i64():X16}");
            _l.Add($"        HeadHair          = 0x{i64():X16}");
            _l.Add($"        HairRootColor     = 0x{i64():X16}");
            _l.Add($"        HairTipColor      = 0x{i64():X16}");
            _l.Add($"        HairLength        = {f32()}");
            _l.Add($"        HairContrast      = {f32()}");
            _l.Add($"        HairGradient      = {f32()}");
            _l.Add($"        FacialHairLip     = 0x{i64():X16}");
            _l.Add($"        FacialHairChin    = 0x{i64():X16}");
            _l.Add($"        FacialHairCheek   = 0x{i64():X16}");
            _l.Add($"        FhLipLength       = {f32()}");
            _l.Add($"        FhChinLength      = {f32()}");
            _l.Add($"        FhCheekLength     = {f32()}");
            _l.Add($"        EyelashLength     = {f32()}");
            _l.Add($"        FhRootColor       = 0x{i64():X16}");
            _l.Add($"        FhTipColor        = 0x{i64():X16}");
            _l.Add($"        FhContrast        = {f32()}");
            _l.Add($"        FhGradient        = {f32()}");
            _l.Add($"        NailColor         = 0x{i64():X16}");
            _l.Add($"        NailOpacity       = {f32()}");

            int dd = i32();
            _l.Add($"        DecalData count   = {dd} @{q}");
            if (dd is < 0 or > 512) throw new InvalidOperationException($"DecalData count insane: {dd}");
            for (int i = 0; i < dd; i++)
            {
                _l.Add($"          decal[{i}]: Guid=0x{i64():X16} Str={f32()} SU={f32()} SV={f32()} Slot={ReadU(d, q, 8)}"); q += 8;
                _l.Add($"                   MergeBase=0x{i64():X16} OffU={f32()} OffV={f32()} Angle={f32()} Color=0x{i64():X16} Discol={f32()}");
            }

            int dbg = i32();
            _l.Add($"        DecalBlendGroups count = {dbg} @{q}");
            if (dbg is < 0 or > 512) throw new InvalidOperationException($"DecalBlendGroups count insane: {dbg}");
            for (int i = 0; i < dbg; i++)
            {
                _l.Add($"          blend[{i}]: Decal=0x{i64():X16} Color=0x{i64():X16} Intensity={f32()}");
            }

            _l.Add($"        Gender enum1 = {ReadU(d, q, 1)}"); q += 1;
            _l.Add($"        Race   enum4 = {ReadU(d, q, 4)}"); q += 4;
            _l.Add($"        Class  enum5 = {ReadU(d, q, 5)}"); q += 5;

            int mm = i32();
            _l.Add($"        FaceMorphWeightMaps count = {mm} @{q}");
            if (mm is < 0 or > 512) throw new InvalidOperationException($"FaceMorphWeightMaps count insane: {mm}");
            for (int i = 0; i < mm; i++)
            {
                string nm = Ansi(d, ref q);
                float wt = f32();
                _l.Add($"          morph[{i}] '{nm}' = {wt}");
            }

            int sv = i32();
            _l.Add($"        SectionsValues count = {sv} @{q}");
            if (sv is < 0 or > 512) throw new InvalidOperationException($"SectionsValues count insane: {sv}");
            for (int i = 0; i < sv; i++)
            {
                int key = (int)ReadU(d, q, 5); q += 5;
                double x = F64(d, q); q += 64;
                double y = F64(d, q); q += 64;
                double z = F64(d, q); q += 64;
                _l.Add($"          section[{i}] key={key} value=({x}, {y}, {z})");
            }

            c.P = q;
        }

        // =================== raw bit helpers ===================

        /// <summary>Scan every BIT offset for a plausible [i32 len][ANSI chars] string
        /// (len 2..64, all printable, at least one letter). The TMap<FName,float> keys
        /// light up as a consecutive run of hits.</summary>
        private void ScanStrings(byte[] d, int bits, string title)
        {
            _l.Add("");
            _l.Add($"--- string scan: {title} ({bits}b) ---");
            int found = 0;
            for (int p = 0; p + 32 < bits && found < 150; p++)
            {
                int len = unchecked((int)ReadU(d, p, 32));
                if (len < 2 || len > 64) continue;
                bool ok = true;
                int q = p + 32;
                var sb = new StringBuilder();
                for (int i = 0; i < len - 1 && ok; i++)
                {
                    int chv = (int)ReadU(d, q, 8);
                    q += 8;
                    if (chv is < 32 or > 126) ok = false;
                    else sb.Append((char)chv);
                }
                if (!ok) continue;
                bool hasLetter = false;
                foreach (char ch in sb.ToString()) { if (char.IsLetter(ch)) { hasLetter = true; break; } }
                if (!hasLetter) continue;
                _l.Add($"  @{p} len={len} '{sb}'");
                found++;
            }
            if (found == 0) _l.Add("  (none)");
        }

        /// <summary>Sweep every bit offset in [from, from+span) reading a status SIP;
        /// report offsets where it equals one of the wanted next-cmds.</summary>
        private void StatusSweep(byte[] d, int from, int span, int[] wants, string title)
        {
            _l.Add("");
            _l.Add($"--- status sweep: {title} ---");
            var hits = new List<string>();
            for (int o = 0; o < span && from + o + 24 < d.Length * 8; o++)
            {
                int v = SipAt(d, from + o);
                if (wants.Contains(v))
                {
                    hits.Add($"+{o} (bit {from + o}) -> {v}");
                }
            }
            _l.Add(hits.Count > 0 ? "  " + string.Join(";  ", hits.Take(80)) : "  (no hits)");
        }

        /// <summary>Fine sweep for a specific status value (e.g. 5 = the next visit before a name).</summary>
        private void NameBoundarySweep(byte[] d, int from, int span, string title)
        {
            _l.Add("");
            _l.Add($"--- name-boundary sweep: {title} ---");
            var hits = new List<string>();
            for (int o = 0; o < span; o++)
            {
                int v = SipAt(d, from + o);
                int len = SipLen(d, from + o);
                if (v is >= 1 and <= 17)
                {
                    hits.Add($"@{from + o} (o={o}) -> status {v} (sip {len}b)");
                }
            }
            _l.Add(hits.Count > 0 ? "  " + string.Join(";  ", hits) : "  (no hits)");
        }

        /// <summary>The anchored TMap walk: the first morph name sits @8204 (its [i32 len] field).
        /// count@8172 = 41 pairs ending @17557 — but names CONTINUE past it: dump the boundary
        /// and walk a possible SECOND map block. Also dump pair-value windows.</summary>
        private void MorphTMapWalk(byte[] d, int bits)
        {
            _l.Add("");
            _l.Add("--- TMap anchor walk (first name @8204; count field @8172) ---");
            _l.Add($"  count1 u32 @8172 = {unchecked((int)ReadU(d, 8172, 32))}");
            _l.Add($"  pair1 raw (280b from 8204): {Bits(d, 8204, 280)}");
            int p = 8204;
            for (int i = 0; i < 41; i++)
            {
                int len = unchecked((int)ReadU(d, p, 32));
                p += 32 + 8 * (len - 1) + 73;
            }
            _l.Add($"  map1 (41 pairs) ends @{p}");
            _l.Add($"  boundary raw [17497..17700]: {Bits(d, p - 60, 200)}");
            int count2 = unchecked((int)ReadU(d, p, 32));
            _l.Add($"  count2 u32 @{p} = {count2}");
            int q = p + 32;
            int n2 = 0;
            while (q + 32 < bits && n2 < count2)
            {
                int len = unchecked((int)ReadU(d, q, 32));
                if (len < 2 || len > 64) { _l.Add($"    map2 pair[{n2}] BADLEN {len} @{q}"); break; }
                q += 32 + 8 * (len - 1) + 73;
                n2++;
            }
            _l.Add($"  map2 walked {n2}/{count2} pairs -> @{q} (payload {bits}, residual {bits - q})");
            // pair-value windows: pair1's value (mostly zeros) + 'Cheeks_Fat' (a likely nonzero weight)
            _l.Add($"  pair1 value window [8380..8460): {Bits(d, 8380, 80)}");
            _l.Add($"  'Cheeks_Fat' value window [9481..9560): {Bits(d, 9481, 80)}");
        }

        /// <summary>Greedy pair reconstruction: from the known first name @8204, walk pair by
        /// pair — after each [len][chars], SCAN FORWARD for the next valid [i32 len 4..64]
        /// + printable name; V = the gap = the pair-value width. Prints every pair with its
        /// value bits so the variable-width grammar is visible.</summary>
        private void MorphPairReconstruct(byte[] d, int bits)
        {
            _l.Add("");
            _l.Add("--- greedy pair reconstruction from @8204 ---");
            int p = 8204;
            int idx = 0;
            var vHist = new SortedDictionary<int, int>();
            while (p + 32 < bits && idx < 200)
            {
                int len = unchecked((int)ReadU(d, p, 32));
                if (len < 2 || len > 64) { _l.Add($"  pair[{idx}] BADLEN {len} @{p} — stop"); break; }
                var sb = new StringBuilder();
                for (int c = 0; c < len - 1; c++) sb.Append((char)ReadU(d, p + 32 + 8 * c, 8));
                int nameEnd = p + 32 + 8 * (len - 1);
                // scan forward for the next valid name field
                int q = nameEnd;
                int v = -1;
                string next = "";
                while (q + 32 + 40 < bits && q - nameEnd < 260)
                {
                    int l2 = unchecked((int)ReadU(d, q, 32));
                    if (l2 is >= 4 and <= 64)
                    {
                        bool ok = true;
                        for (int c = 0; c < l2 - 1 && ok; c++)
                        {
                            int chv = (int)ReadU(d, q + 32 + 8 * c, 8);
                            if (chv is < 32 or > 126 || (c == 0 && !char.IsLetter((char)chv))) ok = false;
                        }
                        if (ok)
                        {
                            var sb2 = new StringBuilder();
                            for (int c = 0; c < l2 - 1; c++) sb2.Append((char)ReadU(d, q + 32 + 8 * c, 8));
                            v = q - nameEnd;
                            next = sb2.ToString();
                            break;
                        }
                    }
                    q++;
                }
                vHist[v] = vHist.GetValueOrDefault(v) + 1;
                _l.Add($"  pair[{idx,2}] @{p} '{sb}' V={v} val: {Bits(d, nameEnd, v is > 0 and <= 120 ? v : 0)}");
                if (v < 0) { _l.Add("    (no next name found — stop)"); break; }
                p = q;
                idx++;
                if (idx % 20 == 0) _l.Add($"    ... next '{next}'");
            }
            _l.Add($"  V histogram: {string.Join(", ", vHist.Select(kv => $"{kv.Key}x{kv.Value}"))}");
        }

        /// <summary>Silent FCharacterCustomizationSaveData validation walk; returns the end
        /// position or -1. Pair grammar = the greedy-proven [i32 len][chars][73-bit value].</summary>
        private static int TryCustomization(byte[] d, int s, int pe, out string note)
        {
            note = "";
            int p = s;
            float F() { float v = F32(d, p); p += 32; return v; }
            long L() { long v = unchecked((long)ReadU(d, p, 64)); p += 64; return v; }
            int I() { int v = unchecked((int)ReadU(d, p, 32)); p += 32; return v; }
            bool SliderOk(float v) { return !float.IsNaN(v) && !float.IsInfinity(v) && Math.Abs(v) <= 10f; }

            long preset = L();
            int seed = I();
            float hue = F(), pig = F(), nd1 = F(), nd2 = F();
            if (!SliderOk(hue) || !SliderOk(pig) || !SliderOk(nd1) || !SliderOk(nd2)) return -1;
            int skinSet = I();
            L(); L(); L(); L(); L(); L(); L(); // EyeColor..HairTipColor
            if (!SliderOk(F()) || !SliderOk(F()) || !SliderOk(F())) return -1;
            L(); L(); L(); // FacialHair shapes
            if (!SliderOk(F()) || !SliderOk(F()) || !SliderOk(F()) || !SliderOk(F())) return -1;
            L(); L();
            if (!SliderOk(F()) || !SliderOk(F())) return -1;
            L();
            if (!SliderOk(F())) return -1;

            int dd = I();
            if (dd is < 0 or > 64) return -1;
            p += dd * 424;
            int dbg = I();
            if (dbg is < 0 or > 64) return -1;
            p += dbg * 160;

            p += 1 + 4 + 5; // Gender/Race/Class packed enums

            int mm = I();
            if (mm is < 2 or > 200) return -1;
            for (int i = 0; i < mm; i++)
            {
                int len = unchecked((int)ReadU(d, p, 32));
                p += 32;
                if (len < 2 || len > 64) return -1;
                for (int ch2 = 0; ch2 < len - 1; ch2++)
                {
                    int chv = (int)ReadU(d, p, 8);
                    p += 8;
                    if (chv is < 32 or > 126) return -1;
                }
                p += 73;
                if (p > pe) return -1;
            }

            int sv = I();
            if (sv is < 0 or > 64) return -1;
            for (int i = 0; i < sv; i++)
            {
                int key = (int)ReadU(d, p, 5);
                p += 5;
                if (key > 29) return -1;
                p += 192;
            }
            if (p > pe) return -1;
            note = $"S={s} preset=0x{preset:X16} seed={seed} hue={hue} pig={pig} skinSet={skinSet} decals={dd} blends={dbg} morphs={mm} sections={sv} end={p}";
            return p == pe ? p : -1;
        }


        private void Safe(Action a, string what)
        {
            try { a(); }
            catch (Exception ex) { _l.Add($"!! {what}: {ex.GetType().Name}: {ex.Message}"); }
        }

        private static ContentBlockReader.ContentBlock Block(List<ContentBlockReader.ContentBlock> blocks, ulong objId)
        {
            return blocks.First(x =>
                x.Type is ContentBlockReader.BlockType.DynamicSubObject or ContentBlockReader.BlockType.StablyNamedSubObject
                && x.SubGuid.ObjectId == objId
                && x.PayloadBits > 0);
        }

        private static List<ContentBlockReader.ContentBlock> ReadBlocks(byte[] content, int bits, int from)
        {
            var list = new List<ContentBlockReader.ContentBlock>();
            var w = new Ue5BitReader(content, bits);
            w.SetBunchEnd(bits);
            w.Position = from;
            while (w.Position < bits && list.Count < 40)
            {
                ContentBlockReader.ContentBlock? b;
                try { b = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true); }
                catch { break; }
                if (b is null || b.Value.HardOverflow) break;
                list.Add(b.Value);
            }
            return list;
        }

        private static int Bit(byte[] d, int p) => (d[p >> 3] >> (p & 7)) & 1;

        private static ulong ReadU(byte[] d, int p, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++) { v |= (ulong)Bit(d, p + i) << i; }
            return v;
        }

        /// <summary>sub_14F5520 (slot 50): LSB-accumulating bits, early-stop when mask+value >= Max.</summary>
        private static int ReadBoundedInt(byte[] d, ref int p, int max)
        {
            if (p < 0) return 0;
            int mask = 1, value = 0;
            int limit = d.Length * 8;
            while (mask != 0 && p < limit)
            {
                if (Bit(d, p) != 0) value |= mask;
                p++;
                mask <<= 1;
                if (mask + value >= max) break;
            }
            return value;
        }

        private static int SipAt(byte[] d, int p)
        {
            int v = 0, sh = 0;
            for (;;)
            {
                int c = (int)ReadU(d, p, 8);
                p += 8;
                v |= (c >> 1) << sh;
                if ((c & 1) == 0) break;
                sh += 7;
            }
            return v;
        }

        private static int SipLen(byte[] d, int p)
        {
            int n = 0;
            for (;;)
            {
                int c = (int)ReadU(d, p, 8);
                p += 8;
                n += 8;
                if ((c & 1) == 0) break;
            }
            return n;
        }

        private static int ReadSip(byte[] d, ref int p)
        {
            int v = SipAt(d, p);
            p += SipLen(d, p);
            return v;
        }

        private static float F32(byte[] d, int p) => BitConverter.Int32BitsToSingle(unchecked((int)ReadU(d, p, 32)));

        private static double F64(byte[] d, int p) => BitConverter.Int64BitsToDouble(unchecked((long)ReadU(d, p, 64)));

        private static string Guid128(byte[] d, ref int p)
        {
            ulong obj = ReadU(d, p, 64); p += 64;
            uint sid = (uint)ReadU(d, p, 32); p += 32;
            uint rnd = (uint)ReadU(d, p, 32); p += 32;
            return $"0x{obj:X}/{sid}/{rnd}";
        }

        private static string FGuid(byte[] d, ref int p)
        {
            uint a = (uint)ReadU(d, p, 32); p += 32;
            uint b = (uint)ReadU(d, p, 32); p += 32;
            uint cc = (uint)ReadU(d, p, 32); p += 32;
            uint e = (uint)ReadU(d, p, 32); p += 32;
            return $"{a:X8}-{b:X8}-{cc:X8}-{e:X8}";
        }

        /// <summary>Variant: [scalars][decals][blends][GRC][count][pairs] with NO sections map.</summary>
        private static int TryCustomizationNoSections(byte[] d, int s, int pe, out string note)
        {
            note = "";
            int p = s;
            float F() { float v = F32(d, p); p += 32; return v; }
            long L() { long v = unchecked((long)ReadU(d, p, 64)); p += 64; return v; }
            int I() { int v = unchecked((int)ReadU(d, p, 32)); p += 32; return v; }
            bool SliderOk(float v) { return !float.IsNaN(v) && !float.IsInfinity(v) && Math.Abs(v) <= 10f; }

            long preset = L();
            int seed = I();
            float hue = F(), pig = F(), nd1 = F(), nd2 = F();
            if (!SliderOk(hue) || !SliderOk(pig) || !SliderOk(nd1) || !SliderOk(nd2)) return -1;
            int skinSet = I();
            L(); L(); L(); L(); L(); L(); L();
            if (!SliderOk(F()) || !SliderOk(F()) || !SliderOk(F())) return -1;
            L(); L(); L();
            if (!SliderOk(F()) || !SliderOk(F()) || !SliderOk(F()) || !SliderOk(F())) return -1;
            L(); L();
            if (!SliderOk(F()) || !SliderOk(F())) return -1;
            L();
            if (!SliderOk(F())) return -1;

            int dd = I();
            if (dd is < 0 or > 64) return -1;
            p += dd * 424;
            int dbg = I();
            if (dbg is < 0 or > 64) return -1;
            p += dbg * 160;
            p += 1 + 4 + 5;

            int mm = I();
            if (mm is < 2 or > 200) return -1;
            for (int i = 0; i < mm; i++)
            {
                int len = unchecked((int)ReadU(d, p, 32));
                p += 32;
                if (len < 2 || len > 64) return -1;
                for (int ch2 = 0; ch2 < len - 1; ch2++)
                {
                    int chv = (int)ReadU(d, p, 8);
                    p += 8;
                    if (chv is < 32 or > 126) return -1;
                }
                p += 73;
                if (p > pe) return -1;
            }
            if (p != pe) return -1;
            note = $"S={s} preset=0x{preset:X16} seed={seed} hue={hue} pig={pig} skinSet={skinSet} decals={dd} blends={dbg} morphs={mm} (no sections) end={p}";
            return p;
        }

        private static string Ansi(byte[] d, ref int p)
        {
            int len = unchecked((int)ReadU(d, p, 32));
            p += 32;
            if (len <= 0 || len > 4096) return $"<BADLEN {len}>";
            var sb = new StringBuilder();
            for (int i = 0; i < len - 1; i++) { sb.Append((char)ReadU(d, p, 8)); p += 8; }
            return sb.ToString();
        }

        private static string Bits(byte[] d, int from, int n)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < n && from + i < d.Length * 8; i++) sb.Append(Bit(d, from + i));
            return sb.ToString();
        }

        private static string RepoPath(string rel)
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
            return Path.Combine(dir!.FullName, rel);
        }
    }
}
