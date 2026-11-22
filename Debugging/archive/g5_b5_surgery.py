# G5 B5 surgery (run once, then delete): h69 blob deletion + dead-gate sweep + ledger ZERO +
# stamp r106 + certification final form + stale-comment fixes. Anchor asserts everywhere.
import sys, os, re
sys.stdout.reconfigure(encoding='utf-8')

def rd(p): return open(p, encoding='utf-8').read()
def wr(p, d): open(p, 'w', encoding='utf-8', newline='').write(d)

# ============ 0. delete the production PlayerConfigWindowProbe duplicate (oracle verified) ============
p = 'src/Aoc.GameServer/Protocol/Emit/PlayerConfigWindowProbe.cs'
assert os.path.exists(p)
os.remove(p)
print('deleted production PlayerConfigWindowProbe.cs (oracle copy verified superset)')

# ============ 1. PcPostOpenPropertyEmitter: h69 blob gone ============
p = 'src/Aoc.GameServer/Protocol/Emit/PcPostOpenPropertyEmitter.cs'
d = rd(p)

old = "        private const uint StreamingStatusHandle = 69;      // ClientUpdateMultipleLevelsStreamingStatusCompressed\n"
assert d.count(old) == 1
d = d.replace(old, "")

i = d.find("        // The genuine's verbatim value bits (phased_d1_constants.txt). r73 INSPECTION")
assert i > 0
j = d.find("        private const int StreamingStatusBits = 3449;\n", i)
assert j > i
j += len("        private const int StreamingStatusBits = 3449;\n")
d = d[:i] + d[j:]

# CapturedValueBitsTotal + doc
i = d.find("        /// <summary>The captured-value debt this emitter ships per login")
assert i > 0
j = d.find("internal static long CapturedValueBitsTotal => StreamingStatusBits;", i)
assert j > i
j += len("internal static long CapturedValueBitsTotal => StreamingStatusBits;\n")
d = d[:i] + d[j:]

# WriteHexValue
i = d.find("        private static void WriteHexValue(Ue5BitWriter w, string hex, int valueBits)")
assert i > 0
j = d.find("        }\n", i)
assert j > i
j += len("        }\n\n")
d = d[:i] + d[j:]

# BuildVoiceAndStatusContent: doc + signature + branch
i = d.find("        /// <summary>Bunch 1 (the genuine chSeq-958 shape)")
assert i > 0
j = d.find("            return (w.ToArray(), w.BitPosition);", i)
assert j > i
j += len("            return (w.ToArray(), w.BitPosition);\n")
NEW = """        /// <summary>Bunch 1 (the genuine chSeq-958 shape): the value-less voice grammar pair
        /// (h70 handshake + h27 enable=false). G5 (2026-11-21): the h69 streaming-status push is
        /// DELETED - its value was the CAPTURE session's streaming-REGION state (shift-1-packed
        /// level paths, r73 inspection; the compressed codec never closed), retired live-proven
        /// by the r73/r74 A/B and now removed with the blob. The oracle keeps the bytes for the
        /// decode tests.</summary>
        public static (byte[] Content, int BitCount) BuildVoiceAndStatusContent()
        {
            Ue5BitWriter w = new(512);
            WriteRpcBlock(w, VoiceHandshakeHandle, null, 0);
            WriteRpcBlock(w, EnableNetworkVoiceHandle, x => x.WriteBit(0), 1);
"""
d = d[:i] + NEW + d[j:]

# BuildLoginResponseBunches: param gone
old = """        /// <summary>Build the full ch3 login-response bunch set (Phase D), riding ch3 at
        /// baseSeq..+2: (1) voice + streaming status, (2) ClientSetTime, (3) ClientRestart +
        /// ClientSetCameraMode. The caller places baseSeq after every lower sequence.</summary>
        public static (byte[] Bunch, ushort Seq, string Label)[] BuildLoginResponseBunches(SpawnProfile profile, PlayerNetGuidBlock block, ushort baseSeq,
            bool sendStreamingStatus = true)
        {
            (byte[] Content, int BitCount) c1 = BuildVoiceAndStatusContent(sendStreamingStatus);"""
assert d.count(old) == 1
d = d.replace(old, """        /// <summary>Build the full ch3 login-response bunch set (Phase D), riding ch3 at
        /// baseSeq..+2: (1) the voice pair, (2) ClientSetTime, (3) ClientRestart +
        /// ClientSetCameraMode. The caller places baseSeq after every lower sequence.</summary>
        public static (byte[] Bunch, ushort Seq, string Label)[] BuildLoginResponseBunches(SpawnProfile profile, PlayerNetGuidBlock block, ushort baseSeq)
        {
            (byte[] Content, int BitCount) c1 = BuildVoiceAndStatusContent();""")

old = 'At(0, c1, "voice+streaming-status RPCs (h70/h27/h69)"),'
assert d.count(old) == 1
d = d.replace(old, 'At(0, c1, "voice RPCs (h70/h27)"),')
assert "StreamingStatusHex" not in d and "StreamingStatusBits" not in d and "CapturedValueBitsTotal" not in d and "WriteHexValue" not in d
wr(p, d)
print('emitter: h69 gone')

# ============ 2. NativeConnectSequencer ============
p = 'src/Aoc.GameServer/Net/NativeConnectSequencer.cs'
d = rd(p)

assert d.count("voice+streaming-status (h70/h27/h69), ClientSetTime") == 1
d = d.replace("voice+streaming-status (h70/h27/h69), ClientSetTime", "voice pair (h70/h27), ClientSetTime")

old = """            // server data arrives. The h69 streaming-status push rode this cluster since
            // Phase-D; RETIRED at r74 (the live A/B proves environment activation without it).
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_LOGIN_RESPONSES, true))
            {
                // r74: h69 streaming-status RETIRED - the r73 A/B run (2026-11-10, stamp r73) proved
                // the environment activates identically WITHOUT the push (config windows/XPTracker/
                // storage all identical, zero new error classes). Default OFF = voice pair only;
                // 1 = the captured blob (rollback path until the blob is deleted at G5).
                bool sendH69 = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_H69_STATUS, false);
                ushort loginSeq = (ushort)((baseSeq + 2) & 0x3FF);
                foreach ((byte[] bunch, ushort seq, string label) in PcPostOpenPropertyEmitter.BuildLoginResponseBunches(profile, block, loginSeq, sendH69))"""
assert d.count(old) == 1
d = d.replace(old, """            // server data arrives. The h69 streaming-status push rode this cluster since
            // Phase-D; RETIRED live-proven at r74 and DELETED at G5 (the blob was the capture
            // session's streaming-region state - see PcPostOpenPropertyEmitter).
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_LOGIN_RESPONSES, true))
            {
                ushort loginSeq = (ushort)((baseSeq + 2) & 0x3FF);
                foreach ((byte[] bunch, ushort seq, string label) in PcPostOpenPropertyEmitter.BuildLoginResponseBunches(profile, block, loginSeq))""")

# 559 message: gate-label interpolations gone
i = d.find("Console.Error.WriteLine($\"[Sequencer] >> ch3 player-config windows (")
assert i > 0
j = d.find("\n", i)
OLDMSG = d[i:j]
assert "AOC_WINDOW_B_GENERATIVE" in OLDMSG and "AOC_PC_ROOTS_GENERATIVE" in OLDMSG
NEWMSG = "Console.Error.WriteLine($\"[Sequencer] >> ch3 player-config windows ({pcBunches.Count} fragments, chSeq {pcSeq}..{(ushort)((pcSeq + pcBunches.Count - 1) & 0x3FF)}, {pcBunches.Sum(b => b.Length)}B, GENERATIVE - G5) sent BEFORE the storage windows -> {session.ClientKey}\");"
d = d[:i] + NEWMSG + d[j:]

# rung-2 comment (242-245)
old = """            // RUNG-3 (2026-10-20i; FLIPPED DEFAULT ON r104d 2026-11-20): the store's creator
            // payload drives the ch19 morph block - the r104c live run proved the per-
            // character M1 emission (ch19 completed, zero errors). A row without json falls
            // back to the rung-2 slice in the emitter (warning, never a throw)."""
assert d.count(old) == 1
d = d.replace(old, """            // RUNG-3 (2026-10-20i; FLIPPED DEFAULT ON r104d 2026-11-20): the store's creator
            // payload drives the ch19 morph block - the r104c live run proved the per-
            // character M1 emission (ch19 completed, zero errors). A row without json falls
            // back to the SPARSE generative default model (warning, never a throw; the rung-2
            // captured slice retired at G5 - MorphStructLawTests pins Build(default) bit-exact).""")
wr(p, d)
print('sequencer: h69 read + gate labels gone')

# ============ 3. GameServerHost: dead-gate sweep + stamp ============
p = 'src/Aoc.GameServer/GameServerHost.cs'
d = rd(p)
DROP = {
    'AOC_SYNTH_MORPH', 'AOC_PATCH_CHAR_NAME', 'AOC_SEND_H69_STATUS',
    'AOC_STORAGE_GENERATIVE', 'AOC_STORAGE_CH19_GENERATIVE', 'AOC_DROP_CH19_COMPONENTS',
    'AOC_CH19_STATS_GENERATIVE', 'AOC_CH19_COMBAT_GENERATIVE', 'AOC_CH19_RESOURCE_GENERATIVE',
    'AOC_CH19_ROOT_GENERATIVE', 'AOC_CH19_ALIGNMENT_GENERATIVE', 'AOC_CH19_PINIT_GENERATIVE',
    'AOC_CH19_OWNER_GENERATIVE', 'AOC_CH19_APPEARANCE_GENERATIVE', 'AOC_CH19_ABILITY_GENERATIVE',
    'AOC_CH19_BASECHAR_GENERATIVE', 'AOC_GAMESTATE_GENERATIVE', 'AOC_CH3_REGISTRY_GENERATIVE',
    'AOC_PAWN_DELTAS_GENERATIVE', 'AOC_CH19_WRAPPER_GENERATIVE', 'AOC_BIND_RESOURCE_STORAGE',
    'AOC_RESOURCE_CLASS_GUID', 'AOC_WINDOW_B_GENERATIVE', 'AOC_PC_ROOTS_GENERATIVE',
    'AOC_SEND_ABILITY_REPLY',
}
i = d.find('enum CommandLineArgs : byte')
ob = d.find('{', i)
cb = d.find('\n    }', ob)
body = d[ob + 1:cb]
lines = body.split('\n')
out, pend = [], []
for ln in lines:
    s = ln.strip()
    m = re.fullmatch(r'([A-Z_0-9]+),', s)
    if m and m.group(1) in DROP:
        pend = []          # drop the member AND its attached comment buffer
        continue
    if s.startswith('//'):
        pend.append(ln)
        continue
    if s == '':
        pend = []
    else:
        out.extend(pend); pend = []
    out.append(ln)
if pend: out.extend(pend)
newbody = '\n' + """
        // G5 (2026-11-21): the conversion-era generative gates (r70-r105: the CH19_* swaps, the
        // storage/config/gamestate/deltas/registry/wrapper gates, SYNTH_MORPH, BIND_RESOURCE_STORAGE,
        // PATCH_CHAR_NAME, DROP_CH19_COMPONENTS, RESOURCE_CLASS_GUID, SEND_H69_STATUS, SEND_ABILITY_REPLY)
        // are REMOVED - those paths ship unconditional-generative and the captured bytes now live
        // only in src/Aoc.GameServer.Tests/Oracle/. The remaining flags are route kill-switches and
        // diagnostics, not capture rollbacks.
""" + '\n'.join(out)
d = d[:ob + 1] + newbody + d[cb:]

old_stamp = d[d.find('            Console.WriteLine("[HOST] BUILD STAMP:'):d.find('\n', d.find('            Console.WriteLine("[HOST] BUILD STAMP:'))]
assert 'r105b' in old_stamp
new_stamp = '            Console.WriteLine("[HOST] BUILD STAMP: r106 (G5 - the rollback machinery is DELETED: probes moved to the test oracle, every generative gate unconditional, the h69 blob gone, the conversion ledger at ZERO). Round history: docs/STATUS.md - do NOT append here again; keep this line short.)");'
d = d.replace(old_stamp, new_stamp)
wr(p, d)
print(f'host: dropped {len(DROP)} dead gates, stamp r106')

# ============ 4. ConversionLedger: final ZERO form ============
p = 'src/Aoc.GameServer/Protocol/Emit/ConversionLedger.cs'
NEW_LEDGER = '''// THE CONVERSION LEDGER - CLOSED FORM (r63 2026-11-08 -> G5 2026-11-21,
// docs/plans/PLAN - Generative Emission Conversion.md).
//
// The ledger was the single declared inventory of captured-bytes debt on the emission paths:
// born because the no-splicing directive was prose-only for ten rounds and the r58-r62 arc kept
// adding gate-ON splices the aggregated metric did not name. Its four governance rules (mirrored
// by ConversionLedgerTests) were: COMPLETENESS (every capture-bearing Protocol/Emit file declared,
// no stale entries), NO-GROWTH (DefaultPathDebtBits() only shrinks; raising the baseline is a user
// decision), TAG COVERAGE (probe-byte copiers tag through EmissionProvenance), and DEBT GATED OFF
// (the default live path ships only DefaultPath regions; dead forensics must not regain defaults).
//
// G5 (round 106) ships the program's end state: BOTH lists EMPTY and the ratchet pinned at ZERO.
// Every captured region converted live-proven (r63-r105b) and the probe bytes moved to reader-side
// test oracles (src/Aoc.GameServer.Tests/Oracle/, same-FQN copies); the rollback replays are
// deleted, not gated. The types stay because ConversionLedgerTests keeps enforcing the closed
// state: a NEW capture array in Protocol/Emit fails COMPLETENESS (it would need a ledger row + a
// declared conversion phase), and DefaultPathDebtBits() <= 0 fails NO-GROWTH on contact.
namespace Aoc.GameServer.Protocol.Emit;

public enum LedgerState
{
    /// <summary>Captured bytes ship on the default live path, awaiting conversion.</summary>
    Splicing,
    /// <summary>Proven dead or retired; forensics-only behind a default-OFF gate; delete on schedule.</summary>
    DeadPendingDeletion,
    /// <summary>Converted - generative bytes ship; the source entry is removed with the probe.</summary>
    Converted,
}

public enum LedgerPhase
{
    G1a_Delete,
    G1b_LoginConstants,
    G1c_PawnDeltas,
    G2_Ch77Generative,
    G3_AppearanceRung3AndWrapper,
    G4_Ch3WindowsAndCh6,
}

/// <summary>One declared unit of captured debt. <see cref="CapturedBits"/> measures the
/// CURRENT bytes from the declaring source, so the ratchet tracks edits, not comments.</summary>
public sealed record LedgerEntry(
    string Region,
    string Source,
    Func<long> CapturedBits,
    LedgerState State,
    LedgerPhase Phase,
    string Notes);

public static class ConversionLedger
{
    /// <summary>Regions shipped on the default live path today. EMPTY since G5 (r106): the
    /// arc 536,875 -> 0 is documented round-by-round in docs/STATUS.md + the PLAN.</summary>
    public static IReadOnlyList<LedgerEntry> DefaultPath { get; } = [];

    /// <summary>Gate-OFF/dead forensic paths. EMPTY since G5 (r106): the last one (the ch77
    /// ability replay, demoted by the r63 calibration) left production with its probe.</summary>
    public static IReadOnlyList<LedgerEntry> GateOffOrDead { get; } = [];

    /// <summary>Sum of the default-path entries' captured bits (the ratchet measurement).</summary>
    public static long DefaultPathDebtBits() => DefaultPath.Sum(e => e.CapturedBits());

    /// <summary>The one-way ratchet: ZERO since G5 (r106, 2026-11-21) - the default live path
    /// emits no captured bytes. Restoring any value here requires an explicit user decision.</summary>
    public const long BaselineDefaultPathDebtBits = 0;

    /// <summary>Files exempt from the probe-tag coverage rule. EMPTY since G5 (r106) - no
    /// production file reads probe bytes any more.</summary>
    public static IReadOnlyList<string> ProxyTagExemptions { get; } = [];
}
'''
wr(p, NEW_LEDGER)
print('ledger: closed form (empty, baseline 0)')

# ============ 5. CaptureCertificationTests: final empty form ============
p = 'src/Aoc.GameServer.Tests/CaptureCertificationTests.cs'
NEW_CERT = '''// G5-i/G5-iv CAPTURE CERTIFICATION (2026-11-21) - CLOSED FORM. The generative program's end
// state (docs/plans/PLAN "G5 DELETION PLAN") is the EMPTY set: src/Aoc.GameServer holds NO
// capture arrays and NO captured blobs. This test enforces that permanently:
//   1. no `static readonly byte[]` / capture-carrier record arrays anywhere in Protocol/Emit;
//   2. no decoder call sites (Convert.FromBase64String / FromHex(">=64hex") / quoted >=128-hex)
//      anywhere in Protocol/Emit;
//   3. the ConversionLedger ratchet stays pinned at ZERO (DefaultPathDebtBits <= 0).
// A NEW capture array or blob landing in production fails 1/2 on contact; a re-gated replay
// fails 3 via the ledger. The captured bytes live ONLY in reader-side test oracles
// (src/Aoc.GameServer.Tests/Oracle/) - legal as decode fixtures, illegal as emission source.
using System.Text.RegularExpressions;
using Xunit;

namespace Aoc.GameServer.Tests;

public class CaptureCertificationTests
{
    // The shapes captured payloads actually use. NOTE: `Fragment[]` (the old probe flag-table
    // shape) is deliberately ABSENT - Ch19TailTopology.Fragment carries flags + sizes only, no
    // bytes; the capture-carrier shapes are byte[] arrays and the old probe-internal types.
    private static readonly Regex ArrayDecl = new(
        @"static readonly (byte\[\]|TailFragment\[\]|ReplyContent)", RegexOptions.Compiled);
    private static readonly Regex DecoderCall = new(
        @"(Convert\\.FromBase64String|FromHex\(""[0-9a-fA-F]{64,}|""[0-9a-fA-F]{128,}"")", RegexOptions.Compiled);

    private static string ProductionEmitDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "Aoc.GameServer", "Protocol", "Emit");
    }

    [Fact]
    public void Production_holds_no_capture_arrays()
    {
        var found = new Dictionary<string, int>();
        foreach (string file in Directory.EnumerateFiles(ProductionEmitDir(), "*.cs"))
        {
            int n = ArrayDecl.Matches(File.ReadAllText(file)).Count;
            if (n > 0) found[Path.GetFileName(file)] = n;
        }
        string report = string.Join("\\n", found.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}"));
        Assert.True(found.Count == 0,
            "PRODUCTION HOLDS CAPTURE ARRAYS (G5 closed set violated - captures belong in "
            + $"src/Aoc.GameServer.Tests/Oracle/ as reader-side oracles):\\n{report}");
    }

    [Fact]
    public void Production_holds_no_decoder_blobs()
    {
        var violations = new List<string>();
        foreach (string file in Directory.EnumerateFiles(ProductionEmitDir(), "*.cs"))
        {
            int hits = DecoderCall.Matches(File.ReadAllText(file)).Count;
            if (hits > 0) violations.Add($"{Path.GetFileName(file)}: {hits} decoder/blob hits");
        }
        Assert.True(violations.Count == 0,
            "CAPTURE-STYLE BLOBS IN PRODUCTION (G5 closed set violated):\\n" + string.Join("\\n", violations));
    }

    [Fact]
    public void The_ledger_stays_pinned_at_zero()
    {
        long measured = Aoc.GameServer.Protocol.Emit.ConversionLedger.DefaultPathDebtBits();
        long baseline = Aoc.GameServer.Protocol.Emit.ConversionLedger.BaselineDefaultPathDebtBits;
        Assert.True(measured == 0 && baseline == 0,
            $"the G5 closed ledger must read ZERO/ZERO (measured {measured}, baseline {baseline}) - "
            + "restoring captured bytes on any path is a user decision (PLAN governance)");
    }
}
'''
wr(p, NEW_CERT)
print('certification: closed form')

# ============ 6. CharacterNamePatchTests: mechanism deleted -> remove test ============
p = 'src/Aoc.GameServer.Tests/CharacterNamePatchTests.cs'
assert os.path.exists(p)
os.remove(p)
print('CharacterNamePatchTests.cs deleted (ReplaceCharacterName/ReplaceMorphBlockPayload gone; the name law is covered by Ch19WrapperEmitterTests W3)')

# ============ 7. stale gate comments -> history ============
fixes = [
    ('src/Aoc.GameServer/Protocol/Emit/StoragePayloadEmitter.cs',
     "// Gates: AOC_STORAGE_GENERATIVE (ch3, r77 DEFAULT ON) / AOC_STORAGE_CH19_GENERATIVE (ch19, r84\n// DEFAULT ON). r85: BOTH channels gain the corrected generative Equipment + the generative 971 push.",
     "// Unconditional-generative since G5 (r106; was AOC_STORAGE_GENERATIVE ch3 r77 / AOC_STORAGE_CH19_GENERATIVE ch19 r84).\n// r85: BOTH channels gained the corrected generative Equipment + the generative 971 push."),
    ('src/Aoc.GameServer/Protocol/Emit/GameStateChainEmitter.cs',
     "so AOC_GAMESTATE_GENERATIVE is FLIPPED DEFAULT ON; the\n    /// captured replay remains the 0-rollback. The probe's 127,314b stay listed in the\n    /// ConversionLedger until the field deletes at G5 (Ch3Config precedent).",
     "so the generative chain became the path;\n    /// G5 (r106) DELETED the captured replay (the 127,314b probe moved to the test oracle; the\n    /// ConversionLedger closed at ZERO)."),
    ('src/Aoc.GameServer/Protocol/Emit/SpawnEmitters.cs',
     "AOC_APPEARANCE_FROM_STORE is armed (default OFF).",
     "AOC_APPEARANCE_FROM_STORE is armed (default ON)."),
    ('src/Aoc.GameServer/Protocol/Emit/ResourceStorageBind.cs',
     "/// Gated AOC_BIND_RESOURCE_STORAGE (default ON).",
     "/// Unconditional since G5 (r106; was AOC_BIND_RESOURCE_STORAGE, default ON since r42)."),
    ('src/Aoc.GameServer/Protocol/Emit/ActionbarRpcEmitter.cs',
     "// block - the law-form that replaces the captured plain1 block2 of the ch3 post-init\n// registry track (AOC_CH3_REGISTRY_GENERATIVE; see PcPostInitWindowEmitter).",
     "// block - the law-form that replaced the captured plain1 block2 of the ch3 post-init\n// registry track (registry replay deleted at G5; see PcPostInitWindowEmitter)."),
    ('src/Aoc.GameServer/Protocol/Emit/PcRootChainEmitter.cs',
    "/// Generative emitters for the config-window PC-root blocks' WALK-CHAIN payloads (plan G4/P1,\n/// 2026-11-10 round 72; gate AOC_PC_ROOTS_GENERATIVE, ships OFF until live-proven).",
    "/// Generative emitters for the config-window PC-root blocks' WALK-CHAIN payloads (plan G4/P1,\n/// 2026-11-10 round 72; live-proven r72b, unconditional since G5)."),
    ('src/Aoc.GameServer/Protocol/Emit/PlayerConfigEmitter.cs',
    "// ROUND 34 (2026-10-23b) -> G4 GENERATIVE WINDOWS (r70/r71) -> r72 GENERATIVE ROOT CHAINS\n// (AOC_PC_ROOTS_GENERATIVE, LIVE-PROVEN r72b) -> G5 (2026-11-21): THE CAPTURED REPLAY IS DELETED.",
    "// ROUND 34 (2026-10-23b) -> G4 GENERATIVE WINDOWS (r70/r71) -> r72 GENERATIVE ROOT CHAINS\n// (LIVE-PROVEN r72b) -> G5 (2026-11-21): THE CAPTURED REPLAY IS DELETED."),
]
for p, old, new in fixes:
    d = rd(p)
    assert d.count(old) == 1, f"comment anchor failed: {p}"
    wr(p, d.replace(old, new))
print('stale gate comments rewritten to history')
print('B5 SURGERY DONE')
