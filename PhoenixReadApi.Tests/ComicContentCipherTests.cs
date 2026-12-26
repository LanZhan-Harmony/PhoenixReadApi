using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using PhoenixReadApi.Internal.Infrastructure.Crypto;

namespace PhoenixReadApi.Tests;

/// <summary>漫画话次内容解密与图片 AES-256-GCM 解密单元测试。</summary>
public sealed class ComicContentCipherTests
{
    private static readonly byte[] MasterKey =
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

    [Test]
    public async Task ComicImageCipherRoundTripsAndRejectsTamperedOrInvalidData()
    {
        byte[] keyBytes = new byte[32];
        for (int i = 0; i < keyBytes.Length; i++)
        {
            keyBytes[i] = (byte)(i + 1);
        }

        string keyHex = Convert.ToHexStringLower(keyBytes);
        byte[] fakeJpeg = [0xFF, 0xD8, 0xFF, 0xDB, 0x01, 0x02, 0x03, 0x04, 0xFF, 0xD9];
        byte[] encrypted = EncryptGcm(fakeJpeg, keyBytes);

        byte[] decrypted = ComicImageCipher.Decrypt(encrypted, keyHex);
        await Assert.That(decrypted.SequenceEqual(fakeJpeg)).IsTrue();

        byte[] tampered = [.. encrypted];
        tampered[^1] ^= 0xFF;
        await Assert.ThrowsAsync<AuthenticationTagMismatchException>(async () =>
        {
            _ = ComicImageCipher.Decrypt(tampered, keyHex);
            await Task.CompletedTask;
        });

        await Assert.ThrowsAsync<FormatException>(async () =>
        {
            _ = ComicImageCipher.Decrypt(new byte[10], keyHex);
            await Task.CompletedTask;
        });

        await Assert.ThrowsAsync<FormatException>(async () =>
        {
            _ = ComicImageCipher.Decrypt(encrypted, "deadbeef");
            await Task.CompletedTask;
        });
    }

    [Test]
    public async Task ClientFetchesComicChapterAndDownloadsDecryptedImageWithoutAuthHeaders()
    {
        byte[] contentKey = [3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3];
        byte[] imageKey = Enumerable.Range(10, 32).Select(static x => (byte)x).ToArray();
        string imageKeyHex = Convert.ToHexStringLower(imageKey);
        byte[] fakeJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0xFF, 0xD9];
        byte[] encryptedImage = EncryptGcm(fakeJpeg, imageKey);
        bool cdnHadCookie = false;
        bool cdnHadToken = false;

        using StubHandler handler = new(request =>
        {
            string host = request.RequestUri?.Host ?? string.Empty;
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;

            if (host == "img.example.com")
            {
                cdnHadCookie = request.Headers.Contains("Cookie");
                cdnHadToken = request.Headers.Contains("x-tt-token");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(encryptedImage),
                };
            }

            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/crypt/registerkey")
            {
                string encKey = EncryptWithMasterKey(
                    contentKey,
                    Encoding.ASCII.GetBytes("1122334455667788")
                );
                return JsonResponse(
                    $$"""{"code":0,"data":{"key":"{{encKey}}","keyver":1,"key_register_ts":1700000000},"message":"ok"}"""
                );
            }

            if (path == "/reading/reader/batch_full/v")
            {
                string comicJson = $$"""
                    {
                      "itemId": 2001,
                      "encrypt": true,
                      "encrypt_key": "{{imageKeyHex}}",
                      "picInfos": [
                        {"picUrl": "https://img.example.com/p1.image", "width": 1000, "height": 1777, "md5": "abc"}
                      ],
                      "lowPicInfos": [
                        {"picUrl": "https://img.example.com/p1_low.image", "width": 480, "height": 853, "md5": "def"}
                      ]
                    }
                    """;
                string c1 = EncryptChapter(comicJson, contentKey);
                return JsonResponse(
                    $$"""
                    {
                      "code": 0,
                      "message": "SUCCESS",
                      "data": {
                        "2001": {
                          "title": "第1话",
                          "content": "{{c1}}",
                          "code": 0,
                          "code_i32": 0,
                          "crypt_status": 0,
                          "compress_status": 1,
                          "key_version": 1,
                          "paragraphs_num": 0,
                          "parse_mode": 1,
                          "text_type": 2
                        }
                      }
                    }
                    """
                );
            }

            return JsonResponse("""{"code":0,"message":"ok"}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions
            {
                DeviceId = "1234567890",
                InstallId = "9876543210",
                RetryCount = 1,
            }
        );

        ComicChapterContent chapter = await client.GetComicChapterContentAsync(
            "7125633571594701838",
            new ComicChapter { Id = "2001", Title = "第1话" }
        );

        await Assert.That(chapter.Id).IsEqualTo("2001");
        await Assert.That(chapter.ComicId).IsEqualTo("7125633571594701838");
        await Assert.That(chapter.IsEncrypted).IsTrue();
        await Assert.That(chapter.Images.Count).IsEqualTo(1);
        await Assert.That(chapter.ThumbnailImages.Count).IsEqualTo(1);
        await Assert.That(chapter.Images[0].Width).IsEqualTo(1000);
        await Assert.That(chapter.ThumbnailImages[0].Width).IsEqualTo(480);

        byte[] imageBytes = await client.DownloadComicImageAsync(chapter, chapter.Images[0]);
        await Assert.That(imageBytes.SequenceEqual(fakeJpeg)).IsTrue();
        await Assert.That(cdnHadCookie).IsFalse();
        await Assert.That(cdnHadToken).IsFalse();
    }

    private static byte[] EncryptGcm(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> key)
    {
        byte[] nonce = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
        byte[] ciphertext = new byte[plaintext.Length];
        byte[] tag = new byte[16];
        using AesGcm aesGcm = new(key, 16);
        aesGcm.Encrypt(nonce, plaintext, ciphertext, tag);

        byte[] packet = new byte[12 + ciphertext.Length + 16];
        nonce.CopyTo(packet);
        ciphertext.CopyTo(packet.AsSpan(12));
        tag.CopyTo(packet.AsSpan(12 + ciphertext.Length));
        return packet;
    }

    private static string EncryptWithMasterKey(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> iv)
    {
        byte[] ciphertext;
        using (Aes aes = Aes.Create())
        {
            aes.Key = MasterKey;
            ciphertext = aes.EncryptCbc(plaintext, iv, PaddingMode.PKCS7);
        }

        byte[] packet = new byte[16 + ciphertext.Length];
        iv.CopyTo(packet);
        ciphertext.CopyTo(packet.AsSpan(16));
        return Convert.ToBase64String(packet);
    }

    private static string EncryptChapter(string json, ReadOnlySpan<byte> key)
    {
        byte[] payload = Encoding.UTF8.GetBytes(json);
        using MemoryStream ms = new();
        using (GZipStream gzip = new(ms, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(payload);
        }

        byte[] compressed = ms.ToArray();
        byte[] iv = Encoding.ASCII.GetBytes("0011223344556677");
        byte[] ciphertext;
        using (Aes aes = Aes.Create())
        {
            aes.Key = key.ToArray();
            ciphertext = aes.EncryptCbc(compressed, iv, PaddingMode.PKCS7);
        }

        byte[] packet = new byte[16 + ciphertext.Length];
        iv.CopyTo(packet);
        ciphertext.CopyTo(packet.AsSpan(16));
        return Convert.ToBase64String(packet);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }
}
