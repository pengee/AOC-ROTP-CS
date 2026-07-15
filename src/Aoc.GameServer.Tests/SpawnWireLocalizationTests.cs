// Step 2 (localization) — verify the 5 Session-G spawn bunches our WRITER emits are
// internally bit-self-consistent: the actor-bunch header's declared BunchDataBits must
// not exceed the payload bits actually present in the bunch. This mirrors EXACTLY the
// check the real client performs ("Bunch header overflowed") — but parsed from the RAW
// bunch bytes (the client's overflow check is relative to the bunch start, not the
// packet start, so the packet prefix is irrelevant and must not be factored in).
//
// If every bunch passes (declared <= actual payload) our encoder is width-correct and
// the client's rejection is content/state, not a bit-width/alignment bug.

using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class SpawnWireLocalizationTests
{
    private static byte[] LoadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

    [Fact]
    public void SpawnBunches_AreBitSelfConsistent_NoHeaderOverflow()
    {
        NetGuidAllocator allocator = new NetGuidAllocator();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("player-loc");
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        byte[] pcTail = LoadFixture("captured_pc_tail_bytes.bin");

        PlayerPawnSequence seq = PlayerPawnSplicer.Assemble(block, profile, pcTail, 848);

        var bunches = new (string Name, byte[] Bytes)[]
        {
            ("PC", seq.PcSpawn),
            ("Pawn", seq.PawnSpawn),
            ("PlayerState", seq.PlayerStateSpawn),
            ("Possession", seq.Possession),
            ("NameUpdate", seq.NameUpdate),
        };

        foreach ((string name, byte[] bunch) in bunches)
        {
            // Parse the raw bunch (no packet wrapper) — isolates header-vs-payload.
            // NOTE: ParsedBunch.DataStartBit is set to the POST-HEADER position (payload start).
            Ue5BitReader reader = new Ue5BitReader(bunch, bunch.Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8);

            Assert.NotNull(b);
            int payloadStart = b.DataStartBit;            // position of payload start (post-header)
            int payloadBits = bunch.Length * 8 - payloadStart;
            int overhang = bunch.Length * 8 - payloadStart - (int)b.BunchDataBits;

            // (1) The declared payload must fit the actual payload region (client overflow guard).
            Assert.True(b.BunchDataBits <= (uint)payloadBits,
                $"[{name}] BUNCH HEADER OVERFLOW: header claims {b.BunchDataBits} data bits but only " +
                $"{payloadBits} bits are present (headerBits={b.HeaderBits}, payloadStart={payloadStart}, " +
                $"control={b.IsControl} open={b.IsOpen} reliable={b.IsReliable} ch={b.Channel} " +
                $"pme={b.HasPackageMapExports} seq={b.CheckSequence}, bunchLen={bunch.Length}).");

            // (2) Underflow guard: every bit after the declared payload must be <= 7 trailing
            // byte-align padding (the bunch is a whole number of bytes). More => real payload
            // bits were left unaccounted (writer under-sized BunchDataBits).
            Assert.True(overhang is >= 0 and <= 7,
                $"[{name}] trailing overhang {overhang} bits (expected 0..7). Larger => underflow: " +
                $"headerBits={b.HeaderBits} dataBits={b.BunchDataBits} payloadStart={payloadStart} " +
                $"bunchLen={bunch.Length}.");
        }
    }

    [Fact]
    public void NmtWelcome_Baseline_IsBitSelfConsistent()
    {
        // The NMT Welcome is a bunch the real client DOES accept; it must pass the same
        // overflow check our spawn bunches are subjected to, establishing the baseline.
        byte[] nmtBunch = NmtBuilder.BuildWelcome("/Game/Levels/Verra_World_Master",
            "/Game/Blueprints/GameModes/BP_AoCGameMode", "https://ashesofcreation.com").ToArray();

        Ue5BitReader reader = new Ue5BitReader(nmtBunch, nmtBunch.Length * 8);
        ParsedBunch? b = PacketParser.ParseBunchHeader(ref reader, nmtBunch.Length * 8);

        Assert.NotNull(b);
        int payloadStart = b.DataStartBit;
        int payloadBits = nmtBunch.Length * 8 - payloadStart;
        int overhang = nmtBunch.Length * 8 - payloadStart - (int)b.BunchDataBits;

        Assert.True(b.BunchDataBits <= (uint)payloadBits,
            $"NMT baseline overflowed: claims {b.BunchDataBits} but {payloadBits} present.");
        Assert.True(overhang is >= 0 and <= 7,
            $"NMT baseline trailing overhang {overhang} bits (expected 0..7).");
    }

    [Fact]
    public void SpawnBunches_AreByteAligned_NoTrailingPadBits()
    {
        NetGuidAllocator allocator = new NetGuidAllocator();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("player-align");
        SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        byte[] pcTail = LoadFixture("captured_pc_tail_bytes.bin");

        PlayerPawnSequence seq = PlayerPawnSplicer.Assemble(block, profile, pcTail, 848);

        var bunches = new (string Name, byte[] Bytes)[]
        {
            ("PC", seq.PcSpawn),
            ("Pawn", seq.PawnSpawn),
            ("PlayerState", seq.PlayerStateSpawn),
            ("Possession", seq.Possession),
            ("NameUpdate", seq.NameUpdate),
        };

        foreach ((string name, byte[] bunch) in bunches)
        {
            if (bunch.Length == 0) continue;

            Ue5BitReader reader = new Ue5BitReader(bunch, bunch.Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8);

            Assert.NotNull(b);
            int totalBits = b.DataStartBit + (int)b.BunchDataBits;
            Assert.True(totalBits % 8 == 0,
                $"[{name}] NOT BYTE-ALIGNED: headerBits={b.HeaderBits} + BunchDataBits={b.BunchDataBits} = {totalBits} bits, " +
                $"bunchLen={bunch.Length} bytes (={bunch.Length * 8} bits). Trailing gap = {bunch.Length * 8 - totalBits} bits.");
        }
    }
}
