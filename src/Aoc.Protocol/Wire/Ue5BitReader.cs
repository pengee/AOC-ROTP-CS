// Port of protocol/wire/ue5_primitives.h + packet_reader.h.
// LSB-first per-byte bit I/O, matching UE5 FBitReader/FBitWriter convention.
// This is the ONE source of truth for wire-format primitives in the C# port.

using System.Text;

namespace Aoc.Protocol.Wire;

/// <summary>
/// LSB-first bit reader over a byte buffer (UE5 FBitReader semantics).
/// Out-of-range reads return 0 and set <see cref="Overflowed"/> rather than throwing.
/// </summary>
public ref struct Ue5BitReader
{
    public readonly struct Snapshot
    {
        public readonly int Pos;
        public readonly bool Overflowed;

        public Snapshot(int pos, bool overflowed)
        {
            Pos = pos;
            Overflowed = overflowed;
        }
    }
    
    private readonly ReadOnlySpan<byte> _data;
    private readonly int _effectiveBits;
    private int _pos;
    private bool _overflowed;
    
    public Snapshot Save() => new(_pos, _overflowed);
    public void Restore(Snapshot s) { _pos = s.Pos; _overflowed = s.Overflowed; }

    public Ue5BitReader(ReadOnlySpan<byte> data) : this(data, data.Length * 8) { }

    public Ue5BitReader(ReadOnlySpan<byte> data, int effectiveBits)
    {
        _data = data;
        _effectiveBits = effectiveBits;
        _pos = 0;
    }

    public int Position { get => _pos; set => _pos = value; }
    public int EffectiveBits => _effectiveBits;
    public int RemainingBits => _pos < _effectiveBits ? _effectiveBits - _pos : 0;
    public bool Overflowed => _overflowed;
    public void ClearOverflow() => _overflowed = false;

    public ulong ReadBits(int n)
    {
        if (n <= 0) return 0;
        if (_pos + n > _effectiveBits) { _overflowed = true; return 0; }
        ulong val = 0;
        for (int i = 0; i < n; i++)
        {
            int byteIdx = (_pos + i) / 8;
            int bitIdx = (_pos + i) % 8;
            if (byteIdx < _data.Length)
                val |= (ulong)((_data[byteIdx] >> bitIdx) & 1) << i;
        }
        _pos += n;
        return val;
    }

    public int ReadBit() => (int)ReadBits(1);

    public byte ReadUInt8() => (byte)ReadBits(8);
    public ushort ReadUInt16() => (ushort)ReadBits(16);
    public uint ReadUInt32() => (uint)ReadBits(32);
    public ulong ReadUInt64() => ReadBits(64);

    /// <summary>UE5 FArchive::SerializeInt — adaptive bit count in [0, maxVal).</summary>
    public uint ReadSerializeInt(uint maxVal)
    {
        if (_pos >= _effectiveBits) { _overflowed = true; return 0; }
        if (maxVal <= 1) return 0;
        uint value = 0;
        uint mask = 1;
        while (value + mask < maxVal && mask != 0)
        {
            if (ReadBits(1) != 0) value |= mask;
            mask <<= 1;
        }
        return value;
    }

    /// <summary>UE5 SerializeIntPacked — variable-length 7-bit-per-byte uint64.</summary>
    public ulong? ReadSip()
    {
        int before = _pos;
        ulong value = 0;
        int shift = 0;
        for (int i = 0; i < 10; i++)
        {
            byte bv = (byte)ReadBits(8);
            value |= (ulong)(bv >> 1) << shift;
            if ((bv & 1) == 0) break;
            shift += 7;
            if (shift >= 64) break;
        }

        if (_pos > _effectiveBits)
        {
            _pos = before; _overflowed = true; return null;
        }
        
        return value;
    }

    /// <summary>UE5 FString. Returns null on malformed/overflow.</summary>
    public string? ReadFString(int maxChars = 1024)
    {
        if (_pos + 32 > _effectiveBits)
        {
            _overflowed = true; return null;
        }
        
        int saveNum = (int) ReadUInt32();
        if (saveNum == 0) { return string.Empty; }
        bool isUtf16 = saveNum < 0;
        int count = isUtf16 ? -saveNum : saveNum;
        
        if (count < 1 || count > maxChars)
        {
            return null;
        }

        StringBuilder builder = new StringBuilder();
        
        if (!isUtf16)
        {
            for (int i = 0; i < count; i++)
            {
                if (_pos + 8 > _effectiveBits)
                {
                    _overflowed = true;
                    return null;
                }
                char readUInt8 = (char) ReadUInt8();
                if (readUInt8 == '\0') { break; }
                
                builder.Append(readUInt8);
            }
            while (builder.Length + 1 < count)
            {
                if (_pos + 8 > _effectiveBits) { break; }
                ReadUInt8();
                builder.Append('?');
                if (builder.Length + 1 >= count) { break; }
            }
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                if (_pos + 16 > _effectiveBits)
                {
                    _overflowed = true;
                    return null;
                }
                ushort readBits = (ushort) ReadBits(16);
                if (readBits == 0) { break; }
                builder.Append(readBits < 128 ? (char) (readBits & 0xFF) : '?');
            }
        }
        
        return builder.ToString();
    }
}
