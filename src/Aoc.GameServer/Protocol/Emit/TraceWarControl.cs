// r109 TRACE INSTRUMENT (Bundle A, docs/RUNBOOK-trace-bundle-A.md): the war-record CONTROL file
// loader. The G5 invariant holds: production embeds ZERO captured bytes - the genuine pd986 record
// pair lives ONLY in the test oracle (Oracle/PawnPostInitDeltaProbe.cs), and the trace run extracts
// it to an EXTERNAL file that the host reads ONLY when AOC_TRACE_WAR_CONTROL names a path.
// Purpose: in one x64dbg session the client's content-block reader (sub_4230D50, HDR-ENUM site
// 0x423189D) sees the genuine record pair (control, parses clean) and OUR generative pair (the r108
// FATAL) back-to-back on ch19 - the diff of the per-block header values is the 17-bit header law.
// Standing directive: this replay is DIAGNOSTIC-ONLY - never on the default path, and the fix for
// the r108 fatal stays a CRACKED law, not these bytes.
namespace Aoc.GameServer.Protocol.Emit;

public static class TraceWarControl
{
    // File format: [u32 magic 'AWC1'][u32 version=1][u32 totalBits][packed payload, bit0-first
    // inside every byte, ceil(totalBits/8) bytes]. The payload = the pd986 record-pair bit slice
    // ([17b hdr][SIP export][SIP window-bits][window] x 2, 1508 bits as captured).
    public const uint Magic = 0x31435741;   // 'A','W','C','1' little-endian
    public const uint Version = 1;
    public const int MaxBits = 65536;

    /// <summary>Loads + validates a control file. On any problem returns false with a human-readable
    /// <paramref name="error"/> (the sequencer logs it and continues WITHOUT the control - a missing
    /// trace instrument must never break a session).</summary>
    public static bool TryLoad(string path, out byte[] content, out int bits, out string error)
    {
        content = Array.Empty<byte>(); bits = 0; error = "";
        if (string.IsNullOrWhiteSpace(path)) { error = "empty path"; return false; }
        if (!File.Exists(path)) { error = $"file not found: {path}"; return false; }
        try
        {
            byte[] raw = File.ReadAllBytes(path);
            if (raw.Length < 12) { error = $"file too short ({raw.Length}B)"; return false; }
            uint magic = (uint)(raw[0] | raw[1] << 8 | raw[2] << 16 | raw[3] << 24);
            uint version = (uint)(raw[4] | raw[5] << 8 | raw[6] << 16 | raw[7] << 24);
            uint total = (uint)(raw[8] | raw[9] << 8 | raw[10] << 16 | raw[11] << 24);
            if (magic != Magic) { error = $"bad magic 0x{magic:X8} (want 0x{Magic:X8})"; return false; }
            if (version != Version) { error = $"bad version {version} (want {Version})"; return false; }
            if (total == 0 || total > MaxBits) { error = $"totalBits {total} out of range (0,{MaxBits}]"; return false; }
            if (raw.Length != 12 + (total + 7) / 8) { error = $"payload length {raw.Length - 12} != ceil({total}/8)"; return false; }
            content = raw[12..]; bits = (int)total;
            return true;
        }
        catch (Exception e) { error = $"{e.GetType().Name}: {e.Message}"; return false; }
    }
}
