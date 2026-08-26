namespace Aoc.Protocol.Wire
{
    public ref struct ProtoReader
    {
        private ReadOnlySpan<byte> _span;
        private int _pos;

        public ProtoReader(ReadOnlySpan<byte> span)
        {
            _span = span;
            _pos = 0;
        }

        public int Position => _pos;
        public bool HasRemaining => _pos < _span.Length;

        public bool TryReadTag(out uint fieldNumber, out uint wireType)
        {
            int pos = _pos;
            if (!ProtoVarint.TryRead(_span, ref pos, out ulong tag))
            {
                fieldNumber = 0;
                wireType = 0;
                return false;
            }
            _pos = pos;
            fieldNumber = (uint)(tag >> 3);
            wireType = (uint)(tag & 0x07);
            return true;
        }

        public bool TryReadField(out ProtoField field)
        {
            field = default;
            if (!TryReadTag(out uint fieldNumber, out uint wireType))
            {
                return false;
            }

            ulong varint = 0;
            ReadOnlyMemory<byte> bytes = ReadOnlyMemory<byte>.Empty;

            switch (wireType)
            {
                case 0:
                    if (!ProtoVarint.TryRead(_span, ref _pos, out varint))
                    {
                        return false;
                    }
                    break;
                case 1:
                    if (_pos + 8 > _span.Length)
                    {
                        return false;
                    }
                    _pos += 8;
                    break;
                case 2:
                    if (!ProtoVarint.TryRead(_span, ref _pos, out ulong len))
                    {
                        return false;
                    }
                    if (len > int.MaxValue || _pos + (int)len > _span.Length)
                    {
                        return false;
                    }
                    int lenInt = (int)len;
                    bytes = _span[_pos..(_pos + lenInt)].ToArray();
                    _pos += lenInt;
                    break;
                case 5:
                    if (_pos + 4 > _span.Length)
                    {
                        return false;
                    }
                    _pos += 4;
                    break;
                default:
                    // Unknown wire type – stop cleanly
                    return false;
            }

            field = new ProtoField(fieldNumber, wireType, varint, bytes);
            return true;
        }

        private static int GetVarintSize(ulong value)
        {
            int size = 0;
            do
            {
                size++;
                value >>= 7;
            } while (value != 0);
            return size;
        }
    }
}
