using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Empirical RPC-bunch template extractor. Walks ch3 post-open bunches in the GENUINE
    /// replay and reads an FName from each bunch's content start (per FNameResolver.ReadFName =
    /// the inverse of the RPC FName wire format). Bunches whose content decodes to a real
    /// function name are genuine RPC bunches — their header flags + FName + trailing param bits
    /// are the exact template for emitting ClientRestart.
    /// Output -> Debugging/output/rpc_template_probe.txt
    /// </summary>
    public sealed class RpcBunchTemplateProbe
    {
        private readonly ITestOutputHelper _output;
        public RpcBunchTemplateProbe(ITestOutputHelper output) => _output = output;

        private static string OutDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.GetTempPath();
            }
        }

        [Fact]
        public void ExtractRpcBunchTemplates()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // Known RPC function names from TRACE §8.4 (so we can recognize genuine RPC bunches).
            var knownRpc = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ClientMoveResponsePacket", "ClientAckUpdateLevelVisibility", "ClientSetSpectatorWaiting",
                "ClientRestart", "ClientInitializeCharacter", "RequestInitializeCharacter",
                "ClientSetSpectatorLocation", "ClientWasKicked", "ClientReturnToMainMenuWithTextReason",
                "ClientGameEnded", "ClientTravel", "ClientCapBandwidth", "ClientFlushLevelStreaming",
                "ReceiveUnPossessPawn", "ServerAcknowledgePossession", "ServerSetSpectatorLocation",
                "ServerSetSpectatorWaiting", "ServerNotifyLoadedWorld", "ServerRestartPlayer",
            };

            var sb = new StringBuilder();
            int pcChannel = 3;
            int hits = 0;
            int scanned = 0;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                List<BunchChunk> chunks;
                try { chunks = BunchFramingWalker.FramePacket(rpkt).ToList(); }
                catch { continue; }
                foreach (var c in chunks)
                {
                    if (c.Channel != pcChannel || c.Kind == BunchType.ActorOpen) continue;
                    int bufBits = rpkt.Raw.Length * 8;
                    int end = c.ContentStartBit + c.ContentBitCount;
                    if (end > bufBits || c.ContentBitCount < 8 || c.ContentBitCount > 256) continue;

                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    rr.Position = c.ContentStartBit;
                    rr.SetBunchEnd(end);
                    string? name = FNameResolver.ReadFName(ref rr);
                    if (name == null) continue;
                    scanned++;

                    int fnameBits = rr.Position - c.ContentStartBit;
                    int remBits = c.ContentBitCount - fnameBits;
                    byte[] rem = new byte[(remBits + 7) / 8];
                    var rr2 = new Ue5BitReader(rpkt.Raw, bufBits);
                    rr2.Position = c.ContentStartBit + fnameBits;
                    rr2.SetBunchEnd(end);
                    for (int i = 0; i < remBits; i++)
                        if (rr2.ReadBit() != 0) rem[i / 8] |= (byte)(1 << (i % 8));

                    bool isRpc = knownRpc.Contains(name) || name.StartsWith("Client") || name.StartsWith("Server");
                    sb.AppendLine($"{(isRpc ? ">>> " : "    ")}ch={c.Channel} seq={c.ChSeq} rel={c.IsReliable} open={c.IsOpen} " +
                        $"close={c.IsClose} partial={c.IsPartial} kind={c.Kind} bits={c.ContentBitCount} " +
                        $"fname='{name}' fnameBits={fnameBits} remBits={remBits} remHex={Convert.ToHexString(rem).ToLowerInvariant()}");
                    if (isRpc) hits++;
                    if (hits >= 60 && scanned >= 120) break;
                }
                if (hits >= 60) break;
            }
            sb.Insert(0, $"scannedFNameReads={scanned} rpcHits={hits}\n");
            string file = Path.Combine(OutDir, "rpc_template_probe.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
