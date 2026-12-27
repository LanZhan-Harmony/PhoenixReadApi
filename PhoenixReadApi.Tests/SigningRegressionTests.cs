using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using PhoenixReadApi.Internal.Infrastructure.Crypto;

namespace PhoenixReadApi.Tests;

/// <summary>使用合成输入和优化前版本的输出摘要，不依赖外部向量文件或联网。</summary>
public sealed class SigningRegressionTests
{
    private const uint Timestamp = 1_750_000_000;
    private const long Milliseconds = Timestamp * 1000L;
    private const string Url = "https://example.invalid/play";
    private const string Query = "version_name=2.1&x=one%20two";

    [Test]
    public async Task CarrierAndField13MatchReference()
    {
        string[] carriers =
        [
            "A5C442883C526C01C55CF6B292D0936C3D9C62DC6406F21D3BB85A1EB0D7412B",
            "82A0B3FD34CA2CAC6264741B4AA2864687E25BAC49D68D544CF539E6E01BE824",
            "D8A59376AC450B9DB79C148A1E96503203EC89C18F9ABF52B56D6D7AF092E5AA",
            "A09F461B672465234F3551E9C88BCD770FA63478CC92E292271F2F4B89EFA2D9",
        ];
        string[] fields =
        [
            "3E2DE10374709BE1F3B3FE883B4AF1DEED844D66E284BEB8EA3658624DEB1869",
            "DDA897D8651F7564E2F4C9F296486927AC4FCC1D648882BBBF3238278F1C92EA",
            "19948D67588732F7FA33063B2FC0AA64D2918D082D32702C7EAA49E1F9CB2905",
            "52EACB09FDDC17734B244EA481E39CA68AD81D5E7A52235E493AD6E14AE001AC",
        ];
        byte[] source = Enumerable.Range(0, 257).Select(i => (byte)i).ToArray();
        for (int i = 0; i < carriers.Length; i++)
        {
            uint ts = Timestamp + (uint)i;
            byte[] carrier = XMedusaSigner.AesV3Encrypt(source, new byte[16], new byte[16], ts);
            byte[] field = XMedusaSigner.HashF13V5(new byte[32], new byte[16], ts);
            await Assert.That(Digest(carrier)).IsEqualTo(carriers[i]);
            await Assert.That(Digest(field)).IsEqualTo(fields[i]);
        }
    }

    [Test]
    public async Task AppField13SelectionAndBytesMatchReference()
    {
        using MemoryStream aggregate = new();
        byte[] field = new byte[20];
        for (uint i = 0; i < 128; i++)
        {
            bool success = XMedusaSigner.TryHashF13V5(
                new byte[32],
                new byte[16],
                Timestamp + i,
                field
            );
            aggregate.WriteByte((byte)(success ? field.Length : 0));
            if (success)
            {
                aggregate.Write(field);
            }
        }

        await Assert
            .That(Digest(aggregate.ToArray()))
            .IsEqualTo("6D532A26154DAEB336279E1F9C75130D64ABD9FED99538EC21E7805B373B2E75");
    }

    [Test]
    public async Task DeviceMessagesAndHeadersMatchReference()
    {
        byte[] device = XMedusaSigner.EncodeDeviceInfo(
            "123",
            Milliseconds,
            Milliseconds + 456,
            "12",
            "手机",
            "品牌"
        );
        byte[] emulator = XMedusaSigner.EncodeEmulatorDeviceInfo("123", Milliseconds);
        await Assert
            .That(Digest(device))
            .IsEqualTo("08621FF8A98B83ADB37DBE7B873A98A8C97AAA722EA68D5E69B9182B77C33613");
        await Assert
            .That(Digest(emulator))
            .IsEqualTo("DE97B6979BB28E7A53F622FCB65BAC7179B01FD328B46A23FBB0A88EE160684D");
        await Assert
            .That(Digest(XGorgonSigner.SignV5(Query, "test-短剧"u8, Timestamp, 123)))
            .IsEqualTo("CAFE95349894D4A2CA3B27B4D375D00EB16C3FCD10DA474EAD9084B54063365A");
        await Assert
            .That(Digest(XHeliosSigner.SignV5(Timestamp, [1, 2, 3, 4])))
            .IsEqualTo("5A45C5BD5737ADE9488BB53B8663BF901C4DB4602115A3B8F17938635C5568FC");
        await Assert
            .That(Digest(XArgusSigner.SignPlayback(Query, [], Timestamp, 123, "42", "101", "202")))
            .IsEqualTo("632DBE1467C7EFED92AC06DB033B86818F5D697BF69F045C57F79B30B000FF35");
        string longArgus = XArgusSigner.SignPlayback(
            "",
            new byte[16],
            Timestamp,
            456,
            "42",
            new string('剧', 600),
            ""
        );
        await Assert
            .That(Digest(longArgus))
            .IsEqualTo("F2F562FAAC8D610BB606AC471BE08DFD1FF79CB62F125A713C79A16986B63524");
        await Assert
            .That(Digest(TtEncrypt.Encrypt("test-短剧"u8)))
            .IsEqualTo("EE90D69DD70CAA4C5A6CA7ED11F40067B183A487706C0817C1FD4ED0C0A12A1D");
    }

    [Test]
    public async Task PlaybackUrlsAndAppQueriesMatchReference()
    {
        string play = PhoenixReadPlaybackSigner.BuildPlaybackV5Url(
            Url,
            "1&",
            "2+",
            "3 ",
            Milliseconds,
            "a+b/="
        );
        string tab = PhoenixReadPlaybackSigner.BuildVideoTabUrl(
            Url,
            "v&",
            "1&",
            "2+",
            "3 ",
            Milliseconds,
            "a+b/="
        );
        await Assert
            .That(Digest(play))
            .IsEqualTo("364DF03E8C5829DA670020F50BA157F12F2FF17437875B5C110D98260E721BA0");
        await Assert
            .That(Digest(tab))
            .IsEqualTo("EFD0A2533C4ED0DAF955937C320E4E0D5CB82191B71F8E137873C80EDB1F1E84");
        await Assert
            .That(Digest(Sign("")))
            .IsEqualTo("FEB2E99153020EB402A850509FA783D9D2812A12EA6B9DFF7703CE853E27B074");
        const string query =
            "z&device_id=0&z=1+a&iid=1&&%61=%2B!%27%28%29%2A&x=1=2&ts=123&_rticket=3";
        await Assert
            .That(Digest(Sign(query)))
            .IsEqualTo("C56558C7128649EA798DF2B713BEB9E1BB08C861A6D97534E68768665B5762E4");
        await Assert
            .That(Digest(Sign("q=" + new string('中', 400))))
            .IsEqualTo("B347EC5095EC48687AE57B1289190BF597E2839B01415C52A580FB5C4462A61F");
        string longValue = new('a', 301);
        await Assert.That(Sign("q=" + longValue + "+x")).IsEqualTo(Sign("q=" + longValue + "%20x"));

        static string Sign(string query)
        {
            using HttpRequestMessage request = new();
            Uri uri = new(Url + "?" + query);
            DateTimeOffset now = DateTimeOffset.FromUnixTimeMilliseconds(Milliseconds + 999);
            return AppRequestV5Signer.Sign(request, uri, [], "0", now).AbsoluteUri;
        }
    }

    [Test]
    public async Task PooledGzipMatchesStreamForEmptyAndIncompressibleInputs()
    {
        byte[] large = new byte[80_000];
        new Random(42).NextBytes(large);
        foreach (byte[] data in new byte[][] { [], "test-短剧"u8.ToArray(), large })
        {
            using MemoryStream stream = new();
            using (GZipStream gzip = new(stream, CompressionLevel.Optimal, leaveOpen: true))
            {
                gzip.Write(data);
            }
            byte[] expected = stream.ToArray();
            await Assert
                .That(TtEncrypt.GzipAndEncrypt(data).SequenceEqual(TtEncrypt.Encrypt(expected)))
                .IsTrue();
            if (expected.Length > 9)
            {
                expected.AsSpan(4, 6).Clear();
            }
            await Assert
                .That(PhoenixReadPlaybackSigner.CompressJavaGzip(data).SequenceEqual(expected))
                .IsTrue();
        }
    }

    private static string Digest(string text) => Digest(Encoding.UTF8.GetBytes(text));

    private static string Digest(ReadOnlySpan<byte> bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes));
}
