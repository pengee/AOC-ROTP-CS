using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// AoC's distributed NetGUID (UIntrepidNetServerPackageMap::InternalLoadObject).
    /// 128-bit struct: ObjectId(64) + ServerId(32) + Randomizer(32), written as 4 × uint32 LSB-first.
    /// </summary>
    public struct FIntrepidNetworkGUID
    {
        // The object identifier (64 bits, unique per actor within a server instance).
        public ulong ObjectId;
    
        // The server ID that owns this GUID (32 bits).
        public uint ServerId;
    
        // A randomizer to prevent GUID collisions across restarts (32 bits).
        public uint Randomizer;

        // True if the ObjectId is non-zero (valid GUID).
        public bool IsValid => ObjectId != 0;
    
        // True if all fields are zero (default/invalid GUID).
        public bool IsDefault => ObjectId == 0 && ServerId == 0 && Randomizer == 0;

        /// <summary>
        /// Create a FIntrepidNetworkGUID from a 64-bit object ID with default ServerId and Randomizer.
        /// </summary>
        /// <param name="obj">The 64-bit object identifier.</param>
        /// <returns>A new FIntrepidNetworkGUID with the given ObjectId.</returns>
        public static FIntrepidNetworkGUID FromU64(ulong obj) => new() { ObjectId = obj };
    }

    /// <summary>
    /// Write/read an FIntrepidNetworkGUID (128 bits, 4 × uint32 LSB-first).
    /// Used by PackageMapExporter to serialize GUIDs on the wire.
    /// </summary>
    public static class IntrepidNetGuid
    {
        /// <summary>
        /// Write a FIntrepidNetworkGUID to the bit writer as 4 consecutive uint32 values (LSB-first).
        /// Layout: ObjectIdLo(32) + ObjectIdHi(32) + ServerId(32) + Randomizer(32).
        /// </summary>
        /// <param name="writer">The bit writer to write to.</param>
        /// <param name="networkGuid">The GUID to write.</param>
        public static void Write(Ue5BitWriter writer, FIntrepidNetworkGUID networkGuid)
        {
            uint objLo = (uint) (networkGuid.ObjectId & 0xFFFFFFFFUL);
            uint objHi = (uint) (networkGuid.ObjectId >> 32);
            writer.WriteUInt32(objLo);
            writer.WriteUInt32(objHi);
            writer.WriteUInt32(networkGuid.ServerId);
            writer.WriteUInt32(networkGuid.Randomizer);
        }

        /// <summary>
        /// Read a FIntrepidNetworkGUID from the bit reader as 4 consecutive uint32 values (LSB-first).
        /// Reassembles ObjectIdLo + ObjectIdHi into a single ulong.
        /// </summary>
        /// <param name="reader">The bit reader positioned at the GUID data (passed by ref to preserve cursor advances).</param>
        /// <returns>The deserialized FIntrepidNetworkGUID.</returns>
        public static FIntrepidNetworkGUID Read(ref Ue5BitReader reader)
        {
            uint objLo = (uint) reader.ReadBits(32);
            uint objHi = (uint) reader.ReadBits(32);
            uint serverId = (uint) reader.ReadBits(32);
            uint randomizer = (uint) reader.ReadBits(32);
        
            return new FIntrepidNetworkGUID
            {
                ObjectId = objLo | ((ulong )objHi << 32),
                ServerId = serverId,
                Randomizer = randomizer,
            };
        }
    }
}
