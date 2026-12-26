using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using PhoenixReadApi.Internal.Infrastructure.Crypto;

namespace PhoenixReadApi.Tests;

/// <summary>书籍正文 V1 密钥协商、AES-128-CBC + GZip 加解密及小说客户端流程单元测试。</summary>
public sealed class BookContentCipherTests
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
    public async Task CreateRegisterKeyContentUsesLittleEndianDeviceAndUserIds()
    {
        const long deviceId = 1008672613342628L;
        const long userId = 2996637849889472L;
        byte[] iv = Encoding.ASCII.GetBytes("adc352da-c32b-4a");

        string encoded = BookContentCipher.CreateRegisterKeyContent(deviceId, userId, iv);
        byte[] packet = Convert.FromBase64String(encoded);

        await Assert.That(packet.Length).IsEqualTo(48);
        await Assert.That(packet.AsSpan(0, 16).SequenceEqual(iv)).IsTrue();

        byte[] decrypted;
        using (Aes aes = Aes.Create())
        {
            aes.Key = MasterKey;
            decrypted = aes.DecryptCbc(packet.AsSpan(16), packet.AsSpan(0, 16), PaddingMode.PKCS7);
        }

        await Assert.That(decrypted.Length).IsEqualTo(16);
        await Assert
            .That(BinaryPrimitives.ReadInt64LittleEndian(decrypted.AsSpan(0, 8)))
            .IsEqualTo(deviceId);
        await Assert
            .That(BinaryPrimitives.ReadInt64LittleEndian(decrypted.AsSpan(8, 8)))
            .IsEqualTo(userId);
    }

    [Test]
    public async Task DecryptRegisterKeyAndChapterContentRoundTripWithGzip()
    {
        byte[] contentKey = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        string encryptedKey = EncryptWithMasterKey(
            contentKey,
            Encoding.ASCII.GetBytes("0123456789abcdef")
        );

        byte[] actualKey = BookContentCipher.DecryptRegisterKey(encryptedKey);
        await Assert.That(actualKey.SequenceEqual(contentKey)).IsTrue();

        const string xhtml =
            "<html><head><title>ignore</title></head><body><h1>第1章 测试</h1><p>第一段内容。</p><p>第二段 &amp; 结尾。</p></body></html>";
        string encryptedChapter = EncryptChapter(xhtml, contentKey, compress: true);

        string decryptedHtml = BookContentCipher.DecryptChapterContent(
            encryptedChapter,
            actualKey,
            compressStatus: 1
        );
        await Assert.That(decryptedHtml).IsEqualTo(xhtml);

        string plainText = BookContentCipher.ExtractPlainText(decryptedHtml);
        await Assert.That(plainText).IsEqualTo("第1章 测试\n第一段内容。\n第二段 & 结尾。");
    }

    [Test]
    public async Task DecryptChapterContentDetectsGzipEvenWhenFlagIsZero()
    {
        byte[] contentKey = [16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1];
        const string xhtml = "<html><body><p>自动识别 gzip 魔数。</p></body></html>";
        string encryptedChapter = EncryptChapter(xhtml, contentKey, compress: true);

        string decryptedHtml = BookContentCipher.DecryptChapterContent(
            encryptedChapter,
            contentKey,
            compressStatus: 0
        );
        await Assert.That(decryptedHtml).IsEqualTo(xhtml);
    }

    [Test]
    public async Task DecryptRejectsInvalidInputs()
    {
        await Assert.ThrowsAsync<FormatException>(async () =>
        {
            _ = BookContentCipher.DecryptRegisterKey(string.Empty);
            await Task.CompletedTask;
        });

        await Assert.ThrowsAsync<FormatException>(async () =>
        {
            _ = BookContentCipher.DecryptRegisterKey(Convert.ToBase64String(new byte[16]));
            await Task.CompletedTask;
        });

        await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            _ = BookContentCipher.DecryptChapterContent("AAAA", new byte[8], compressStatus: 1);
            await Task.CompletedTask;
        });
    }

    [Test]
    public async Task ClientBatchChapterContentsCachesKeySkipsFailuresAndPreservesOrder()
    {
        byte[] oldKey = [1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1];
        byte[] newKey = [2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2];
        int registerKeyCalls = 0;

        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/crypt/registerkey")
            {
                registerKeyCalls++;
                byte[] issuedKey = registerKeyCalls == 1 ? oldKey : newKey;
                int issuedVersion = registerKeyCalls == 1 ? 1 : 2;
                string encryptedKey = EncryptWithMasterKey(
                    issuedKey,
                    Encoding.ASCII.GetBytes("abcdef0123456789")
                );
                return JsonResponse(
                    $$"""{"code":0,"data":{"key":"{{encryptedKey}}","keyver":{{issuedVersion}},"key_register_ts":1700000000},"message":"ok"}"""
                );
            }

            if (path == "/reading/reader/batch_full/v")
            {
                string c1 = EncryptChapter(
                    "<html><body><p>章节一</p></body></html>",
                    newKey,
                    compress: true
                );
                string c3 = EncryptChapter(
                    "<html><body><p>章节三</p></body></html>",
                    newKey,
                    compress: true
                );
                return JsonResponse(
                    $$"""
                    {
                      "code": 0,
                      "message": "SUCCESS",
                      "data": {
                        "1003": {
                          "title": "第3章",
                          "content": "{{c3}}",
                          "author_speak": "感谢阅读",
                          "code": 0,
                          "code_i32": 0,
                          "crypt_status": 0,
                          "compress_status": 1,
                          "key_version": 2,
                          "paragraphs_num": 1,
                          "parse_mode": 1,
                          "text_type": 2
                        },
                        "1002": {
                          "title": "失败章",
                          "content": "",
                          "code": 10001,
                          "code_i32": 10001
                        },
                        "1001": {
                          "title": "第1章",
                          "content": "{{c1}}",
                          "author_speak": "",
                          "code": 0,
                          "code_i32": 0,
                          "crypt_status": 0,
                          "compress_status": 1,
                          "key_version": 2,
                          "paragraphs_num": 1,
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

        IReadOnlyList<NovelChapterContent> items = await client.GetBatchNovelChapterContentsAsync(
            "7414011485757639704",
            ["1001", "1002", "1003", "1001", "1004"]
        );

        await Assert.That(items.Count).IsEqualTo(2);
        await Assert.That(items[0].Id).IsEqualTo("1001");
        await Assert.That(items[0].NovelId).IsEqualTo("7414011485757639704");
        await Assert.That(items[0].Content).IsEqualTo("章节一");
        await Assert.That(items[1].Id).IsEqualTo("1003");
        await Assert.That(items[1].Content).IsEqualTo("章节三");
        await Assert.That(items[1].AuthorSpeak).IsEqualTo("感谢阅读");
        await Assert.That(registerKeyCalls).IsEqualTo(2);

        NovelChapterContent single = await client.GetNovelChapterContentAsync(
            "7414011485757639704",
            new NovelChapter { Id = "1001", Title = "第1章" }
        );
        await Assert.That(single.Content).IsEqualTo("章节一");
        await Assert.That(registerKeyCalls).IsEqualTo(2);

        client.Logout();
        _ = await client.GetNovelChapterContentAsync("7414011485757639704", "1001");
        await Assert.That(registerKeyCalls).IsEqualTo(3);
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

    private static string EncryptChapter(string html, ReadOnlySpan<byte> key, bool compress)
    {
        byte[] payload = Encoding.UTF8.GetBytes(html);
        if (compress)
        {
            using MemoryStream ms = new();
            using (GZipStream gzip = new(ms, CompressionLevel.Fastest, leaveOpen: true))
            {
                gzip.Write(payload);
            }
            payload = ms.ToArray();
        }

        byte[] iv = Encoding.ASCII.GetBytes("fedcba9876543210");
        byte[] ciphertext;
        using (Aes aes = Aes.Create())
        {
            aes.Key = key.ToArray();
            ciphertext = aes.EncryptCbc(payload, iv, PaddingMode.PKCS7);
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
