// Step 2 — tests for ActorState (dirty tracking via flags only).

using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class ActorStateTests
    {
        private static ActorSchema TestSchema() => new()
        {
            Type = ActorType.PlayerState,
            ClassName = "AAoCPlayerState",
            RootProperties =
            [
                new PropertySchema { Handle = 1, Name = "BoolProp", Type = PropType.Bool },
                new PropertySchema { Handle = 2, Name = "UInt32Prop", Type = PropType.UInt32 },
                new PropertySchema { Handle = 3, Name = "FloatProp", Type = PropType.Float },
                new PropertySchema { Handle = 4, Name = "EnumProp", Type = PropType.Enum },
                new PropertySchema { Handle = 5, Name = "FGuidProp", Type = PropType.FGuid },
                new PropertySchema { Handle = 6, Name = "FStringProp", Type = PropType.FString },
            ]
        };

        [Fact]
        public void ActorState_Apply_Single_MarksHandleDirty()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(1, SchemaValue.GetBool(true));
            Assert.True(state.IsDirty(1));
            Assert.False(state.IsDirty(2));
            Assert.Single(state.DirtyRootHandles);
        }

        [Fact]
        public void ActorState_Apply_Multiple_MarksAllDirty()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(1, SchemaValue.GetBool(true));
            state.Apply(2, SchemaValue.GetU32(42));
            state.Apply(3, SchemaValue.GetFloat(3.14f));

            Assert.Equal(3, state.DirtyRootHandles.Count);
            Assert.True(state.IsDirty(1));
            Assert.True(state.IsDirty(2));
            Assert.True(state.IsDirty(3));
        }

        [Fact]
        public void ActorState_Apply_Batch_MarksAllDirty()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            Dictionary<uint, SchemaValue> v1 = new()
            {
                [1] = SchemaValue.GetBool(false),
                [2] = SchemaValue.GetU32(100),
                [3] = SchemaValue.GetFloat(1.0f),
            };

            state.Apply(v1);
            Assert.Equal(3, state.DirtyRootHandles.Count);
        }

        [Fact]
        public void ActorState_Apply_OverwriteSameHandle_MarksOnce()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            // Same handle called twice — HashSet keeps unique count.
            state.Apply(2, SchemaValue.GetU32(100));
            state.Apply(2, SchemaValue.GetU32(200));
            Assert.Single(state.DirtyRootHandles);
            Assert.True(state.Current.TryGetValue(2, out SchemaValue? val));
            Assert.Equal(200u, (uint)val.ULong);
        }

        [Fact]
        public void ActorState_SerializeDirty_ReturnsPayloadsOnlyForDirty()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(1, SchemaValue.GetBool(true));
            state.Apply(2, SchemaValue.GetU32(42));
            state.Apply(4, SchemaValue.OfByteEnum(7));
            state.Apply(5, SchemaValue.OfFGuid(new byte[16] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F, 0x10 }));

            Dictionary<uint, byte[]> payloads = state.SerializeDirty();

            Assert.Equal(4, payloads.Count);
            Assert.True(payloads.ContainsKey(1));
            Assert.True(payloads.ContainsKey(2));
            Assert.True(payloads.ContainsKey(4));
            Assert.True(payloads.ContainsKey(5));
            Assert.False(payloads.ContainsKey(3));

            Assert.Empty(state.DirtyRootHandles);
        }

        [Fact]
        public void ActorState_SerializeDirty_HandlesSorted()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(6, SchemaValue.GetString("world"));
            state.Apply(4, SchemaValue.OfByteEnum(3));
            state.Apply(1, SchemaValue.GetBool(true));
            state.Apply(3, SchemaValue.GetFloat(2.71f));
            state.Apply(2, SchemaValue.GetU32(99));
            state.Apply(5, SchemaValue.OfFGuid(new byte[16]));

            Dictionary<uint, byte[]> payloads = state.SerializeDirty();

            List<uint> keys = [..payloads.Keys];
            Assert.Equal(new[] { 1u, 2u, 3u, 4u, 5u, 6u }, keys);
        }

        [Fact]
        public void ActorState_SerializeDirty_NoDirtyHandles_ReturnsEmpty()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            Dictionary<uint, byte[]> payloads = state.SerializeDirty();
            Assert.Empty(payloads);

            state.Apply(1, SchemaValue.GetBool(true));
            state.SerializeDirty();
            Assert.Empty(state.DirtyRootHandles);

            // No new changes — should return empty.
            payloads = state.SerializeDirty();
            Assert.Empty(payloads);
        }

        [Fact]
        public void ActorState_ClearDirty_ClearsWithoutSerializing()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(1, SchemaValue.GetBool(true));
            state.Apply(2, SchemaValue.GetU32(42));
            Assert.Equal(2, state.DirtyRootHandles.Count);

            state.ClearDirty();
            Assert.Empty(state.DirtyRootHandles);
            Assert.Empty(state.SerializeDirty());
        }

        [Fact]
        public void ActorState_CurrentUpdatedAfterApply()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(2, SchemaValue.GetU32(10));

            Assert.True(state.Current.TryGetValue(2, out SchemaValue? val));
            Assert.Equal(10u, (uint)val.ULong);
        }

        [Fact]
        public void ActorState_EnumValue_Tracked()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(4, SchemaValue.OfByteEnum(5));
            Assert.True(state.IsDirty(4));
            state.SerializeDirty();
            Assert.False(state.IsDirty(4));

            state.Apply(4, SchemaValue.OfByteEnum(3));
            Assert.True(state.IsDirty(4));
        }

        [Fact]
        public void ActorState_FGuidValue_Tracked()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            byte[] guid = new byte[16] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
            state.Apply(5, SchemaValue.OfFGuid(guid));
            Assert.True(state.IsDirty(5));
            state.SerializeDirty();
            Assert.False(state.IsDirty(5));

            byte[] guid2 = new byte[16] { 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 };
            state.Apply(5, SchemaValue.OfFGuid(guid2));
            Assert.True(state.IsDirty(5));
        }

        [Fact]
        public void ActorState_MultipleApplySerializeDirtyLoops()
        {
            ActorSchema schema = TestSchema();
            ActorState state = new() { Schema = schema };

            state.Apply(2, SchemaValue.GetU32(100));
            Dictionary<uint, byte[]> d1 = state.SerializeDirty();
            Assert.Single(d1);

            // Apply same value — still dirty (no-op filtering is done by ActorRegistry, not ActorState).
            state.Apply(2, SchemaValue.GetU32(100));
            Dictionary<uint, byte[]> d2 = state.SerializeDirty();
            Assert.Single(d2);
        }
    }
}
