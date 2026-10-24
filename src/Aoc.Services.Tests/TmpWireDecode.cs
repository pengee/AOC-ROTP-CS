// r38 diagnostic (the side-chat ask): decode the ACTUAL GetCharacters reply the client
// receives - the roster order + each blob's fields (5 = id, 6 = name, 10 = created,
// 11 = updated) - against the REAL emulator.db (a temp copy; Initialize would migrate it).
using System;
using System.IO;
using System.Linq;
using Aoc.Services.XClient;
using Aoc.Store;
using Google.Protobuf;
using IcsXClient;
using IcsCommon;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.Services.Tests
{
    public class TmpWireDecode(ITestOutputHelper output)
    {
        [Fact]
        public void Decode_The_Actual_GetCharacters_Reply()
        {
            string? root = null;
            for (DirectoryInfo? d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            {
                if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln"))) { root = d.FullName; break; }
            }
            Assert.NotNull(root);
            string srcDb = Path.Combine(root!, "src", "Aoc.Server", "data", "emulator.db");
            Assert.True(File.Exists(srcDb), srcDb);
            string dir = Path.Combine(Path.GetTempPath(), "r38-wire-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string dbFile = Path.Combine(dir, "emulator.db");
            File.Copy(srcDb, dbFile);
            try
            {
                CharacterStore store = new CharacterStore($"Data Source={dbFile}");
                store.Initialize();
                XClientEmulator emulator = new(charactersPath: null, store: store);
                const string world = "aoc-emu-uswest0-local";

                MessageWrapper request = new MessageWrapper
                {
                    MessageData = ByteString.CopyFrom(new GetCharactersRequest { WorldId = world }.ToByteArray()),
                };
                byte[] replyBytes = emulator.BuildGetCharacters(request).MessageData.ToByteArray();
                output.WriteLine($"reply bytes: {replyBytes.Length}");
                DumpRaw(replyBytes, output);

                GetCharactersReply? reply = GetCharactersReply.Parser.ParseFrom(replyBytes);
                output.WriteLine($"roster entries: {reply.CharactersRaw.Count}");
                int idx = 0;
                foreach (ByteString bs in reply.CharactersRaw)
                {
                    byte[] blob = bs.ToByteArray();
                    output.WriteLine($"-- entry {idx} ({blob.Length}B) --");
                    DumpCharacterBlob(blob, output);
                    idx++;
                }
            }
            finally
            {
                try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
            }
        }

        /// <summary>Walks the raw protobuf fields of one character blob and prints the
        /// top-level field numbers + the decoded values (the varints/strings/bytes).</summary>
        private static void DumpCharacterBlob(byte[] blob, ITestOutputHelper output)
        {
            int pos = 0;
            while (pos < blob.Length)
            {
                (int fieldNum, int wireType, int headerLen) = ReadKey(blob, pos);
                pos += headerLen;
                switch (wireType)
                {
                    case 0: // varint
                        (ulong value, int len) = ReadVarint(blob, pos);
                        pos += len;
                        output.WriteLine($"   field {fieldNum} varint = {value} (0x{value:X})");
                        break;
                    case 2: // length-delimited
                        (ulong l, int ll) = ReadVarint(blob, pos);
                        pos += ll;
                        int n = (int)l;
                        byte[] data = blob[pos..Math.Min(pos + n, blob.Length)];
                        pos += n;
                        string asText = System.Text.Encoding.UTF8.GetString(data);
                        bool printable = data.All(b => b >= 0x20 && b < 0x7F);
                        output.WriteLine($"   field {fieldNum} bytes[{n}] = {(printable ? "\"" + asText + "\"" : Convert.ToHexString(data)[..Math.Min(48, Convert.ToHexString(data).Length)] + "...")}");
                        break;
                    default:
                        output.WriteLine($"   field {fieldNum} wire{wireType} (stop)");
                        return;
                }
            }
        }

        private static void DumpRaw(byte[] bytes, ITestOutputHelper output)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Math.Min(64, bytes.Length); i++) { sb.Append(Convert.ToHexString(bytes[i..(i + 1)])).Append(' '); }
            output.WriteLine("head: " + sb);
        }

        private static (int, int, int) ReadKey(byte[] b, int pos)
        {
            (ulong key, int len) = ReadVarint(b, pos);
            return ((int)(key >> 3), (int)(key & 7), len);
        }

        private static (ulong, int) ReadVarint(byte[] b, int pos)
        {
            ulong v = 0; int shift = 0; int i = 0;
            while (pos + i < b.Length)
            {
                byte by = b[pos + i];
                v |= (ulong)(by & 0x7F) << shift;
                i++;
                if ((by & 0x80) == 0) { break; }
                shift += 7;
            }
            return (v, i);
        }
    }
}
