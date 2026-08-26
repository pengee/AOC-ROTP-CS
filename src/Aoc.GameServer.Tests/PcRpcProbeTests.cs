using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// PcRpcProbe.BuildParameterlessRpcBunch must emit [bunch header][SI(handle,max)][SIP(0)]:
    /// scanning the emitted bits for a start offset where the canonical reader recovers
    /// (handle, SIP==0) consuming all remaining bits must yield EXACTLY ONE solution — i.e.
    /// the body is unambiguously decodable under the same grammar used for inbound
    /// property/RPC streams (ActorRootReader.DecodeProperties semantics).
    /// </summary>
    public sealed class PcRpcProbeTests
    {
        [Theory]
        [InlineData(346u, 512u)]
        [InlineData(183u, 256u)]
        [InlineData(1205u, 2048u)]
        public void ParameterlessRpcBunch_UniqueCleanParse(uint handle, uint maxHandle)
        {
            Environment.SetEnvironmentVariable("AOC_CIC_MAXHANDLE", maxHandle.ToString());
            try
            {
                byte[] bunch = PcRpcProbe.BuildParameterlessRpcBunch(handle, chSequence: 777);
                var bits = new bool[bunch.Length * 8];
                for (int i = 0; i < bits.Length; i++)
                    bits[i] = (bunch[i >> 3] >> (i & 7)) != 0;

                int solutions = 0;
                for (int start = 0; start + 16 <= bits.Length; start++)
                {
                    var r = new Ue5BitReader(bunch, bunch.Length * 8);
                    r.Position = start;
                    uint h = r.ReadSerializeIntFull(handle > maxHandle ? handle : maxHandle);
                    if (h != handle) continue;
                    ulong? sip = r.ReadSip();
                    if (sip is null || sip.Value != 0) continue;
                    // remaining bits must be zero-padding only
                    bool clean = true;
                    for (int p = r.Position; p < bits.Length; p++)
                        if (bits[p]) { clean = false; break; }
                    if (clean) solutions++;
                }
                Assert.Equal(1, solutions);
            }
            finally
            {
                Environment.SetEnvironmentVariable("AOC_CIC_MAXHANDLE", null);
            }
        }
    }
}
