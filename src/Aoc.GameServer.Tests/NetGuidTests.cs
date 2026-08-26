using System.Text;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class NetGuidAllocatorTests
    {
        [Fact]
        public void First_Block_Base_Is_DynamicBase()
        {
            NetGuidAllocator alloc = new NetGuidAllocator();
            PlayerNetGuidBlock block = alloc.AllocatePlayerBlock("p1");
            Assert.Equal(NetGuidAllocator.KDynamicBase, block.Base);
        }

        [Fact]
        public void Block_Slots_Stride_By_Two()
        {
            NetGuidAllocator alloc = new NetGuidAllocator();
            PlayerNetGuidBlock b = alloc.AllocatePlayerBlock("p1");
            Assert.Equal(b.Base + 0, b.PlayerController);
            Assert.Equal(b.Base + 2, b.Pawn);
            Assert.Equal(b.Base + 4, b.PlayerState);
            Assert.Equal(b.Base + 6, b.AbilityComponent);
            Assert.Equal(b.Base + 8, b.StatsComponent);
            Assert.Equal(b.Base + 10, b.AlignmentComponent);
            Assert.Equal(b.Base + 12, b.CombatComponent);
            Assert.Equal(b.Base + 14, b.BaseCharacterInfo);
            Assert.Equal(b.Base + 16, b.InteractInfo);
        }

        [Fact]
        public void All_Slots_Are_Even_ObjectIds()
        {
            NetGuidAllocator alloc = new NetGuidAllocator();
            PlayerNetGuidBlock b = alloc.AllocatePlayerBlock("p1");
            Assert.Equal(0uL, b.Pawn & 1);
            Assert.Equal(0uL, b.PlayerState & 1);
        }

        [Fact]
        public void Distinct_Players_Get_Distinct_Blocks()
        {
            NetGuidAllocator alloc = new NetGuidAllocator();
            PlayerNetGuidBlock a = alloc.AllocatePlayerBlock("p1");
            PlayerNetGuidBlock b = alloc.AllocatePlayerBlock("p2");
            Assert.NotEqual(a.Base, b.Base);
            Assert.Equal(NetGuidAllocator.KBlockSize, b.Base - a.Base);
        }

        [Fact]
        public void Get_And_Release_Block()
        {
            NetGuidAllocator alloc = new NetGuidAllocator();
            alloc.AllocatePlayerBlock("p1");
            Assert.True(alloc.GetBlock("p1").IsValid);
            alloc.ReleasePlayerBlock("p1");
            Assert.False(alloc.GetBlock("p1").IsValid);
        }
    }

    public class IntrepidNetGuidTests
    {
        [Fact]
        public void RoundTrip_Preserves_All_Fields()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            FIntrepidNetworkGUID g = new FIntrepidNetworkGUID
            {
                ObjectId = 0x123456789ABCDEF0UL,
                ServerId = 7,
                Randomizer = 9,
            };
            IntrepidNetGuid.Write(w, g);

            Ue5BitReader r = new Ue5BitReader(w.RawBytes, w.BitPosition);
            FIntrepidNetworkGUID back = IntrepidNetGuid.Read(ref r);
            Assert.Equal(g.ObjectId, back.ObjectId);
            Assert.Equal(g.ServerId, back.ServerId);
            Assert.Equal(g.Randomizer, back.Randomizer);
        }

        [Fact]
        public void Default_Guid_Is_All_Zero()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            IntrepidNetGuid.Write(w, default);
            Ue5BitReader r = new Ue5BitReader(w.RawBytes, w.BitPosition);
            FIntrepidNetworkGUID back = IntrepidNetGuid.Read(ref r);
            Assert.True(back.IsDefault);
        }

        [Fact]
        public void Written_Size_Is_128_Bits()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            IntrepidNetGuid.Write(w, FIntrepidNetworkGUID.FromU64(42));
            Assert.Equal(16, w.ByteLength);
        }
    }

    public class PackageMapExporterTests
    {
        private static string ReadFString(ref Ue5BitReader r)
        {
            int saveNum = (int)r.ReadUInt32();
            if (saveNum == 0) return "";
            StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < saveNum - 1; i++)
                sb.Append((char)r.ReadBits(8));
            r.ReadBits(8); // NUL
            return sb.ToString();
        }

        [Fact]
        public void Null_Terminator_Entry_Is_16_Zero_Bytes()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            PackageMapExporter.WriteExportEntry(w, ExportEntry.Null());
            Assert.Equal(16, w.ByteLength);
            Assert.All(w.ToArray(), b => Assert.Equal(0, b));
        }

        [Fact]
        public void Section_Header_And_Count_RoundTrip()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            ExportEntry asset = ExportEntry.Asset(120, "/Game/Classes/BP_RandomChar.BP_RandomChar_C", checksum: 0xABCD);
            PackageMapExporter.WriteExportSection(w, new[] { asset });

            Ue5BitReader r = new Ue5BitReader(w.RawBytes, w.BitPosition);
            Assert.Equal(0, r.ReadBit());                  // bHasRepLayoutExport
            Assert.Equal(1u, r.ReadUInt32());               // NumGUIDsInBunch
            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
            Assert.Equal(120uL, guid.ObjectId);            // asset ObjectId
            Assert.Equal(0u, guid.ServerId);
            Assert.Equal(0u, guid.Randomizer);
            int flags = (int)r.ReadBits(8);
            Assert.Equal(0x05, flags);                      // bHasPath + bHasChecksum
            // null outer GUID (128 zero bits)
            FIntrepidNetworkGUID outer = IntrepidNetGuid.Read(ref r);
            Assert.True(outer.IsDefault);
            string path = ReadFString(ref r);
            Assert.Equal("/Game/Classes/BP_RandomChar.BP_RandomChar_C", path);
            Assert.Equal(0xABCDu, r.ReadUInt32());          // checksum
        }

        [Fact]
        public void NoPath_Entry_Has_Zero_Flags_And_No_Path()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            ExportEntry e = new ExportEntry { Guid = FIntrepidNetworkGUID.FromU64(5), HasPath = false };
            PackageMapExporter.WriteExportEntry(w, e);

            Ue5BitReader r = new Ue5BitReader(w.RawBytes, w.BitPosition);
            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
            Assert.Equal(5uL, guid.ObjectId);
            Assert.Equal(0ul, r.ReadBits(8));                // flags = 0x00
        }

        [Fact]
        public void Asset_With_Checksum_ByteLength_Is_Expected()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            ExportEntry asset = ExportEntry.Asset(120, "/Game/X", checksum: 0xABCD);
            PackageMapExporter.WriteExportSection(w, new[] { asset });
            // header(1) + count(32) + guid(128) + flags(8) + null outer(128)
            // + FString "/Game/X" (32 count + 9 bytes) + checksum(32)
            Assert.Equal(54, w.ByteLength);
        }
    }
}
