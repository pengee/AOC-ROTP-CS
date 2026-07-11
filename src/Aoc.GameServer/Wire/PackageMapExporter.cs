// Port of protocol/emit/package_map_exporter.{h,cpp} — AoC PackageMap export section.
// Writes the inline NetGUID→path mapping that precedes actor content when
// bHasPackageMapExports=1. Only AoC divergence from stock UE5: the 128-bit
// FIntrepidNetworkGUID replaces the 32-bit FNetworkGUID.

using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire;

/// <summary>One entry in the export chain — a NetGUID possibly carrying its path inline.</summary>
public sealed class ExportEntry
{
    public FIntrepidNetworkGUID Guid;
    public bool HasPath;
    public bool NoLoad;
    public bool HasChecksum;
    public string Path = "";
    public uint Checksum;
    public ExportEntry? Outer;

    /// <summary>Terminating null entry (ObjectId=0). UE5 stops recursion here.</summary>
    public static ExportEntry Null() => new();

    /// <summary>Static-asset entry (class blueprint path). Sets bHasPath=1, bHasChecksum=(checksum!=0).</summary>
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

/// <summary>Writes the AoC PackageMap export section (NetGUID→path chain).</summary>
public static class PackageMapExporter
{
    /// <summary>Write the full export section: [bHasRepLayoutExport=0][uint32 NumGUIDs] + entries.</summary>
    public static int WriteExportSection(Ue5BitWriter w, ReadOnlySpan<ExportEntry> entries)
    {
        int start = w.BitPosition;
        w.WriteBit(0); // bHasRepLayoutExport = 0 (NetGUID exports, not RepLayout)
        w.WriteUInt32((uint)entries.Length);
        foreach (var entry in entries)
            WriteExportEntry(w, entry);
        return w.BitPosition - start;
    }

    /// <summary>Write a single (recursive) export entry. Returns bits written.</summary>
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

    /// <summary>Write the 8-bit FExportFlags byte (bits 3-7 reserved zero).</summary>
    public static void WriteExportFlags(Ue5BitWriter w, bool bHasPath, bool bNoLoad, bool bHasChecksum)
    {
        byte flags = 0;
        if (bHasPath) flags |= 0x01;
        if (bNoLoad) flags |= 0x02;
        if (bHasChecksum) flags |= 0x04;
        w.WriteUInt8(flags);
    }

    /// <summary>Write a UE5 ANSI FString (int32 save_num incl. NUL + ASCII + NUL).</summary>
    public static void WriteFString(Ue5BitWriter w, string s) => NmtBuilder.WriteFStringAnsi(w, s);
}
