using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// T2 for PC: value-based GUID remap of the PC capture fixture (capture → emulator GUIDs).
    /// Mirrors PawnGuidRemap. The capture contains SNA actor GUID + archetype constant
    /// 0x309FD7F5912A3C33, and a Block0 destroy sub-object GUID. Both are remapped by value.
    /// Exports are already identical, so no export remap is needed.
    /// </summary>
    public static class PcGuidRemap
    {
        public static byte[] Remap(byte[] capture, IReadOnlyList<(FIntrepidNetworkGUID From, FIntrepidNetworkGUID To)> map)
        {
            byte[] result = (byte[])capture.Clone();
            foreach ((FIntrepidNetworkGUID from, FIntrepidNetworkGUID to) in map)
            {
                int totalBits = capture.Length * 8;
                for (int pos = 0; pos + 128 <= totalBits; pos++)
                {
                    if (!GuidEquals(capture, pos, from)) { continue; }
                    WriteGuid(result, pos, to);
                }
            }
            return result;
        }

        public static List<(FIntrepidNetworkGUID From, FIntrepidNetworkGUID To)> BuildMap(byte[] capture, ulong emulatorPcObjId, uint emulatorServerId)
        {
            FIntrepidNetworkGUID actorFrom = LocateActorByArchetype(capture);
            FIntrepidNetworkGUID block0From = ReadBlock0Guid(capture);

            FIntrepidNetworkGUID actorTo = new FIntrepidNetworkGUID
            {
                ObjectId = emulatorPcObjId,
                ServerId = emulatorServerId,
                Randomizer = SpawnEmitters.RandomHash(emulatorPcObjId),
            };

            ulong block0Obj = emulatorPcObjId + 0x200;
            FIntrepidNetworkGUID block0To = new FIntrepidNetworkGUID
            {
                ObjectId = block0Obj,
                ServerId = emulatorServerId,
                Randomizer = SpawnEmitters.RandomHash(block0Obj),
            };

            List<(FIntrepidNetworkGUID, FIntrepidNetworkGUID)> map =
            [
                (actorFrom, actorTo),
                (block0From, block0To)
            ];
            return map;
        }

        private const ulong PcArchetypeObj = 0x309FD7F5912A3C33UL;

        private static FIntrepidNetworkGUID LocateActorByArchetype(byte[] d)
        {
            int totalBits = d.Length * 8;
            for (int pos = 128; pos + 128 <= totalBits; pos++)
            {
                if (ReadBits(d, pos, 64) == PcArchetypeObj
                    && (uint)ReadBits(d, pos + 64, 32) == 0
                    && (uint)ReadBits(d, pos + 96, 32) == 0)
                {
                    return ReadGuid(d, pos - 128);
                }
            }
            throw new InvalidOperationException("PC archetype GUID not found");
        }

        private static FIntrepidNetworkGUID ReadBlock0Guid(byte[] d)
        {
            const int block0Start = 4126;
            const int guidStart = block0Start + 2;
            return ReadGuid(d, guidStart);
        }

        private static bool GuidEquals(byte[] d, int pos, FIntrepidNetworkGUID g)
            => ReadBits(d, pos, 64) == g.ObjectId
               && (uint)ReadBits(d, pos + 64, 32) == g.ServerId
               && (uint)ReadBits(d, pos + 96, 32) == g.Randomizer;

        private static FIntrepidNetworkGUID ReadGuid(byte[] d, int pos) => new()
        {
            ObjectId = ReadBits(d, pos, 64),
            ServerId = (uint)ReadBits(d, pos + 64, 32),
            Randomizer = (uint)ReadBits(d, pos + 96, 32),
        };

        private static ulong ReadBits(byte[] d, int pos, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++)
            {
                if (((d[(pos + i) >> 3] >> ((pos + i) & 7)) & 1) != 0)
                {
                    v |= 1UL << i;
                }
            }
            return v;
        }

        private static void WriteGuid(byte[] d, int pos, FIntrepidNetworkGUID g)
        {
            WriteBits(d, pos, g.ObjectId, 64);
            WriteBits(d, pos + 64, g.ServerId, 32);
            WriteBits(d, pos + 96, g.Randomizer, 32);
        }

        private static void WriteBits(byte[] d, int pos, ulong value, int n)
        {
            for (int i = 0; i < n; i++)
            {
                int bit = (int)((value >> i) & 1);
                int p = pos + i;
                d[p >> 3] = (byte)((d[p >> 3] & ~(1 << (p & 7))) | (bit << (p & 7)));
            }
        }
    }
}
