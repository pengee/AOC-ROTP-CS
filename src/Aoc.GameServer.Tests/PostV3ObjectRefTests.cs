using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Validates the post-V3 object-ref encoder + generator against the fh-verified read
    /// oracle (reconciled 2026-09-20): variable-width bounded ReadSerializeInt (sub_14F5520)
    /// + ReadSip + ReadBits, no terminator handle (streams end at exhaustion). This is a
    /// deterministic, local BitDiff-style gate: if the write side (ObjectRefCodec /
    /// PostV3PropertyStream) diverges from the read side, the round-trip fails here —
    /// before any live-client run. The earlier full-width read form (which the original
    /// ch=78 capture decode used) is superseded.
    /// </summary>
    public sealed class PostV3ObjectRefTests
    {
        private const int MaxHandle = PlayerPawnSchema.MaxHandle; // 31

        [Fact]
        public void ObjectRefCodec_WriteNew_MatchesCapturedCh78PlayerStateSample()
        {
            // Captured ch=78 PlayerState ref (Debugging/output/pawn_objref_raw.txt):
            //   rawLE = 0xFD 0x38 0x4F 0xA1 0x02 0x88 0x96 0x26 0x01
            //   -> ObjectId = 0x26968802A14F38FD (low 64 bits, LSB-first), flag = 0x01
            const ulong objectId = 0x2696_8802_A14F_38FDUL;
            byte[] expected = [0xFD, 0x38, 0x4F, 0xA1, 0x02, 0x88, 0x96, 0x26, 0x01];

            Ue5BitWriter w = new(16);
            int bits = ObjectRefCodec.WriteNew(w, objectId);

            Assert.Equal(ObjectRefCodec.NewRefBits, bits); // 72
            Assert.Equal(expected, w.ToArray());
        }

        [Fact]
        public void PawnPostV3_EncodesFourObjectRefs_VerifiedAgainstReadOracle()
        {
            const ulong pc = 0x1111_2222_3333_4444UL;
            const ulong ps = 0x5555_6666_7777_8888UL;

            Dictionary<uint, SchemaValue> refs = new()
            {
                [10] = SchemaValue.OfObjectRef(pc), // Owner
                [13] = SchemaValue.OfObjectRef(pc), // Instigator
                [15] = SchemaValue.OfObjectRef(ps), // PlayerState
                [16] = SchemaValue.OfObjectRef(pc), // Controller
            };

            Ue5BitWriter w = new(256);
            PostV3PropertyStream.Write(w, PlayerPawnSchema.Build(), refs, MaxHandle);

            // Decode with the fh-verified oracle (variable-width bounded handle; no
            // terminator handle — the stream ends at exhaustion).
            var r = new Ue5BitReader(w.RawBytes, w.BitPosition);
            var decoded = new List<(uint Handle, ulong ObjectId)>();

            while (true)
            {
                if (r.RemainingBits < 1) break; // exhaustion
                uint handle = r.ReadSerializeInt((uint) MaxHandle);
                if (r.Overflowed || handle >= MaxHandle) break; // garbage guard

                ulong? sip = r.ReadSip();
                Assert.True(sip.HasValue, $"SIP underflow at handle {handle}");
                int payloadBits = (int) sip.Value;

                // Object refs are 72-bit NEW refs.
                Assert.Equal(ObjectRefCodec.NewRefBits, payloadBits);

                ulong objectId = r.ReadBits(64);
                byte flag = (byte) r.ReadBits(8);
                Assert.Equal(ObjectRefCodec.NewRefFlag, flag); // 0x01

                decoded.Add((handle, objectId));
            }

            Assert.Equal(
                new List<(uint, ulong)> { (10, pc), (13, pc), (15, ps), (16, pc) },
                decoded);
        }

    }
}
