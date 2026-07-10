// Port of ue5::write_bits / write_sip / write_serialize_int / add_termination
// from protocol/wire/ue5_primitives.h. LSB-first per-byte bit writer.

using System;

namespace Aoc.Protocol.Wire;

/// <summary>
/// LSB-first bit writer (UE5 FBitWriter semantics). Grows on demand.
/// </summary>
public sealed class Ue5BitWriter
{
    private byte[] _buf;
    private int _bitPos;

    public Ue5BitWriter(int capacityBytes = 2048)
    {
        _buf = new byte[Math.Max(1, capacityBytes)];
        _bitPos = 0;
    }

    public ReadOnlySpan<byte> RawBytes => _buf;
    public int BitPosition => _bitPos;
    public int ByteLength => (_bitPos + 7) / 8;

    public void WriteBits(ulong value, int n)
    {
        for (int i = 0; i < n; i++)
        {
            int byteIdx = (_bitPos + i) / 8;
            int bitIdx = (_bitPos + i) % 8;
            if (byteIdx >= _buf.Length) Grow(byteIdx + 1);
            if ((value >> i & 1) != 0)
                _buf[byteIdx] |= (byte)(1 << bitIdx);
            else
                _buf[byteIdx] &= (byte)~(1 << bitIdx);
        }
        _bitPos += n;
    }

    public void WriteBit(int b) => WriteBits((ulong)b, 1);
    public void WriteUInt8(byte v) => WriteBits(v, 8);
    public void WriteUInt16(ushort v) => WriteBits(v, 16);
    public void WriteUInt32(uint v) => WriteBits(v, 32);
    public void WriteUInt64(ulong v) => WriteBits(v, 64);

    /// <summary>UE5 SerializeInt — writes the bits required to encode value in [0, maxVal).</summary>
    public void WriteSerializeInt(uint value, uint maxVal)
    {
        if (maxVal <= 1) return;
        uint newVal = 0;
        uint mask = 1;
        while (newVal + mask < maxVal && mask != 0)
        {
            WriteBits((value & mask) != 0 ? 1u : 0u, 1);
            if ((value & mask) != 0) newVal |= mask;
            mask <<= 1;
        }
    }

    /// <summary>UE5 SerializeIntPacked — write uint64 as 1..10 bytes.</summary>
    public void WriteSip(ulong value)
    {
        do
        {
            byte b = (byte)((value & 0x7F) << 1);
            value >>= 7;
            if (value > 0) b |= 1;
            WriteBits(b, 8);
        } while (value > 0);
    }

    /// <summary>Append the UE5 PacketHandler termination '1' bit and pad with zeros. Returns new byte length.</summary>
    public int AddTermination()
    {
        WriteBits(1, 1);
        int pad = (8 - (_bitPos % 8)) % 8;
        if (pad > 0) WriteBits(0, pad);
        return _bitPos / 8;
    }

    /// <summary>Copy out the written bytes (length = ByteLength).</summary>
    public byte[] ToArray()
    {
        int n = ByteLength;
        var result = new byte[n];
        Buffer.BlockCopy(_buf, 0, result, 0, n);
        return result;
    }

    private void Grow(int needed)
    {
        int newLen = _buf.Length;
        while (newLen < needed) newLen *= 2;
        Array.Resize(ref _buf, newLen);
    }
}
