using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Verifies the FName dictionary (docs/reference/fname_dictionary.json, extracted from the
    /// live client's UE5.6 FNamePool) is wired into both the READ (decode) and WRITE (emit)
    /// pipelines via <see cref="FNameResolver"/> and <see cref="Ch3FNameDecoder"/>.
    /// </summary>
    public sealed class FNameResolverTests
    {
        private static void EnsureLoaded()
        {
            bool loaded = FNameResolver.Load();
            Assert.True(loaded,
                $"FName dictionary failed to load. DefaultPath={FNameResolver.DefaultPath()} " +
                "(set AOC_FNAME_DICTIONARY or place fname_dictionary.json beside the exe / in docs/reference).");
        }

        // ---- READ pipeline: index -> name ----

        [Fact]
        public void Resolve_KnownIndices()
        {
            EnsureLoaded();
            Assert.Equal("None", FNameResolver.Resolve(0));
            Assert.Equal("ByteProperty", FNameResolver.Resolve(3));
            // EName[102] = Actor (hardcoded engine name; not stored in the pool at 102).
            Assert.Equal("Actor", FNameResolver.Resolve(102));
            // Pool names (large ComparisonIndices) resolve from the dictionary.
            Assert.Equal("ClientMoveResponsePacked", FNameResolver.Resolve(0xA26C)); // == 41580
            Assert.Equal("ClientMoveResponsePacked", FNameResolver.Resolve(41580));
        }

        [Fact]
        public void Resolve_UnknownIndex_FallsBackToLegacyToken()
        {
            EnsureLoaded();
            // 9,999,999 is not a real FName index -> legacy FName[n] fallback.
            Assert.Equal("FName[9999999]", FNameResolver.Resolve(9_999_999));
            // Hardcoded boundary index unknown in both pool and EName table -> EName[n] fallback.
            Assert.Equal("EName[703]", FNameResolver.Resolve(0x2BF));
        }

        [Fact]
        public void Resolve_WithNumberSuffix()
        {
            EnsureLoaded();
            Assert.Equal("ByteProperty_2", FNameResolver.Resolve(3, 2));
        }

        [Fact]
        public void ResolveEName_ResolvesAndPassesThrough()
        {
            EnsureLoaded();
            Assert.Equal("Actor", FNameResolver.ResolveEName("EName[102]"));
            Assert.Equal("Foo", FNameResolver.ResolveEName("Foo"));
            Assert.Equal("None", FNameResolver.ResolveEName("EName[0]"));
        }

        [Fact]
        public void TryResolve_ReturnsTrueForKnownIndex()
        {
            EnsureLoaded();
            Assert.True(FNameResolver.TryResolve(102, out string name));
            Assert.Equal("Actor", name);
            Assert.False(FNameResolver.TryResolve(9_999_999, out _));
        }

        // ---- WRITE pipeline: name -> index ----

        [Fact]
        public void TryGetIndex_RoundTrips()
        {
            EnsureLoaded();
            // "Actor" lives in the pool at ComparisonIndex 531.
            Assert.True(FNameResolver.TryGetIndex("Actor", out int idx));
            Assert.Equal(531, idx);
            Assert.True(FNameResolver.TryGetIndex("ClientMoveResponsePacked", out int idx2));
            Assert.Equal(0xA26C, idx2);
            Assert.False(FNameResolver.TryGetIndex("NoSuchFNameXYZ", out _));
        }

        // ---- WRITE/READ inverse pair (channel-name / RPC FName form) ----

        [Fact]
        public void Write_ReadFName_RoundTrips_Hardcoded()
        {
            EnsureLoaded();
            var w = new Ue5BitWriter();
            FNameResolver.Write(w, 3); // hardcoded EName[3] = ByteProperty
            var r = new Ue5BitReader(w.ToArray());
            Assert.Equal("ByteProperty", FNameResolver.ReadFName(ref r));
        }

        [Fact]
        public void Write_ReadFName_RoundTrips_PoolName()
        {
            EnsureLoaded();
            var w = new Ue5BitWriter();
            FNameResolver.Write(w, 0xA26C); // ClientMoveResponsePacked
            var r = new Ue5BitReader(w.ToArray());
            Assert.Equal("ClientMoveResponsePacked", FNameResolver.ReadFName(ref r));
        }

        [Fact]
        public void Write_ParseStaticName_AgreesForHardcoded()
        {
            EnsureLoaded();
            var w = new Ue5BitWriter();
            FNameResolver.Write(w, 3);
            var r = new Ue5BitReader(w.ToArray());
            // ParseStaticName caps hardcoded indices at 0x2BF, so 3 -> "EName[3]".
            Assert.Equal("EName[3]", PacketParser.ParseStaticName(ref r));
        }

        [Fact]
        public void ReadFName_FStringBranch()
        {
            EnsureLoaded();
            var w = new Ue5BitWriter();
            w.WriteBit(0);                 // not hardcoded
            w.WriteFString("ClientRestart");
            w.WriteUInt32(0);
            var r = new Ue5BitReader(w.ToArray());
            Assert.Equal("ClientRestart", FNameResolver.ReadFName(ref r));
        }

        // ---- Phase 2: ch3 command / RPC FName extraction ----

        [Fact]
        public void Ch3_ResolveCommandFName_KnownMaps()
        {
            EnsureLoaded();
            Assert.Equal("StatRepInt32EveryoneProxy", Ch3FNameDecoder.ResolveCommandFName(0x969A40));
            Assert.Equal("StatRepFloatArrayEveryoneProxy", Ch3FNameDecoder.ResolveCommandFName(0x969A07));
            Assert.Equal("CurrentEffects", Ch3FNameDecoder.ResolveCommandFName(0x9699FF));
        }

        [Fact]
        public void Ch3_ReadRpcFName_FromBunchPayload()
        {
            EnsureLoaded();
            // Simulate an RPC bunch payload whose first field is the RPC FName.
            var w = new Ue5BitWriter();
            FNameResolver.Write(w, 0xA26C); // ClientMoveResponsePacked RPC
            var payload = w.ToArray();
            var r = new Ue5BitReader(payload, payload.Length * 8);
            Assert.Equal("ClientMoveResponsePacked", Ch3FNameDecoder.ReadRpcFName(ref r));
        }

        // ---- Tier 1: channel-name resolution in the bunch header (ParseStaticName EName form) ----

        [Fact]
        public void WriteBunchHeader_ChName_ResolvesThroughResolver()
        {
            EnsureLoaded();
            // "Actor" must map to the engine EName 102 (NOT the pool index 531 that TryGetIndex
            // returns). The resolver-backed path must therefore be wire-identical to the legacy
            // numeric ChNameENameIdx=102 path.
            var ctxNamed = new EmitContext
            {
                Channel = 3, ChSequence = 1, IsReliable = true, IsControl = false, ChName = "Actor"
            };
            var ctxNumeric = new EmitContext
            {
                Channel = 3, ChSequence = 1, IsReliable = true, IsControl = false
            };

            var wNamed = new Ue5BitWriter();
            ActorBuilder.WriteBunchHeader(wNamed, ctxNamed, 0);
            var wNumeric = new Ue5BitWriter();
            ActorBuilder.WriteBunchHeader(wNumeric, ctxNumeric, 0);

            Assert.Equal(wNumeric.ToArray(), wNamed.ToArray());
        }

        [Fact]
        public void WriteBunchHeader_ChName_ParsesBackToActor()
        {
            EnsureLoaded();
            var ctx = new EmitContext
            {
                Channel = 3, ChSequence = 7, IsReliable = true, IsControl = false, ChName = "Actor"
            };
            var w = new Ue5BitWriter();
            ActorBuilder.WriteBunchHeader(w, ctx, 0);

            var r = new Ue5BitReader(w.ToArray());
            var bunch = PacketParser.ParseBunchHeader(ref r, r.EffectiveBits);
            Assert.NotNull(bunch);
            Assert.Equal("Actor", FNameResolver.ResolveEName(bunch!.ChannelName));
        }

        [Fact]
        public void TryGetHardcodedIndex_Actor_IsEName102()
        {
            EnsureLoaded();
            Assert.True(FNameResolver.TryGetHardcodedIndex("Actor", out int idx));
            Assert.Equal(102, idx);
            // The pool path returns the DIFFERENT (pool) index — confirming the two APIs are distinct.
            Assert.True(FNameResolver.TryGetIndex("Actor", out int poolIdx));
            Assert.NotEqual(102, poolIdx);
        }

        // ---- Tier 2: RPC-by-name emit (inverse of Ch3FNameDecoder.ReadRpcFName) ----

        [Fact]
        public void BuildRpcBunch_RoundTripsRpcFName()
        {
            EnsureLoaded();
            byte[] bytes = PcRpcProbe.BuildRpcBunch("ClientMoveResponsePacked", 1);

            var r = new Ue5BitReader(bytes);
            var bunch = PacketParser.ParseBunchHeader(ref r, r.EffectiveBits);
            Assert.NotNull(bunch);
            Assert.Equal(3u, bunch!.Channel);

            r.Position = bunch.DataStartBit;
            Assert.Equal("ClientMoveResponsePacked", Ch3FNameDecoder.ReadRpcFName(ref r));
        }
    }
}
