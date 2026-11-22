// G5 (2026-11-21): CAPTURE ORACLES - moved verbatim out of the production assembly
// (src/Aoc.GameServer/Protocol/Emit/*Probe.cs). Reader-side test oracles only: the default live
// path no longer holds or reads any of these bytes (PLAN G5). Same namespace + type names so the
// oracle tests compile unchanged.
// THE ABILITY REPLY PROBE v4 (r58b, 2026-10-25): the genuine's ch77 design-actor bunch
// CONTENT bits, verbatim (the 51/49-bit bunch headers STRIPPED - the r58 live run proved
// the verbatim-header replay parks the partial window: the client's ch77 expects the
// SESSION's base sequence (the r46-era law: the first reliable bunch on a new channel
// must carry InSeq[ch]+1), not the genuine's 954/955 - every re-send dropped as
// "outdated", the window never completed). The emitter writes OUR headers (the
// ActorBuilder form: the open+reliable+partial+init+pme for the initial; the
// reliable+partial+final for the closer) with the session's ch77 seqs around these
// content bits.
//   seq 954 content = 2793 bits: the SNA (the design actor ObjectId 586|60|0x6EE87EE4)
//     + the export entries (the pme flag rides OUR header) + the first blocks.
//   seq 955 content = 6905 bits: the remaining blocks (the design records: the
//     purchased ranks, the cooldowns, the +1.0/-1.0 float stat modifiers).
// Gated AOC_SEND_ABILITY_REPLY (default ON).
namespace Aoc.GameServer.Protocol.Emit;

public static class Ch77ReplyProbe
{
    public sealed record ReplyContent(int Bits, byte[] Bytes);

    /// <summary>The initial fragment's content (the SNA + the exports + the first blocks).</summary>
    public static readonly ReplyContent Initial = new(2793, Convert.FromBase64String(
        "DAAAAKAEAAAAAAAAeAAAAMj90N0OlAQAAAAAAAB4AAAAyP3Q3QwmAAAAgtjSztzaytzoht7a4N7cytzoADgFe3+kBAAAAAAAAHgA" +
        "AADI/dDdDpQEAAAAAAAAeAAAAMj90N0MGgAAAJLc6MrkwsboktzM3gAiW9PFqQQAAAAAAAB4AAAAyP3Q3Q6UBAAAAAAAAHgAAADI" +
        "/dDdDCQAAACEwubKhtDC5MLG6MrkktzM3gBSMb6YrQQAAAAAAAB4AAAAyP3Q3Q6UBAAAAAAAAHgAAADI/dDdDBYAAACG3trEwuiS" +
        "3MzeAIIYz3GwBAAAAAAAAHgAAADI/dDdDpQEAAAAAAAAeAAAAMj90N0MIgAAAILE0tjS6PKG3trg3tzK3OgAuFzHPLUEAAAAAAAA" +
        "eAAAAMj90N0OlAQAAAAAAAB4AAAAyP3Q3QweAAAApujC6OaG3trg3tzK3OgApHGS4AE="));

    /// <summary>The closing fragment's content (the remaining design records).</summary>
    public static readonly ReplyContent Final = new(6905, Convert.FromBase64String(
        "SgIAAAAAAAA8AAAA5H7obiG7i24xhrQcAAAAAAAAAAAZ4sVq/mov5AAAAAAAAAAAY8UVEku/vTjcBAoAhHcUCAAAAAAQdACuNJvW" +
        "wvHSzkUTBggkCBDxYBIAAAAAAADgAQAAIPdDdwMhiZIAAAAAAAAADwAAALkfuhsLkwAAAAAAAAAPAAAAuR+6m888DASRkAJAUAIA" +
        "AAAAAAA8AAAA5H7obkcQIAgAAAB8ACznbZGnUAUAAAAAAAAAAAAAAAAAAAAAAAAAAAAEIkyUp1AFAAAAOK4OLUAEKWhWbMrfDivl" +
        "tgMAAAAAJCUAAAAAAADAAwAAQO6H7radAI7vAAAAAAAAAA8AAAC5H7qbTwPAhek4eQoV0CM6ADCTlTdPoTJqX7K2yyhPoQKISgAA" +
        "AAAAAIAHAACA3A/d7QwBA8fVoQUEiCAFTYWKTflbhmGl3HYMHgAAAJUUAJQIufIUKoCsBAAAAAAAAHgAAADI/dDdklAAAJYAAAAA" +
        "AAAADwAAALkfulsAtAQAAAAAAAB4AAAAyP3Q3d5gmAGKGQAAAAAAAAAAAAAACQAAABEAAAB4VtZcH2MAAIp2YUITAAAAeVYSXR9j" +
        "AACKdmFCEgAAAHhWRUhNYwAAAMAMQxQAAAB5Vm1ITWMAAADADEMVAAAAeVaawFdjAABmZoY/FgAAANBWdn5yYwAAAACAPxcAAADi" +
        "Vnd+cmMAAAAAgD8YAAAAjgEvVsDnKVQAAIA/GQAAAHkAm0OU5SlUAACAvzoucAAAAAAAAAAAAAAAIAAAAGAAAAAAAMA6PIA8hQoA" +
        "IN8BAAAAAAAAHgAAAHI/dDfeDnkXGQoOiQAAAAAAAAAA/nAwIAAQiEzQasW/53MzGph2iyVPoQIQIIhM0GrFv+dz8x6odoslT6EC" +
        "KDCITNBqxb/nc8MdqHaLJU+hAkhAiEzQasW/53MjILB2iyVPoQIwAECAAEBO2kdPoXJwJLE2DSAADAAYX7IrT6GaZ9WZmSUGACAF" +
        "QF2TbnkK1QiAuibd8hSqAABln8vlKVQBAMo+l8tTqBAAAAAAAAAAIAAAAAAAAABAAAAAAAAAAAAIAFD2uVyeQhUAoOxzuTyFCoAB" +
        "AAAAHQAAAAAAAOA/AAAAAAAA4D8AAAAAAADgPyQAAHIVhclTqAAA"));
}
