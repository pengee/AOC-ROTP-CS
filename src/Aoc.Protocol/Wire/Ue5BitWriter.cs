// Port of ue5::write_bits / write_sip / write_serialize_int / add_termination
// from protocol/wire/ue5_primitives.h. LSB-first per-byte bit writer.

namespace Aoc.Protocol.Wire;

/// <summary>
/// LSB-first bit writer (UE5 FBitWriter semantics). Grows on demand.
/// </summary>
public sealed class Ue5BitWriter
{
    private byte[] _buffer;
    public int BitPosition { get; private set; }
    
    public Ue5BitWriter(int capacityBytes = 2048)
    {
        _buffer = new byte[Math.Max(1, capacityBytes)];
        BitPosition = 0;
    }

    public ReadOnlySpan<byte> RawBytes => _buffer;
    
    public int ByteLength => (BitPosition + 7) / 8;

    public void WriteBits(ulong value, int n)
    {
        for (int i = 0; i < n; i++)
        {
            int byteIdx = (BitPosition + i) / 8;
            int bitIdx = (BitPosition + i) % 8;
            if (byteIdx >= _buffer.Length) Grow(byteIdx + 1);
            if ((value >> i & 1) != 0)
                _buffer[byteIdx] |= (byte)(1 << bitIdx);
            else
                _buffer[byteIdx] &= (byte)~(1 << bitIdx);
        }
        BitPosition += n;
    }

    public void WriteBit(int b) => WriteBits((ulong)b, 1);
    public void WriteUInt8(byte v) => WriteBits(v, 8);
    public void WriteUInt16(ushort v) => WriteBits(v, 16);
    public void WriteUInt32(uint v) => WriteBits(v, 32);
    public void WriteUInt64(ulong v) => WriteBits(v, 64);

    /// <summary>
    /// UE5 SerializeInt — writes the bits required to encode value in [0, maxVal).
    /// </summary>
    /// <param name="value"></param>
    /// <param name="maxVal"></param>
    public void WriteSerializeInt(uint value, uint maxVal)
    {
        if (maxVal <= 1) { return; }
        uint newVal = 0;
        uint mask = 1;
        while (newVal + mask < maxVal && mask != 0)
        {
            WriteBits((value & mask) != 0 ? 1u : 0u, 1);
            if ((value & mask) != 0)
            {
                newVal |= mask;
            }
            mask <<= 1;
        }
    }

    /// <summary>
    /// UE5 SerializeIntPacked — write uint64 as 1..10 bytes.
    /// </summary>
    /// <param name="value"></param>
    public void WriteSip(ulong value)
    {
        do
        {
            byte nextByte = (byte) ((value & 0x7F) << 1);
            value >>= 7;
            if (value > 0)
            {
                nextByte |= 1;
            }
            WriteBits(nextByte, 8);
        } while (value > 0);
    }

    /// <summary>
    /// Append the UE5 PacketHandler termination '1' bit and pad with zeros. Returns new byte length.
    /// </summary>
    /// <returns></returns>
    public int AddTermination()
    {
        WriteBits(1, 1);
        int pad = (8 - (BitPosition % 8)) % 8;
        if (pad > 0) WriteBits(0, pad);
        return BitPosition / 8;
    }

    /// <summary>
    /// Copy out the written bytes (length = ByteLength).
    /// </summary>
    /// <returns></returns>
    public byte[] ToArray()
    {
        int length = ByteLength;
        byte[] result = new byte[length];
        Buffer.BlockCopy(_buffer, 0, result, 0, length);
        return result;
    }

    /// <summary>
    /// UE5-compatible in-place bit patch: overwrite 
    /// </summary>
    /// <param name="bitPos">bits at an absolute bit position without moving the write cursor.</param>
    /// <param name="value">without moving the write cursor.</param>
    /// <param name="length"></param>
    public void WriteBitsAt(int bitPos, ulong value, int length)
    {
        for (int i = 0; i < length; i++)
        {
            int byteIdx = (bitPos + i) / 8;
            int bitIdx = (bitPos + i) % 8;
            if (byteIdx >= _buffer.Length) Grow(byteIdx + 1);
            if ((value >> i & 1) != 0)
            {
                _buffer[byteIdx] |= (byte)(1 << bitIdx);
            }
            else
            {
                _buffer[byteIdx] &= (byte)~(1 << bitIdx);
            }
        }
    }

    private void Grow(int needed)
    {
        int newLen = _buffer.Length;
        while (newLen < needed)
        {
            newLen *= 2;
        }
        Array.Resize(ref _buffer, newLen);
    }
}
