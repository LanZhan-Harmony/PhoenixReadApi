using System.Text;
using System.Text.Json;
using PhoenixReadApi.Internal.Contracts.App;
using PhoenixReadApi.Internal.Contracts.App.Playback;
using PhoenixReadApi.Internal.Infrastructure.Crypto;

namespace PhoenixReadApi.Tests;

/// <summary>
/// 播放签名（Argus 551 与 34 轮 Ladon）测试向量与行为断言。
/// </summary>
public sealed class PlaybackSignTests
{
    [Test]
    public async Task TestSm3Vectors()
    {
        byte[] emptySm3 = Sm3.Compute([]);
        await Assert
            .That(Convert.ToHexStringLower(emptySm3))
            .IsEqualTo("1ab21d8355cfa17f8e61194831e81a8f22bec8c728fefb747ed035eb5082aa2b");

        byte[] abcSm3 = Sm3.Compute("abc"u8);
        await Assert
            .That(Convert.ToHexStringLower(abcSm3))
            .IsEqualTo("66c7f0f462eeedd9d1f2d46bdc10e4e24167c4875cf2f7a2297da02b8f4ba8e0");

        byte[] zeros16 = new byte[16];
        byte[] zerosSm3 = Sm3.Compute(zeros16);
        await Assert
            .That(Convert.ToHexStringLower(zerosSm3))
            .IsEqualTo("106e34a2b8c7bb13156cfdd0d91379dcc47543dcf9787c68ae5eb582620ae6e8");
    }

    [Test]
    public async Task TestAppRequestV5SignerShapeAndOrdering()
    {
        using HttpRequestMessage req = new(
            HttpMethod.Get,
            "https://api.example.com/reading/bookapi/multi-detail/v?book_id=123&device_type=WKL-AN20&aid=8662&device_id=7000000000000000001&iid=7000000000000000002&os_version=17&device_brand=HONOR&version_name=7.3.9.32&channel=update_64"
        );
        DateTimeOffset now = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_123);

        Uri signedUri = AppRequestV5Signer.Sign(
            req,
            req.RequestUri!,
            [],
            "7000000000000000001",
            now
        );

        await Assert.That(signedUri.Query.StartsWith("?iid=", StringComparison.Ordinal)).IsTrue();
        await Assert.That(signedUri.Query.Contains("&ts=", StringComparison.Ordinal)).IsTrue();
        await Assert
            .That(signedUri.Query.Contains("&_rticket=", StringComparison.Ordinal))
            .IsTrue();
        await Assert.That(req.Headers.Contains("x-khronos")).IsTrue();
        await Assert.That(req.Headers.Contains("x-gorgon")).IsTrue();
        await Assert.That(req.Headers.Contains("x-helios")).IsTrue();
        await Assert.That(req.Headers.Contains("x-medusa")).IsTrue();
        await Assert.That(req.Headers.GetValues("x-argus").First().Length).IsEqualTo(8);
        await Assert.That(req.Headers.GetValues("x-ladon").First().Length).IsEqualTo(8);
        await Assert
            .That(req.Headers.GetValues("x-gorgon").First().Substring(8, 4))
            .IsEqualTo("0000");
        await Assert.That(req.Headers.GetValues("x-medusa").First().Length).IsGreaterThan(800);
    }

    [Test]
    public async Task TestV5CarrierVectors()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "signing-v5-carrier.json");
        if (!File.Exists(path))
        {
            path = @"D:\code\Python\hongguo\_gh_v5\signing-v5-carrier.json";
        }
        Skip.Unless(File.Exists(path), "未提供外部 signing-v5-carrier.json 向量。");

        string json = await File.ReadAllTextAsync(path);
        using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(json);
        foreach (JsonElement elem in doc.RootElement.EnumerateArray())
        {
            uint ts = elem.GetProperty("ts").GetUInt32();
            byte[] source = Convert.FromHexString(elem.GetProperty("source").GetString()!);
            byte[] key = Convert.FromHexString(elem.GetProperty("key").GetString()!);
            byte[] iv = Convert.FromHexString(elem.GetProperty("iv").GetString()!);
            string expectedEnc = elem.GetProperty("encrypted").GetString()!;

            byte[] encrypted = PhoenixReadPlaybackSigner.AesV3Encrypt(source, key, iv, ts);
            await Assert
                .That(Convert.ToHexStringLower(encrypted))
                .IsEqualTo(expectedEnc.ToLowerInvariant());
        }
    }

    [Test]
    public async Task TestV5F13Vectors()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "signing-v5-f13.json");
        if (!File.Exists(path))
        {
            path = @"D:\code\Python\hongguo\_gh_v5\signing-v5-f13.json";
        }
        Skip.Unless(File.Exists(path), "未提供外部 signing-v5-f13.json 向量。");

        string json = await File.ReadAllTextAsync(path);
        using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(json);
        foreach (JsonElement elem in doc.RootElement.EnumerateArray())
        {
            uint ts = elem.GetProperty("ts").GetUInt32();
            byte[] query = Convert.FromHexString(elem.GetProperty("query").GetString()!);
            byte[] body = Convert.FromHexString(elem.GetProperty("body").GetString()!);
            string expectedDigest = elem.GetProperty("digest").GetString()!;

            byte[] f13 = PhoenixReadPlaybackSigner.HashF13V5(query, body, ts);
            // The golden vector digest in signing-v5-f13.json is the 16-byte folded part
            await Assert
                .That(Convert.ToHexStringLower(f13[..16]))
                .IsEqualTo(expectedDigest.ToLowerInvariant());
        }
    }

    [Test]
    public async Task TestV5PayloadAndLive()
    {
        string url =
            "https://api5-normal-sinfonlinea.fqnovel.com/novel/player/multi_video_model/player/v1?aid=8662&app_name=novelread&version_code=74332&version_name=7.4.3.32&channel=vivo_8662_64&device_platform=android&device_type=PGT-AN10&os_version=12&update_version_code=74332&iid=1483721089225898&cdid=test-cdid&device_id=1483721089221802&_rticket=1794887545022";
        byte[] body = Convert.FromHexString("1f8b0800000000000000558fd14ec3300c45ffc5");
        uint ts = 1794887545;
        string deviceId = "1483721089221802";
        string nonceB64 = "AAAAEBAQEBAQEBAQEBAQEBAQ";
        long startMs = 1794887000000;
        uint msgRandom = 123456789;
        uint nonce = 0x11223344;
        uint packRand = 0x55667788;

        string csharpMedusa = PhoenixReadPlaybackSigner.GenerateMedusaCore(
            url,
            body,
            ts,
            deviceId,
            nonceB64,
            startMs,
            msgRandom,
            nonce,
            packRand,
            osVersion: "12",
            deviceType: "PGT-AN10"
        );

        await Assert.That(csharpMedusa).IsNotEmpty();
        await Assert.That(csharpMedusa.Length).IsGreaterThan(800);

        PhoenixReadApi.Internal.Contracts.App.Playback.AppPlaybackPayload payload = new()
        {
            BizParam = new PhoenixReadApi.Internal.Contracts.App.Playback.AppPlaybackBizParam
            {
                DetailPageVersion = 0,
                DeviceLevel = 1,
                DisableDiggStat = false,
                DisableVideoRelateBook = false,
                NeedAllVideoDefinition = true,
                NeedMp4Align = false,
                UseOsPlayer = false,
                UseServerDns = false,
                VideoPlatform = 1024,
            },
            MixedVideoIdMap = new Dictionary<string, List<string>>
            {
                ["1004"] = ["7484637255605160985"],
            },
            DrScene = "player",
        };

        byte[] jsonBytes =
            PhoenixReadApi.Internal.Serialization.JsonAotSerializer.SerializeToUtf8Bytes(payload);
        byte[] gzipBody = PhoenixReadPlaybackSigner.CompressJavaGzip(jsonBytes);

        using HttpClient client = new(
            new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.All }
        );

        using HttpResponseMessage probe = await client.GetAsync(
            "https://api5-normal-sinfonlinea.fqnovel.com/"
        );
        DateTimeOffset? serverDate = probe.Headers.Date;
        long serverMs = serverDate?.ToUnixTimeMilliseconds()
            ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long baseSec = serverMs / 1000;

        string[] candidateHosts =
        [
            "https://api5-normal-sinfonlinea.fqnovel.com/novel/player/video_model/v1/",
            "https://api5-normal-sinfonlinea.fqnovel.com/novel/player/multi_video_model/player/v1",
            "https://api5-normal-sinfonlinea.fqnovel.com/novel/player/multi_video_model/v1",
        ];
        string installId = "1483721089225898";
        string cdid = "test-cdid";

        byte[]? successBytes = null;
        string? lastErr = null;
        foreach (string targetHost in candidateHosts)
        {
            bool isSingle = targetHost.Contains("/video_model/v1/");
            byte[] bodyBytes = isSingle
                ? PhoenixReadApi.Internal.Serialization.JsonAotSerializer.SerializeToUtf8Bytes(
                    new PhoenixReadApi.Internal.Contracts.App.Playback.AppSinglePlaybackPayload
                    {
                        VideoId = "7484637255605160985",
                        BizParam =
                            new PhoenixReadApi.Internal.Contracts.App.Playback.AppSinglePlaybackBizParam
                            {
                                NeedAllVideoDefinition = true,
                                VideoIdType = 0,
                                VideoPlatform = 3,
                            },
                    }
                )
                : gzipBody;
            byte[] bodyMd5 = System.Security.Cryptography.MD5.HashData(bodyBytes);

            (string prefix, string suffix) = PhoenixReadPlaybackSigner.BuildPlaybackV5UrlParts(
                targetHost,
                deviceId,
                installId,
                cdid
            );
            long ticket = PhoenixReadPlaybackSigner.FindTicketMsForBranch12(
                prefix,
                suffix,
                bodyMd5,
                (uint)baseSec,
                baseSec * 1000
            );
            string candUrl = $"{prefix}{ticket}{suffix}";
            (
                string? khronos,
                string? gorgon,
                string? helios,
                string? medusa,
                string? argus,
                string? ladon,
                string? ssStub
            ) = PhoenixReadPlaybackSigner.SignV5(
                candUrl,
                bodyBytes,
                (uint)baseSec,
                deviceId,
                installId
            );

            using HttpRequestMessage req = new(HttpMethod.Post, candUrl);
            req.Headers.TryAddWithoutValidation(
                "User-Agent",
                PhoenixReadApi
                    .Internal
                    .Infrastructure
                    .Runtime
                    .PhoenixReadDeviceProfile
                    .PlaybackUserAgent
            );
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Headers.TryAddWithoutValidation("x-ss-stub", ssStub);
            req.Headers.TryAddWithoutValidation("x-khronos", khronos);
            req.Headers.TryAddWithoutValidation("x-gorgon", gorgon);
            req.Headers.TryAddWithoutValidation("x-helios", helios);
            req.Headers.TryAddWithoutValidation("x-medusa", medusa);
            req.Headers.TryAddWithoutValidation("x-argus", argus);
            req.Headers.TryAddWithoutValidation("x-ladon", ladon);

            req.Content = new ByteArrayContent(bodyBytes);
            req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                "application/json"
            )
            {
                CharSet = "utf-8",
            };
            if (!isSingle)
            {
                req.Content.Headers.ContentEncoding.Add("gzip");
            }

            using HttpResponseMessage res = await client.SendAsync(req);
            byte[] bytes = await res.Content.ReadAsByteArrayAsync();
            if (bytes.Length > 1000)
            {
                successBytes = bytes;
                break;
            }
            lastErr =
                $"HTTP {(int)res.StatusCode}: {Encoding.UTF8.GetString(bytes)} (len={bytes.Length}) for {candUrl}";
        }

        if (successBytes is null)
        {
            const string liveVideoId = "7484637255605160985";
            Span<byte> zeroMd5 = stackalloc byte[16];
            string tabPrefix = PhoenixReadPlaybackSigner.BuildVideoTabUrlPrefix(
                "https://api5-normal-sinfonlinea.fqnovel.com/reading/bookapi/video_tab/multi_video_model/v1/",
                liveVideoId,
                deviceId,
                installId,
                cdid
            );
            long ticket = PhoenixReadPlaybackSigner.FindTicketMsForBranch12(
                tabPrefix,
                string.Empty,
                zeroMd5,
                (uint)baseSec,
                baseSec * 1000
            );
            string tabUrl = $"{tabPrefix}{ticket}";
            string khronos = XKhronosSigner.Format((uint)baseSec);
            string helios = XHeliosSigner.SignV5((uint)baseSec);
            string medusa = XMedusaSigner.SignV5(tabUrl, [], (uint)baseSec, deviceId);

            using HttpRequestMessage req = new(HttpMethod.Get, tabUrl);
            req.Headers.TryAddWithoutValidation(
                "User-Agent",
                PhoenixReadApi
                    .Internal
                    .Infrastructure
                    .Runtime
                    .PhoenixReadDeviceProfile
                    .PlaybackUserAgent
            );
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Headers.TryAddWithoutValidation("x-khronos", khronos);
            req.Headers.TryAddWithoutValidation("x-helios", helios);
            req.Headers.TryAddWithoutValidation("x-medusa", medusa);

            using HttpResponseMessage res = await client.SendAsync(req);
            byte[] bytes = await res.Content.ReadAsByteArrayAsync();
            if (bytes.Length > 1000)
            {
                successBytes = bytes;
            }
            else
            {
                lastErr += $" | VideoTab len={bytes.Length}";
            }
        }

        if (successBytes is null)
        {
            throw new Exception("Live probe failed: " + lastErr);
        }

        await Assert.That(successBytes).IsNotNull();
        await Assert.That(successBytes!.Length > 1000).IsTrue();

        AppResponse<AppPlaybackData>? appResp =
            PhoenixReadApi.Internal.Serialization.JsonAotSerializer.Deserialize<PhoenixReadApi.Internal.Contracts.App.AppResponse<PhoenixReadApi.Internal.Contracts.App.Playback.AppPlaybackData>>(
                successBytes!
            );
        await Assert.That(appResp).IsNotNull();
        await Assert.That(appResp!.Data).IsNotNull();
        // Check if video_model is in Group1004 or AdditionalData
        bool hasModel =
            (appResp.Data!.Group1004 is { Count: > 0 })
            || (appResp.Data.VideoModelData is { Count: > 0 })
            || (appResp.Data.AdditionalData is { Count: > 0 })
            || appResp.Data.VideoModel.Variants.Count > 0
            || appResp.Data.VideoList.Count > 0;
        await Assert.That(hasModel).IsTrue();
    }

    [Test, NotInParallel("native-signer")]
    public async Task TestNativeMetasecSigner_GeneratesValidHeaders()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        await Assert.That(NativeMetasecSigner.IsAvailable).IsTrue();

        const string url =
            "https://api5-normal-sinfonlinea.fqnovel.com/novel/player/video_model/v1/?device_id=1483721089221802&iid=1483721089225898&_rticket=1794887545022";
        byte[] body = Encoding.UTF8.GetBytes("""{"video_id":"7484637255605160985"}""");

        bool ok = NativeMetasecSigner.TrySign(url, body, out NativeSignHeaders headers);
        await Assert.That(ok).IsTrue();
        await Assert.That(headers.Khronos).IsNotEmpty();
        await Assert.That(headers.Gorgon).IsNotEmpty();
        await Assert.That(headers.Helios).IsNotEmpty();
        await Assert.That(headers.Medusa.Length).IsGreaterThan(800);
    }

    [Test, NotInParallel("native-signer")]
    public async Task TestAppTransport_FallsBackToNativeMetasecSignerOnEmptyResponses()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        const string registerJson = """
            {
              "device_id": 1234567890,
              "install_id": 9876543210,
              "device_id_str": "1234567890",
              "install_id_str": "9876543210"
            }
            """;

        const string searchSuccessJson = """
            {
              "code": 0,
              "message": "success",
              "search_tabs": [
                {
                  "tab_type": 27,
                  "data": [
                    {
                      "celebrity_user_list": [
                        {
                          "user_id": "3112051666323866",
                          "base_info": {
                            "user_id": "3112051666323866",
                            "user_name": "刘念",
                            "user_avatar": "https://example.com/avatar-liunian.jpg",
                            "desc": "短剧演员",
                            "fans_cnt": 123456
                          }
                        }
                      ]
                    }
                  ],
                  "has_more": false
                }
              ]
            }
            """;

        int searchAttempts = 0;
        bool sawNativeMedusa = false;
        List<string> trace = [];

        using NativeFallbackMockHandler handler = new(
            (req) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path.Contains("device_register"))
                {
                    return registerJson;
                }
                if (path.Contains("/search/tab/v"))
                {
                    searchAttempts++;
                    trace.Add(
                        $"#{searchAttempts} uriLen={req.RequestUri?.AbsoluteUri.Length} hdrs=[{string.Join(",", req.Headers.Select(h => $"{h.Key}:{h.Value.FirstOrDefault()?.Length ?? 0}"))}]"
                    );
                    if (
                        !req.Headers.Contains("x-tt-request-tag")
                        && req.Headers.TryGetValues("x-medusa", out var medusaVals)
                        && medusaVals.Any(v => v.Length > 800)
                    )
                    {
                        sawNativeMedusa = true;
                        return searchSuccessJson;
                    }
                    return string.Empty;
                }
                return "{}";
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions { RetryCount = 1, EnableWebFallback = false }
        );

        SearchPage<User> result = await client.SearchUsersAsync("刘念");
        await Assert
            .That(sawNativeMedusa)
            .IsTrue()
            .Because($"attempts={searchAttempts}, trace={string.Join(" | ", trace)}");
        await Assert.That(searchAttempts).IsEqualTo(2); // 1 initial + 1 native fallback
        await Assert.That(result.Items.Count).IsEqualTo(1);
        await Assert.That(result.Items[0].Name).IsEqualTo("刘念");
    }

    private sealed class NativeFallbackMockHandler(Func<HttpRequestMessage, string> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        responder(request),
                        Encoding.UTF8,
                        "application/json"
                    ),
                }
            );
    }
}
