using System.Buffers.Binary;
using System.Text;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

/// <summary>签名协议使用的 Protobuf 写入器。常规消息写入栈缓冲区，超长字段按需扩容。</summary>
internal ref struct ProtoWriter(Span<byte> buffer)
{
    private Span<byte> _buffer = buffer;
    private int _length;

    internal readonly ReadOnlySpan<byte> WrittenSpan => _buffer[.._length];

    internal void WriteSigned(int tag, long value) =>
        WriteUnsigned(tag, (ulong)((value << 1) ^ (value >> 63)));

    internal void WriteUnsigned(int tag, ulong value)
    {
        WriteVarint((ulong)tag << 3);
        WriteVarint(value);
    }

    internal void WriteFloat(int tag, float value)
    {
        WriteVarint(((ulong)tag << 3) | 5);
        BinaryPrimitives.WriteSingleLittleEndian(Allocate(sizeof(float)), value);
    }

    internal void WriteString(int tag, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            int length = Encoding.UTF8.GetByteCount(value);
            Encoding.UTF8.GetBytes(value, AllocateField(tag, length));
        }
    }

    internal void WriteBytes(int tag, scoped ReadOnlySpan<byte> value)
    {
        if (!value.IsEmpty)
        {
            value.CopyTo(AllocateField(tag, value.Length));
        }
    }

    private Span<byte> AllocateField(int tag, int length)
    {
        WriteVarint(((ulong)tag << 3) | 2);
        WriteVarint((ulong)length);
        return Allocate(length);
    }

    private void WriteVarint(ulong value)
    {
        while (value >= 0x80)
        {
            Allocate(1)[0] = (byte)(value | 0x80);
            value >>= 7;
        }
        Allocate(1)[0] = (byte)value;
    }

    private Span<byte> Allocate(int count)
    {
        int start = _length;
        int end = checked(start + count);
        if (end > _buffer.Length)
        {
            byte[] expanded = new byte[Math.Max(end, _buffer.Length * 2)];
            WrittenSpan.CopyTo(expanded);
            _buffer = expanded;
        }
        _length = end;
        return _buffer.Slice(start, count);
    }
}
