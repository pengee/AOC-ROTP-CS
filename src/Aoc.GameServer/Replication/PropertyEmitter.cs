using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using System.Collections.Generic;

namespace Aoc.GameServer.Replication
{
    /// <summary>
    /// UE5 replication delta bunch emitter. Accepts an ActorState with dirty handles
    /// pre-populated, serializes only those properties, and builds the complete delta bunch.
    /// </summary>
    public static class PropertyEmitter
    {
        /// <summary>
        /// Emit a property delta bunch for the given actor state.
        /// Grammar (IDA-verified sub_3F2DC60 ReadPropertyChangeHeader; empirically confirmed against
        /// the captured ch=78 pawn spawn): bunch header + for each dirty root property
        /// [SerializeIntFull(handle, maxHandle)][WriteSip(payloadBits)][value] + terminator
        /// [SerializeIntFull(maxHandle, maxHandle)]. The per-property SIP uses the LSB-continuation
        /// codec (WriteSip), NOT the MSB SerializeIntPacked; the handle uses the full-width
        /// SerializeInt so a terminator value == maxHandle is representable.
        /// </summary>
        /// <param name="schema">The actor's replication schema.</param>
        /// <param name="state">The actor state with DirtyRootHandles populated and Current values set.</param>
        /// <param name="context">The emit context with channel, sequence, and flags.</param>
        /// <param name="outW">The output bit writer to write the complete delta bunch to.</param>
        /// <returns>The total number of bits written.</returns>
        public static int Emit(ActorSchema schema, ActorState state, EmitContext context, Ue5BitWriter outW)
        {
            // Serialize dirty to clear the dirty set and get payloads
            var payloads = state.SerializeDirty();
            if (payloads.Count == 0) { return 0; }

            int start = outW.BitPosition;
            Ue5BitWriter headerTemp = new Ue5BitWriter(128);

            // Build header with placeholder bunchDataBits (patched later).
            ActorBuilder.WriteBunchHeader(headerTemp, context, 0);

            int headerBits = headerTemp.BitPosition;

            // Write header bits to output.
            for (int i = 0; i < headerBits; i++)
            {
                int bit = (headerTemp.RawBytes[i >> 3] >> (i & 7)) & 1;
                outW.WriteBit(bit);
            }

            // Post-V3 property stream: [SerializeIntFull(handle, maxHandle)][WriteSip(payloadBits)][value]*
            // then a terminator (handle == maxHandle). maxHandle is the exclusive bound on valid
            // handles, so a value equal to maxHandle is the loop terminator.
            int maxHandle = schema.RootProperties.Count;
            List<uint> sortedHandles = [..payloads.Keys];
            sortedHandles.Sort();

            foreach (uint handle in sortedHandles)
            {
                // Full-width SerializeInt so the terminator (== maxHandle) is representable.
                outW.WriteSerializeIntFull(handle, (uint)maxHandle);

                byte[] payload = payloads[handle];
                int payloadBitCount = payload.Length * 8;

                // Per-property payload-bit count: LSB-continuation SIP (WriteSip), matching the
                // captured ch=78 decode (ReadSip).
                outW.WriteSip((ulong)payloadBitCount);

                for (int i = 0; i < payloadBitCount; i++)
                {
                    int bit = (payload[i >> 3] >> (i & 7)) & 1;
                    outW.WriteBit(bit);
                }
            }

            // Terminator: handle == maxHandle ends the property stream.
            outW.WriteSerializeIntFull((uint)maxHandle, (uint)maxHandle);

            // Patch the bunchDataBits field in the header.
            uint finalPayloadBits = (uint)(outW.BitPosition - headerBits);
            PatchBunchDataBits(outW, headerBits, finalPayloadBits);

            return outW.BitPosition - start;
        }

        /// <summary>
        /// Patch the BunchDataBits field in a UE5 bunch header at the given bit position.
        /// The header is written by ActorBuilder.WriteBunchHeader with a placeholder value of 0.
        /// Patches the SerializeIntPacked(NumPayloadBits) field at the end of the header.
        /// </summary>
        private static void PatchBunchDataBits(Ue5BitWriter writer, int headerBitPos, uint payloadBits)
        {
            // UE5 SerializeIntPacked writes LSB-first continuation bits (MSB continuation).
            uint value = payloadBits;
            int bitPos = headerBitPos;

            while (value > 0)
            {
                byte nextByte = (byte)(value & 0x7F);
                value >>= 7;
                if (value > 0)
                {
                    nextByte |= 0x80;
                }

                for (int i = 0; i < 8; i++)
                {
                    int bit = (nextByte >> i) & 1;
                    writer.WriteBitsAt(bitPos, (ulong)bit, 1);
                    bitPos++;
                }
            }

            // Write the final continuation byte (0) for SerializeIntPacked.
            for (int i = 0; i < 8; i++)
            {
                writer.WriteBitsAt(bitPos, 0UL, 1);
                bitPos++;
            }
        }
    }
}
