using Aoc.GameServer.Protocol.Schema;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Generator for the post-V3 property stream of an actor-open/actor-update bunch.
    ///
    /// Grammar (fh-oracle-verified 904/904; reconciled 2026-09-20 — the earlier full-width
    /// terminator form is superseded):
    ///
    ///   repeat:
    ///     handle      = WriteSerializeInt(handle, maxHandle)     // variable-width bounded (sub_14F5520)
    ///     payloadBits = WriteSip(numPayloadBits)                 // LSB-continuation SIP (NOT MSB)
    ///     value       = payloadBits bits (property's SerializeItem)
    ///   until the stream ends (reader exhaustion — NO terminator handle)
    ///
    /// No terminator handle exists on the wire: the capture's streams end at the last
    /// value's end (the fh oracle's tail closure), and the early-exit encoder cannot
    /// represent a readable-back terminator — a full-width terminator handle would be read
    /// by the client as a phantom property entry (e.g. handle 15 with Max=31).
    ///
    /// The per-property value is rendered by <see cref="ActorBuilder.EmitProperty"/> — for an
    /// <see cref="PropType.ObjectRef"/> property that is the 72-bit compressed NEW-ref encoder
    /// (<see cref="ObjectRefCodec.WriteNew"/>).
    ///
    /// NOTE: the post-V3 stream carries ROOT-level properties only. Component properties are
    /// replicated through their own sub-object channels and are out of scope here.
    /// </summary>
    public static class PostV3PropertyStream
    {
        /// <summary>
        /// Emit a post-V3 property stream for the given root property values.
        /// </summary>
        /// <param name="writer">The bit writer (already positioned after SNA + V3 content blocks).</param>
        /// <param name="schema">The actor schema (root handles are emitted).</param>
        /// <param name="rootValues">Root property values keyed by handle.</param>
        /// <param name="maxHandle">Handle bound (exclusive). Defaults to schema.RootProperties.Count.</param>
        public static void Write(Ue5BitWriter writer, ActorSchema schema, IReadOnlyDictionary<uint, SchemaValue> rootValues, int? maxHandle = null)
        {
            int bound = maxHandle ?? schema.RootProperties.Count;

            List<PropertySchema> ordered = [.. schema.RootProperties];
            ordered.Sort((a, b) => a.Handle.CompareTo(b.Handle));

            foreach (PropertySchema prop in ordered)
            {
                if (!rootValues.TryGetValue(prop.Handle, out SchemaValue? value))
                {
                    continue;
                }

                Ue5BitWriter valueWriter = new Ue5BitWriter(256);
                ActorBuilder.EmitProperty(prop, value, valueWriter);
                if (valueWriter.BitPosition == 0)
                {
                    continue;
                }

                writer.WriteSerializeInt(prop.Handle, (uint) bound);
                writer.WriteSip((ulong) valueWriter.BitPosition);
                for (int i = 0; i < valueWriter.BitPosition; i++)
                {
                    int bit = (valueWriter.RawBytes[i >> 3] >> (i & 7)) & 1;
                    writer.WriteBit(bit);
                }
            }
        }
    }
}
