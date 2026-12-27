using System.Buffers;
using System.IO.Compression;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

/// <summary>播放与设备注册共用的压缩输出，仅在释放前可读取有效字节。</summary>
internal sealed class GzipBuffer : Stream
{
    private byte[] _buffer;
    private int _length;

    internal GzipBuffer(ReadOnlySpan<byte> source)
    {
        _buffer = ArrayPool<byte>.Shared.Rent(Math.Clamp(source.Length / 2, 256, 16 * 1024));
        try
        {
            using GZipStream gzip = new(this, CompressionLevel.Optimal, leaveOpen: true);
            gzip.Write(source);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _length);

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(!CanWrite, this);
        int end = checked(_length + buffer.Length);
        if (end > _buffer.Length)
        {
            byte[] expanded = ArrayPool<byte>.Shared.Rent(Math.Max(end, _buffer.Length * 2));
            WrittenSpan.CopyTo(expanded);
            ArrayPool<byte>.Shared.Return(_buffer, clearArray: true);
            _buffer = expanded;
        }

        buffer.CopyTo(_buffer.AsSpan(_length));
        _length = end;
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    protected override void Dispose(bool disposing)
    {
        if (disposing && CanWrite)
        {
            ArrayPool<byte>.Shared.Return(_buffer, clearArray: true);
            _buffer = [];
            _length = 0;
        }
        base.Dispose(disposing);
    }

    public override bool CanWrite => _buffer.Length > 0;
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override long Length => _length;
    public override long Position
    {
        get => _length;
        set => throw new NotSupportedException();
    }

    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
