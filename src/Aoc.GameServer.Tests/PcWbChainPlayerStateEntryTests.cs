using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// r107 ROOT CAUSE of the 'player' 3D tag: the shipped wB root chain (pawn@9 + name@53) never
    /// delivered PC.PlayerState — the run logs carry ZERO `FGuidReferences ... PropName: PlayerState`
    /// lines where the genuine shows the unmapped-then-resolved pair, so the PC's PS ref is NULL and
    /// every PS-backed widget falls back to the local default. The entry rides visit 19, the ordinal
    /// of the r47 live-proven OPEN chain ([flag0][SIP19][PS guid][SIP22][FVector][SIP0]).
    /// </summary>
    public class PcWbChainPlayerStateEntryTests
    {
        private static Ue5BitReader Reader(byte[] b, int bits) => new(b, bits);

        [Fact]
        public void WithoutPsId_ChainIsTheLegacyTwoEntryForm()
        {
            var w = new Ue5BitWriter(512);
            PcRootChainEmitter.WritePawnAndNameChain(w, 0x1122334455667788, 60, 0xAABBCCDD, "hero");
            var r = Reader(w.ToArray(), w.BitPosition);
            Assert.Equal(0, r.ReadBit());
            Assert.Equal(PcRootChainEmitter.VisitPawnReference, r.ReadSip());
            Assert.Equal(0x55667788u, r.ReadUInt32());
            Assert.Equal(0x11223344u, r.ReadUInt32());
            Assert.Equal(60u, r.ReadUInt32());
            Assert.Equal(0xAABBCCDDu, r.ReadUInt32());
            Assert.Equal(PcRootChainEmitter.VisitDesignName, r.ReadSip());   // straight to the name
            Assert.Equal("hero", r.ReadFString());
            Assert.Equal(0UL, r.ReadSip());
            Assert.Equal(0, r.RemainingBits);
        }

        [Fact]
        public void WithPsId_Visit19EntryCarriesThePsTriple_Between9And53()
        {
            var w = new Ue5BitWriter(512);
            PcRootChainEmitter.WritePawnAndNameChain(w, 0x1122334455667788, 60, 0xAABBCCDD, "hero",
                psObjectId: 0x00FFFFFF00010004, psRandomizer: 0x12345678);
            var r = Reader(w.ToArray(), w.BitPosition);
            Assert.Equal(0, r.ReadBit());
            Assert.Equal(PcRootChainEmitter.VisitPawnReference, r.ReadSip());
            r.ReadUInt64(); r.ReadUInt32(); r.ReadUInt32();                  // pawn triple
            Assert.Equal(19UL, r.ReadSip());                                 // PC.PlayerState
            Assert.Equal(0x00010004u, r.ReadUInt32());                       // ps obj low, high
            Assert.Equal(0x00FFFFFFu, r.ReadUInt32());
            Assert.Equal(60u, r.ReadUInt32());
            Assert.Equal(0x12345678u, r.ReadUInt32());                       // PS's OWN randomizer
            Assert.Equal(PcRootChainEmitter.VisitDesignName, r.ReadSip());
            Assert.Equal("hero", r.ReadFString());
            Assert.Equal(0UL, r.ReadSip());
            Assert.Equal(0, r.RemainingBits);
        }
    }
}
