// Port of protocol/emit/intrepid_netguid.h — AoC's 128-bit distributed NetGUID.
// Replaces stock UE5's 32-bit FNetworkGUID. Layout: 4 consecutive uint32 LSB-first.

using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire;

/// <summary>AoC's distributed NetGUID (UIntrepidNetServerPackageMap::InternalLoadObject).</summary>
public struct FIntrepidNetworkGUID
{
    public ulong ObjectId;
    public uint ServerId;
    public uint Randomizer;

    public bool IsValid => ObjectId != 0;
    public bool IsDefault => ObjectId == 0 && ServerId == 0 && Randomizer == 0;

    public static FIntrepidNetworkGUID FromU64(ulong obj) => new() { ObjectId = obj };
}

/// <summary>Write/read an FIntrepidNetworkGUID (128 bits, 4 × uint32 LSB-first).</summary>
public static class IntrepidNetGuid
{
    public static void Write(Ue5BitWriter bw, FIntrepidNetworkGUID g)
    {
        uint objLo = (uint)(g.ObjectId & 0xFFFFFFFFUL);
        uint objHi = (uint)(g.ObjectId >> 32);
        bw.WriteUInt32(objLo);
        bw.WriteUInt32(objHi);
        bw.WriteUInt32(g.ServerId);
        bw.WriteUInt32(g.Randomizer);
    }

    public static FIntrepidNetworkGUID Read(ref Ue5BitReader r)
    {
        uint objLo = (uint)r.ReadBits(32);
        uint objHi = (uint)r.ReadBits(32);
        uint serverId = (uint)r.ReadBits(32);
        uint randomizer = (uint)r.ReadBits(32);
        return new FIntrepidNetworkGUID
        {
            ObjectId = objLo | ((ulong)objHi << 32),
            ServerId = serverId,
            Randomizer = randomizer,
        };
    }
}
