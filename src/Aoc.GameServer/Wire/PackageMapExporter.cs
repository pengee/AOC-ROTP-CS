/// <summary>
/// Port of protocol/emit/package_map_exporter.{h,cpp} — AoC PackageMap export section.
/// Writes the inline NetGUID→path mapping that precedes actor content when
/// bHasPackageMapExports=1. Only AoC divergence from stock UE5: the 128-bit
/// FIntrepidNetworkGUID replaces the 32-bit FNetworkGUID.
/// </summary>

using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// One entry in the export chain — a NetGUID possibly carrying its path inline.
    /// Used by PackageMapExporter to serialize the NetGUID→path mapping in NMT bunches.
    /// </summary>
    public sealed class ExportEntry
    {
        // The NetGUID for this export entry.
        public FIntrepidNetworkGUID Guid;
        // True if this entry carries a path string (bHasPath=1).
        public bool HasPath;
        // True if the asset should not be loaded (bNoLoad=1).
        public bool NoLoad;
        // True if this entry carries a checksum (bHasChecksum=1).
        public bool HasChecksum;
        // The asset path string (e.g., "/Script/CoreUObject.Class").
        public string Path = "";
        // The optional checksum for the export entry.
        public uint Checksum;
        // The outer (parent) export entry, for recursive chain traversal.
        public ExportEntry? Outer;

        /// <summary>
        /// Create a terminating null entry (ObjectId=0). UE5 stops recursion at null entries.
        /// </summary>
        /// <returns>A new ExportEntry with all default/zero fields.</returns>
        public static ExportEntry Null() => new();

        /// <summary>
        /// Create a static-asset entry with a class blueprint path. Sets bHasPath=1 and bHasChecksum=(checksum!=0).
        /// </summary>
        /// <param name="objectId">The 64-bit object identifier for the asset.</param>
        /// <param name="path">The asset path string (e.g., "/Script/CoreUObject.Class").</param>
        /// <param name="checksum">Optional checksum (0 = no checksum flag set).</param>
        /// <param name="noLoad">True if the asset should not be loaded (bNoLoad=1).</param>
        /// <returns>A new ExportEntry for a static asset.</returns>
        public static ExportEntry Asset(ulong objectId, string path, uint checksum = 0, bool noLoad = false)
            => new()
            {
                Guid = FIntrepidNetworkGUID.FromU64(objectId),
                HasPath = true,
                NoLoad = noLoad,
                HasChecksum = checksum != 0,
                Path = path,
                Checksum = checksum,
            };
    }

    /// <summary>
    /// Writes the AoC PackageMap export section (NetGUID→path chain).
    /// Used by NMT bunches with bHasPackageMapExports=1 to serialize actor class mappings.
    /// </summary>
    public static class PackageMapExporter
    {
        /// <summary>
        /// Write the full export section: bHasRepLayoutExport(1) + NumGUIDs(32) + entries.
        /// Returns the total bits written.
        /// </summary>
        /// <param name="w">The bit writer to write to.</param>
        /// <param name="entries">The span of export entries to serialize.</param>
        /// <returns>The total number of bits written.</returns>
        public static int WriteExportSection(Ue5BitWriter w, ReadOnlySpan<ExportEntry> entries)
        {
            int start = w.BitPosition;
            w.WriteBit(0); // bHasRepLayoutExport = 0 (NetGUID exports, not RepLayout)
            w.WriteUInt32((uint)entries.Length);
            foreach (var entry in entries)
                WriteExportEntry(w, entry);
            return w.BitPosition - start;
        }

        /// <summary>
        /// Write a single (recursive) export entry: GUID + flags + optional path + optional checksum + outer chain.
        /// Returns the total bits written for this entry.
        /// </summary>
        /// <param name="w">The bit writer to write to.</param>
        /// <param name="entry">The ExportEntry to write.</param>
        /// <returns>The total number of bits written for this entry.</returns>
        public static int WriteExportEntry(Ue5BitWriter w, ExportEntry entry)
        {
            int start = w.BitPosition;
            IntrepidNetGuid.Write(w, entry.Guid);

            if (entry.Guid.ObjectId == 0)
                return w.BitPosition - start;

            WriteExportFlags(w, entry.HasPath, entry.NoLoad, entry.HasChecksum);

            if (!entry.HasPath)
                return w.BitPosition - start;

            if (entry.Outer is not null)
                WriteExportEntry(w, entry.Outer);
            else
                IntrepidNetGuid.Write(w, default); // explicit null terminator (128 zero bits)

            WriteFString(w, entry.Path);

            if (entry.HasChecksum)
                w.WriteUInt32(entry.Checksum);

            return w.BitPosition - start;
        }

        /// <summary>
        /// Write the 8-bit FExportFlags byte (bits 0-2: bHasPath/bNoLoad/bHasChecksum, bits 3-7 reserved zero).
        /// </summary>
        /// <param name="w">The bit writer to write to.</param>
        /// <param name="bHasPath">Set bit 0 if this entry carries a path string.</param>
        /// <param name="bNoLoad">Set bit 1 if the asset should not be loaded.</param>
        /// <param name="bHasChecksum">Set bit 2 if this entry carries a checksum.</param>
        public static void WriteExportFlags(Ue5BitWriter w, bool bHasPath, bool bNoLoad, bool bHasChecksum)
        {
            byte flags = 0;
            if (bHasPath) flags |= 0x01;
            if (bNoLoad) flags |= 0x02;
            if (bHasChecksum) flags |= 0x04;
            w.WriteUInt8(flags);
        }

        /// <summary>
        /// Write a UE5 ANSI FString (int32 save_num including NUL + ASCII bytes + NUL terminator).
        /// Delegates to NmtBuilder.WriteFStringAnsi.
        /// </summary>
        /// <param name="w">The bit writer to write to.</param>
        /// <param name="s">The string to encode.</param>
        public static void WriteFString(Ue5BitWriter w, string s) => NmtBuilder.WriteFStringAnsi(w, s);
    }
}
