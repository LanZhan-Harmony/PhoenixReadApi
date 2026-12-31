using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>搜索异常传播、Web 回退开关、并发去重及多季取消传播单元测试。</summary>
public sealed class ReliabilityTests
{
    [Test]
    public async Task SearchBooksAsync_PropagatesCancellationHttpAndJsonErrors()
    {
        // 1. 调用前已取消
        using (StubHandler handler = new(static _ => JsonResponse("{}")))
        using (HttpClient httpClient = new(handler))
        using (PhoenixReadApiClient client = new(httpClient))
        {
            using CancellationTokenSource cts = new();
            cts.Cancel();
            await Assert
                .That(async () =>
                    await client.SearchBooksAsync("test", cancellationToken: cts.Token)
                )
                .Throws<OperationCanceledException>();
        }

        // 2. 请求进行中取消
        using (
            StubHandler handler = new(
                async (req, ct) =>
                {
                    if (req.RequestUri?.AbsolutePath == "/service/2/device_register/")
                    {
                        return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                    }

                    await Task.Delay(TimeSpan.FromSeconds(5), ct);
                    return JsonResponse("{}");
                }
            )
        )
        using (HttpClient httpClient = new(handler))
        using (
            PhoenixReadApiClient client = new(
                httpClient,
                new PhoenixReadApiOptions { RetryCount = 0 }
            )
        )
        {
            using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(150));
            await Assert
                .That(async () =>
                    await client.SearchBooksAsync("test", cancellationToken: cts.Token)
                )
                .Throws<OperationCanceledException>();
        }

        // 3. HTTP 503
        using (
            StubHandler handler = new(req =>
            {
                if (req.RequestUri?.AbsolutePath == "/service/2/device_register/")
                {
                    return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                }

                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = new StringContent("unavailable", Encoding.UTF8, "text/plain"),
                };
            })
        )
        using (HttpClient httpClient = new(handler))
        using (
            PhoenixReadApiClient client = new(
                httpClient,
                new PhoenixReadApiOptions { RetryCount = 0 }
            )
        )
        {
            await Assert
                .That(async () => await client.SearchBooksAsync("test"))
                .Throws<PhoenixReadApiHttpException>();
        }

        // 4. 损坏的 JSON
        using (
            StubHandler handler = new(req =>
            {
                if (req.RequestUri?.AbsolutePath == "/service/2/device_register/")
                {
                    return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                }

                return JsonResponse("{not-valid-json");
            })
        )
        using (HttpClient httpClient = new(handler))
        using (
            PhoenixReadApiClient client = new(
                httpClient,
                new PhoenixReadApiOptions { RetryCount = 0 }
            )
        )
        {
            await Assert
                .That(async () => await client.SearchBooksAsync("test"))
                .Throws<PhoenixReadApiException>();
        }
    }

    [Test]
    public async Task SearchDramasAsync_WhenWebFallbackDisabled_NeverCallsWeb()
    {
        int appCalls = 0;
        int webCalls = 0;

        // 场景 1: App 返回 503
        using (
            StubHandler handler = new(req =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path == "/service/2/device_register/")
                {
                    return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                }

                if (path == "/reading/bookapi/search/tab/v/")
                {
                    Interlocked.Increment(ref appCalls);
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                }

                if (path == "/api/search/result")
                {
                    Interlocked.Increment(ref webCalls);
                    return JsonResponse("""{"search_result":[]}""");
                }

                return JsonResponse("""{"code":0,"data":{}}""");
            })
        )
        using (HttpClient httpClient = new(handler))
        using (
            PhoenixReadApiClient client = new(
                httpClient,
                new PhoenixReadApiOptions
                {
                    EnableWebFallback = false,
                    EnableNativeSignerFallback = false,
                    RetryCount = 0,
                }
            )
        )
        {
            // 分页路径（直接传播异常，不调用 Web）
            await Assert
                .That(async () => await client.SearchDramasAsync("kw", offset: 20))
                .Throws<PhoenixReadApiHttpException>();
            await Assert.That(appCalls).IsEqualTo(1);
            await Assert.That(webCalls).IsEqualTo(0);

            // 首页路径（不调用 Web 搜索结果回退，且在无建议结果时传播 App 异常）
            await Assert
                .That(async () => await client.SearchDramasAsync("kw", offset: 0))
                .Throws<PhoenixReadApiHttpException>();
            await Assert.That(appCalls).IsEqualTo(2);
            await Assert.That(webCalls).IsEqualTo(0);
        }

        // 场景 2: App 返回空结果
        appCalls = 0;
        webCalls = 0;
        using (
            StubHandler handler = new(req =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path == "/service/2/device_register/")
                {
                    return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                }

                if (path == "/reading/bookapi/search/tab/v/")
                {
                    Interlocked.Increment(ref appCalls);
                    return JsonResponse("""{"code":0,"search_tabs":[]}""");
                }

                if (path == "/api/search/result")
                {
                    Interlocked.Increment(ref webCalls);
                    return JsonResponse("""{"search_result":[]}""");
                }

                return JsonResponse("""{"code":0,"data":{}}""");
            })
        )
        using (HttpClient httpClient = new(handler))
        using (
            PhoenixReadApiClient client = new(
                httpClient,
                new PhoenixReadApiOptions
                {
                    EnableWebFallback = false,
                    EnableNativeSignerFallback = false,
                    RetryCount = 0,
                }
            )
        )
        {
            SearchPage<Drama> page = await client.SearchDramasAsync("empty", offset: 0);
            await Assert.That(page.Items.Count).IsEqualTo(0);
            await Assert.That(appCalls).IsEqualTo(1);
            await Assert.That(webCalls).IsEqualTo(0);
        }
    }

    [Test]
    public async Task GetSuggestionsAsync_SingleCallerCancelDoesNotBreakDedup()
    {
        int httpCalls = 0;
        TaskCompletionSource requestStarted = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        TaskCompletionSource releaseResponse = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        using StubHandler handler = new(
            async (req, _) =>
            {
                if (req.RequestUri?.AbsolutePath == "/incent_resource/suggestion")
                {
                    Interlocked.Increment(ref httpCalls);
                    requestStarted.TrySetResult();
                    await releaseResponse.Task;
                    return JsonResponse(
                        """{"suggest_list":[{"name":"测试热词","word_type":"common_query"}]}"""
                    );
                }

                return JsonResponse("{}");
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions { RetryCount = 0 }
        );

        // 预取消调用不应发起请求
        using (CancellationTokenSource preCanceled = new())
        {
            preCanceled.Cancel();
            await Assert
                .That(async () =>
                    await client.GetSuggestionsAsync(
                        "dedup",
                        maxResults: 5,
                        cancellationToken: preCanceled.Token
                    )
                )
                .Throws<OperationCanceledException>();
            await Assert.That(httpCalls).IsEqualTo(0);
        }

        using CancellationTokenSource ctsA = new();
        Task<IReadOnlyList<SearchSuggestion>> taskA = client.GetSuggestionsAsync(
            "dedup",
            maxResults: 5,
            cancellationToken: ctsA.Token
        );
        await requestStarted.Task;

        Task<IReadOnlyList<SearchSuggestion>> taskB = client.GetSuggestionsAsync(
            "dedup",
            maxResults: 5
        );
        await Assert.That(httpCalls).IsEqualTo(1);

        // A 取消等待，但共享任务仍在字典中
        ctsA.Cancel();
        await Assert.That(async () => await taskA).Throws<OperationCanceledException>();

        // C 在请求未完成时加入，仍应复用原 HTTP 请求
        Task<IReadOnlyList<SearchSuggestion>> taskC = client.GetSuggestionsAsync(
            "dedup",
            maxResults: 5
        );
        await Assert.That(httpCalls).IsEqualTo(1);

        releaseResponse.TrySetResult();
        IReadOnlyList<SearchSuggestion> resB = await taskB;
        IReadOnlyList<SearchSuggestion> resC = await taskC;

        await Assert.That(resB.Count).IsEqualTo(1);
        await Assert.That(resC.Count).IsEqualTo(1);
        await Assert.That(httpCalls).IsEqualTo(1);
    }

    [Test]
    public async Task GetDramaSeasonsAsync_PropagatesCancellationInsteadOfDegrading()
    {
        using CancellationTokenSource cts = new();
        using StubHandler handler = new(
            async (req, ct) =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path == "/service/2/device_register/")
                {
                    return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                }

                if (path == "/novel/player/video_detail/v1/")
                {
                    return JsonResponse(
                        """{"code":0,"data":{"video_data":{"series_id":"74123456789","series_title":"测试剧","episode_cnt":1,"video_list":[{"vid":"74123456790","vid_index":1,"title":"第1集"}]}}}"""
                    );
                }

                if (path == "/reading/bookapi/plan/v1/")
                {
                    cts.Cancel();
                    ct.ThrowIfCancellationRequested();
                    await Task.Delay(TimeSpan.FromSeconds(5), ct);
                }

                return JsonResponse("""{"code":0,"data":[]}""");
            }
        );

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions { EnableWebFallback = false, RetryCount = 0 }
        );

        await Assert
            .That(async () => await client.GetDramaSeasonsAsync("74123456789", cts.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task SearchDramasAsync_DoesNotLeakOtherTabAndPreservesEmptyPageCursor()
    {
        using StubHandler handler = new(req =>
        {
            string path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/search/tab/v/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "search_tabs": [
                        {
                          "tab_type": "29",
                          "data": [],
                          "has_more": true,
                          "next_offset": 40,
                          "search_id": "session-29",
                          "passback": "ctx-29"
                        },
                        {
                          "tab_type": "1",
                          "data": [
                            {
                              "series_data": [
                                { "series_id": "74000000001", "series_name": "综合结果" }
                              ]
                            }
                          ],
                          "has_more": true,
                          "next_offset": 77,
                          "search_id": "session-1",
                          "passback": "ctx-1"
                        }
                      ]
                    }
                    """
                );
            }

            return JsonResponse("""{"suggest_list":[]}""");
        });

        using HttpClient httpClient = new(handler);
        using PhoenixReadApiClient client = new(
            httpClient,
            new PhoenixReadApiOptions
            {
                EnableWebFallback = false,
                EnableNativeSignerFallback = false,
                RetryCount = 0,
            }
        );

        // 非首页查询：必须保留空页 tab_type="29" 的分页游标，不能串到 tab_type="1"
        SearchPage<Drama> page = await client.SearchDramasAsync("kw", offset: 20);
        await Assert.That(page.Items.Count).IsEqualTo(0);
        await Assert.That(page.HasMore).IsTrue();
        await Assert.That(page.NextOffset).IsEqualTo(40);
        await Assert.That(page.SearchId).IsEqualTo("session-29");
        await Assert.That(page.Passback).IsEqualTo("ctx-29");
        await Assert.That(page.IsLimited).IsFalse();

        // 默认首页查询：也必须保留 Passback
        SearchPage<Drama> firstPage = await client.SearchDramasAsync("kw", offset: 0);
        await Assert.That(firstPage.SearchId).IsEqualTo("session-29");
        await Assert.That(firstPage.Passback).IsEqualTo("ctx-29");
        await Assert.That(firstPage.NextOffset).IsEqualTo(40);
    }

    [Test]
    public async Task SearchDramasAsync_DefaultHomeThrowsWhenBothFailOrEmptyNamesAndPageFails()
    {
        // 场景 1: names 与 page 同时 503 -> 抛出 PhoenixReadApiFallbackException
        using (
            StubHandler handler = new(req =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path == "/service/2/device_register/")
                {
                    return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                }

                if (
                    path == "/reading/bookapi/search/tab/v/"
                    || path == "/incent_resource/suggestion"
                )
                {
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                }

                return JsonResponse("""{"code":0,"data":{}}""");
            })
        )
        using (HttpClient httpClient = new(handler))
        using (
            PhoenixReadApiClient client = new(
                httpClient,
                new PhoenixReadApiOptions
                {
                    EnableWebFallback = false,
                    EnableNativeSignerFallback = false,
                    RetryCount = 0,
                }
            )
        )
        {
            await Assert
                .That(async () => await client.SearchDramasAsync("both-fail"))
                .Throws<PhoenixReadApiFallbackException>();
        }

        // 场景 2: names 成功但为空，page 503 -> 传播 page 异常
        using (
            StubHandler handler = new(req =>
            {
                string path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (path == "/service/2/device_register/")
                {
                    return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
                }

                if (path == "/reading/bookapi/search/tab/v/")
                {
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                }

                if (path == "/incent_resource/suggestion")
                {
                    return JsonResponse("""{"suggest_list":[]}""");
                }

                return JsonResponse("""{"code":0,"data":{}}""");
            })
        )
        using (HttpClient httpClient = new(handler))
        using (
            PhoenixReadApiClient client = new(
                httpClient,
                new PhoenixReadApiOptions
                {
                    EnableWebFallback = false,
                    EnableNativeSignerFallback = false,
                    RetryCount = 0,
                }
            )
        )
        {
            await Assert
                .That(async () => await client.SearchDramasAsync("page-fail"))
                .Throws<PhoenixReadApiHttpException>();
        }
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder
    ) : HttpMessageHandler
    {
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> syncResponder)
            : this((req, _) => Task.FromResult(syncResponder(req))) { }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => responder(request, cancellationToken);
    }
}
