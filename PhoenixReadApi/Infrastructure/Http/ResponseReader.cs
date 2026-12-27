using System.Buffers;

namespace PhoenixReadApi.Internal.Infrastructure.Http;

/// <summary>按大小限制读取响应正文，避免缓存超大或不受信任的数据。</summary>
internal static class ResponseReader
{
    private const int ChunkSize = 16 * 1024;

    internal static async Task<byte[]> ReadBytesAsync(
        HttpResponseMessage response,
        int maxBytes,
        CancellationToken cancellationToken
    )
    {
        await using Stream stream = await response
            .Content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        long? declared = response.Content.Headers.ContentLength;
        byte[] buffer = declared is > 0 && declared <= maxBytes ? new byte[(int)declared] : [];
        int length = 0;
        bool pooled = false;
        byte[] chunk = ArrayPool<byte>.Shared.Rent(ChunkSize);
        try
        {
            // Content-Length 只作为容量提示。读满后仍需检查是否有额外数据。
            while (true)
            {
                int remaining = maxBytes - length;
                int count = remaining >= ChunkSize ? ChunkSize : remaining + 1;
                bool full = length == buffer.Length;
                Memory<byte> destination = full
                    ? chunk.AsMemory(0, count)
                    : buffer.AsMemory(length, Math.Min(count, buffer.Length - length));
                int read = await stream
                    .ReadAsync(destination, cancellationToken)
                    .ConfigureAwait(false);
                if (read == 0)
                {
                    return !pooled && length == buffer.Length
                        ? buffer
                        : buffer.AsSpan(0, length).ToArray();
                }

                if (read > remaining)
                {
                    throw new PhoenixReadApiResponseException(
                        "站点响应过大.",
                        response.RequestMessage?.RequestUri?.AbsolutePath
                    );
                }

                if (full)
                {
                    int capacity = (int)Math.Min(maxBytes, Math.Max(ChunkSize, buffer.Length * 2L));
                    byte[] expanded = ArrayPool<byte>.Shared.Rent(
                        Math.Max(length + read, capacity)
                    );
                    buffer.AsSpan(0, length).CopyTo(expanded);
                    if (pooled)
                    {
                        ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                    }
                    buffer = expanded;
                    pooled = true;
                    chunk.AsSpan(0, read).CopyTo(buffer.AsSpan(length));
                }
                length += read;
            }
        }
        finally
        {
            if (pooled)
            {
                ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
            }
            ArrayPool<byte>.Shared.Return(chunk, clearArray: true);
        }
    }
}
