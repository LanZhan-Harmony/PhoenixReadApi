using System.Security.Cryptography;

namespace PhoenixReadApi.Internal.Infrastructure.Crypto;

/// <summary>漫画图片 <c>AES-256-GCM</c> 解密工具（封包格式：<c>nonce[12] + ciphertext + tag[16]</c>）。</summary>
internal static class ComicImageCipher
{
    private const int KeyLength = 32;
    private const int NonceLength = 12;
    private const int TagLength = 16;

    internal static byte[] Decrypt(ReadOnlySpan<byte> encryptedBytes, string encryptKeyHex)
    {
        if (string.IsNullOrWhiteSpace(encryptKeyHex))
        {
            throw new FormatException("漫画图片解密密钥为空。");
        }

        byte[] keyBytes;
        try
        {
            keyBytes = Convert.FromHexString(encryptKeyHex.Trim());
        }
        catch (FormatException exception)
        {
            throw new FormatException("漫画图片解密密钥不是有效的十六进制字符串。", exception);
        }

        try
        {
            if (keyBytes.Length != KeyLength)
            {
                throw new FormatException("漫画图片解密密钥长度必须为 32 字节。");
            }

            if (encryptedBytes.Length < NonceLength + TagLength)
            {
                throw new FormatException("漫画图片密文长度不足。");
            }

            int cipherLength = encryptedBytes.Length - NonceLength - TagLength;
            ReadOnlySpan<byte> nonce = encryptedBytes[..NonceLength];
            ReadOnlySpan<byte> ciphertext = encryptedBytes.Slice(NonceLength, cipherLength);
            ReadOnlySpan<byte> tag = encryptedBytes.Slice(NonceLength + cipherLength, TagLength);

            byte[] plaintext = new byte[cipherLength];
            using AesGcm aesGcm = new(keyBytes, TagLength);
            aesGcm.Decrypt(nonce, ciphertext, tag, plaintext);
            return plaintext;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyBytes);
        }
    }
}
