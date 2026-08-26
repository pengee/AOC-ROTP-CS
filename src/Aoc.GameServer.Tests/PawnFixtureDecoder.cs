// Phase D — test helper: decodes a captured Pawn/PC ActorOpen bunch payload
// (export section + SerializeNewActor) to recover the exact values, so the
// generator can be round-trip validated against the capture.
//
// NOTE: captured_pawn_actor_open.bin is export-section ONLY (7 exports, 917 bytes;
// the SNA section is absent) — the 3-GUID reads overflow without advancing and
// HasLocation decodes false, so the SNA code paths below are unreachable on that
// fixture. The SNA writer grammar is exercised byte-faithfully by SpawnHeaderTests
// / SpawnWriterTests against the PC fixture (the reassembled PC spawn capture).

using Aoc.Protocol.Wire;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Tests
{
    public sealed class PawnFixtureDecode
    {
        public List<ExportEntry> Exports = new();
        public FIntrepidNetworkGUID Actor;
        public FIntrepidNetworkGUID Archetype;
        public FIntrepidNetworkGUID Level;
        public bool HasLocation;
        public bool QuantizeLocation;
        public int LocX, LocY, LocZ;
        public bool HasRotation, HasScale, HasVelocity;
    }

    public static class PawnFixtureDecoder
    {
        public static PawnFixtureDecode Decode(byte[] fixture, out int snaEndBits)
        {
            var r = new Ue5BitReader(fixture);
            var result = new PawnFixtureDecode();

            // Export section: [bHasRepLayoutExport=0][uint32 NumGUIDs] + entries.
            r.ReadBit(); // bHasRepLayoutExport (ignored)
            uint num = r.ReadUInt32();
            for (int i = 0; i < (int)num; i++)
            {
                var e = ReadExport(ref r);
                if (e is not null) result.Exports.Add(e);
            }

            // SerializeNewActor.
            result.Actor = IntrepidNetGuid.Read(ref r);
            result.Archetype = IntrepidNetGuid.Read(ref r);
            result.Level = IntrepidNetGuid.Read(ref r);

            result.HasLocation = r.ReadBit() == 1;
            if (result.HasLocation)
            {
                result.QuantizeLocation = r.ReadBit() == 1;
                if (result.QuantizeLocation)
                    (result.LocX, result.LocY, result.LocZ) = ReadPackedVector(ref r, 24);
                else
                {
                    r.ReadBits(64); r.ReadBits(64); r.ReadBits(64);
                }
            }

            result.HasRotation = r.ReadBit() == 1;
            if (result.HasRotation)
            {
                ReadCompressedShort(ref r); ReadCompressedShort(ref r); ReadCompressedShort(ref r);
            }

            result.HasScale = r.ReadBit() == 1;
            if (result.HasScale) ReadPackedVector(ref r, 24);

            result.HasVelocity = r.ReadBit() == 1;
            if (result.HasVelocity) ReadPackedVector(ref r, 20);

            snaEndBits = r.Position;
            return result;
        }

        private static ExportEntry? ReadExport(ref Ue5BitReader r)
        {
            var g = IntrepidNetGuid.Read(ref r);
            if (g.ObjectId == 0) return null;
            byte flags = (byte)r.ReadBits(8);
            bool hasPath = (flags & 1) != 0;
            bool noLoad = (flags & 2) != 0;
            bool hasChecksum = (flags & 4) != 0;
            var e = new ExportEntry
            {
                Guid = g,
                HasPath = hasPath,
                NoLoad = noLoad,
                HasChecksum = hasChecksum,
            };
            if (hasPath)
            {
                e.Outer = ReadExport(ref r);
                e.Path = r.ReadFString() ?? "";
                if (hasChecksum) e.Checksum = r.ReadUInt32();
            }
            return e;
        }

        private static (int, int, int) ReadPackedVector(ref Ue5BitReader r, int maxBitsPerComponent)
        {
            // IDA-grounded MAIN codec (sub_1D30010): prefix SerializeInt(128) with
            // v7=(prefix>>6), numBits=prefix&0x3F, then 3x numBits-bit 2's-complement
            // comps (raw wire comps = cm × 10 for location). The historical
            // SerializeInt(25) + bias-offset grammar was structurally incompatible with
            // the client. maxBitsPerComponent is unused (the wire prefix self-describes).
            uint prefix = r.ReadSerializeInt(128);
            int numBits = (int)(prefix & 0x3F);
            if (numBits == 0)
            {
                // v7 ? 3x doubles : 3x floats — consume the widest form (never occurs in fixtures).
                r.ReadBits(64 * 3);
                return (0, 0, 0);
            }
            int ix = Sdec(r.ReadBits(numBits), numBits);
            int iy = Sdec(r.ReadBits(numBits), numBits);
            int iz = Sdec(r.ReadBits(numBits), numBits);
            return (ix, iy, iz);
        }

        private static int Sdec(ulong raw, int numBits)
        {
            if (numBits <= 0) return 0;
            ulong sign = 1UL << (numBits - 1);
            return (int)((long)(raw ^ sign) - (long)sign);
        }

        private static short ReadCompressedShort(ref Ue5BitReader r)
        {
            bool bShort = r.ReadBit() == 1;
            if (bShort) return (short)r.ReadUInt16();
            int v = 0;
            for (int i = 0; i < 8; i++) v |= r.ReadBit() << i;
            return (short)(sbyte)v;
        }
    }
}
