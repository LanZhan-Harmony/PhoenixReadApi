using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

/// <summary>国密 SM3 密码杂凑算法（供 X-Argus 与 X-Medusa 等六神签名共用）。</summary>
internal static class Sm3
{
    /// <summary>计算输入字节序列的 32 字节 SM3 摘要。</summary>
    internal static byte[] Compute(ReadOnlySpan<byte> input)
    {
        byte[] output = new byte[32];
        Compute(input, output);
        return output;
    }

    /// <summary>将输入字节序列的 32 字节 SM3 摘要写入目标缓冲区。</summary>
    internal static void Compute(ReadOnlySpan<byte> input, Span<byte> destination)
    {
        ulong bitLength = (ulong)input.Length * 8uL;
        int paddedOffset = input.Length + 1;
        int remainder = paddedOffset % 64;
        paddedOffset += remainder <= 56 ? (56 - remainder) : (120 - remainder);

        byte[]? rented = null;
        Span<byte> buffer =
            paddedOffset + 8 <= 512
                ? stackalloc byte[paddedOffset + 8]
                : (rented = ArrayPool<byte>.Shared.Rent(paddedOffset + 8)).AsSpan(
                    0,
                    paddedOffset + 8
                );
        try
        {
            buffer.Clear();
            input.CopyTo(buffer);
            buffer[input.Length] = 0x80;
            BinaryPrimitives.WriteUInt64BigEndian(buffer.Slice(paddedOffset, 8), bitLength);

            Span<uint> v =
            [
                0x7380166Fu,
                0x4914B2B9u,
                0x172442D7u,
                0xDA8A0600u,
                0xA96F30BCu,
                0x163138AAu,
                0xE38DEE4Du,
                0xB0FB0E4Eu,
            ];
            Span<uint> w = stackalloc uint[68];

            for (int block = 0; block < buffer.Length; block += 64)
            {
                w.Clear();
                for (int i = 0; i < 16; i++)
                {
                    w[i] = BinaryPrimitives.ReadUInt32BigEndian(buffer.Slice(block + i * 4, 4));
                }

                for (int i = 16; i < w.Length; i++)
                {
                    uint x = w[i - 16] ^ w[i - 9] ^ BitOperations.RotateLeft(w[i - 3], 15);
                    w[i] =
                        x
                        ^ BitOperations.RotateLeft(x, 15)
                        ^ BitOperations.RotateLeft(x, 23)
                        ^ BitOperations.RotateLeft(w[i - 13], 7)
                        ^ w[i - 6];
                }

                uint a = v[0];
                uint b = v[1];
                uint c = v[2];
                uint d = v[3];
                uint e = v[4];
                uint f = v[5];
                uint g = v[6];
                uint h = v[7];

                for (int j = 0; j < 64; j++)
                {
                    uint tj = j < 16 ? 0x79CC4519u : 0x7A879D8Au;
                    uint ff = j < 16 ? a ^ b ^ c : (a & b) | (a & c) | (b & c);
                    uint gg = j < 16 ? e ^ f ^ g : (e & f) | (~e & g);
                    uint ss1 = BitOperations.RotateLeft(
                        BitOperations.RotateLeft(a, 12) + e + BitOperations.RotateLeft(tj, j),
                        7
                    );
                    uint tt1 = ff + d + (ss1 ^ BitOperations.RotateLeft(a, 12)) + (w[j] ^ w[j + 4]);
                    uint tt2 = gg + h + ss1 + w[j];

                    d = c;
                    c = BitOperations.RotateLeft(b, 9);
                    b = a;
                    a = tt1;
                    h = g;
                    g = BitOperations.RotateLeft(f, 19);
                    f = e;
                    e = tt2 ^ BitOperations.RotateLeft(tt2, 9) ^ BitOperations.RotateLeft(tt2, 17);
                }

                v[0] ^= a;
                v[1] ^= b;
                v[2] ^= c;
                v[3] ^= d;
                v[4] ^= e;
                v[5] ^= f;
                v[6] ^= g;
                v[7] ^= h;
            }

            for (int i = 0; i < v.Length; i++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(destination.Slice(i * 4, 4), v[i]);
            }
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }
}
