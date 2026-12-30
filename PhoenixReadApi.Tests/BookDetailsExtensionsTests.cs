using System.Net;
using System.Text;

namespace PhoenixReadApi.Tests;

/// <summary>小说、漫画与有声听书详情与独立关联/推荐接口单元测试。</summary>
public sealed class BookDetailsExtensionsTests
{
    [Test]
    public async Task NovelDetailsAndStandaloneExtensionApisWork()
    {
        List<string> paths = [];
        string? planQuery = null;

        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            paths.Add(path);

            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/directory/all_items/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "book_info": {"book_id": "100", "book_name": "测试小说", "read_count": 29773, "read_count_all": 6319724, "shelf_cnt_history": 1343513},
                        "item_data_list": [{"item_id": "101", "title": "第1章"}]
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/plan/v:version/")
            {
                planQuery = request.RequestUri?.Query;
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [
                        {
                          "cell_name": "“木小玥”其他作品",
                          "show_type": 362,
                          "book_data": [
                            {"book_id": "111", "book_name": "替身沦陷"},
                            {"book_id": "112", "book_name": "重生在折辱失忆太子前"}
                          ]
                        },
                        {
                          "cell_name": "相似书单",
                          "show_type": 363,
                          "book_data": [
                            {"book_id": "999", "book_name": "应被过滤掉的书"}
                          ]
                        }
                      ]
                    }
                    """
                );
            }

            if (path == "/reading/reader/book/lastpage/recommend/v:version/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [{"book_id": "201", "book_name": "还在读小说A"}]
                    }
                    """
                );
            }

            if (path == "/reading/reader/book/recommend_data_plan/v:version/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "cell_data": [
                          {
                            "cell_name": "关联作品",
                            "show_type": 376,
                            "video_data": [
                              {
                                "series_id": "301",
                                "title": "改编短剧A",
                                "video_desc": "改编简介A",
                                "cover": "https://img.example/cover.jpg",
                                "episode_cnt": 80,
                                "play_cnt": 12345,
                                "score": "8.2",
                                "create_time": "1742636551",
                                "category_schema": "[{\"category_id\":474,\"name\":\"日久生情\"},{\"category_id\":84,\"name\":\"皇后\"},{\"category_id\":758,\"name\":\"古代\"}]",
                                "video_detail": {
                                  "series_id_str": "301",
                                  "series_status": 1,
                                  "episode_right_text": "共80集",
                                  "followed_cnt": 998877,
                                  "ai_usage_type": 0,
                                  "celebrities": [
                                    {
                                      "celebrity_id": "501",
                                      "nickname": "演员甲",
                                      "role_name": "主角甲",
                                      "sub_title": "饰 主角甲"
                                    }
                                  ]
                                }
                              }
                            ],
                            "book_data": [{"book_id": "401", "book_name": "改编有声书A"}]
                          }
                        ]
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

        NovelDetails details = await client.GetNovelDetailsAsync("100");
        await Assert.That(details.Novel.Title).IsEqualTo("测试小说");
        await Assert.That(details.Novel.ReadCount).IsEqualTo(29773);
        await Assert.That(details.Novel.TotalReadCount).IsEqualTo(6319724);
        await Assert.That(details.Novel.FavoriteCount).IsEqualTo(1343513);
        // 主详情不应额外请求推荐或同作者接口
        await Assert.That(paths.Contains("/reading/bookapi/plan/v:version/")).IsFalse();
        await Assert
            .That(paths.Contains("/reading/reader/book/lastpage/recommend/v:version/"))
            .IsFalse();
        await Assert
            .That(paths.Contains("/reading/reader/book/recommend_data_plan/v:version/"))
            .IsFalse();

        IReadOnlyList<Novel> sameAuthor = await client.GetNovelSameAuthorNovelsAsync("100");
        await Assert.That(planQuery).IsNotNull();
        await Assert.That(planQuery!.Contains("scene=10", StringComparison.Ordinal)).IsTrue();
        await Assert
            .That(planQuery.Contains("from=detailpage_booklist", StringComparison.Ordinal))
            .IsTrue();
        await Assert.That(planQuery.Contains("limit=0", StringComparison.Ordinal)).IsTrue();
        await Assert.That(sameAuthor.Count).IsEqualTo(2);
        await Assert.That(sameAuthor[0].Title).IsEqualTo("替身沦陷");
        await Assert.That(sameAuthor[1].Title).IsEqualTo("重生在折辱失忆太子前");

        IReadOnlyList<Novel> related = await client.GetNovelRelatedNovelsAsync("100");
        await Assert.That(related.Count).IsEqualTo(1);
        await Assert.That(related[0].Title).IsEqualTo("还在读小说A");

        IReadOnlyList<NovelAdaptationItem> adaptations = await client.GetNovelAdaptationsAsync(
            "100"
        );
        await Assert.That(adaptations.Count).IsEqualTo(2);
        Drama adaptedDrama = (Drama)adaptations[0].Value!;
        await Assert.That(adaptedDrama.Id).IsEqualTo("301");
        await Assert.That(adaptedDrama.Title).IsEqualTo("改编短剧A");
        await Assert.That(adaptedDrama.Description).IsEqualTo("改编简介A");
        await Assert.That(adaptedDrama.CoverUrl).IsEqualTo("https://img.example/cover.jpg");
        await Assert.That(adaptedDrama.Score).IsEqualTo(8.2);
        await Assert.That(adaptedDrama.EpisodeCount).IsEqualTo(80);
        await Assert.That(adaptedDrama.PlayCount).IsEqualTo(12345);
        await Assert.That(adaptedDrama.Category).IsEqualTo("日久生情");
        await Assert.That(string.Join(',', adaptedDrama.Tags)).IsEqualTo("日久生情,皇后,古代");
        await Assert.That(adaptedDrama.Remark).IsEqualTo("共80集");
        await Assert.That(adaptedDrama.FavoriteCount).IsEqualTo(998877);
        await Assert.That(adaptedDrama.CreatedAtUnixSeconds).IsEqualTo(1742636551);
        await Assert.That(adaptedDrama.Status).IsEqualTo(ReleaseStatus.Completed);
        await Assert.That(adaptedDrama.Credits.Count).IsEqualTo(1);
        await Assert.That(adaptedDrama.Credits[0].User.Name).IsEqualTo("演员甲");
        await Assert.That(adaptedDrama.IsAiGenerated).IsFalse();
        await Assert.That(adaptations[1].Value is Audiobook).IsTrue();
    }

    [Test]
    public async Task NovelSameAuthorPropagatesServerError()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/plan/v:version/")
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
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

        await Assert.ThrowsAsync<PhoenixReadApiHttpException>(async () =>
            await client.GetNovelSameAuthorNovelsAsync("100")
        );
    }

    [Test]
    public async Task ComicDetailsMapsRecommendationsAndFetchesThumbnails()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/comic_tab/comic_detail/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "comic_data": {"book_id": "500", "book_name": "测试漫画", "read_count": 2800, "read_count_all": 2475785, "shelf_cnt_history": 276776},
                        "rec_data": {
                          "rec_comic_data": [{"book_id": "501", "book_name": "推荐漫画A"}],
                          "rec_book_data": [{"book_id": "502", "book_name": "同类小说A"}]
                        }
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/directory/all_items/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "item_data_list": [{"item_id": "601", "title": "第1话"}]
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/directory/all_infos/v")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": [
                        {"item_id": "601", "chapter_thumb_url": "https://img.example.com/601.heic"}
                      ]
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

        ComicDetails details = await client.GetComicDetailsAsync("500");
        await Assert.That(details.Comic.ReadCount).IsEqualTo(2800);
        await Assert.That(details.Comic.TotalReadCount).IsEqualTo(2475785);
        await Assert.That(details.Comic.FavoriteCount).IsEqualTo(276776);
        await Assert.That(details.RecommendedComics.Count).IsEqualTo(1);
        await Assert.That(details.RecommendedComics[0].Title).IsEqualTo("推荐漫画A");
        await Assert.That(details.RelatedNovels.Count).IsEqualTo(1);
        await Assert.That(details.RelatedNovels[0].Title).IsEqualTo("同类小说A");

        IReadOnlyDictionary<string, string> thumbs = await client.GetComicChapterThumbnailsAsync(
            details.Chapters
        );
        await Assert.That(thumbs.Count).IsEqualTo(1);
        await Assert.That(thumbs["601"]).IsEqualTo("https://img.example.com/601.heic");
    }

    [Test]
    public async Task AudiobookDetailsStaysLightAndRecommendationsApiWorks()
    {
        List<string> paths = [];

        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            paths.Add(path);

            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/bookapi/audio/detail/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "data": {
                        "book_id": "700",
                        "book_name": "真人有声书",
                        "related_novel_bookid": "800"
                      }
                    }
                    """
                );
            }

            if (path == "/reading/bookapi/directory/all_items/v")
            {
                return JsonResponse("""{"code":0,"message":"ok","data":{"item_data_list":[]}}""");
            }

            if (path == "/reading/reader/recommend/book/")
            {
                return JsonResponse(
                    """
                    {
                      "code": 0,
                      "message": "ok",
                      "plan_data": {
                        "cell_data": [
                          {
                            "cell_name": "主播其他书籍",
                            "show_type": 326,
                            "book_data": [{"book_id": "701", "book_name": "主播另一本书"}]
                          }
                        ]
                      },
                      "data": [{"book_id": "702", "book_name": "大家在听A"}]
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

        AudiobookDetails details = await client.GetAudiobookDetailsAsync("700");
        await Assert.That(details.Audiobook.RelatedNovelId).IsEqualTo("800");
        // 主详情不应额外请求原著详情或推荐接口
        await Assert.That(paths.Contains("/reading/bookapi/multi-detail/v")).IsFalse();
        await Assert.That(paths.Contains("/reading/reader/recommend/book/")).IsFalse();

        AudiobookRecommendations recommendations = await client.GetAudiobookRecommendationsAsync(
            "700"
        );
        await Assert.That(recommendations.NarratorOtherAudiobooks.Count).IsEqualTo(1);
        await Assert
            .That(recommendations.NarratorOtherAudiobooks[0].Title)
            .IsEqualTo("主播另一本书");
        await Assert.That(recommendations.RecommendedAudiobooks.Count).IsEqualTo(1);
        await Assert.That(recommendations.RecommendedAudiobooks[0].Title).IsEqualTo("大家在听A");
    }

    [Test]
    public async Task AudiobookRecommendationsPropagatesProviderError()
    {
        using StubHandler handler = new(request =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path == "/service/2/device_register/")
            {
                return JsonResponse("""{"device_id":1234567890,"install_id":9876543210}""");
            }

            if (path == "/reading/reader/recommend/book/")
            {
                return JsonResponse("""{"code":"10001","message":"BAD_PARAM"}""");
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

        await Assert.ThrowsAsync<PhoenixReadApiProviderException>(async () =>
            await client.GetAudiobookRecommendationsAsync("700")
        );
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
