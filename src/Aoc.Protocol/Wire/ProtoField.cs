namespace Aoc.Protocol.Wire
{
    /// <summary>
    /// Immutable representation of a decoded protobuf field.
    /// </summary>
    public readonly struct ProtoField(uint fieldNumber, uint wireType, ulong varintValue, ReadOnlyMemory<byte> bytesValue)
    {
        public uint FieldNumber { get; } = fieldNumber;
        public uint WireType { get; } = wireType;
        public ulong VarintValue { get; } = varintValue;
        public ReadOnlyMemory<byte> BytesValue { get; } = bytesValue;

        public bool IsVarint => WireType == 0;
    
        public bool IsLengthDelimited => WireType == 2;
    }
}