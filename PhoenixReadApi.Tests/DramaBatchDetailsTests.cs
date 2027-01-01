using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>批量短剧详情多季元数据映射单元测试。</summary>
public sealed class DramaBatchDetailsTests
{
    [Test]
    public async Task BatchDramaDetailsMapsMultiSeasonMetadataAndSourceNovel()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/novel/player/multi_video_detail/player/v1")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "7593750960325790745": {
                          "video_data": {
                            "series_id_str": "7593750960325790745",
                            "series_title": "一品布衣2：烽火篇",
                            "is_multi_season": true,
                            "season_index": 2,
                            "related_album_id": "7540959931562740761",
                            "video_list": [
                              {"vid": "7593750960325790746", "episode": 1, "title": "第1集"}
                            ]
                          },
                          "video_relate_book": {
                            "book_info": {"book_id": "7001", "book_name": "一品布衣原著"}
                          }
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

        IReadOnlyList<DramaDetails> details = await client.GetBatchDramaDetailsAsync([
            "7593750960325790745",
        ]);
        await Assert.That(details.Count).IsEqualTo(1);
        await Assert.That(details[0].AlbumId).IsEqualTo("7540959931562740761");
        await Assert.That(details[0].IsMultiSeason).IsTrue();
        await Assert.That(details[0].SeasonNumber).IsEqualTo(2);
        await Assert.That(details[0].SourceNovel?.Title).IsEqualTo("一品布衣原著");
    }

    [Test]
    public async Task GetDramaDetailsAsync_MapsSiblingVideoRelateBookToSourceNovel()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/novel/player/video_detail/v1/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "video_data": {
                          "series_id": "7567664386936949784",
                          "series_title": "冒姓琅琊",
                          "episode_cnt": 1,
                          "video_list": [
                            { "vid": "7567664386936949785", "vid_index": 1, "title": "第1集" }
                          ]
                        },
                        "video_relate_book": {
                          "book_info": {
                            "book_id": "7414011485757639704",
                            "book_name": "关于南朝贵公子是我冒充的这回事",
                            "creation_status": "1",
                            "tags": "历史古代,魂穿"
                          }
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
            new PhoenixReadApiOptions { EnableNativeSignerFallback = false, RetryCount = 0 }
        );

        DramaDetails details = await client.GetDramaDetailsAsync("7567664386936949784");
        await Assert.That(details.SourceNovel).IsNotNull();
        await Assert.That(details.SourceNovel!.Id).IsEqualTo("7414011485757639704");
        await Assert.That(details.SourceNovel.Title).IsEqualTo("关于南朝贵公子是我冒充的这回事");
        await Assert.That(details.SourceNovel.Status).IsEqualTo(ReleaseStatus.Ongoing);
        await Assert.That(details.SourceNovel.StatusText).IsEqualTo("连载中");
    }

    [Test]
    public async Task GetDramaDetailsAsync_MapsCreationStatusZeroToCompletedSourceNovel()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/novel/player/video_detail/v1/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "video_data": {
                          "series_id": "7484566994277125145",
                          "series_title": "请君入我怀",
                          "episode_cnt": 1,
                          "video_list": [
                            { "vid": "7484566994277125146", "vid_index": 1, "title": "第1集" }
                          ]
                        },
                        "video_relate_book": {
                          "book_info": {
                            "book_id": "7181811308424072249",
                            "book_name": "请君入我怀",
                            "creation_status": "0"
                          }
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
            new PhoenixReadApiOptions { EnableNativeSignerFallback = false, RetryCount = 0 }
        );

        DramaDetails details = await client.GetDramaDetailsAsync("7484566994277125145");
        await Assert.That(details.SourceNovel).IsNotNull();
        await Assert.That(details.SourceNovel!.Status).IsEqualTo(ReleaseStatus.Completed);
        await Assert.That(details.SourceNovel.StatusText).IsEqualTo("已完结");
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
