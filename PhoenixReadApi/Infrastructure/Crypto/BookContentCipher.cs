using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

/// <summary>
/// 书籍正文 V1 密钥协商（<c>/reading/crypt/registerkey</c>）及章节内容加解密与解压工具，供小说与漫画共用。
/// </summary>
internal static class BookContentCipher
{
    private const int BlockSize = 16;
    private const int KeyLength = 16;
    private const int MaxDecompressedBytes = 16 * 1024 * 1024;

    private static readonly byte[] RegisterKeyMasterKey =
    [
        0xac,
        0x25,
        0xc6,
        0x7d,
        0xdd,
        0x8f,
        0x38,
        0xc1,
        0xb3,
        0x7a,
        0x23,
        0x48,
        0x82,
        0x8e,
        0x22,
        0x2e,
    ];

    internal static string CreateRegisterKeyContent(
        long deviceId,
        long userId,
        ReadOnlySpan<byte> iv = default
    )
    {
        Span<byte> ivBuffer = stackalloc byte[BlockSize];
        if (iv.IsEmpty)
        {
            string guidPrefix = Guid.NewGuid().ToString("D")[..BlockSize];
            Encoding.ASCII.GetBytes(guidPrefix, ivBuffer);
        }
        else if (iv.Length == BlockSize)
        {
            iv.CopyTo(ivBuffer);
        }
        else
        {
            throw new ArgumentException("IV 长度必须为 16 字节。", nameof(iv));
        }

        Span<byte> plaintext = stackalloc byte[BlockSize];
        BinaryPrimitives.WriteInt64LittleEndian(plaintext[..8], deviceId);
        BinaryPrimitives.WriteInt64LittleEndian(plaintext[8..], userId);

        Span<byte> ciphertext = stackalloc byte[BlockSize * 2];
        int written;
        using (Aes aes = Aes.Create())
        {
            aes.Key = RegisterKeyMasterKey;
            written = aes.EncryptCbc(plaintext, ivBuffer, ciphertext, PaddingMode.PKCS7);
        }

        byte[] packet = new byte[BlockSize + written];
        ivBuffer.CopyTo(packet);
        ciphertext[..written].CopyTo(packet.AsSpan(BlockSize));
        return Convert.ToBase64String(packet);
    }

    internal static byte[] DecryptRegisterKey(string encryptedKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(encryptedKeyBase64))
        {
            throw new FormatException("密钥密文为空。");
        }

        byte[] raw = Base64Decoder.Decode(encryptedKeyBase64);
        ValidateCipherPacket(raw, "密钥密文格式无效。");

        byte[] decrypted;
        using (Aes aes = Aes.Create())
        {
            aes.Key = RegisterKeyMasterKey;
            decrypted = aes.DecryptCbc(
                raw.AsSpan(BlockSize),
                raw.AsSpan(0, BlockSize),
                PaddingMode.PKCS7
            );
        }

        if (decrypted.Length != KeyLength)
        {
            CryptographicOperations.ZeroMemory(decrypted);
            throw new CryptographicException("解密后的内容密钥长度无效。");
        }

        return decrypted;
    }

    internal static string DecryptChapterContent(
        string contentBase64,
        ReadOnlySpan<byte> contentKey,
        int compressStatus
    )
    {
        if (contentKey.Length != KeyLength)
        {
            throw new ArgumentException("内容密钥长度必须为 16 字节。", nameof(contentKey));
        }

        if (string.IsNullOrWhiteSpace(contentBase64))
        {
            return string.Empty;
        }

        byte[] raw = Base64Decoder.Decode(contentBase64);
        ValidateCipherPacket(raw, "章节密文格式无效。");

        byte[] decrypted;
        using (Aes aes = Aes.Create())
        {
            aes.Key = contentKey.ToArray();
            decrypted = aes.DecryptCbc(
                raw.AsSpan(BlockSize),
                raw.AsSpan(0, BlockSize),
                PaddingMode.PKCS7
            );
        }

        bool isGzip =
            compressStatus == 1
            || (decrypted.Length >= 2 && decrypted[0] == 0x1F && decrypted[1] == 0x8B);
        if (!isGzip)
        {
            return Encoding.UTF8.GetString(decrypted);
        }

        byte[] decompressed = DecompressGzip(decrypted);
        return Encoding.UTF8.GetString(decompressed);
    }

    internal static string ExtractPlainText(string htmlContent)
    {
        if (string.IsNullOrWhiteSpace(htmlContent))
        {
            return string.Empty;
        }

        StringBuilder sb = new(htmlContent.Length / 2);
        int i = 0;
        bool inIgnoredTag = false;
        string ignoredTagName = string.Empty;

        while (i < htmlContent.Length)
        {
            char c = htmlContent[i];
            if (c == '<')
            {
                int close = htmlContent.IndexOf('>', i + 1);
                if (close < 0)
                {
                    break;
                }

                ReadOnlySpan<char> tagInner = htmlContent.AsSpan(i + 1, close - i - 1).Trim();
                bool isClosing = tagInner.StartsWith('/');
                if (isClosing)
                {
                    tagInner = tagInner[1..].TrimStart();
                }

                int nameEnd = 0;
                while (
                    nameEnd < tagInner.Length
                    && !char.IsWhiteSpace(tagInner[nameEnd])
                    && tagInner[nameEnd] != '/'
                )
                {
                    nameEnd++;
                }

                ReadOnlySpan<char> tagName = tagInner[..nameEnd];
                if (inIgnoredTag)
                {
                    if (
                        isClosing
                        && tagName.Equals(ignoredTagName, StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        inIgnoredTag = false;
                        ignoredTagName = string.Empty;
                    }
                }
                else if (
                    !isClosing
                    && (
                        tagName.Equals("head", StringComparison.OrdinalIgnoreCase)
                        || tagName.Equals("style", StringComparison.OrdinalIgnoreCase)
                        || tagName.Equals("script", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    inIgnoredTag = true;
                    ignoredTagName = tagName.ToString();
                }
                else if (IsLineBreakTag(tagName, isClosing))
                {
                    AppendNewLineIfNeeded(sb);
                }

                i = close + 1;
                continue;
            }

            if (!inIgnoredTag)
            {
                sb.Append(c);
            }

            i++;
        }

        string decoded = WebUtility.HtmlDecode(sb.ToString());
        string[] lines = decoded
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
        StringBuilder normalized = new(decoded.Length);
        foreach (string line in lines)
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (normalized.Length > 0)
            {
                normalized.Append('\n');
            }

            normalized.Append(trimmed);
        }

        return normalized.ToString();
    }

    private static void ValidateCipherPacket(byte[] raw, string errorMessage)
    {
        if (raw.Length < BlockSize * 2 || (raw.Length - BlockSize) % BlockSize != 0)
        {
            throw new FormatException(errorMessage);
        }
    }

    private static byte[] DecompressGzip(byte[] compressed)
    {
        using MemoryStream input = new(compressed, writable: false);
        using GZipStream gzip = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        byte[] buffer = new byte[8192];
        int totalRead = 0;

        while (true)
        {
            int read = gzip.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
            if (totalRead > MaxDecompressedBytes)
            {
                throw new InvalidDataException("章节解压后大小超出允许上限。");
            }

            output.Write(buffer, 0, read);
        }

        return output.ToArray();
    }

    private static bool IsLineBreakTag(ReadOnlySpan<char> tagName, bool isClosing)
    {
        if (tagName.Equals("br", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return isClosing
            && (
                tagName.Equals("p", StringComparison.OrdinalIgnoreCase)
                || tagName.Equals("div", StringComparison.OrdinalIgnoreCase)
                || tagName.Equals("h1", StringComparison.OrdinalIgnoreCase)
                || tagName.Equals("h2", StringComparison.OrdinalIgnoreCase)
                || tagName.Equals("h3", StringComparison.OrdinalIgnoreCase)
            );
    }

    private static void AppendNewLineIfNeeded(StringBuilder sb)
    {
        if (sb.Length > 0 && sb[^1] != '\n')
        {
            sb.Append('\n');
        }
    }
}
